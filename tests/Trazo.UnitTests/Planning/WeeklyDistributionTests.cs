using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// How the weekly sets of hypertrophy plans are spread, over the profiles of the 0.29.0 measurement. The bounds are what the
/// engine reaches with a small margin, to notice a regression; they are not physiological figures.
/// </summary>
public sealed class WeeklyDistributionTests
{
    private static readonly TrainingMuscleGroup[] Major =
        [TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Hamstrings,
         TrainingMuscleGroup.Glutes, TrainingMuscleGroup.Deltoids];

    private static IEnumerable<(string Name, List<TrainingExercisePrescription> Week)> Plans()
    {
        string[]?[] equipment = [null, ["dumbbell", "bench", "pull-up-bar"]];
        foreach (var items in equipment)
        foreach (var level in new[] { TrainingExperience.Intermediate, TrainingExperience.Advanced })
        foreach (var days in new[] { 2, 3, 4 })
        foreach (var minutes in new[] { 40, 45, 60, 75, 90 })
        foreach (var seed in new[] { 1, 7, 23 })
        {
            var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, level, days, items, null, null, 12, minutes);
            var generation = MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), RealCatalog.Candidates());
            if (!generation.Succeeded) continue;
            yield return ($"{(items is null ? "gym" : "home")}/{level}/{days}d/{minutes}m/s{seed}",
                generation.Sessions.Where(s => s.WeekNumber == 3).SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).ToList());
        }
    }

    private static decimal Sets(List<TrainingExercisePrescription> week, TrainingMuscleGroup muscle) => week.Sum(e => e.Sets *
        (e.MuscleContributions is { } all ? all.GetValueOrDefault(muscle) : e.PrimaryMuscleGroups.Contains(muscle) ? 1m : 0m));

    [Fact]
    public void NoMajorMuscleIsLeftUnderFourWeeklySets()
    {
        var under = Plans().SelectMany(p => Major.Where(m => Sets(p.Week, m) < 4m).Select(m => $"{p.Name} {m}")).ToList();

        Assert.True(under.Count == 0, string.Join("; ", under));
    }

    [Fact]
    public void FiveSetExercisesStayTheExceptionAndNoneHasMore()
    {
        var all = Plans().SelectMany(p => p.Week).ToList();

        Assert.All(all, e => Assert.True(e.Sets <= 5));
        var share = (decimal)all.Count(e => e.Sets == 5) / all.Count;
        Assert.True(share <= 0.32m, $"{share:P1} of exercises have five sets");
    }
}
