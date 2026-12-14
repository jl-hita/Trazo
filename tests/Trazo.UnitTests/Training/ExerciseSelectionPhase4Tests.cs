using Trazo.Application.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning.Baseline;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>Selection rules that read the muscle functions (docs/planning-engine.md, "Selection and replacements").</summary>
public sealed class ExerciseSelectionPhase4Tests
{
    private static IReadOnlyCollection<TrainingExerciseCandidate> Catalog => RealCatalog.Candidates();
    private static readonly int[] Seeds = [1, 2, 3, 7, 42, 100, 2026, 31337];
    private static readonly string[] Thrusts =
        ["hip-thrust", "barbell-glute-bridge", "glute-bridge", "plate-loaded-glute-drive", "single-leg-glute-bridge"];

    private static TrainingExerciseCandidate Of(string id) => Catalog.Single(c => c.ExerciseId == id);

    private static bool Direct(string id, TrainingMuscleFunction function) =>
        Catalog.First(c => c.ExerciseId == id).Functions is { } f && f.TryGetValue(function, out var role) && role == TrainingFunctionRole.Direct;

    private static TrainingSessionPrescription[] Week(
        int seed, TrainingGoal goal = TrainingGoal.Hypertrophy, int days = 3, int minutes = 75, string[]? equipment = null,
        TrainingMuscleVolumeTarget[]? targets = null, string[]? previous = null, TrainingMovementPattern[]? lifts = null)
    {
        var week = new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday, DayOfWeek.Saturday };
        var result = TrainingProgramGenerator.Generate(new TrainingProgramGenerationRequest(
            goal, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4, week.Take(days).ToArray(), minutes, equipment ?? [], [],
            targets, SelectionSeed: seed, PreviousBlockExerciseIds: previous, PriorityLifts: lifts), Catalog);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        return result.Prescription!.Sessions.Where(s => s.WeekNumber == 1).ToArray();
    }

    private static IEnumerable<string> Ids(TrainingSessionPrescription[] sessions) => sessions.SelectMany(s => s.Exercises).Select(e => e.ExerciseId);

    [Fact]
    public void TwoShoulderIsolationsOfAWeekAreNotTheSamePartWhileAnotherHasNothing() => Assert.All(Seeds, seed =>
    {
        var ids = Ids(Week(seed)).ToArray();
        var isolations = ids.Where(id => Of(id) is { MovementPattern: TrainingMovementPattern.Accessory } c
            && c.PrimaryMuscleGroups.Count == 1 && c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Deltoids)).ToArray();
        if (isolations.Length < 2) return;
        Assert.Contains(ids, id => Direct(id, TrainingMuscleFunction.LateralDeltoid));
        Assert.Contains(ids, id => Direct(id, TrainingMuscleFunction.PosteriorDeltoid));
    });

    [Fact]
    public void AHypertrophyWeekHasAHingeThatTrainsTheHamstringsDirectly() => Assert.All(Seeds, seed =>
        Assert.Contains(Ids(Week(seed)), id => Direct(id, TrainingMuscleFunction.HamstringHipExtension)));

    [Fact]
    public void TheDeadliftSomeoneDeclaredStillLeadsItsSession() => Assert.All(Seeds, seed =>
        Assert.Contains("deadlift", Ids(Week(seed, lifts: [TrainingMovementPattern.Hinge]))));

    [Fact]
    public void ARunningPlanKeepsTheHingeItWasProgressing() => Assert.All(Seeds, seed =>
        Assert.Contains("deadlift", Ids(Week(seed, previous: ["deadlift"]))));

    [Fact]
    public void EmphasizedGlutesMayTakeAHipThrustNextToTheHingeAndNotInItsPlace()
    {
        TrainingMuscleVolumeTarget[] glutes = [new(TrainingMuscleGroup.Glutes, Priority: 1, TargetWeeklyPrimarySets: 18)];
        var weeks = Seeds.Select(seed => (Plain: Week(seed), Emphasized: Week(seed, targets: glutes))).ToArray();

        Assert.Contains(weeks, w => Ids(w.Emphasized).Any(Thrusts.Contains));
        Assert.All(weeks, w =>
        {
            Assert.DoesNotContain(Ids(w.Plain), Thrusts.Contains);
            // The hinge that trains the hamstrings is still there.
            Assert.Contains(Ids(w.Emphasized), id => Direct(id, TrainingMuscleFunction.HamstringHipExtension));
        });
    }

    [Fact]
    public void EquipmentFewGymsHaveLosesTiesButIsStillUsedWhenItIsAllThereIs()
    {
        Assert.All(Seeds, seed => Assert.DoesNotContain("single-arm-plate-loaded-lateral-raise", Ids(Week(seed))));
        var only = Seeds.SelectMany(seed => Ids(Week(seed, equipment:
            ["barbell", "squat-rack", "bench", "plate-loaded-lateral-raise-machine"]))).ToArray();
        Assert.Contains("single-arm-plate-loaded-lateral-raise", only);
    }

    [Fact]
    public void TheHamstringPreferenceNeverCostsTheOnlyLegDayItsQuadricepsWork()
    {
        // Five days with a single leg day: swapping its trap bar deadlift used to leave six quadriceps sets instead of ten.
        var profile = BaselineMatrix.Profiles.Single(p => p.Id == "base|Hypertrophy|Advanced|5|gym|60");
        Assert.All(new[] { 2, 7 }, seed =>
        {
            var generation = MesocycleGenerator.Generate(
                BaselineMatrix.PlanProfileOf(profile), seed, BaselineMatrix.SlotOf("accumulation").Slot, Catalog);
            var week = generation.Sessions.Where(s => s.WeekNumber == 1).SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson));
            Assert.True(week.Sum(e => e.Sets * Of(e.ExerciseId).Contributions().GetValueOrDefault(TrainingMuscleGroup.Quadriceps)) >= 9m);
        });
    }

    [Fact]
    public void APushingDayDoesNotTakeAFacePullThatOnlyTiesWithAShoulderExerciseOfItsOwn()
    {
        var profile = BaselineMatrix.Profiles.Single(p => p.Id == "base|Strength|Advanced|5|gym|60");
        Assert.All(new[] { 1, 2, 3, 7, 42 }, seed =>
        {
            var generation = MesocycleGenerator.Generate(
                BaselineMatrix.PlanProfileOf(profile), seed, BaselineMatrix.SlotOf("accumulation").Slot, Catalog);
            Assert.All(generation.Sessions.Where(s => s.Title.StartsWith("Empuje", StringComparison.Ordinal)),
                session => Assert.DoesNotContain(PrescriptionJson.Read(session.PrescriptionJson), e => e.ExerciseId == "face-pull"));
        });
    }

    private static TrainingExerciseAlternative[] Replacements(string id, TrainingExerciseCandidate[]? catalog = null) =>
        TrainingExerciseAlternativeFinder.Find(id, (catalog ?? Catalog.ToArray()).Single(c => c.ExerciseId == id).PrimaryMuscleGroups,
            catalog ?? Catalog, new HashSet<string>(), TrainingGoal.Hypertrophy, TrainingExperience.Advanced, null, 10).Alternatives.ToArray();

    [Fact]
    public void ALateralRaiseIsReplacedByAnotherLateralRaiseFirst()
    {
        var alternatives = Replacements("lateral-raise");

        var laterals = alternatives.TakeWhile(a => Direct(a.ExerciseId, TrainingMuscleFunction.LateralDeltoid)).ToArray();
        Assert.True(laterals.Length >= 2);
        Assert.All(alternatives.Where(a => !Direct(a.ExerciseId, TrainingMuscleFunction.LateralDeltoid)), a =>
        {
            Assert.Equal(TrainingAlternativeSimilarity.Different, a.Similarity);
            Assert.Contains("LateralDeltoid", a.LostFunctions);
        });
        Assert.Equal(TrainingAlternativeSimilarity.Same, alternatives.Single(a => a.ExerciseId == "seated-dumbbell-lateral-raise").Similarity);
    }

    [Fact]
    public void SharingAMuscleIsNotBeingTheSameExercise()
    {
        var romanian = Replacements("romanian-deadlift");

        var dumbbell = romanian.Single(a => a.ExerciseId == "dumbbell-romanian-deadlift");
        // The same muscles and functions, but it cannot be loaded as far: an alternative, never the same.
        Assert.Equal((TrainingAlternativeSimilarity.Similar, true), (dumbbell.Similarity, dumbbell.LessLoadable));
        var thrust = romanian.Single(a => a.ExerciseId == "hip-thrust");
        Assert.Equal(TrainingAlternativeSimilarity.Different, thrust.Similarity);
        Assert.Contains("Hamstrings", thrust.LostMuscles);
        Assert.Contains("HamstringHipExtension", thrust.LostFunctions);

        Assert.Equal(TrainingAlternativeSimilarity.Same, Replacements("machine-chest-fly").Single(a => a.ExerciseId == "pec-deck").Similarity);
        Assert.Equal("leg-curl", Replacements("seated-leg-curl")[0].ExerciseId);
        var ball = Replacements("leg-curl").Single(a => a.ExerciseId == "ball-leg-curl");
        Assert.Equal((TrainingAlternativeSimilarity.Similar, true), (ball.Similarity, ball.LessLoadable));
    }

    [Fact]
    public void ABodyweightCurlReplacesAMachineCurlAsLessLoadableNeverAsTheSame()
    {
        var curl = Replacements("leg-curl").Single(a => a.ExerciseId == "sliding-leg-curl");
        Assert.Equal((TrainingAlternativeSimilarity.Similar, true), (curl.Similarity, curl.LessLoadable));
    }

    [Theory]
    [InlineData("hip-thrust", "deadlift")]
    [InlineData("barbell-glute-bridge", "romanian-deadlift")]
    [InlineData("plate-loaded-glute-drive", "hex-bar-deadlift")]
    public void AThrustAndADeadliftDoNotStandInForEachOther(string thrust, string hinge)
    {
        var fromThrust = Replacements(thrust);
        // Its own kind first; the deadlifts after, and said to change the stimulus.
        Assert.Contains(fromThrust[0].ExerciseId, Thrusts);
        Assert.Contains(fromThrust, a => a.ExerciseId == hinge);
        Assert.All(fromThrust.Where(a => !Thrusts.Contains(a.ExerciseId)),
            a => Assert.Equal(TrainingAlternativeSimilarity.Different, a.Similarity));

        var fromHinge = Replacements(hinge);
        Assert.DoesNotContain(fromHinge[0].ExerciseId, Thrusts);
        Assert.All(fromHinge.Where(a => Thrusts.Contains(a.ExerciseId)),
            a => Assert.Equal(TrainingAlternativeSimilarity.Different, a.Similarity));
    }

    [Fact]
    public void WhatNobodyGradedIsNeverCalledTheSame()
    {
        var mine = Of("lateral-raise") with { ExerciseId = "my-raise", Functions = null, IsOwnedByCurrentProfessional = true };
        var catalog = Catalog.Append(mine).ToArray();

        Assert.NotEqual(TrainingAlternativeSimilarity.Same, Replacements("lateral-raise", catalog).Single(a => a.ExerciseId == "my-raise").Similarity);
        Assert.All(Replacements("my-raise", catalog), a => Assert.NotEqual(TrainingAlternativeSimilarity.Same, a.Similarity));
    }
}
