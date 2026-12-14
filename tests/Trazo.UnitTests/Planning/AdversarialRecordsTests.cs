using Trazo.Application.Planning;
using Trazo.Application.Planning.Longitudinal;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>Records written to make the engine fail: wrong, inflated, duplicated or impossible.</summary>
public sealed class AdversarialRecordsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 18, 0, 0, TimeSpan.Zero);

    private static ExerciseExposureRecord Exposure(int daysAgo, decimal load, int reps, decimal? rir = 2m, bool pain = false) => new(
        Now.AddDays(-daysAgo), "bench-press", 3, 8, 12, 2m, TrainingProgressionRule.DoubleProgression, true,
        Enumerable.Range(0, 3).Select(_ => new SetRecord(load, reps, rir, true, null, pain)).ToList(), WorkoutOutcome.Completed, "Good");

    private static ExerciseAdvice Advice(params ExerciseExposureRecord[] history) => AdaptationPlanner.Evaluate(new AdaptationInput(
        history, [new SessionRecord(history[^1].At, WorkoutOutcome.Completed, "None", "Good", false, null, 1m)], ["bench-press"], [], Now)).Exercises.Single();

    [Theory]
    [InlineData(40, 400)]   // one zero too many
    [InlineData(100, 220)]  // pounds written as kilos
    public void ALoadFarAboveTheLastOneIsNotCarriedUntilItIsRepeated(int usual, int written)
    {
        var once = Advice(Exposure(14, usual, 10), Exposure(7, usual, 10), Exposure(0, written, 12));
        Assert.Equal(usual, once.NextLoadKg);
        Assert.Equal("HoldAndReview", once.Action);

        var repeated = Advice(Exposure(14, usual, 10), Exposure(7, written, 10), Exposure(0, written, 10));
        Assert.Equal(written, repeated.NextLoadKg);
    }

    [Theory]
    [InlineData(100, 105)]
    [InlineData(5, 9)]     // light loads move in large proportions
    [InlineData(100, 40)]  // downwards is harmless
    public void OrdinaryChangesAreNotTakenForMistakes(int before, int latest) => Assert.False(LoadJump.IsUnconfirmed(latest, before));

    [Theory]
    [InlineData(100, 12, 5)]  // reserve always overstated
    [InlineData(100, 12, 0)]  // reserve always zero
    [InlineData(100, 60, 5)]  // repetitions inflated
    public void FalseEffortOrRepetitionsNeverMoveTheLoadMoreThanTenPercentAtOnce(int load, int reps, int rir)
    {
        var advice = Advice(Exposure(14, load, reps, rir), Exposure(7, load, reps, rir), Exposure(0, load, reps, rir));
        Assert.InRange(advice.NextLoadKg ?? load, load * 0.9m, load * 1.1m);
    }

    [Fact]
    public void SuddenPainStopsTheProgressionWhateverTheRecordsSayBefore()
    {
        var advice = Advice(Exposure(14, 60, 12), Exposure(7, 60, 12), Exposure(0, 60, 12, pain: true));
        Assert.NotEqual("IncreaseLoad", advice.Action);
        Assert.True(advice.NextLoadKg is null || advice.NextLoadKg <= 60m);
    }

    [Fact]
    public void ARepeatedSetAndImpossibleNumbersAreRefused()
    {
        LogSetRequest Set(int number, decimal weight, int reps) => new("bench-press", number, weight, reps, 2m, true, null, false);
        LogSessionRequest With(params LogSetRequest[] sets) => new("Completed", null, null, null, false, null, sets);
        Assert.False(LogSessionValidator.Parse(With(Set(1, 60, 8), Set(1, 60, 8))).Succeeded);
        Assert.False(LogSessionValidator.Parse(With(Set(1, 1500, 8))).Succeeded);
        Assert.False(LogSessionValidator.Parse(With(Set(1, 60, 500))).Succeeded);
        Assert.False(LogSessionValidator.Parse(With(Set(1, -5, 8))).Succeeded);
    }

    [Fact]
    public void EquipmentWithNothingToPullWithIsExplainedAndContradictoryPrioritiesAreRefused()
    {
        // Since engine 0.40.0 such a profile gets a plan without pulling that says so, instead of being refused.
        var none = PlanTestCatalog.Profile(equipment: ["stability-ball"]);
        var generation = MesocycleGenerator.Generate(none, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), RealCatalog.Candidates());
        Assert.True(generation.Succeeded, string.Join("; ", generation.Errors));
        Assert.Contains(generation.Quality!.Warnings, w => w.Contains("tirón"));

        var everything = TrainingMusclePriorityPlanner.Configurable.Take(4).ToDictionary(m => m, _ => TrainingMusclePriority.Emphasize);
        Assert.False(TrainingMusclePriorityPlanner.Build(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, everything, 4, 60).Succeeded);
    }

    [Fact]
    public void ARaiseThatDoesNotFitIsNotARaise()
    {
        MesocycleGeneration Generate(IReadOnlyDictionary<TrainingMuscleGroup, decimal> targets) => MesocycleGenerator.Generate(
            PlanTestCatalog.Profile(days: 2, minutes: 30), 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), RealCatalog.Candidates(), learnedTargets: targets);
        var baseline = MesocycleGenerator.Baselines(PlanTestCatalog.Profile(days: 2, minutes: 30)).Single(b => b.Muscle == TrainingMuscleGroup.Lats);
        // Far more than two half-hour sessions can hold.
        var raised = new Dictionary<TrainingMuscleGroup, decimal> { [baseline.Muscle] = baseline.Target + 8 };
        Assert.Equal([baseline.Muscle], VolumeDelivery.Undelivered(raised, [(baseline.Muscle, baseline.Target, baseline.Target)], Generate));
    }
}
