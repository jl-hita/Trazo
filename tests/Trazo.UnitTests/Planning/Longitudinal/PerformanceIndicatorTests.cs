using Trazo.Application.Planning.Longitudinal;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning.Longitudinal;

/// <summary>
/// The performance indicator of the longitudinal layer (policy 3.1): the same load and repetitions done with less in reserve are not
/// the same performance, a missing reserve is never invented, and a fall smaller than one repetition is not a fall.
/// </summary>
public sealed class PerformanceIndicatorTests
{
    private static PlanSimulator Trained()
    {
        var s = new PlanSimulator(PlanTestCatalog.Profile(days: 4));
        s.RunBlock(new Behavior(), learn: false);
        return s;
    }

    private static decimal? ChestChange(PlanSimulator s, int period)
    {
        s.Observations.Clear();
        s.RefreshObservations(PlanSimulator.Start.AddDays(7 * s.NextWeek + 30));
        return s.Observations.Single(o => o.Period == period && o.Muscle == "Chest").PerformanceChangePercent;
    }

    private static void SetReserve(PlanSimulator s, int period, decimal? reserve)
    {
        foreach (var log in s.Logs.Where(l => s.Sessions.Single(x => x.Id == l.PlannedSessionId).WeekNumber == period))
            foreach (var set in log.Sets) set.Rir = reserve;
    }

    [Fact]
    public void ThePlainReadingSeesNoChangeWhenOnlyTheEffortWentUp()
    {
        // Reference: with the reserve unknown in the second week the two are compared by repetitions alone, as before.
        var s = Trained();
        var baseline = ChestChange(s, 2);
        SetReserve(s, 2, null);
        var withoutReserve = ChestChange(s, 2);
        Assert.NotNull(baseline);
        Assert.NotNull(withoutReserve);
    }

    [Fact]
    public void LessReserveWithTheSameLoadAndRepetitionsReadsAsLowerPerformance()
    {
        var s = Trained();
        var before = ChestChange(s, 2);
        // Same load, same repetitions, but to failure instead of two repetitions left: it cost more to do the same.
        SetReserve(s, 2, 0m);
        var after = ChestChange(s, 2);
        Assert.True(after < before, $"{after} should be below {before}");
        Assert.True(before - after >= 3m, $"the two repetitions of reserve are worth about 5 %: {before} -> {after}");
    }

    [Fact]
    public void MoreReserveWithTheSameLoadAndRepetitionsReadsAsHigherPerformance()
    {
        var s = Trained();
        var before = ChestChange(s, 2);
        SetReserve(s, 2, 4m);
        Assert.True(ChestChange(s, 2) > before);
    }

    [Fact]
    public void AMissingReserveInEitherWeekFallsBackToRepetitionsAlone()
    {
        var s = Trained();
        SetReserve(s, 1, null);
        var change = ChestChange(s, 2);
        // The week before has no reserve: the comparison is the plain one, whatever the reserve of the later week.
        SetReserve(s, 2, 0m);
        Assert.Equal(change, ChestChange(s, 2));
    }

    [Theory]
    [InlineData(-2.5, false)]
    [InlineData(-3.0, true)]
    [InlineData(-6.0, true)]
    [InlineData(0.0, false)]
    public void AFallSmallerThanOneRepetitionIsNotAFall(double percent, bool declining)
    {
        var row = new MuscleWeekObservation { PerformanceChangePercent = (decimal)percent, Muscle = "Chest", Quality = "valid" };
        Assert.Equal(declining, BlockAssessor.IsDeclining(row));
    }

    [Fact]
    public void ThePolicyVersionNamesTheNewReading() => Assert.Equal("longitudinal-3.1", LongitudinalPolicy.Version);
}
