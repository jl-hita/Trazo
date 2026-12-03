using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>Old history, exercise tolerance and aerobic work in the recovery advice (engine 0.26.0).</summary>
public sealed class IndividualisationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Only_what_came_after_the_last_long_break_counts()
    {
        var days = new[] { -200, -190, -100, -20, -10 }.Select(d => Now.AddDays(d)).ToArray();
        Assert.Equal(days[3..], StaleHistory.SinceLastBreak(days, d => d));
        Assert.Equal(days[..2], StaleHistory.SinceLastBreak(days[..2], d => d));
        Assert.False(StaleHistory.IsStale(Now.AddDays(-StaleHistory.Days), Now));
        Assert.True(StaleHistory.IsStale(Now.AddDays(-StaleHistory.Days - 1), Now));
    }

    [Fact]
    public void One_complaint_is_not_enough_and_old_complaints_are_forgotten()
    {
        ToleranceExposure At(string id, int days, bool complaint) => new(id, Now.AddDays(-days), complaint);
        var bad = ExerciseTolerance.PoorlyTolerated(
        [
            At("once", 3, true), At("once", 10, false),
            At("twice", 3, true), At("twice", 10, true),
            At("long-ago", 100, true), At("long-ago", 110, true),
            At("diluted", 1, false), At("diluted", 2, false), At("diluted", 3, false), At("diluted", 4, false), At("diluted", 5, false),
            At("diluted", 6, true), At("diluted", 7, true)
        ], Now);
        Assert.Equal(["twice"], bad);
    }

    [Fact]
    public void A_badly_tolerated_exercise_loses_priority_and_is_never_removed()
    {
        var candidates = PlanTestCatalog.Candidates();
        var id = candidates[0].ExerciseId;
        var changed = ExerciseTolerance.Deprioritise(candidates, new HashSet<string> { id });
        Assert.Equal(candidates.Count, changed.Count);
        Assert.Equal(Math.Max(0, candidates[0].SelectionPriority - ExerciseTolerance.PriorityPenalty), changed[0].SelectionPriority);
        Assert.Equal(candidates[1], changed[1]);
    }

    [Theory]
    [InlineData("run", 30, true, RecoveryState.Wait)]
    [InlineData("run", 30, false, RecoveryState.Ready)]
    [InlineData("bike", 45, true, RecoveryState.Wait)]
    [InlineData("swim", 90, true, RecoveryState.Ready)]
    [InlineData("walk", 180, true, RecoveryState.Ready)]
    public void Only_hard_or_long_leg_work_delays_a_leg_session(string kind, int minutes, bool hard, RecoveryState expected)
    {
        var legs = new RecoveryCandidate(Guid.NewGuid(), 1, "Legs", [new RecoveryPlannedExercise(["Quadriceps"], [], 6)]);
        var chest = new RecoveryCandidate(Guid.NewGuid(), 2, "Chest", [new RecoveryPlannedExercise(["Chest"], [], 6)]);
        var cardio = new[] { new RecoveryCardio(Now.AddHours(-2), kind, minutes, hard) };
        var result = RecoveryAdvisor.Recommend([legs, chest], [], Now, TrainingExperience.Intermediate, cardio: cardio);
        Assert.Equal(expected, result.Next.State);
        if (expected != RecoveryState.Ready) Assert.Equal(chest.SessionId, Assert.Single(result.Alternatives).SessionId);
    }
}
