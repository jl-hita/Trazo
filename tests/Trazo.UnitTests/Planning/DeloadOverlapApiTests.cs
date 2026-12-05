using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>The automatic deload never lightens a second time what the plan already made light.</summary>
public sealed class DeloadOverlapApiTests() : PlansApiBase(enforced: false)
{
    [Fact]
    public async Task AnAutomaticDeloadLeavesTheSessionsOfAPlannedDeloadAsTheyWere()
    {
        var (user, client, week) = await StartPlanAsync();
        var sessions = week.GetProperty("sessions").EnumerateArray().ToList();
        async Task StressedAsync(JsonElement session, int hoursAgo)
        {
            var response = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetGuid()}/log", new
            {
                outcome = "Partial", nonCompletionReason = "Fatigue", recovery = "Insufficient", sessionRpe = 10, performedAt = Now.AddHours(-hoursAgo),
                sets = session.GetProperty("exercises").EnumerateArray().Select(e => new
                {
                    exerciseId = e.GetProperty("exerciseId").GetString(), setNumber = 1, weightKg = 50m, repetitions = 6, rir = 0, completed = true
                }).ToArray()
            });
            Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        }
        await StressedAsync(sessions[0], 3);
        await StressedAsync(sessions[1], 2);
        // The fourth session of the week opens the block the plan had already made a deload.
        var planned = await InDbAsync(async db =>
        {
            var session = await db.PlannedSessions.SingleAsync(s => s.Id == sessions[3].GetProperty("id").GetGuid());
            var block = await db.TrainingMesocycles.AsNoTracking().SingleAsync(m => m.Id == session.MesocycleId);
            var deload = new TrainingMesocycle
            {
                Id = Guid.NewGuid(), PlanId = block.PlanId, Sequence = block.Sequence + 1, PhaseSequenceNumber = block.PhaseSequenceNumber,
                PhaseType = "deload", IsDeload = true, StartWeek = block.StartWeek + block.Weeks, Weeks = 1,
                CreatedAt = block.CreatedAt
            };
            db.TrainingMesocycles.Add(deload);
            session.MesocycleId = deload.Id;
            await db.SaveChangesAsync();
            return (session.Id, session.PrescriptionJson);
        });

        await StressedAsync(sessions[2], 1);

        var records = await InDbAsync(db => db.PlanAdaptations.AsNoTracking().Where(a => a.PlanId != Guid.Empty).ToListAsync());
        Assert.Contains(records, a => a.Kind == "deload");
        var after = await InDbAsync(db => db.PlannedSessions.AsNoTracking().SingleAsync(s => s.Id == planned.Id));
        Assert.Equal(planned.PrescriptionJson, after.PrescriptionJson);
        Assert.False(PrescriptionJson.IsAdaptationDeload(after.PrescriptionJson));
        Assert.NotEqual(Guid.Empty, user.Id);
    }

    private async Task<T> InDbAsync<T>(Func<TrazoDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }
}
