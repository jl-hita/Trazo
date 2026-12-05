using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The vertical presses of the shipped catalog (docs/exercise-catalog-audit.md): the machine stays the default, dumbbells are a
/// full alternative, and nothing else about a week changes for it.
/// </summary>
public sealed class VerticalPressPriorityTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = RealCatalog.Candidates();
    private static readonly HashSet<string> Vertical = Catalog.Where(c => c.MovementPattern == TrainingMovementPattern.VerticalPush)
        .Select(c => c.ExerciseId).ToHashSet(StringComparer.Ordinal);

    private static List<string> Presses(string[]? equipment, TrainingGoal goal, TrainingExperience level, int seed)
    {
        var profile = PlanTestCatalog.Profile(goal, level, 4, equipment, null, null, 12, 75);
        var generation = MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog);
        Assert.True(generation.Succeeded, string.Join("; ", generation.Errors));
        return generation.Sessions.Where(s => s.WeekNumber == 3).SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))
            .Select(e => e.ExerciseId).Where(Vertical.Contains).ToList();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(23)]
    public void AGymWeekWithTwoOverheadPressesUsesTheMachineAndDumbbells(int seed)
    {
        foreach (var level in new[] { TrainingExperience.Beginner, TrainingExperience.Intermediate, TrainingExperience.Advanced })
        {
            var presses = Presses(null, TrainingGoal.Hypertrophy, level, seed);
            if (presses.Count < 2) continue;
            Assert.Contains("machine-shoulder-press", presses);
            Assert.Contains("dumbbell-shoulder-press", presses);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(23)]
    public void StrengthKeepsTheBarbellPress(int seed)
    {
        Assert.All(Presses(null, TrainingGoal.Strength, TrainingExperience.Intermediate, seed), id => Assert.Equal("ohp", id));
        Assert.All(Presses(["barbell", "squat-rack", "bench", "dumbbell"], TrainingGoal.Strength, TrainingExperience.Intermediate, seed),
            id => Assert.Equal("ohp", id));
    }

    [Fact]
    public void TheDumbbellPressRanksUnderTheMachineAndAboveTheBarbellVariants()
    {
        int Priority(string id) => Catalog.Single(c => c.ExerciseId == id).SelectionPriority;

        Assert.True(Priority("machine-shoulder-press") > Priority("dumbbell-shoulder-press"));
        Assert.True(Priority("dumbbell-shoulder-press") > Priority("ohp"));
    }
}
