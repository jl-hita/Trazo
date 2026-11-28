using Trazo.Application.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;
using M = Trazo.Training.TrainingMuscleGroup;

namespace Trazo.UnitTests.Training;

/// <summary>Repetition ranges by exercise and goal, and progression and loads over wide ranges.</summary>
public sealed class RepetitionPrescriptionTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = RealCatalog.Candidates();
    private static readonly Dictionary<string, TrainingExerciseCandidate> ById = Catalog.ToDictionary(c => c.ExerciseId);

    private static IReadOnlyList<TrainingExercisePrescription> Generated(
        TrainingGoal goal, TrainingExperience experience, IReadOnlyCollection<TrainingExerciseCandidate>? catalog = null)
    {
        var profile = PlanTestCatalog.Profile(goal, experience, 4, [], [], [], minutes: 75);
        var block = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), catalog ?? Catalog);
        Assert.True(block.Succeeded, string.Join(" ", block.Errors));
        return block.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).ToList();
    }

    [Theory]
    [InlineData(TrainingExperience.Intermediate)]
    [InlineData(TrainingExperience.Advanced)]
    public void HypertrophyStartsAtThePreferredRangeOfEachExercise(TrainingExperience experience)
    {
        var exercises = Generated(TrainingGoal.Hypertrophy, experience);

        Assert.All(exercises, e => Assert.Equal(
            ById[e.ExerciseId].HypertrophyPreferredRepRange, new TrainingRepetitionRange(e.MinRepetitions, e.MaxRepetitions)));
        // Different exercises ask different things: there is no single range for everything.
        Assert.True(exercises.Select(e => (e.MinRepetitions, e.MaxRepetitions)).Distinct().Count() > 1);
    }

    [Fact]
    public void ABeginnerStartsHigherAndStaysInsideWhatTheExerciseAllows()
    {
        Assert.All(Generated(TrainingGoal.Hypertrophy, TrainingExperience.Beginner), e =>
        {
            var allowed = ById[e.ExerciseId].HypertrophyAllowedRepRange!;
            Assert.True(allowed.Contains(new(e.MinRepetitions, e.MaxRepetitions)), e.ExerciseId);
            Assert.True(e.MinRepetitions >= Math.Min(8, ById[e.ExerciseId].HypertrophyPreferredRepRange!.Max - 2), e.ExerciseId);
        });
    }

    [Fact]
    public void StrengthKeepsItsOwnRanges()
    {
        var plain = Catalog.Select(c => c with { HypertrophyPreferredRepRange = null, HypertrophyAllowedRepRange = null }).ToList();
        var graded = Generated(TrainingGoal.Strength, TrainingExperience.Intermediate);
        var ungraded = Generated(TrainingGoal.Strength, TrainingExperience.Intermediate, plain);

        Assert.Equal(
            ungraded.Select(e => (e.ExerciseId, e.MinRepetitions, e.MaxRepetitions)),
            graded.Select(e => (e.ExerciseId, e.MinRepetitions, e.MaxRepetitions)));
        Assert.Contains(graded, e => e.MaxRepetitions <= 6);
    }

    [Fact]
    public void ACatalogWithoutRangesKeepsTheEarlierOnes()
    {
        var plain = Catalog.Select(c => c with { HypertrophyPreferredRepRange = null, HypertrophyAllowedRepRange = null }).ToList();

        var ranges = Generated(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, plain)
            .Select(e => (e.MinRepetitions, e.MaxRepetitions)).Distinct();

        Assert.All(ranges, r => Assert.Contains(r, new[] { (6, 10), (8, 12), (10, 15), (12, 20) }));
    }

    private static TrainingExerciseProgressionPrescription Wide(int min = 10, int max = 20) =>
        new("raise", 3, min, max, 2m, TrainingProgressionRule.DoubleProgression, 1m);

    private static TrainingExerciseExposure Exposure(decimal load, int reps, decimal? rir = null) =>
        new(Enumerable.Repeat(new TrainingExecutedSet("working", load, reps, rir, true), 3).ToArray());

    [Fact]
    public void WithoutReserve_ReachingTheTopNeedsThreeSessions_ButClearlyPassingItNeedsTwo()
    {
        var atTop = TrainingExerciseProgressionEngine.Evaluate(Wide(), [Exposure(30, 20), Exposure(30, 20)]);
        var above = TrainingExerciseProgressionEngine.Evaluate(Wide(), [Exposure(30, 22), Exposure(30, 23)]);

        Assert.Equal(TrainingExerciseProgressionAction.ConfirmTopOfRange, atTop.Action);
        Assert.Equal(TrainingExerciseProgressionAction.IncreaseLoad, above.Action);
    }

    [Fact]
    public void OneBadSessionNeverMovesTheLoad()
    {
        var advice = TrainingExerciseProgressionEngine.Evaluate(Wide(), [Exposure(30, 15, 2), Exposure(30, 7, 0)]);

        Assert.Equal(TrainingExerciseProgressionAction.HoldAndReview, advice.Action);
        Assert.Null(advice.SuggestedLoadKg);
    }

    [Fact]
    public void ANewRangeStartsItsOwnHistory()
    {
        var earlier = Exposure(30, 12, 2) with { HistoricalPrescription = new(3, 8, 12, 2m) };
        var now = Exposure(30, 20, 2) with { HistoricalPrescription = new(3, 10, 20, 2m) };

        var advice = TrainingExerciseProgressionEngine.Evaluate(Wide(), [earlier, now]);

        Assert.Equal(TrainingExerciseProgressionAction.ConfirmTopOfRange, advice.Action);
    }

    [Fact]
    public void ALongSetOnlyRaisesTheLoadHalfAsFar()
    {
        TrainingExecutedSet[] Done(int reps) => [new("working", 100m, reps, 3m, true)];

        var fromShort = TrainingLoadEstimator.Suggest(Done(10), 3, 6, 2m, 0.5m)!;
        var fromLong = TrainingLoadEstimator.Suggest(Done(25), 3, 6, 2m, 0.5m)!;

        Assert.Equal(110m, fromShort.LoadKg);
        Assert.Equal(105m, fromLong.LoadKg);
    }

    [Fact]
    public void MovingToManyMoreRepetitionsMayLowerTheLoadMoreThanAFailureDoes()
    {
        TrainingExecutedSet[] done = [new("working", 100m, 6, 2m, true)];

        Assert.Equal(90m, TrainingLoadEstimator.Suggest(done, 15, 20, 2m, 0.5m)!.LoadKg);
        Assert.Equal(81m, TrainingLoadEstimator.Suggest(done, 15, 20, 2m, 0.5m,
            maximumDropPercent: TrainingLoadEstimator.NewRangeMaximumDropPercent)!.LoadKg);
    }

    [Fact]
    public void WithoutReserveAnEstimateNeverLowersALoadThatStayedInTheRange()
    {
        IReadOnlyList<TrainingExecutedSet> session = [new("working", 100m, 8, null, true)];

        Assert.Equal(100m, LoadEstimation.Estimate([session, session], 8, 12, 2m, 100m));
        // With the reserve written the same sessions do say the load is heavy.
        IReadOnlyList<TrainingExecutedSet> toFailure = [new("working", 100m, 8, 0m, true)];
        Assert.True(LoadEstimation.Estimate([toFailure, toFailure], 8, 12, 2m, 100m) < 100m);
    }

    private static string Stored(int min, int max) => PrescriptionJson.Serialize(
    [
        new TrainingExercisePrescription("lateral-raise", "1", "Elevación", 1, 3, min, max, 2m, 90,
            TrainingProgressionRule.DoubleProgression, "x", [M.Deltoids], [])
    ]);

    [Fact]
    public void ASwapBringsTheReplacementsRangeOnlyWhenItDoesNotAdmitTheOldOne()
    {
        var squat = ById["squat"];

        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(Stored(10, 20), "lateral-raise", squat, out var fitted, out _, true));
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(Stored(8, 12), "lateral-raise", squat, out var kept, out _, true));
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(Stored(10, 20), "lateral-raise", squat, out var written, out _));

        var replaced = Assert.Single(PrescriptionJson.Read(fitted));
        Assert.Equal((6, 10), (replaced.MinRepetitions, replaced.MaxRepetitions));
        Assert.Equal((8, 12), (PrescriptionJson.Read(kept)[0].MinRepetitions, PrescriptionJson.Read(kept)[0].MaxRepetitions));
        // What a person wrote is theirs.
        Assert.Equal((10, 20), (PrescriptionJson.Read(written)[0].MinRepetitions, PrescriptionJson.Read(written)[0].MaxRepetitions));
        Assert.Equal(1m, replaced.Contribution(M.Quadriceps));
    }
}
