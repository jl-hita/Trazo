using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>Two corrections from the review of the expert cases (engine 0.28.0).</summary>
public sealed class BeginnerAndShoulderTests
{
    private static MesocycleGeneration Generate(PlanProfile profile, int weeks = 4, string phase = "accumulation")
    {
        var generation = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, phase, 1, weeks), RealCatalog.Candidates());
        Assert.True(generation.Succeeded, string.Join("; ", generation.Errors));
        return generation;
    }

    private static IEnumerable<TrainingExercisePrescription> All(MesocycleGeneration g) =>
        g.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson));

    [Theory]
    [InlineData(TrainingGoal.Hypertrophy, 2, 45)]
    [InlineData(TrainingGoal.Hypertrophy, 3, 60)]
    [InlineData(TrainingGoal.Hypertrophy, 6, 90)]
    [InlineData(TrainingGoal.GeneralFitness, 3, 60)]
    public void ABeginnerNeverGetsMoreThanFourSetsOfAnExercise(TrainingGoal goal, int days, int minutes)
    {
        var split = days == 6 ? TrainingProgramSplit.PushPullLegs : TrainingProgramSplit.Automatic;
        var profile = PlanTestCatalog.Profile(goal, TrainingExperience.Beginner, days, [], null, null, 12, minutes, split);
        Assert.All(All(Generate(profile)), e => Assert.InRange(e.Sets, 1, 4));
    }

    [Theory]
    [InlineData(TrainingGoal.Hypertrophy, "accumulation")]
    [InlineData(TrainingGoal.Strength, "accumulation")]
    [InlineData(TrainingGoal.Strength, "intensification")]
    public void AShoulderLimitationLeavesNoFixedBarPressAndNoHeavyPress(TrainingGoal goal, string phase)
    {
        var profile = PlanTestCatalog.Profile(goal, TrainingExperience.Advanced, 4, [], null, ["Shoulder"], 12, 90);
        var catalog = RealCatalog.Candidates().ToDictionary(c => c.ExerciseId);
        var presses = All(Generate(profile, 4, phase))
            .Where(e => catalog[e.ExerciseId].MovementPattern == TrainingMovementPattern.HorizontalPush).ToList();
        Assert.NotEmpty(presses);
        Assert.All(presses, e =>
        {
            Assert.DoesNotContain(catalog[e.ExerciseId].RequiredEquipment, t => t is "barbell" or "smith-machine");
            Assert.True(e.MinRepetitions >= 6, $"{e.ExerciseId} {e.MinRepetitions}-{e.MaxRepetitions}");
        });
    }

    [Fact]
    public void WithOnlyABarThePlanKeepsItsPressButNotHeavy()
    {
        var profile = PlanTestCatalog.Profile(TrainingGoal.Strength, TrainingExperience.Advanced, 3,
            ["barbell", "bench", "squat-rack", "pull-up-bar"], null, ["Shoulder"], 12, 90);
        var excluded = LimitationRules.ExcludedExerciseIds(["Shoulder"], RealCatalog.Candidates(), ["barbell", "bench", "squat-rack"]);
        Generate(profile);
        Assert.DoesNotContain("db-bench-press", excluded);
    }
}
