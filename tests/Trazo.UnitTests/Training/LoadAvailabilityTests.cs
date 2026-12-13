using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>A next load is a number only when that load is known to be available (INC-089).</summary>
public sealed class LoadAvailabilityTests
{
    private static readonly LoadAvailability Dumbbells = LoadAvailability.Of([36m, 38m, 40m, 42m, 44m]);

    [Fact]
    public void ItOnlyAnswersAboutALoadThatIsOneOfItsOwn()
    {
        Assert.Equal(42m, Dumbbells.NextAbove(40m));
        Assert.Equal(38m, Dumbbells.NextBelow(40m));
        Assert.Null(Dumbbells.NextAbove(44m));
        Assert.Null(Dumbbells.NextAbove(41m));
        Assert.Null(LoadAvailability.Unknown.NextAbove(40m));
    }

    /// <summary>Unknown, as every exercise is today: the direction and the load last used as a reference, no other number.</summary>
    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(60)]
    [InlineData(140)]
    public void WithoutAvailabilityNoOtherWeightIsEverNamed(int kg)
    {
        var up = Advise(null, Top(0, kg), Top(3, kg));
        Assert.Equal((nameof(TrainingExerciseProgressionAction.IncreaseLoad), kg, TrainingLoadGuidance.NextAvailable),
            (up.Action, up.NextLoadKg, up.LoadGuidance));

        var down = Advise(null, Session(0, kg, reps: 6), Session(3, kg, reps: 6));
        Assert.Equal((nameof(TrainingExerciseProgressionAction.ReduceLoad), (decimal?)null, TrainingLoadGuidance.LowerAvailable),
            (down.Action, down.NextLoadKg, down.LoadGuidance));

        var easy = Advise(null, Session(0, kg, rir: 5m));
        Assert.Equal(kg, easy.NextLoadKg);
    }

    /// <summary>Having lifted 57.5 and 60 says nothing about 62.5 being there.</summary>
    [Fact]
    public void TwoLoadsInARowDoNotGiveAThird()
    {
        var advice = Advise(null, Top(0, 57.5m), Top(3, 60m), Top(6, 60m));

        Assert.Equal(60m, advice.NextLoadKg);
        Assert.Equal(TrainingLoadGuidance.NextAvailable, advice.LoadGuidance);
    }

    [Theory]
    // Dumbbells of two in two, a barbell with its plates, a stack of five in five.
    [InlineData(new[] { 38, 40, 42 }, 40, 42)]
    [InlineData(new[] { 120, 125, 130 }, 120, 125)]
    [InlineData(new[] { 95, 100, 105 }, 100, 105)]
    public void AKnownNextLoadWithinTheCeilingIsGiven(int[] loads, int now, int next)
    {
        var advice = Advise(Known(loads), Top(0, now), Top(3, now));

        Assert.Equal(next, advice.NextLoadKg);
        Assert.Null(advice.LoadGuidance);
    }

    [Theory]
    [InlineData(new[] { 40, 45 }, 40)]
    [InlineData(new[] { 40, 50, 60 }, 40)]
    public void AKnownJumpAboveTheCeilingIsEarnedWithRepetitionsFirst(int[] loads, int now)
    {
        var advice = Advise(Known(loads), Top(0, now), Top(3, now));

        Assert.Equal(nameof(TrainingExerciseProgressionAction.AddRepetitions), advice.Action);
        Assert.Equal(now, advice.NextLoadKg);
    }

    /// <summary>Another gym, another set, the total written where the loads are per hand, pounds: the current load is not one of them.</summary>
    [Theory]
    [InlineData(new[] { 20, 22, 24 }, 44)]
    [InlineData(new[] { 35, 40, 45, 50 }, 22)]
    [InlineData(new[] { 90, 110, 130 }, 60)]
    public void LoadsThatAreNotTheOnesBeingLiftedSayNothing(int[] loads, int now)
    {
        var advice = Advise(Known(loads), Top(0, now), Top(3, now));

        Assert.Equal(now, advice.NextLoadKg);
        Assert.Equal(TrainingLoadGuidance.NextAvailable, advice.LoadGuidance);
    }

    /// <summary>Each exercise carries its own loads: the same history gives each set of dumbbells its own next one.</summary>
    [Fact]
    public void TwoSetsOfDumbbellsDoNotShareTheirSteps()
    {
        Assert.Equal(42m, Advise(Known([40, 42]), Top(0, 40m), Top(3, 40m)).NextLoadKg);
        Assert.Equal(41m, Advise(Known([40, 41]), Top(0, 40m), Top(3, 40m)).NextLoadKg);
    }

    [Fact]
    public void AKnownReductionGoesToALoadThatExists()
    {
        var advice = Advise(Known([50, 55, 60]), Session(0, 60m, reps: 6), Session(3, 60m, reps: 6));

        Assert.Contains(advice.NextLoadKg, new decimal?[] { 50m, 55m });
        Assert.Null(advice.LoadGuidance);
    }

    [Fact]
    public void ACalibrationLandsOnAKnownLoad()
    {
        var advice = Advise(Known([100, 103, 108, 120]), Session(0, 100m, rir: 5m));

        Assert.Equal(108m, advice.NextLoadKg);
    }

    [Theory]
    [InlineData("pain")]
    [InlineData("pause")]
    [InlineData("recovery")]
    [InlineData("incomplete")]
    public void NothingHeavierIsSaidWhenSomethingHoldsIt(string what)
    {
        var first = Top(0, 40m);
        var last = Top(3, 40m);
        if (what == "pain") last = last with { Sets = last.Sets.Select(s => s with { Pain = true }).ToArray() };
        if (what == "recovery") last = last with { Recovery = "Insufficient" };
        if (what == "incomplete")
            last = last with { Sets = last.Sets.Select((s, i) => i == 0 ? s : new SetRecord(null, null, null, false, "time", false)).ToArray() };

        foreach (var available in new[] { null, Dumbbells })
        {
            var advice = AdaptationPlanner.Advise(
                [first with { Availability = available }, last with { Availability = available }], holdActive: what == "pause", painPending: false);

            Assert.Null(advice.LoadGuidance);
            Assert.True(advice.NextLoadKg is null or <= 40m);
        }
    }

    [Theory]
    [InlineData(TrainingLoadMode.BodyweightLoadable, 0)]
    [InlineData(TrainingLoadMode.BodyweightLoadable, 10)]
    [InlineData(TrainingLoadMode.Assisted, 30)]
    public void AddedWeightAndAssistanceAreNeverNumbersEither(TrainingLoadMode mode, int kg)
    {
        var advice = Advise(null, Top(0, kg) with { LoadMode = mode }, Top(3, kg) with { LoadMode = mode });

        Assert.DoesNotContain("2.5", advice.Explanation);
        Assert.DoesNotContain("2,5", advice.Explanation);
        Assert.True(advice.NextLoadKg is null || advice.NextLoadKg == kg);
    }

    private static LoadAvailability Known(int[] loads) => LoadAvailability.Of(loads.Select(x => (decimal)x));

    private static ExerciseAdvice Advise(LoadAvailability? available, params ExerciseExposureRecord[] history) =>
        AdaptationPlanner.Advise(history.Select(e => e with { Availability = available }).ToArray(), holdActive: false, painPending: false);

    private static ExerciseExposureRecord Top(int day, decimal kg) => Session(day, kg);

    private static ExerciseExposureRecord Session(int day, decimal kg, int reps = 12, decimal rir = 2m) => new(
        new DateTimeOffset(2026, 10, 1, 10, 0, 0, TimeSpan.Zero).AddDays(day), "lift", 3, 8, 12, 2m, TrainingProgressionRule.DoubleProgression,
        true, Enumerable.Range(0, 3).Select(_ => new SetRecord(kg, reps, rir, true, null, false)).ToArray(), WorkoutOutcome.Completed, "Good");
}
