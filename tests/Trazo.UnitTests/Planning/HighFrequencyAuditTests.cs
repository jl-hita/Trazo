using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;
using Xunit.Abstractions;

namespace Trazo.UnitTests.Planning;

/// <summary>Faults found reading five and six day plans over the real catalog (engine 0.27.0).</summary>
public sealed class HighFrequencyAuditTests(ITestOutputHelper output)
{
    private static MesocycleGeneration Generate(PlanProfile profile)
    {
        var generation = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), RealCatalog.Candidates());
        Assert.True(generation.Succeeded, string.Join(" | ", generation.Errors));
        return generation;
    }

    [Theory]
    [InlineData(5, TrainingExperience.Beginner, 45)]
    [InlineData(5, TrainingExperience.Intermediate, 60)]
    [InlineData(6, TrainingExperience.Intermediate, 45)]
    [InlineData(6, TrainingExperience.Intermediate, 75)]
    [InlineData(6, TrainingExperience.Advanced, 90)]
    public void FrequentFullBodyKeepsTheLegsUnderTheWeeklyCeiling(int sessions, TrainingExperience experience, int minutes)
    {
        var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, experience, 4, [], null, null, 12, minutes, TrainingProgramSplit.FullBody)
            with { SchedulingMode = PlanSchedulingMode.Sequence, SessionsPerPeriod = sessions, TrainingDays = [] };
        foreach (var period in Generate(profile).Sessions.GroupBy(s => s.WeekNumber))
        {
            var volume = TrainingStimulus.Volume(period.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)));
            output.WriteLine(string.Join(" ", volume.OrderByDescending(v => v.Value).Select(v => $"{v.Key}={v.Value:0.#}")));
            // A period holds an odd number of an A/B rotation when it has five sessions, and the last week may add a set.
            Assert.All(volume, v => Assert.True(v.Value <= 22m, $"week {period.Key}: {v.Key} {v.Value}"));
            foreach (var muscle in new[] { TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Hamstrings, TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats })
                Assert.True(volume.GetValueOrDefault(muscle) >= 4m, $"week {period.Key}: {muscle} {volume.GetValueOrDefault(muscle)}");
        }
    }

    [Theory]
    [InlineData(TrainingExperience.Intermediate)]
    [InlineData(TrainingExperience.Advanced)]
    public void WithWeightsAtHandNoPressIsDoneWithTheBodyAlone(TrainingExperience experience)
    {
        var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, experience, 5,
            ["barbell", "bench", "squat-rack", "dumbbell", "cable", "pull-up-bar"], null, null, 12, 60, TrainingProgramSplit.Hybrid);
        var catalog = RealCatalog.Candidates().ToDictionary(c => c.ExerciseId);
        var bare = Generate(profile).Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))
            .Select(e => catalog[e.ExerciseId])
            .Where(c => c.MovementPattern is TrainingMovementPattern.VerticalPush or TrainingMovementPattern.HorizontalPush && c.RequiredEquipment.Count == 0)
            .Select(c => c.ExerciseId).Distinct().ToList();
        Assert.Empty(bare);
    }

    [Fact]
    public void WithoutAnyImplementThePressIsStillThere()
    {
        var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, ["pull-up-bar", "resistance-band"], null, null, 12, 60);
        var catalog = RealCatalog.Candidates().ToDictionary(c => c.ExerciseId);
        Assert.Contains(Generate(profile).Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)),
            e => catalog[e.ExerciseId].MovementPattern is TrainingMovementPattern.VerticalPush or TrainingMovementPattern.HorizontalPush);
    }
}
