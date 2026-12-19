using Trazo.Application.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F5.1–F5.3 over SYNTHETIC gaps and SYNTHETIC deciders. The deciders below are test doubles, not selection rules of the engine:
/// nothing here is real engine output, none of it is paridad between two real rules, and none of it says anything scientific.
/// </summary>
public sealed class ShadowRunnerTests
{
    private const string Engine = "0.42.0";

    private static ShadowGap Gap(int week, int place, string pattern = "horizontal-push", int seed = 7) =>
        new("synthetic", week, 0, place, pattern, "hypertrophy", "intermediate", "full-gym", seed);

    /// <summary>Candidates by id; the data of the ones in <c>unknown</c> is not evaluated; the ones in <c>noEquipment</c> are discarded.</summary>
    private sealed class FixedSource(IReadOnlyList<string> ids, string[]? unknown = null, string[]? noEquipment = null, bool shuffle = false) : IShadowCandidateSource
    {
        public IReadOnlyList<ShadowCandidateFact> GetCandidates(ShadowGap gap)
        {
            var facts = ids.Select(id => new ShadowCandidateFact(id, !(unknown ?? []).Contains(id), (noEquipment ?? []).Contains(id) ? "equipment" : null)).ToList();
            if (shuffle) facts.Reverse();
            return facts;
        }
    }

    /// <summary>Synthetic decider: orders eligible candidates by a fixed list (ids not in the list go last, alphabetically) and takes the first.</summary>
    private sealed class OrderDecider(string rule, string config, DecisiveCriterion decisive, params string[] preferred) : IShadowDecider
    {
        public string RuleId => rule;
        public string ConfigurationId => config;
        public string EngineVersion { get; init; } = Engine;
        public ShadowDecision Decide(ShadowGap gap, IReadOnlyList<ShadowCandidateFact> candidates)
        {
            var eligible = candidates.Where(c => c.DiscardedBy is null).Select(c => c.ExerciseId)
                .OrderBy(id => Array.IndexOf(preferred, id) is var i && i < 0 ? int.MaxValue : i).ThenBy(id => id, StringComparer.Ordinal).ToArray();
            return new(eligible.FirstOrDefault(), decisive, ShadowCandidates.FromFacts(candidates, eligible), config);
        }
    }

    private sealed class ThrowingDecider : IShadowDecider
    {
        public string RuleId => "boom"; public string ConfigurationId => "candidate-2"; public string EngineVersion => Engine;
        public ShadowDecision Decide(ShadowGap gap, IReadOnlyList<ShadowCandidateFact> candidates) => throw new InvalidOperationException("internal detail that must not reach the report");
    }

    private sealed class ThrowingSource : IShadowCandidateSource
    {
        public IReadOnlyList<ShadowCandidateFact> GetCandidates(ShadowGap gap) => throw new InvalidOperationException("x");
    }

    private static readonly string[] Ids = ["bench-press", "incline-press", "dips", "push-up"];

    private static ShadowRunDefinition Run(IShadowCandidateSource source, IShadowDecider current, IShadowDecider alternative, params ShadowGap[] gaps) =>
        new("synthetic-run", gaps.Length == 0 ? [Gap(1, 0), Gap(1, 1), Gap(2, 0)] : gaps, source, current, alternative);

    // ---------- F5.1 ----------

    [Fact]
    public void SeverityIsStructuralNeverAJudgementOfTheAlternative()
    {
        Assert.Equal(DifferenceSeverity.Informational, ShadowComparer.SeverityOf(DifferenceKind.NoDifference, Comparability.Comparable));
        Assert.Equal(DifferenceSeverity.Informational, ShadowComparer.SeverityOf(DifferenceKind.TieBreak, Comparability.Comparable));
        Assert.Equal(DifferenceSeverity.Relevant, ShadowComparer.SeverityOf(DifferenceKind.Tolerance, Comparability.Comparable));
        Assert.Equal(DifferenceSeverity.Relevant, ShadowComparer.SeverityOf(DifferenceKind.UnknownData, Comparability.Comparable));
        Assert.Equal(DifferenceSeverity.PotentiallyCritical, ShadowComparer.SeverityOf(DifferenceKind.Unexplained, Comparability.Comparable));
        Assert.Equal(DifferenceSeverity.PotentiallyCritical, ShadowComparer.SeverityOf(DifferenceKind.TechnicalError, Comparability.NotComparable));
        Assert.Equal(DifferenceSeverity.PotentiallyCritical, ShadowComparer.SeverityOf(DifferenceKind.NoDifference, Comparability.Incomplete));
    }

    [Fact]
    public void EverySeverityIsDefinedForEveryKindAndComparability()
    {
        foreach (var kind in Enum.GetValues<DifferenceKind>())
            foreach (var comparability in Enum.GetValues<Comparability>())
                Assert.True(Enum.IsDefined(ShadowComparer.SeverityOf(kind, comparability)));
    }

    [Fact]
    public void AnotherEngineVersionMakesTheComparisonNotComparable()
    {
        var gap = Gap(1, 0);
        var current = new ShadowDecision("a", DecisiveCriterion.IntrinsicPriority, [new("a", 0)], "legacy-1", null, "0.42.0", "rule-0");
        var alternative = current with { ConfigurationId = "candidate-2", EngineVersion = "0.43.0", RuleId = "rule-1", SelectedExerciseId = "b" };
        var d = ShadowComparer.Classify(gap, current, alternative);
        Assert.Equal(DifferenceKind.NotComparable, d.Kind);
        Assert.Equal(Comparability.NotComparable, d.Comparability);
        Assert.Equal(DifferenceSeverity.PotentiallyCritical, d.Severity);
        Assert.Contains(ShadowNote.EngineVersionMismatch, d.NoteCodes);
    }

    [Fact]
    public void ADecisionWithoutAConfigurationIdIsNotComparable()
    {
        var d = ShadowComparer.Classify(Gap(1, 0),
            new("a", DecisiveCriterion.IntrinsicPriority, [new("a", 0)], "legacy-1"),
            new("a", DecisiveCriterion.IntrinsicPriority, [new("a", 0)], " "));
        Assert.Equal(DifferenceKind.NotComparable, d.Kind);
        Assert.Contains(ShadowNote.ConfigurationNotIdentified, d.NoteCodes);
    }

    [Theory]
    [InlineData("none-with-candidates")]
    [InlineData("selection-without-candidates")]
    [InlineData("selection-outside-candidates")]
    public void ADecisionThatContradictsItsOwnCandidatesIsIncompleteAndCritical(string flaw)
    {
        var broken = flaw switch
        {
            "none-with-candidates" => new ShadowDecision(null, DecisiveCriterion.IntrinsicPriority, [new("a", 0)], "c2"),
            "selection-without-candidates" => new ShadowDecision("a", DecisiveCriterion.IntrinsicPriority, [], "c2"),
            _ => new ShadowDecision("zzz", DecisiveCriterion.IntrinsicPriority, [new("a", 0)], "c2")
        };
        var ok = new ShadowDecision("a", DecisiveCriterion.IntrinsicPriority, [new("a", 0)], "legacy-1");
        var d = ShadowComparer.Classify(Gap(1, 0), ok, broken);
        Assert.Equal(Comparability.Incomplete, d.Comparability);
        Assert.Equal(DifferenceSeverity.PotentiallyCritical, d.Severity);
        Assert.NotEmpty(d.NoteCodes);
    }

    [Fact]
    public void UnevaluatedCandidatesAreNotedAndNeverCountedAsZero()
    {
        var current = new ShadowDecision("a", DecisiveCriterion.IntrinsicPriority, [new("a", 0), new("b", 1, null, false)], "legacy-1");
        var d = ShadowComparer.Classify(Gap(1, 0), current, current with { ConfigurationId = "c2" });
        Assert.Contains(ShadowNote.UnevaluatedCandidates, d.NoteCodes);
        Assert.Equal(2, d.EligibleCurrent);
    }

    [Fact]
    public void NotComparableGapsAreExcludedFromTheChangeCountsButCounted()
    {
        var okSame = new ShadowDecision("a", DecisiveCriterion.IntrinsicPriority, [new("a", 0)], "legacy-1", null, "0.42.0");
        var otherEngine = okSame with { EngineVersion = "0.9.0", SelectedExerciseId = "b" };
        var result = ShadowComparer.Compare([(Gap(1, 0), okSame, otherEngine)]);
        Assert.Equal(0, result.Summary.Changed);
        Assert.Equal(1, result.Summary.NotComparable);
        Assert.Equal(1, result.Summary.SeverityCounts[DifferenceSeverity.PotentiallyCritical]);
    }

    // ---------- F5.2 ----------

    [Fact]
    public void TheSourceIsCalledOncePerGapAndBothDecidersReceiveTheSameFacts()
    {
        var seen = new List<string>();
        var source = new CountingSource(Ids, seen);
        var result = ShadowRunner.Run(Run(source, new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority, "bench-press"),
            new OrderDecider("r1", "candidate-2", DecisiveCriterion.Tolerance, "incline-press")));
        Assert.Equal(3, seen.Count);
        Assert.Equal(3, result.Comparison.Summary.Changed);
    }

    private sealed class CountingSource(IReadOnlyList<string> ids, List<string> seen) : IShadowCandidateSource
    {
        public IReadOnlyList<ShadowCandidateFact> GetCandidates(ShadowGap gap)
        {
            seen.Add(gap.Key);
            return ids.Select(id => new ShadowCandidateFact(id)).ToArray();
        }
    }

    [Fact]
    public void RecordedDecisionsReplayWhatWasExportedAndNeverInventAMissingOne()
    {
        var gap = Gap(1, 0);
        var recorded = new RecordedDecisions("r0", "legacy-1", Engine,
            [(gap, new ShadowDecision("bench-press", DecisiveCriterion.IntrinsicPriority, [new("bench-press", 0)], "ignored"))]);
        Assert.Equal("bench-press", recorded.Decide(gap, []).SelectedExerciseId);
        Assert.Equal("legacy-1", recorded.Decide(gap, []).ConfigurationId);
        var missing = recorded.Decide(Gap(9, 9), []);
        Assert.Equal("no-recorded-decision", missing.Error);
        Assert.Null(missing.SelectedExerciseId);
    }

    // ---------- F5.3 ----------

    [Fact]
    public void LegacyAgainstTheSameDecisionsIsEveryGapUnchangedButTheRunSaysItIsNotAComparison()
    {
        // Two deciders with the same rule and configuration: every gap is equal, and the run is flagged invalid, because it compares a thing with itself.
        var same = new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority, "bench-press");
        var result = ShadowRunner.Run(Run(new FixedSource(Ids), same, new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority, "bench-press")));
        Assert.Equal(0, result.Comparison.Summary.Changed);
        Assert.False(result.Valid);
        Assert.Contains(result.Issues, i => i.Kind == ShadowIssueKind.InvalidComparison && i.Detail == "same-rule-and-configuration");
    }

    [Fact]
    public void TwoRunsWithTheSameInputsGiveTheSameBytesWhateverTheOrderOfTheInputs()
    {
        var current = new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority, "bench-press", "dips");
        var alternative = new OrderDecider("r1", "candidate-2", DecisiveCriterion.Rotation, "dips", "bench-press");
        var gaps = new[] { Gap(2, 0), Gap(1, 1), Gap(1, 0), Gap(1, 0, "vertical-pull") };
        var a = ShadowRunner.Run(Run(new FixedSource(Ids), current, alternative, gaps));
        var b = ShadowRunner.Run(Run(new FixedSource(Ids, shuffle: true), current, alternative, gaps.Reverse().ToArray()));
        Assert.Equal(a.ToText(), b.ToText());
        Assert.Equal(a.Hash(), b.Hash());
        Assert.Equal(a.Identity.InputHash, b.Identity.InputHash);
    }

    [Fact]
    public void TheReportNamesTheRuleTheConfigurationAndTheEngineOfBothSides()
    {
        var result = ShadowRunner.Run(Run(new FixedSource(Ids), new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority),
            new OrderDecider("r1", "candidate-2", DecisiveCriterion.Tolerance, "dips")));
        var text = result.ToText();
        Assert.Contains("current=r0@legacy-1/engine 0.42.0", text);
        Assert.Contains("alternative=r1@candidate-2/engine 0.42.0", text);
        Assert.Contains("input=", text);
    }

    [Fact]
    public void AFailingDeciderIsATechnicalErrorForThatGapAndTheRunGoesOn()
    {
        var result = ShadowRunner.Run(Run(new FixedSource(Ids), new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority), new ThrowingDecider()));
        Assert.Equal(3, result.Comparison.Summary.NotEvaluable);
        Assert.Equal(3, result.Issues.Count(i => i.Kind == ShadowIssueKind.DeciderFailed));
        Assert.True(result.Valid);
        // The exception's own message (it could carry data) never reaches the report.
        Assert.DoesNotContain("internal detail", result.ToText());
    }

    [Fact]
    public void AFailingSourceMakesBothSidesTechnicalErrorsAndIsReported()
    {
        var result = ShadowRunner.Run(Run(new ThrowingSource(), new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority),
            new OrderDecider("r1", "candidate-2", DecisiveCriterion.Tolerance)));
        Assert.Equal(3, result.Issues.Count(i => i.Kind == ShadowIssueKind.SourceFailed));
        Assert.Equal(3, result.Comparison.Summary.NotEvaluable);
        Assert.Equal(0, result.Comparison.Summary.ByKind[DifferenceKind.NoDifference]);
    }

    [Fact]
    public void DuplicatedGapsAndAnEmptyRunAreInvalidComparisons()
    {
        var current = new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority);
        var alternative = new OrderDecider("r1", "candidate-2", DecisiveCriterion.Tolerance);
        var duplicated = ShadowRunner.Run(new("dup", [Gap(1, 0), Gap(1, 0)], new FixedSource(Ids), current, alternative));
        Assert.False(duplicated.Valid);
        Assert.Equal(1, duplicated.Identity.Gaps);
        var empty = ShadowRunner.Run(new("empty", [], new FixedSource(Ids), current, alternative));
        Assert.False(empty.Valid);
        Assert.Contains(empty.Issues, i => i.Detail == "no-gaps");
    }

    [Fact]
    public void UnknownCandidatesAreReportedAsIncompleteInputAndStayVisibleInTheDecision()
    {
        var result = ShadowRunner.Run(Run(new FixedSource(Ids, unknown: ["dips"]), new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority),
            new OrderDecider("r1", "candidate-2", DecisiveCriterion.UnevaluatedData, "dips")));
        Assert.Equal(3, result.Issues.Count(i => i.Kind == ShadowIssueKind.IncompleteInput));
        Assert.All(result.Comparison.Differences, d => Assert.Equal(DifferenceKind.UnknownData, d.Kind));
        Assert.All(result.Comparison.Differences, d => Assert.Contains(ShadowNote.UnevaluatedCandidates, d.NoteCodes));
    }

    [Fact]
    public void DiscardedCandidatesAreNeverEligibleAndTheGapWithoutAlternativeIsCounted()
    {
        var result = ShadowRunner.Run(Run(new FixedSource(Ids, noEquipment: Ids), new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority),
            new OrderDecider("r1", "candidate-2", DecisiveCriterion.Tolerance)));
        Assert.Equal(3, result.Comparison.Summary.GapsWithoutCandidate);
        Assert.Equal(0, result.Comparison.Summary.Changed);
    }

    /// <summary>A grid of synthetic gaps (goal × level × equipment × seed) with two synthetic deciders: shows the runner scales over a matrix and that its output is reproducible. It does not exercise the engine.</summary>
    [Fact]
    public void ASyntheticGridIsClassifiedCompletelyAndReproducibly()
    {
        var gaps = (from goal in new[] { "hypertrophy", "strength" } from level in new[] { "beginner", "intermediate", "advanced" }
                    from equipment in new[] { "full-gym", "home-minimal", "none" } from seed in new[] { 1, 2, 3 }
                    select new ShadowGap("grid", 1, 0, 0, "horizontal-push", goal, level, equipment, seed)).ToArray();
        var current = new OrderDecider("r0", "legacy-1", DecisiveCriterion.IntrinsicPriority, "bench-press", "incline-press");
        var alternative = new OrderDecider("r1", "candidate-2", DecisiveCriterion.Undeclared, "incline-press", "bench-press");
        var first = ShadowRunner.Run(new("grid", gaps, new FixedSource(Ids), current, alternative));
        var second = ShadowRunner.Run(new("grid", gaps, new FixedSource(Ids), current, alternative));
        Assert.Equal(54, first.Identity.Gaps);
        Assert.Equal(54, first.Comparison.Summary.Unexplained); // no declared criterion ⇒ stays unexplained, never forced
        Assert.Equal(first.Hash(), second.Hash());
        Assert.All(first.Comparison.Differences, d => Assert.Equal(DifferenceSeverity.PotentiallyCritical, d.Severity));
    }

    // ---------- Isolation ----------

    [Fact]
    public void TheShadowFilesDoNotTouchTheDatabaseTheClockRandomnessOrTheDisk()
    {
        var root = FindRepositoryRoot();
        foreach (var file in new[] { "ShadowComparison.cs", "ShadowRunner.cs" })
        {
            var source = File.ReadAllText(Path.Combine(root, "src", "Trazo.Application", "EngineConfig", file));
            foreach (var forbidden in new[] { "DbContext", "DateTime", "DateTimeOffset", "TimeProvider", "Random", "System.IO", "File.", "HttpClient", "ILogger", "Trazo.Infrastructure" })
                Assert.DoesNotContain(forbidden, source);
        }
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Trazo.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Trazo.sln not found.");
    }
}
