using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The role of an exercise in a generated session: what the generator writes, that it does not come from the position, and the
/// aptitude it reads.
/// </summary>
public sealed class ExerciseRoleTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = RealCatalog.Candidates();

    private static IReadOnlyList<TrainingExercisePrescription> Exercises(GeneratedSession session) =>
        PrescriptionJson.Read(session.PrescriptionJson);

    private static IReadOnlyList<GeneratedSession> Block(
        TrainingGoal goal, TrainingExperience experience = TrainingExperience.Intermediate, int days = 3, string[]? equipment = null)
    {
        var profile = PlanTestCatalog.Profile(goal, experience, days, equipment ?? [], null, null, 12, 75, TrainingProgramSplit.Automatic);
        var result = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog);
        Assert.True(result.Succeeded, string.Join(" || ", result.Errors));
        return result.Sessions;
    }

    private static TrainingMovementPattern PatternOf(string exerciseId) =>
        Catalog.Single(c => c.ExerciseId == exerciseId).MovementPattern;

    [Theory]
    [InlineData(TrainingGoal.Strength)]
    [InlineData(TrainingGoal.Hypertrophy)]
    [InlineData(TrainingGoal.GeneralFitness)]
    public void EveryGeneratedExerciseHasTheRoleOfItsGoalAndPattern(TrainingGoal goal)
    {
        foreach (var days in new[] { 2, 3, 4 })
            foreach (var session in Block(goal, days: days))
            {
                var exercises = Exercises(session);
                Assert.All(exercises, e => Assert.NotNull(e.Role));
                var leads = exercises.Count(e => e.Role == ExerciseRole.PrimaryLift);
                Assert.Equal(goal == TrainingGoal.Strength ? 1 : 0, leads);
                foreach (var e in exercises.Where(e => e.Role != ExerciseRole.PrimaryLift))
                    Assert.Equal(ExerciseRoles.For(goal, PatternOf(e.ExerciseId), leads: false), e.Role);
            }
    }

    [Fact]
    public void RolesAreTheOnesTheDesignDescribes()
    {
        Assert.Equal(ExerciseRole.PrimaryLift, ExerciseRoles.For(TrainingGoal.Strength, TrainingMovementPattern.Squat, true));
        Assert.Equal(ExerciseRole.StrengthDevelopment, ExerciseRoles.For(TrainingGoal.Strength, TrainingMovementPattern.Squat, false));
        Assert.Equal(ExerciseRole.MuscleDevelopment, ExerciseRoles.For(TrainingGoal.Strength, TrainingMovementPattern.Accessory, false));
        Assert.Equal(ExerciseRole.MuscleDevelopment, ExerciseRoles.For(TrainingGoal.Hypertrophy, TrainingMovementPattern.Squat, false));
        Assert.Equal(ExerciseRole.StrengthDevelopment, ExerciseRoles.For(TrainingGoal.GeneralFitness, TrainingMovementPattern.Squat, false));
        Assert.Equal(ExerciseRole.Complementary, ExerciseRoles.For(TrainingGoal.GeneralFitness, TrainingMovementPattern.Accessory, false));
        foreach (var goal in Enum.GetValues<TrainingGoal>())
            Assert.Equal(ExerciseRole.Complementary, ExerciseRoles.For(goal, TrainingMovementPattern.Core, false));
    }

    [Fact]
    public void RulesBeforeRolesWriteNone()
    {
        var request = new TrainingProgramGenerationRequest(
            TrainingGoal.Strength, TrainingExperience.Intermediate, new DateOnly(2026, 1, 5), 4,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], 75, [], [], RulesBeforeRoles: true);
        var plan = TrainingProgramGenerator.Generate(request, Catalog).Prescription!;
        Assert.All(plan.Sessions.SelectMany(s => s.Exercises), e => Assert.Null(e.Role));
    }

    [Fact]
    public void APrescriptionWithoutARoleIsStoredAsBefore()
    {
        var stored = PrescriptionJson.Serialize(Exercises(Block(TrainingGoal.Strength)[0]).Select(e => e with { Role = null }));
        Assert.DoesNotContain("\"role\"", stored);
        Assert.All(PrescriptionJson.Read(stored), e => Assert.Null(e.Role));
    }

    [Fact]
    public void TheRoleIsWrittenByNameAndSurvivesAReadAndAWrite()
    {
        var stored = Block(TrainingGoal.Strength)[0].PrescriptionJson;
        Assert.Contains("\"role\":\"PrimaryLift\"", stored);
        Assert.Equal(PrescriptionJson.Read(stored).Select(e => e.Role),
            PrescriptionJson.Read(PrescriptionJson.Serialize(PrescriptionJson.Read(stored))).Select(e => e.Role));
    }

    /// <summary>The table states what the equipment already said for the seed catalog: adding it changed no aptitude.</summary>
    [Fact]
    public void TheAptitudeTableAgreesWithTheEquipmentOfTheSeedCatalog()
    {
        foreach (var candidate in Catalog)
        {
            var byEquipment = StrengthAptitudes.Of(candidate with { ExerciseId = "own-" + candidate.ExerciseId });
            Assert.True(byEquipment == StrengthAptitudes.Of(candidate), candidate.ExerciseId);
        }
    }

    [Fact]
    public void AptitudeIsApartFromTheSelectionScore_AndFollowsTheImplementDescribed()
    {
        var bench = Catalog.Single(c => c.ExerciseId == "bench-press");
        Assert.Equal(StrengthAptitude.High, StrengthAptitudes.Of(bench with { SelectionPriority = 0 }));
        Assert.Equal(StrengthAptitude.High, StrengthAptitudes.Of(bench with { SelectionPriority = 100 }));
        // Another implement under the same id is another exercise to the table.
        Assert.Equal(StrengthAptitude.Moderate, StrengthAptitudes.Of(bench with { RequiredEquipment = ["cable"] }));
        // What the catalog states wins.
        Assert.Equal(StrengthAptitude.None, StrengthAptitudes.Of(bench with { StrengthAptitude = StrengthAptitude.None }));
    }
}
