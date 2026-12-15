using Trazo.Application.Planning.Longitudinal;
using Trazo.Domain.Planning;
using Xunit;

namespace Trazo.UnitTests.Planning.Longitudinal;

/// <summary>The carry kept in shadow reads a fall exactly as the longitudinal layer does: same limit, same valid periods.</summary>
public sealed class VolumeCarryShadowCriterionTests
{
    private static MuscleWeekObservation Row(int period, decimal? change, string quality = "valid", bool deload = false, int pain = 0,
        string muscle = "Chest", int fatigue = 0) => new()
    {
        Muscle = muscle, Quality = quality, Period = period, IsDeload = deload, PerformanceChangePercent = change, PainSessions = pain,
        FatigueSignals = fatigue, CompletedSets = 10, PrescribedSets = 10, PerformedSets = 10, FeedbackAnswers = 3
    };

    private static int Declining(params MuscleWeekObservation[] rows) =>
        VolumeCarryShadow.ResultsOf(rows).Sum(r => r.DecliningPeriods);

    [Theory]
    [InlineData(-2.99, 0)]
    [InlineData(-3.00, 1)]
    [InlineData(-3.01, 1)]
    [InlineData(-2.5, 0)]
    [InlineData(0.0, 0)]
    [InlineData(4.0, 0)]
    public void AFallOfThreePercentCountsAsAFall(double change, int expected) =>
        Assert.Equal(expected, Declining(Row(1, (decimal)change)));

    [Fact]
    public void NoComparisonIsNoFall() => Assert.Equal(0, Declining(Row(1, null)));

    [Theory]
    [InlineData("partial")]
    [InlineData("excluded")]
    public void ThePeriodsTheLongitudinalLayerDiscardsAreNotCounted(string quality) =>
        Assert.Equal(0, Declining(Row(1, -6m, quality)));

    [Fact]
    public void ADeloadWeekIsNotCounted() => Assert.Equal(0, Declining(Row(1, -6m, deload: true)));

    [Fact]
    public void PainIsStillCountedInEveryPeriod()
    {
        var results = VolumeCarryShadow.ResultsOf([Row(1, null, "excluded", pain: 1), Row(2, null, deload: true, pain: 1)]);
        Assert.Equal(2, results.Sum(r => r.PainSessions));
    }

    [Fact]
    public void TheCountMatchesTheReadingTheLongitudinalLayerMakesOfTheSameRows()
    {
        MuscleWeekObservation[] rows =
        [
            Row(1, -3.00m), Row(2, -3.01m), Row(3, -2.99m), Row(4, -3.00m, "partial"), Row(5, -9m, "excluded"),
            Row(6, -9m, deload: true), Row(7, null), Row(8, -3.00m)
        ];
        var summary = BlockAssessor.Summarize(new BlockEvidence(Guid.Empty, 1, false, rows));
        Assert.Equal(3, summary.DecliningPeriods);
        Assert.Equal(summary.DecliningPeriods, Declining(rows));
    }

    [Theory]
    [InlineData(-2.99, 2, 0)]
    [InlineData(-3.00, 0, 2)]
    [InlineData(-3.01, 0, 2)]
    public void TheProposedCarryChangesAtTheLimit(double change, int proposed, int declining)
    {
        var rows = new[] { Row(1, (decimal)change), Row(2, (decimal)change) };
        var carry = VolumeCarryShadow.Compute(1, [new BlockSetChange(new Dictionary<string, decimal> { ["Chest"] = 1m }, 2)],
            VolumeCarryShadow.ResultsOf(rows));
        var muscle = Assert.Single(carry.Muscles);
        Assert.Equal(proposed, muscle.ProposedSets);
        Assert.Equal(declining, muscle.DecliningPeriods);
    }

    [Fact]
    public void FallsInDiscardedPeriodsDoNotHoldBackTheProposal()
    {
        var rows = new[] { Row(1, -6m, "partial"), Row(2, -6m, deload: true), Row(3, 1m) };
        var carry = VolumeCarryShadow.Compute(1, [new BlockSetChange(new Dictionary<string, decimal> { ["Chest"] = 1m }, 2)],
            VolumeCarryShadow.ResultsOf(rows));
        Assert.Equal(2, carry.Muscles.Single().ProposedSets);
    }

    [Fact]
    public void TheVersionTellsThisReadingFromTheOlderOnes() => Assert.Equal("carry-shadow-3", VolumeCarryShadow.Version);

    /// <summary>
    /// The only line of the real reading that changed is how the valid periods are picked. It must keep picking what it picked:
    /// the verdict and the counts of a block do not depend on the shadow and do not move at the limit.
    /// </summary>
    [Theory]
    [InlineData(-2.99, 0, BlockVerdict.Stable)]
    [InlineData(-3.00, 2, BlockVerdict.Unfavorable)]
    [InlineData(-3.01, 2, BlockVerdict.Unfavorable)]
    public void TheDecisionsOfTheRealReadingDoNotChange(double change, int unfavorable, BlockVerdict verdict)
    {
        MuscleWeekObservation[] rows =
        [
            Row(1, 1m), Row(2, (decimal)change, fatigue: 2), Row(3, (decimal)change, fatigue: 2), Row(4, 1m),
            Row(5, -9m, "partial", fatigue: 2), Row(6, -9m, deload: true, fatigue: 2)
        ];
        var summary = BlockAssessor.Summarize(new BlockEvidence(Guid.Empty, 1, false, rows));
        Assert.Equal(4, summary.ValidPeriods);
        Assert.Equal(1, summary.PartialPeriods);
        Assert.Equal(unfavorable, summary.UnfavorablePeriods);
        Assert.Equal(verdict, summary.Verdict);

        var evidence = new DeloadEvidence(rows, false, false, 0, 3);
        Assert.False(DeloadNeed.CanSkip(evidence) && unfavorable > 0);
    }
}
