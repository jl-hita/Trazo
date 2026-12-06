using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// What the displayed duration can exceed the declared maximum by until the allocation limits with the same model (phase 5, decision D-P02):
/// the largest excess measured over the 770 profiles and 5 seeds of the engine baseline. Tests of what a program or a plan SHOWS use it;
/// tests of what the engine DECIDES read <c>PlanningMinutes</c> and need no margin.
/// </summary>
internal static class DisplayedExcess
{
    public const int LargestMinutes = 16;
}

/// <summary>PR 1c: the duration the person is told counts the approach sets that are prescribed and the second side of one-sided work.</summary>
public sealed class DisplayedDurationTests
{
    private static TrainingExercisePrescription Exercise(string id, int sets, int min, int max, int rest, int? warmup = null) => new(
        id, "v", id, 1, sets, min, max, 2m, rest, TrainingProgressionRule.DoubleProgression, "x",
        [TrainingMuscleGroup.Chest], [], WarmupSets: warmup);

    private static decimal Displayed(IReadOnlyList<TrainingExercisePrescription> exercises, params string[] unilateral) =>
        SessionClosure.DisplayedSeconds(exercises, new Dictionary<string, string>(), [], unilateral.ToHashSet());

    private static decimal Engine(IReadOnlyList<TrainingExercisePrescription> exercises) =>
        SessionClosure.GeneratedSeconds(exercises, new Dictionary<string, string>(), []);

    [Fact]
    public void WithoutApproachSetsOrOneSidedWorkTheDisplayedDurationIsTheEnginesOwn()
    {
        var plain = new[] { Exercise("a", 3, 8, 12, 90), Exercise("b", 4, 10, 15, 60) };
        Assert.Equal(Engine(plain), Displayed(plain));
    }

    [Fact]
    public void TheSecondSideOfAOneSidedExerciseTakesItsWorkAgain()
    {
        var session = new[] { Exercise("a", 3, 8, 12, 90), Exercise("lunge", 3, 8, 12, 90) };
        // 3 sets of 10 repetitions on average at 2.5 s.
        Assert.Equal(75m, Displayed(session, "lunge") - Engine(session));
        Assert.Equal(0m, Displayed(session, "not-in-the-session") - Engine(session));
    }

    [Fact]
    public void TwoApproachSetsAreCoveredByTheSessionAndEachOneBeyondTakesNinetySeconds()
    {
        Assert.Equal(0m, Displayed([Exercise("a", 3, 8, 12, 90, warmup: 2)]) - Engine([Exercise("a", 3, 8, 12, 90, warmup: 2)]));
        var five = new[] { Exercise("a", 3, 8, 12, 90, warmup: 2), Exercise("b", 3, 8, 12, 90, warmup: 1), Exercise("c", 3, 8, 12, 90, warmup: 2) };
        Assert.Equal(3 * 90m, Displayed(five) - Engine(five));
    }

    [Fact]
    public void TheRampOfAHeavyLiftIsNotCountedTwice()
    {
        // 5 repetitions with 240 s of rest: a ramp of four sets; the engine's model already adds two sets' worth, the displayed one counts the four once.
        var heavy = new[] { Exercise("squat", 4, 3, 5, 240, warmup: 4) };
        Assert.Equal(Engine(heavy), Displayed(heavy));
        var withAnother = new[] { Exercise("squat", 4, 3, 5, 240, warmup: 4), Exercise("press", 3, 8, 12, 90, warmup: 1) };
        Assert.Equal(1 * 90m, Displayed(withAnother) - Engine(withAnother));
    }

    [Fact]
    public void ARoutineWrittenByHandKeepsItsOwnModel()
    {
        var json = PrescriptionJson.Serialize([Exercise("a", 4, 8, 12, 90), Exercise("lunge", 3, 8, 12, 90)]);
        var facts = new ExerciseFacts(new HashSet<string>(), new HashSet<string> { "lunge" });
        Assert.Equal(SessionClosure.Minutes(json, SessionModel.Manual), SessionClosure.Minutes(json, SessionModel.Manual, facts));
    }
}
