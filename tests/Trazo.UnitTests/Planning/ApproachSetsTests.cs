using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>The approach-set rule (PR 1b): a demanding lift always gets its own approach sets, the rest follow the rule they always had.</summary>
public sealed class ApproachSetsTests
{
    private static ApproachSetInput Lift(string[] muscles, int maxReps = 12, int rest = 120, bool demanding = false) =>
        new(muscles, maxReps, rest, demanding);

    [Fact]
    public void ADemandingLiftAfterAnotherThatWarmedItsMusclesStillGetsOneSet_AndNamesTheMusclesItWorks()
    {
        var rule = TrainingApproachSets.For([
            Lift(["Quadriceps", "Glutes"]),                          // a leg press warms both
            Lift(["Quadriceps", "Glutes"], demanding: true),         // then the barbell squat
            Lift(["Quadriceps", "Glutes"])]);                        // and a lunge after it
        Assert.Equal(2, rule[0]!.Sets);
        Assert.Equal(1, rule[1]!.Sets);
        Assert.Contains("Cuádriceps, Glúteos", rule[1]!.Note);
        Assert.Null(rule[2]);
    }

    [Fact]
    public void ADemandingLiftThatOpensTheSessionGetsTwo_AndOneWithoutMusclesToWarmStillCountsAsFirst()
    {
        var rule = TrainingApproachSets.For([Lift(["Hamstrings", "Glutes"], demanding: true), Lift(["Quadriceps"])]);
        Assert.Equal(2, rule[0]!.Sets);
        Assert.Equal(1, rule[1]!.Sets);
    }

    [Fact]
    public void TheRampOfAHeavyLowRepetitionLiftComesBeforeAnythingElse_AndCoreOnlyExercisesGetNothing()
    {
        var rule = TrainingApproachSets.For([
            Lift(["Abdominals"], demanding: true),
            Lift(["Quadriceps"], maxReps: 5, rest: 240, demanding: true)]);
        Assert.Null(rule[0]);
        Assert.Equal(4, rule[1]!.Sets);
        Assert.Contains("porcentaje", rule[1]!.Note);
    }

    [Fact]
    public void WithoutDemandTheRuleIsTheOneItAlwaysWas()
    {
        var rule = TrainingApproachSets.For([Lift(["Chest"]), Lift(["Chest"]), Lift(["Triceps"])]);
        Assert.Equal([2, (int?)null, 1], rule.Select(r => r?.Sets));
    }

    [Theory]
    [InlineData(TrainingMovementPattern.Squat, "barbell", true)]
    [InlineData(TrainingMovementPattern.Hinge, "trap-bar", true)]
    [InlineData(TrainingMovementPattern.Squat, "smith-machine", true)]
    [InlineData(TrainingMovementPattern.Squat, "dumbbell", false)]
    [InlineData(TrainingMovementPattern.Squat, "hack-squat-machine", false)]
    [InlineData(TrainingMovementPattern.HorizontalPush, "barbell", false)]
    [InlineData(TrainingMovementPattern.Accessory, "barbell", false)]
    public void OnlySquatsAndHingesWithAHeavyImplementAreDemanding(TrainingMovementPattern pattern, string equipment, bool expected)
    {
        var candidate = PlanTestCatalog.Candidates().First() with { MovementPattern = pattern, RequiredEquipment = [equipment] };
        Assert.Equal(expected, TrainingApproachSets.IsDemanding(candidate));
    }
}
