using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The learning between blocks does not add work that an open pain hold keeps from going up: nothing at all while the pain is about
/// a whole session, and nothing on the exercise that hurts when the pain is about one.
/// </summary>
public sealed class LearningPainHoldTests() : PlansApiBase(enforced: false)
{
    private async Task<T> InDbAsync<T>(Func<TrazoDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    private sealed record Generated(List<(string Action, string Muscle, string Reason)> Decisions, Dictionary<string, int> ThirdBlockSets);

    /// <summary>Two stalled, well tolerated blocks that asked for more back (lats); then the block after them is generated.</summary>
    private async Task<Generated> GenerateAfterTwoStalledBlocksAsync(string email, Func<Guid, List<string>, IEnumerable<PainHold>> holds)
    {
        var (user, client, _) = await StartPlanAsync(email);
        var exercises = await InDbAsync(async db => (await db.PlannedSessions.AsNoTracking()
                .Where(s => db.TrainingPlans.Any(p => p.Id == s.PlanId && p.UserId == user.Id)).Select(s => s.PrescriptionJson).ToListAsync())
            .SelectMany(json => Trazo.Application.Planning.PrescriptionJson.Read(json).Select(e => e.ExerciseId)).Distinct().Order().ToList());
        await InDbAsync(async db =>
        {
            var plan = await db.TrainingPlans.SingleAsync(p => p.UserId == user.Id);
            for (var sequence = 1; sequence <= 2; sequence++)
                foreach (var row in ExpertReviewCases.Rows(plan.Id, sequence, new ExpertReviewCases.Week(0m, Low: 2)))
                {
                    row.UserId = user.Id;
                    row.Muscle = "Lats";
                    row.ProcessedThrough = Now;
                    db.MuscleWeekObservations.Add(row);
                }
            plan.StartDate = DateOnly.FromDateTime(Now.UtcDateTime).AddDays(-7 * 5);
            db.PainHolds.AddRange(holds(user.Id, exercises));
            return await db.SaveChangesAsync();
        });

        await client.GetAsync("/api/v1/plans/current/week");

        var decisions = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/volume-decisions"))).GetProperty("decisions")
            .EnumerateArray().Select(d => (d.GetProperty("action").GetString()!, d.GetProperty("muscle").GetString()!, d.GetProperty("reason").GetString()!)).ToList();
        var sets = await InDbAsync(async db =>
        {
            var plan = await db.TrainingPlans.AsNoTracking().SingleAsync(p => p.UserId == user.Id);
            var block = await db.TrainingMesocycles.AsNoTracking().Where(m => m.PlanId == plan.Id).OrderByDescending(m => m.Sequence).FirstAsync();
            return (await db.PlannedSessions.AsNoTracking().Where(s => s.MesocycleId == block.Id).Select(s => s.PrescriptionJson).ToListAsync())
                .SelectMany(json => Trazo.Application.Planning.PrescriptionJson.Read(json)).GroupBy(e => e.ExerciseId)
                .ToDictionary(g => g.Key, g => g.Sum(e => e.Sets));
        });
        return new(decisions, sets);
    }

    private static PainHold Hold(Guid user, string? exercise, DateTimeOffset? resolved = null) => new()
    {
        Id = Guid.NewGuid(), UserId = user, ExerciseId = exercise, OpenedAt = Now.AddDays(-90), ResolvedAt = resolved
    };

    private static bool Raised(Generated generated) => generated.Decisions.Any(d => d.Action == "increase");

    [Fact]
    public async Task WithoutHolds_TheStalledMuscleGetsOneSetMore()
    {
        var generated = await GenerateAfterTwoStalledBlocksAsync("none@example.com", (_, _) => []);
        Assert.True(Raised(generated), string.Join(" | ", generated.Decisions));
    }

    [Fact]
    public async Task AnOpenSessionPainStopsEveryRaise()
    {
        var generated = await GenerateAfterTwoStalledBlocksAsync("session@example.com", (user, _) => [Hold(user, null)]);

        Assert.False(Raised(generated), string.Join(" | ", generated.Decisions));
        Assert.Contains(generated.Decisions, d => d.Muscle == "Lats" && d.Action == "hold" && d.Reason.Contains("dolor"));
    }

    [Fact]
    public async Task APainOnEveryExerciseStopsTheRaise_AndOneOnAnExerciseNotInThePlanDoesNot()
    {
        var everything = await GenerateAfterTwoStalledBlocksAsync("all@example.com", (user, exercises) => exercises.Select(e => Hold(user, e)));
        Assert.False(Raised(everything), string.Join(" | ", everything.Decisions));

        var elsewhere = await GenerateAfterTwoStalledBlocksAsync("other@example.com", (user, _) => [Hold(user, "an-exercise-not-in-the-plan")]);
        Assert.True(Raised(elsewhere), string.Join(" | ", elsewhere.Decisions));
    }

    [Fact]
    public async Task AConfirmedPainNoLongerStopsTheLearning()
    {
        var generated = await GenerateAfterTwoStalledBlocksAsync("closed@example.com",
            (user, exercises) => exercises.Select(e => Hold(user, e, Now.AddDays(-80))).Append(Hold(user, null, Now.AddDays(-80))));

        Assert.True(Raised(generated), string.Join(" | ", generated.Decisions));
    }
}
