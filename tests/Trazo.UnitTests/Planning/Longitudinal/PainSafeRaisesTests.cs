using Trazo.Application.Planning;
using Trazo.Application.Planning.Longitudinal;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning.Longitudinal;

/// <summary>Which raises an open pain hold stops, with the same profile and seed on both sides.</summary>
public sealed class PainSafeRaisesTests
{
    private static readonly PlanProfile Profile = PlanTestCatalog.Profile(
        TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4,
        ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"], null, null, 12, 75);

    private static MesocycleGeneration Generate(IReadOnlyDictionary<TrainingMuscleGroup, decimal> targets) => MesocycleGenerator.Generate(
        Profile, 7, new MesocycleSlot(3, 1, "accumulation", 6, 4), PlanTestCatalog.Candidates(), continuesPreviousBlock: true,
        learnedTargets: targets);

    private static Dictionary<(int, string), int> Sets(IReadOnlyDictionary<TrainingMuscleGroup, decimal> targets) => Generate(targets).Sessions
        .SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson).Select(e => (s.WeekNumber, e)))
        .GroupBy(x => (x.WeekNumber, x.e.ExerciseId)).ToDictionary(g => g.Key, g => g.Sum(x => x.e.Sets));

    /// <param name="previous">13 is a set more than the plan; 11 is a set given back to a muscle that had been lowered.</param>
    private static (Dictionary<TrainingMuscleGroup, decimal> Learned, (TrainingMuscleGroup, decimal, decimal)[] Raises,
        HashSet<string> Grows, HashSet<string> Others) Raise(decimal previous)
    {
        var learned = new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Lats] = previous + 1 };
        var raises = new[] { (TrainingMuscleGroup.Lats, previous, 13m) };
        var with = Sets(learned);
        var without = Sets(previous == 13m ? [] : new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Lats] = previous });
        var grows = with.Where(p => p.Value > without.GetValueOrDefault(p.Key)).Select(p => p.Key.Item2).ToHashSet();
        var others = with.Keys.Select(k => k.Item2).Where(id => !grows.Contains(id)).ToHashSet();
        Assert.NotEmpty(grows);
        Assert.NotEmpty(others);
        return (learned, raises, grows, others);
    }

    private static IReadOnlyList<TrainingMuscleGroup> Blocked(
        (Dictionary<TrainingMuscleGroup, decimal> Learned, (TrainingMuscleGroup, decimal, decimal)[] Raises, HashSet<string> Grows,
            HashSet<string> Others) raise, bool session, params string[] held) =>
        PainSafeRaises.Blocked(raise.Learned, raise.Raises, session, held.ToHashSet(), Generate);

    [Theory]
    [InlineData(13)]
    [InlineData(11)]
    public void ARaiseThatWouldLoadTheExerciseThatHurtsIsStopped(int previous)
    {
        var raise = Raise(previous);
        Assert.All(raise.Grows, exercise => Assert.Equal([TrainingMuscleGroup.Lats], Blocked(raise, false, exercise)));
    }

    [Theory]
    [InlineData(13)]
    [InlineData(11)]
    public void PainOnAnExerciseTheRaiseDoesNotReachStopsNothing(int previous)
    {
        var raise = Raise(previous);
        Assert.All(raise.Others, exercise => Assert.Empty(Blocked(raise, false, exercise)));
    }

    [Fact]
    public void SessionPainStopsEveryRaise_AndNoHoldStopsNone()
    {
        var raise = Raise(13m);
        Assert.Equal([TrainingMuscleGroup.Lats], Blocked(raise, true));
        Assert.Empty(Blocked(raise, false));
    }
}
