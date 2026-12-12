using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>What the load shown with a session asks the progression (INC-086).</summary>
public sealed class EarnedIncreaseTests
{
    [Fact]
    public void OneSetAtTheTopOfTheRangeDoesNotEarnALoad()
    {
        var full = Exposure(0, 60m, 12);
        var oneSet = full with { Sets = full.Sets.Take(1).ToArray() };

        var advice = AdaptationPlanner.AdviseRange([oneSet, oneSet with { At = full.At.AddDays(3) }], 8, 12, false, false);

        Assert.NotEqual(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice!.Action);
    }

    [Fact]
    public void TheWorkOfBothSessionsEarnsIt()
    {
        var advice = AdaptationPlanner.AdviseRange([Exposure(0, 60m, 12), Exposure(3, 60m, 12)], 8, 12, false, false);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice!.Action);
    }

    [Fact]
    public void ARangeNeverDoneHasNoAdvice() =>
        Assert.Null(AdaptationPlanner.AdviseRange([Exposure(0, 60m, 12)], 3, 5, false, false));

    /// <summary>No step is read from the loads used: two sets of dumbbells mixed do not make a step of half a kilo.</summary>
    [Fact]
    public void TheStepDoesNotComeFromTheLoadsInTheHistory()
    {
        var history = new[] { 20m, 22m, 22.5m, 24m, 24m }.Select((kg, i) => Exposure(i * 3, kg, i < 3 ? 8 : 12)).ToArray();

        var advice = AdaptationPlanner.Advise(history, holdActive: false, painPending: false);

        // The general step the engine already had, the same whatever was lifted before.
        var alone = AdaptationPlanner.Advise(history.TakeLast(2).ToArray(), holdActive: false, painPending: false);
        Assert.Equal(alone.NextLoadKg, advice.NextLoadKg);
        Assert.NotEqual(24.5m, advice.NextLoadKg);
    }

    private static ExerciseExposureRecord Exposure(int day, decimal kg, int reps) => new(
        new DateTimeOffset(2026, 10, 1, 10, 0, 0, TimeSpan.Zero).AddDays(day), "lift", 3, 8, 12, 2m, TrainingProgressionRule.DoubleProgression,
        true, Enumerable.Range(0, 3).Select(_ => new SetRecord(kg, reps, 2m, true, null, false)).ToArray(), WorkoutOutcome.Completed, "Good");
}
