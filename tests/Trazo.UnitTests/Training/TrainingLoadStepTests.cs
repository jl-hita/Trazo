using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

public sealed class TrainingLoadStepTests
{
    [Theory]
    // Too few different loads to say anything.
    [InlineData("dumbbell", "22,24", null)]
    [InlineData("dumbbell", "24,24,24", null)]
    // Dumbbells that go up 2 kg, a stack of 5, microplates on a bar.
    [InlineData("dumbbell", "20,22,24", "2")]
    [InlineData("leg_press_machine", "40,45,50", "5")]
    [InlineData("cable", "25,30,40", "5")]
    [InlineData("barbell", "60,61.25,62.5", "1.25")]
    // A bar takes smaller plates whatever was added until now, and so does what the catalog does not know.
    [InlineData("barbell", "40,45,50", null)]
    [InlineData("smith_machine", "40,45,50", null)]
    [InlineData(null, "40,45,50", null)]
    // Jumps larger than any usual step, loads that are no grid, and pounds written as kilos.
    [InlineData("leg_press_machine", "40,50,60", null)]
    [InlineData("leg_press_machine", "40,45,52.5", null)]
    [InlineData("dumbbell", "20,20.4,20.8", null)]
    public void AStepIsOnlyReadWhenTheLoadsShowOne(string? equipment, string loads, string? expected) =>
        Assert.Equal(expected is null ? null : Parse(expected), TrainingLoadStep.Observed(equipment, loads.Split(',').Select(Parse)));

    [Fact]
    public void WithoutAStepInTheHistoryTheGeneralDefaultStands()
    {
        Assert.Equal(1m, TrainingLoadStep.For(12m, "dumbbell", [12m]));
        Assert.Equal(2.5m, TrainingLoadStep.For(60m, "leg_press_machine", []));
    }

    [Theory]
    // The engine asks for the load that exists on the stack, once the repetitions support a jump of more than five percent.
    [InlineData("leg_press_machine", 65)]
    // On a bar the same history means large jumps were chosen, not that small plates are missing.
    [InlineData("barbell", 62.5)]
    public void TheProgressionUsesTheStepOfTheEquipment(string equipment, decimal expected)
    {
        var history = new[] { Exposure(equipment, 0, 50m, 8), Exposure(equipment, 3, 55m, 8), Exposure(equipment, 6, 60m, 12), Exposure(equipment, 9, 60m, 12) };

        var advice = AdaptationPlanner.Advise(history, holdActive: false, painPending: false);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice.Action);
        Assert.Equal(expected, advice.NextLoadKg);
    }

    [Fact]
    public void OneSetAtTheTopOfTheRangeDoesNotEarnALoad()
    {
        var full = Exposure("barbell", 0, 60m, 12);
        var oneSet = full with { Sets = full.Sets.Take(1).ToArray() };

        var advice = AdaptationPlanner.AdviseRange([oneSet, oneSet with { At = full.At.AddDays(3) }], 8, 12, false, false);

        Assert.NotEqual(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice!.Action);
    }

    [Fact]
    public void ARangeNeverDoneHasNoAdvice() =>
        Assert.Null(AdaptationPlanner.AdviseRange([Exposure("barbell", 0, 60m, 12)], 3, 5, false, false));

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    private static ExerciseExposureRecord Exposure(string equipment, int day, decimal kg, int reps) => new(
        new DateTimeOffset(2026, 10, 1, 10, 0, 0, TimeSpan.Zero).AddDays(day), "lift", 3, 8, 12, 2m, TrainingProgressionRule.DoubleProgression,
        true, Enumerable.Range(0, 3).Select(_ => new SetRecord(kg, reps, 2m, true, null, false)).ToArray(), WorkoutOutcome.Completed, "Good",
        Equipment: equipment);
}
