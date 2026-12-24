using Trazo.Application.Catalog;
using Trazo.Application.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;
using M = Trazo.Training.TrainingMuscleGroup;

namespace Trazo.UnitTests.Training;

/// <summary>A set counts for each muscle by the exercise's coefficient, the same everywhere volume is read.</summary>
public sealed class MuscleParticipationTests
{
    private static TrainingExercisePrescription Exercise(
        string id, int sets, M[] primary, M[]? effective = null, M[]? incidental = null,
        Dictionary<M, decimal>? contributions = null, int order = 1) =>
        new(id, "1", id, order, sets, 8, 12, 2m, 90, TrainingProgressionRule.DoubleProgression, "test",
            primary, [.. effective ?? [], .. incidental ?? []], EffectiveSecondaryMuscleGroups: effective ?? [],
            MuscleContributions: contributions);

    private static TrainingSessionPrescription Session(DayOfWeek day, params TrainingExercisePrescription[] exercises) =>
        new(1, day, "S", 40, exercises);

    private static TrainingExercisePrescription Bench(int sets, int order = 1) =>
        Exercise("bench", sets, [M.Chest], effective: [M.Triceps], incidental: [M.Deltoids], order: order);

    [Fact]
    public void AMultiJointSetCountsWholeForThePrimaryMuscle_HalfForTheSecondary_AndNothingForTheIncidental()
    {
        var volume = TrainingProgramVolumeAllocator.CalculateEffectiveVolume([Session(DayOfWeek.Monday, Bench(4))]);

        Assert.Equal(4m, volume[M.Chest]);
        Assert.Equal(2m, volume[M.Triceps]);
        Assert.False(volume.ContainsKey(M.Deltoids));
        // Direct work is told apart from the effective total.
        Assert.False(TrainingProgramVolumeAllocator.CalculatePrimaryVolume([Session(DayOfWeek.Monday, Bench(4))]).ContainsKey(M.Triceps));
    }

    [Fact]
    public void StatedCoefficientsWin_IncludingAZeroAndAnotherStepOfTheScale()
    {
        var stated = new Dictionary<M, decimal> { [M.Chest] = 1m, [M.Triceps] = 0.25m, [M.Deltoids] = 0m };
        var exercise = Exercise("bench", 4, [M.Chest], effective: [M.Triceps, M.Deltoids], contributions: stated);

        Assert.Equal(1m, exercise.Contribution(M.Triceps) * exercise.Sets);
        Assert.Equal(0m, exercise.Contribution(M.Deltoids));
    }

    [Fact]
    public void CoefficientsSurviveStorage_AndAStoredPrescriptionWithoutThemCountsHalfForItsSecondaryMuscles()
    {
        var stored = PrescriptionJson.Serialize(
            [Exercise("bench", 4, [M.Chest], effective: [M.Triceps], contributions: new() { [M.Chest] = 1m, [M.Triceps] = 0.25m })]);
        var old = PrescriptionJson.Serialize([Bench(4)]);

        Assert.Equal(0.25m, Assert.Single(PrescriptionJson.Read(stored)).Contribution(M.Triceps));
        Assert.DoesNotContain("muscleContributions", old);
        Assert.Equal(0.5m, Assert.Single(PrescriptionJson.Read(old)).Contribution(M.Triceps));
        var planned = TrainingMuscleFeedbackMapper.CountPlannedEffectiveSets([stored]);
        Assert.Equal(1m, planned["Triceps"]);
        Assert.Equal(4m, planned["Chest"]);
    }

    [Fact]
    public void DoseStatisticsSeparateDirectAndIndirectSets()
    {
        var dose = LoadMetrics.Dose(
        [
            new DoseWorkout(DateTimeOffset.UnixEpoch,
            [
                new DoseExercise("bench", ["Chest"], ["Triceps"], 4),
                new DoseExercise("pushdown", ["Triceps"], [], 3)
            ])
        ]);

        var triceps = dose.Single(d => d.Muscle == "Triceps");
        Assert.Equal((5m, 3m, 2m), (triceps.Sets, triceps.DirectSets, triceps.IndirectSets));
    }

    [Fact]
    public void TheBalancerNeverTakesASecondaryMusclePastItsCeiling()
    {
        // Regression: rows are added to balance two presses, but the biceps they also train are at their ceiling.
        var week = new[]
        {
            Session(DayOfWeek.Monday,
                Bench(5),
                Exercise("row", 2, [M.Lats], effective: [M.Biceps], order: 2),
                Exercise("curl", 5, [M.Biceps], order: 3))
        };
        var catalog = new[]
        {
            Candidate("bench", TrainingMovementPattern.HorizontalPush), Candidate("row", TrainingMovementPattern.HorizontalPull),
            Candidate("curl", TrainingMovementPattern.Accessory)
        };
        var ceilings = new Dictionary<M, decimal> { [M.Chest] = 20m, [M.Lats] = 20m, [M.Triceps] = 20m, [M.Biceps] = 6m };
        var targets = ceilings.ToDictionary(p => p.Key, _ => 20m);

        var balanced = TrainingProgramBalancer.Balance(week, catalog, TrainingGoal.Hypertrophy, 90, ceilings, targets);

        Assert.True(TrainingProgramVolumeAllocator.CalculateEffectiveVolume(balanced)[M.Biceps] <= 6m);
        // Nothing is under its target to spare, so the presses keep their sets: no proportion costs hypertrophy.
        Assert.Equal(5, balanced[0].Exercises.Single(e => e.ExerciseId == "bench").Sets);
    }

    [Fact]
    public void TheBalancerOnlyTakesSetsFromASurplus()
    {
        var week = new[] { Session(DayOfWeek.Monday, Bench(5)) };
        var catalog = new[] { Candidate("bench", TrainingMovementPattern.HorizontalPush) };
        var ceilings = new Dictionary<M, decimal> { [M.Chest] = 8m, [M.Triceps] = 8m };

        var spare = TrainingProgramBalancer.Balance(week, catalog, TrainingGoal.Hypertrophy, 90, ceilings,
            new Dictionary<M, decimal> { [M.Chest] = 3m, [M.Triceps] = 1m });
        var needed = TrainingProgramBalancer.Balance(week, catalog, TrainingGoal.Hypertrophy, 90, ceilings,
            new Dictionary<M, decimal> { [M.Chest] = 6m, [M.Triceps] = 1m });

        Assert.Equal(3, spare[0].Exercises[0].Sets);
        Assert.Equal(5, needed[0].Exercises[0].Sets);
    }

    [Fact]
    public void TheAllocatorBindsSecondaryMusclesToTheirCeiling()
    {
        // The triceps reach 13 (intermediate target) + 3 with direct work; presses may not push them further.
        var sessions = new[]
        {
            Session(DayOfWeek.Monday, Bench(2), Exercise("extension", 5, [M.Triceps], order: 2)),
            Session(DayOfWeek.Tuesday, Bench(2), Exercise("extension", 5, [M.Triceps], order: 2)),
            Session(DayOfWeek.Thursday, Bench(2), Exercise("extension", 4, [M.Triceps], order: 2))
        };

        var result = TrainingProgramVolumeAllocator.Allocate(sessions, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, null, 120);

        var volume = TrainingProgramVolumeAllocator.CalculateEffectiveVolume(result.Sessions);
        Assert.True(volume[M.Triceps] <= 17m, $"triceps {volume[M.Triceps]}");
    }

    private static TrainingExerciseCandidate Candidate(string id, TrainingMovementPattern pattern) =>
        new(id, "1", id, pattern, [], [TrainingGoal.Hypertrophy], TrainingExperience.Beginner, 80, true, [M.Chest], []);

    [Fact]
    public void EverySeedExerciseStatesValidContributionsAndRanges()
    {
        Assert.All(RealCatalog.Candidates(), c =>
        {
            Assert.NotNull(c.MuscleContributions);
            Assert.All(c.PrimaryMuscleGroups, m => Assert.Equal(1m, c.MuscleContributions![m]));
            Assert.All(c.SecondaryMuscleGroups, m => Assert.Contains(c.MuscleContributions![m], new[] { 0m, 0.5m }));
            Assert.Equal(
                c.SecondaryMuscleGroups.Where(m => c.MuscleContributions![m] > 0).Order(),
                c.EffectiveSecondaryMuscleGroups!.Order());
            Assert.NotNull(c.HypertrophyPreferredRepRange);
            Assert.NotNull(c.HypertrophyAllowedRepRange);
            Assert.True(c.HypertrophyAllowedRepRange!.Contains(c.HypertrophyPreferredRepRange!), c.ExerciseId);
        });
    }

    private static ExerciseMetadata Metadata() => new(
        "x-press", "x", "x", "x", ["a", "b", "c"], [], "push", "compound", "beginner", "barbell", "chest", 5, false, false,
        "HorizontalPush", ["Chest"], ["Triceps", "Deltoids"], "Beginner", ["Hypertrophy"], ["barbell"], 50,
        ["Triceps"], [], [], true, []);

    [Fact]
    public void WithoutStatedCoefficientsTheCatalogDerivesThem()
    {
        var clean = ExerciseMetadataValidator.Validate(Metadata());

        Assert.True(clean.IsValid, clean.Describe());
        Assert.Equal(new Dictionary<string, decimal> { ["Chest"] = 1m, ["Deltoids"] = 0m, ["Triceps"] = 0.5m },
            clean.Metadata.MuscleContributions);
    }

    public static TheoryData<string, ExerciseMetadata> Invalid() => new()
    {
        { "muscleContributions", Metadata() with { MuscleContributions = new Dictionary<string, decimal> { ["Biceps"] = 0.5m } } },
        { "muscleContributions", Metadata() with { MuscleContributions = new Dictionary<string, decimal> { ["Triceps"] = 0.37m } } },
        { "muscleContributions", Metadata() with { MuscleContributions = new Dictionary<string, decimal> { ["Chest"] = 0m } } },       // a primary takes part (a half set is fine since delivery 3)
        { "muscleContributions", Metadata() with { MuscleContributions = new Dictionary<string, decimal> { ["Triceps"] = 0.25m } } },   // not a tenth
        { "effectiveSecondaryMuscles", Metadata() with { MuscleContributions = new Dictionary<string, decimal> { ["Deltoids"] = 0.5m } } },
        { "hypertrophyAllowedRepRange", Metadata() with { HypertrophyPreferredRepRange = new(8, 12) } },
        { "hypertrophyPreferredRepRange", Metadata() with { HypertrophyPreferredRepRange = new(4, 12), HypertrophyAllowedRepRange = new(6, 20) } },
        { "hypertrophyAllowedRepRange", Metadata() with { HypertrophyPreferredRepRange = new(8, 12), HypertrophyAllowedRepRange = new(6, 40) } }
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public void WrongCoefficientsOrRangesAreRefused(string field, ExerciseMetadata metadata) =>
        Assert.Contains(field, ExerciseMetadataValidator.Validate(metadata).Errors.Keys);
}
