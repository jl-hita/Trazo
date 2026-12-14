using Trazo.Application.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>The functions of the muscles (docs/exercise-muscle-contributions.md): what the catalog states and how coverage is judged.</summary>
public sealed class MuscleFunctionTests
{
    private static IReadOnlyCollection<TrainingExerciseCandidate> Catalog => RealCatalog.Candidates();

    private static TrainingExerciseCandidate Of(string id) => Catalog.Single(c => c.ExerciseId == id);

    private static TrainingFunctionRole? Role(string id, TrainingMuscleFunction function) =>
        Of(id).Functions is { } functions && functions.TryGetValue(function, out var role) ? role : null;

    /// <summary>The rules of each family, so that a new or edited exercise cannot be graded unlike its siblings.</summary>
    [Fact]
    public void EveryExerciseOfTheCatalogFollowsTheRulesOfItsFamily()
    {
        Assert.All(Catalog, c =>
        {
            var expected = new SortedDictionary<TrainingMuscleFunction, TrainingFunctionRole>();
            var deltoids = c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Deltoids);
            var lateral = c.Emphasis?.Contains(TrainingExerciseEmphasis.LateralDeltoid) ?? false;
            switch (c.MovementPattern)
            {
                case TrainingMovementPattern.VerticalPush:
                    expected[TrainingMuscleFunction.AnteriorDeltoid] = TrainingFunctionRole.Direct;
                    expected[TrainingMuscleFunction.LateralDeltoid] = TrainingFunctionRole.Partial;
                    break;
                case TrainingMovementPattern.HorizontalPush:
                    expected[TrainingMuscleFunction.AnteriorDeltoid] = TrainingFunctionRole.Partial;
                    break;
                case TrainingMovementPattern.HorizontalPull:
                    expected[TrainingMuscleFunction.PosteriorDeltoid] = TrainingFunctionRole.Partial;
                    break;
                case TrainingMovementPattern.Accessory when deltoids:
                    var part = lateral ? TrainingMuscleFunction.LateralDeltoid
                        : c.ExerciseId.Contains("front-raise", StringComparison.Ordinal) ? TrainingMuscleFunction.AnteriorDeltoid
                        : TrainingMuscleFunction.PosteriorDeltoid;
                    expected[part] = TrainingFunctionRole.Direct;
                    break;
            }
            if (c.MovementPattern is TrainingMovementPattern.Squat or TrainingMovementPattern.Hinge or TrainingMovementPattern.SingleLeg
                && c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Glutes))
                expected[TrainingMuscleFunction.GluteHipExtension] = TrainingFunctionRole.Direct;
            if (c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Abductors))
                expected[TrainingMuscleFunction.HipAbduction] = TrainingFunctionRole.Direct;
            var hamstrings = c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings);
            if (c.MovementPattern == TrainingMovementPattern.Hinge && hamstrings > 0m)
                expected[TrainingMuscleFunction.HamstringHipExtension] =
                    hamstrings == TrainingStimulus.Direct ? TrainingFunctionRole.Direct : TrainingFunctionRole.Partial;
            if (c.MovementPattern == TrainingMovementPattern.Accessory && c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings))
                expected[TrainingMuscleFunction.KneeFlexion] = TrainingFunctionRole.Direct;

            var stated = new SortedDictionary<TrainingMuscleFunction, TrainingFunctionRole>(
                (c.Functions ?? new Dictionary<TrainingMuscleFunction, TrainingFunctionRole>()).ToDictionary(p => p.Key, p => p.Value));
            Assert.Equal((c.ExerciseId, string.Join(';', expected)), (c.ExerciseId, string.Join(';', stated)));
        });
    }

    [Fact]
    public void HipExtensionWithoutHamstringWorkDoesNotCoverTheHamstrings()
    {
        foreach (var id in new[] { "hip-thrust", "glute-bridge", "rack-pull", "sumo-deadlift", "squat" })
        {
            Assert.Null(Role(id, TrainingMuscleFunction.HamstringHipExtension));
            Assert.Null(Role(id, TrainingMuscleFunction.KneeFlexion));
        }
        Assert.Equal(TrainingFunctionRole.Partial, Role("deadlift", TrainingMuscleFunction.HamstringHipExtension));
        Assert.Equal(TrainingFunctionRole.Direct, Role("romanian-deadlift", TrainingMuscleFunction.HamstringHipExtension));
        // Abducting the hip is not extending it.
        Assert.Null(Role("side-lying-hip-abduction", TrainingMuscleFunction.GluteHipExtension));
    }

    private static TrainingExercisePrescription Prescribed(string id, int sets)
    {
        var c = Of(id);
        return new TrainingExercisePrescription(id, c.CatalogVersion, c.Name, 1, sets, 8, 12, 2m, 90,
            TrainingProgressionRule.DoubleProgression, "x", c.PrimaryMuscleGroups, c.SecondaryMuscleGroups,
            EffectiveSecondaryMuscleGroups: c.EffectiveSecondaryMuscleGroups ?? [], MuscleContributions: c.MuscleContributions);
    }

    private static TrainingSessionPrescription Session(params TrainingExercisePrescription[] exercises) =>
        new(1, DayOfWeek.Monday, "A", 5, exercises);

    private static TrainingFunctionSets Sets(TrainingFunctionCoverage coverage, TrainingMuscleFunction function) =>
        coverage.Functions.Single(f => f.Function == function);

    [Fact]
    public void PartialWorkIsKeptApartAndNeverAddsToTheVolumeOfTheMuscle()
    {
        var sessions = new[] { Session(Prescribed("bench-press", 4), Prescribed("barbell-row", 3)) };

        var coverage = TrainingMuscleFunctions.Cover(sessions, Catalog);

        Assert.Equal((0, 4), (Sets(coverage, TrainingMuscleFunction.AnteriorDeltoid).DirectSets, Sets(coverage, TrainingMuscleFunction.AnteriorDeltoid).PartialSets));
        Assert.Equal((0, 3), (Sets(coverage, TrainingMuscleFunction.PosteriorDeltoid).DirectSets, Sets(coverage, TrainingMuscleFunction.PosteriorDeltoid).PartialSets));
        Assert.Equal(0, Sets(coverage, TrainingMuscleFunction.LateralDeltoid).DirectSets);
        // The set count of the shoulders is the one it was: presses and rows do not count for it.
        Assert.False(TrainingStimulus.Volume(sessions[0].Exercises).ContainsKey(TrainingMuscleGroup.Deltoids));
        Assert.Empty(coverage.UnassessedSets);
    }

    [Fact]
    public void AnOverheadPressDoesNotStandInForTheOtherParts()
    {
        var coverage = TrainingMuscleFunctions.Cover([Session(Prescribed("ohp", 4)), Session(Prescribed("lateral-raise", 3))], Catalog);

        Assert.Equal((4, 1), (Sets(coverage, TrainingMuscleFunction.AnteriorDeltoid).DirectSets, Sets(coverage, TrainingMuscleFunction.AnteriorDeltoid).DirectSessions));
        Assert.Equal((3, 4), (Sets(coverage, TrainingMuscleFunction.LateralDeltoid).DirectSets, Sets(coverage, TrainingMuscleFunction.LateralDeltoid).PartialSets));
        Assert.Equal(0, Sets(coverage, TrainingMuscleFunction.PosteriorDeltoid).DirectSets);
    }

    [Fact]
    public void AnExerciseNobodyGradedIsNotAssessedRatherThanMissing()
    {
        var custom = Prescribed("lateral-raise", 3) with { ExerciseId = "my-raise" };

        var coverage = TrainingMuscleFunctions.Cover([Session(custom)], Catalog);

        Assert.Equal(3, coverage.UnassessedSets[TrainingMuscleGroup.Deltoids]);
        Assert.All(coverage.Functions, f => Assert.Equal(0, f.DirectSets + f.PartialSets));
    }

    [Theory]
    [InlineData("Chest", "AnteriorDeltoid", "Direct", false)]
    [InlineData("Chest", "AnteriorDeltoid", "Partial", true)]
    [InlineData("Chest", "KneeFlexion", "Partial", false)]
    [InlineData("Hamstrings", "KneeFlexion", "Direct", true)]
    public void AFunctionNeedsAMuscleThatCanServeIt(string primary, string function, string role, bool fits) =>
        Assert.Equal(fits, TrainingMuscleFunctions.Fits(
            Enum.Parse<TrainingMuscleFunction>(function), Enum.Parse<TrainingFunctionRole>(role), [primary],
            new Dictionary<string, decimal> { [primary] = 1m }));
}
