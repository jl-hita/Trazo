using Trazo.Application.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>F5 preparation: classification of differences over SYNTHETIC decisions. These are not real engine outputs and prove nothing scientific.</summary>
public sealed class ShadowComparisonTests
{
    private static readonly ShadowGap Gap = new("synthetic", 1, 0, 0, "horizontal-push", "hypertrophy", "intermediate", "full-gym", 7);

    private static ShadowDecision Decision(string? selected, DecisiveCriterion decisive, string config, params string[] order) =>
        new(selected, decisive, order.Select((id, i) => new ShadowCandidate(id, i)).ToArray(), config);

    [Fact]
    public void LegacyAgainstLegacyIsNoDifferenceInEveryGap()
    {
        var a = Decision("bench-press", DecisiveCriterion.IntrinsicPriority, "legacy-1", "bench-press", "incline-press", "dips");
        var result = ShadowComparer.Compare([(Gap, a, a), (Gap with { Place = 1 }, a, a)]);
        Assert.Equal(0, result.Summary.Changed);
        Assert.Equal(2, result.Summary.ByKind[DifferenceKind.NoDifference]);
        Assert.Equal(0, result.Summary.CandidatesWhosePositionChanged);
    }

    [Theory]
    [InlineData(DecisiveCriterion.IntrinsicPriority, DifferenceKind.IntrinsicPriority)]
    [InlineData(DecisiveCriterion.MuscleCoverage, DifferenceKind.MuscleCoverage)]
    [InlineData(DecisiveCriterion.LiftSpecificity, DifferenceKind.LiftSpecificity)]
    [InlineData(DecisiveCriterion.Tolerance, DifferenceKind.Tolerance)]
    [InlineData(DecisiveCriterion.Continuity, DifferenceKind.Continuity)]
    [InlineData(DecisiveCriterion.Rotation, DifferenceKind.Rotation)]
    [InlineData(DecisiveCriterion.Equipment, DifferenceKind.Equipment)]
    [InlineData(DecisiveCriterion.TieBreak, DifferenceKind.TieBreak)]
    [InlineData(DecisiveCriterion.UnevaluatedData, DifferenceKind.UnknownData)]
    [InlineData(DecisiveCriterion.WeeklyVariety, DifferenceKind.WeeklyVariety)]
    public void ADeclaredCriterionExplainsTheDifference(DecisiveCriterion decisive, DifferenceKind expected)
    {
        var current = Decision("bench-press", DecisiveCriterion.IntrinsicPriority, "legacy-1", "bench-press", "incline-press");
        var alternative = Decision("incline-press", decisive, "candidate-2", "incline-press", "bench-press");
        var d = ShadowComparer.Classify(Gap, current, alternative);
        Assert.Equal(expected, d.Kind);
        Assert.True(d.FirstCandidateChanged);
        Assert.Equal(2, d.CandidatesWhosePositionChanged);
    }

    [Fact]
    public void ADifferenceWithoutADeclaredCriterionStaysUnexplained()
    {
        var current = Decision("bench-press", DecisiveCriterion.IntrinsicPriority, "legacy-1", "bench-press", "incline-press");
        var alternative = Decision("incline-press", DecisiveCriterion.Undeclared, "candidate-2", "incline-press", "bench-press");
        var result = ShadowComparer.Compare([(Gap, current, alternative)]);
        Assert.Equal(DifferenceKind.Unexplained, result.Differences[0].Kind);
        Assert.Equal(1, result.Summary.Unexplained);
    }

    [Fact]
    public void AFailureOnEitherSideIsATechnicalErrorAndNeverCountsAsNoDifference()
    {
        var ok = Decision("bench-press", DecisiveCriterion.IntrinsicPriority, "legacy-1", "bench-press");
        var failed = new ShadowDecision(null, DecisiveCriterion.Undeclared, [], "candidate-2", "boom");
        var result = ShadowComparer.Compare([(Gap, ok, failed), (Gap, failed, failed)]);
        Assert.Equal(2, result.Summary.NotEvaluable);
        Assert.Equal(0, result.Summary.ByKind[DifferenceKind.NoDifference]);
        Assert.Equal(0, result.Summary.Changed);
    }

    [Fact]
    public void DiscardedCandidatesAreNotEligibleAndTheirReasonIsKept()
    {
        var current = new ShadowDecision("a", DecisiveCriterion.IntrinsicPriority,
            [new("a", 0), new("b", 1), new("c", null, "equipment")], "legacy-1");
        Assert.Equal(["a", "b"], current.Eligible);
        Assert.Equal("equipment", current.Candidates[2].DiscardedBy);
    }

    [Fact]
    public void FewAndEmptyGapsAreCountedAndTheReportIsDeterministic()
    {
        var few = Decision("a", DecisiveCriterion.IntrinsicPriority, "legacy-1", "a", "b", "c");
        var none = new ShadowDecision(null, DecisiveCriterion.Undeclared, [new("x", null, "equipment")], "legacy-1");
        var pairs = new[] { (Gap, few, few), (Gap with { Place = 1 }, none, none) };
        var first = ShadowComparer.Compare(pairs);
        var second = ShadowComparer.Compare(pairs);
        Assert.Equal(1, first.Summary.GapsWithFewCandidates);
        Assert.Equal(1, first.Summary.GapsWithoutCandidate);
        Assert.Equal(first.ToText(), second.ToText());
        Assert.Equal(first.Hash(), second.Hash());
    }

    [Fact]
    public void TheReportContainsOnlyIdentifiersAndCounts()
    {
        var current = Decision("bench-press", DecisiveCriterion.IntrinsicPriority, "legacy-1", "bench-press", "incline-press");
        var alternative = Decision("incline-press", DecisiveCriterion.Tolerance, "candidate-2", "incline-press", "bench-press");
        var text = ShadowComparer.Compare([(Gap, current, alternative)]).ToText();
        Assert.Contains("Tolerance", text);
        Assert.DoesNotContain("@", text);
    }
}
