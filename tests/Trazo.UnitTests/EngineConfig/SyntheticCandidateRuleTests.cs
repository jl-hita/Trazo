using System.Reflection;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F5.5: a synthetic candidate rule (tests only) run through the real runner and comparator over the REAL seed catalog. It proves the
/// instrument classifies every class of difference it can produce and that nothing is left without a class. It is not a comparison of two
/// real rules: nothing here says anything about the engine or about science.
/// </summary>
public sealed class SyntheticCandidateRuleTests
{
    private static readonly IReadOnlyList<ExerciseCatalogItem> Catalog = Trazo.UnitTests.Planning.RealCatalog.Items();
    private static readonly IReadOnlyList<ShadowGap> Gaps = CatalogFactSource.Gaps(Catalog);

    private static ShadowRunResult Run(IShadowDecider? candidate = null, IShadowDecider? current = null, IEnumerable<ShadowGap>? gaps = null, string runId = "synthetic") =>
        ShadowRunner.Run(new(runId, (gaps ?? Gaps).ToList(), new CatalogFactSource(Catalog), current ?? new SyntheticBaselineRule(), candidate ?? new SyntheticCandidateRule()));

    private static readonly DifferenceKind[] Producible = Enum.GetValues<DifferenceKind>()
        .Except([DifferenceKind.ExpectedByNewRule, DifferenceKind.NotComparable]).ToArray();

    /// <summary>The expected class of a gap, computed from the mode and the facts alone, independently of the comparator.</summary>
    private static DifferenceKind Expected(ShadowGap gap)
    {
        var mode = SyntheticModes.ByGapKey(gap);
        if (mode == SyntheticMode.Throw) return DifferenceKind.TechnicalError;
        var eligible = new CatalogFactSource(Catalog).GetCandidates(gap).Where(f => f.DiscardedBy is null).Select(f => f.ExerciseId).OrderBy(id => id, StringComparer.Ordinal).ToList();
        if (mode == SyntheticMode.Agree || eligible.Count < 2) return DifferenceKind.NoDifference;
        return mode switch
        {
            SyntheticMode.IntrinsicPriority => DifferenceKind.IntrinsicPriority,
            SyntheticMode.MuscleCoverage => DifferenceKind.MuscleCoverage,
            SyntheticMode.LiftSpecificity => DifferenceKind.LiftSpecificity,
            SyntheticMode.Tolerance => DifferenceKind.Tolerance,
            SyntheticMode.Continuity => DifferenceKind.Continuity,
            SyntheticMode.Rotation => DifferenceKind.Rotation,
            SyntheticMode.Equipment => DifferenceKind.Equipment,
            SyntheticMode.TieBreak => DifferenceKind.TieBreak,
            SyntheticMode.WeeklyVariety => DifferenceKind.WeeklyVariety,
            SyntheticMode.UnevaluatedData => DifferenceKind.UnknownData,
            _ => DifferenceKind.Unexplained
        };
    }

    // ---- the rule is a test double with one mode per class

    [Fact]
    public void TheGridIsFixedAndCoversEveryModeOfTheSyntheticRule()
    {
        Assert.Equal(Gaps.Count, Gaps.Select(g => g.Key).Distinct().Count());
        Assert.True(Gaps.Count >= 500);
        var used = Gaps.Select(SyntheticModes.ByGapKey).Distinct().ToHashSet();
        Assert.Equal(SyntheticModes.All.ToHashSet(), used);
        Assert.Equal(Gaps.Select(g => g.Key), CatalogFactSource.Gaps(Catalog).Select(g => g.Key));
    }

    [Fact]
    public void EveryModeHasOneClassAndTheTwoSidesAreNamedAsSynthetic()
    {
        Assert.Equal("synthetic-candidate", new SyntheticCandidateRule().RuleId);
        Assert.Equal("synthetic-baseline", new SyntheticBaselineRule().RuleId);
        Assert.NotEqual(new SyntheticCandidateRule().ConfigurationId, new SyntheticBaselineRule().ConfigurationId);
        var declared = SyntheticModes.All.Where(m => m is not (SyntheticMode.Agree or SyntheticMode.Throw)).Select(SyntheticModes.Declared).ToList();
        Assert.Equal(declared.Count, declared.Distinct().Count());
        Assert.Contains(DecisiveCriterion.Undeclared, declared);
    }

    // ---- the instrument classifies every class and leaves nothing without one

    [Fact]
    public void EveryProducibleClassOfDifferenceAppearsOverTheRealCatalog()
    {
        var run = Run();
        Assert.True(run.Valid);
        foreach (var kind in Producible)
            Assert.True(run.Comparison.Summary.ByKind[kind] > 0, $"{kind} never produced");
    }

    [Fact]
    public void EveryGapGetsExactlyTheClassItsModeAndFactsImplyAndNoneIsLeftOut()
    {
        var run = Run();
        Assert.Equal(Gaps.Count, run.Comparison.Differences.Count);
        Assert.Equal(Gaps.Count, run.Comparison.Summary.ByKind.Values.Sum());
        foreach (var difference in run.Comparison.Differences)
            Assert.True(Expected(difference.Gap) == difference.Kind, $"{difference.Gap.Key}: expected {Expected(difference.Gap)}, got {difference.Kind}");
    }

    [Fact]
    public void ADifferenceWithoutADeclaredCriterionStaysUnexplainedAndCritical()
    {
        var run = Run(new SyntheticCandidateRule(_ => SyntheticMode.Undeclared));
        var differing = run.Comparison.Differences.Where(d => d.Kind != DifferenceKind.NoDifference).ToList();
        Assert.NotEmpty(differing);
        Assert.All(differing, d =>
        {
            Assert.Equal(DifferenceKind.Unexplained, d.Kind);
            Assert.Equal(DifferenceSeverity.PotentiallyCritical, d.Severity);
            Assert.Equal(DecisiveCriterion.Undeclared, d.Criterion);
        });
        Assert.Equal(differing.Count, run.Comparison.Summary.Unexplained);
    }

    [Fact]
    public void UnknownDataIsProvisionalAndNeverCountedAsZero()
    {
        var run = Run(new SyntheticCandidateRule(_ => SyntheticMode.UnevaluatedData));
        Assert.Contains(run.Issues, i => i.Kind == ShadowIssueKind.IncompleteInput);
        var unknown = run.Comparison.Differences.Where(d => d.Kind == DifferenceKind.UnknownData).ToList();
        Assert.NotEmpty(unknown);
        Assert.All(unknown, d =>
        {
            Assert.Equal(DifferenceSeverity.Relevant, d.Severity);
            Assert.Contains(ShadowNote.UnevaluatedCandidates, d.NoteCodes);
        });
    }

    [Fact]
    public void SeverityFollowsTheClassOnlyAndNeverJudgesTheCandidate()
    {
        var run = Run();
        foreach (var d in run.Comparison.Differences)
        {
            var expected = d.Kind switch
            {
                DifferenceKind.NoDifference or DifferenceKind.TieBreak => DifferenceSeverity.Informational,
                DifferenceKind.Unexplained or DifferenceKind.TechnicalError => DifferenceSeverity.PotentiallyCritical,
                _ => DifferenceSeverity.Relevant
            };
            Assert.Equal(expected, d.Severity);
        }
        Assert.Equal(0, run.Comparison.Summary.ByKind[DifferenceKind.ExpectedByNewRule]);
    }

    [Fact]
    public void AThrowingCandidateIsATechnicalErrorOnlyAtItsGapsAndTheRunGoesOnWithoutLeakingTheDetail()
    {
        var run = Run();
        var throwing = Gaps.Count(g => SyntheticModes.ByGapKey(g) == SyntheticMode.Throw);
        Assert.True(throwing > 0);
        Assert.Equal(throwing, run.Comparison.Summary.ByKind[DifferenceKind.TechnicalError]);
        Assert.Equal(throwing, run.Issues.Count(i => i.Kind == ShadowIssueKind.DeciderFailed));
        Assert.True(run.Comparison.Summary.Changed > 0);
        Assert.DoesNotContain("synthetic failure", run.ToText());
        Assert.DoesNotContain("detail that must never", run.ToText());
    }

    [Fact]
    public void ARunWhereBothSidesAgreeHasNoDifferenceAndTheSyntheticRuleAddsNone()
    {
        var run = Run(new SyntheticCandidateRule(_ => SyntheticMode.Agree));
        Assert.True(run.Valid);
        Assert.Equal(0, run.Comparison.Summary.Changed);
        Assert.All(run.Comparison.Differences, d => Assert.Equal(DifferenceKind.NoDifference, d.Kind));
    }

    [Fact]
    public void AnotherEngineVersionMakesEveryGapNotComparableAndExcludedFromTheChangeCounts()
    {
        var run = Run(new SyntheticCandidateRule(_ => SyntheticMode.TieBreak, engineVersion: "0.43.0"), gaps: Gaps.Take(50));
        Assert.Equal(50, run.Comparison.Summary.NotComparable);
        Assert.Equal(0, run.Comparison.Summary.Changed);
        Assert.All(run.Comparison.Differences, d =>
        {
            Assert.Equal(DifferenceKind.NotComparable, d.Kind);
            Assert.Equal(DifferenceSeverity.PotentiallyCritical, d.Severity);
            Assert.Contains(ShadowNote.EngineVersionMismatch, d.NoteCodes);
        });
    }

    [Fact]
    public void ARunAgainstItselfIsInvalidWhenTheRuleAndTheConfigurationAreTheSame()
    {
        var run = Run(new SyntheticBaselineRule(), new SyntheticBaselineRule());
        Assert.False(run.Valid);
        Assert.Contains(run.Issues, i => i.Kind == ShadowIssueKind.InvalidComparison);
    }

    // ---- determinism and traceability

    [Fact]
    public void TwoRunsGiveTheSameBytesWhateverTheOrderOfTheGaps()
    {
        var a = Run();
        var b = Run(gaps: Gaps.Reverse());
        Assert.Equal(a.ToText(), b.ToText());
        Assert.Equal(a.Hash(), b.Hash());
        Assert.Equal(a.Hash(), Run().Hash());
    }

    [Fact]
    public void TheReportChangesWhenTheRuleOrTheModeOfAGapChangesAndNamesBothSides()
    {
        var a = Run();
        var other = Run(new SyntheticCandidateRule(g => g.Seed == 1 ? SyntheticMode.TieBreak : SyntheticMode.Rotation));
        Assert.NotEqual(a.Hash(), other.Hash());
        Assert.Contains("current=synthetic-baseline@synthetic-config-0/engine 0.42.0", a.ToText());
        Assert.Contains("alternative=synthetic-candidate@synthetic-config-1/engine 0.42.0", a.ToText());
        Assert.Equal(Gaps.Count, a.Identity.Gaps);
        Assert.Equal(64, a.Identity.InputHash.Length);
    }

    [Fact]
    public void TheDecidersHoldNoStateTheSameGapGivesTheSameDecisionAndTheCatalogIsUntouched()
    {
        var before = Catalog.Select(i => (i.Id, i.IsActive, i.MovementPattern, string.Join(',', i.RequiredEquipment))).ToList();
        var source = new CatalogFactSource(Catalog);
        var rule = new SyntheticCandidateRule(g => SyntheticModes.ByGapKey(g) == SyntheticMode.Throw ? SyntheticMode.Agree : SyntheticModes.ByGapKey(g));
        foreach (var gap in Gaps.Take(60))
        {
            var facts = source.GetCandidates(gap);
            var first = rule.Decide(gap, facts);
            var second = rule.Decide(gap, facts.Reverse().ToList());
            Assert.Equal(first.SelectedExerciseId, second.SelectedExerciseId);
            Assert.Equal(first.Eligible, second.Eligible);
        }
        Assert.Equal(before, Catalog.Select(i => (i.Id, i.IsActive, i.MovementPattern, string.Join(',', i.RequiredEquipment))).ToList());
    }

    [Fact]
    public void TheReportContainsOnlyGapsIdsAndCodes()
    {
        var text = Run().ToText();
        var ids = Catalog.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var line in text.Split('\n').Where(l => l.StartsWith("synthetic-grid|", StringComparison.Ordinal)))
        {
            var parts = line.Split('|');
            Assert.Equal(16, parts.Length); // gap key (9 fields) + kind, severity, comparability, criterion, current, alternative, notes
            foreach (var id in new[] { parts[^3], parts[^2] }.Where(p => p != "-")) Assert.Contains(id, ids);
        }
    }

    // ---- it cannot be reached from the product

    [Fact]
    public void NothingInTheProductImplementsADeciderOrASourceExceptTheTwoReplayTypesOfTheOfflineAdapter()
    {
        var product = new[] { typeof(IShadowDecider).Assembly, typeof(Trazo.Infrastructure.EngineConfig.EngineConfigService).Assembly, typeof(Program).Assembly };
        var implementers = product.SelectMany(a => a.GetTypes())
            .Where(t => !t.IsInterface && (typeof(IShadowDecider).IsAssignableFrom(t) || typeof(IShadowCandidateSource).IsAssignableFrom(t)))
            .Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
        // The two the offline adapter (F5.4) already owns: a replay of recorded decisions and a source of already-mapped facts. Neither contains a rule.
        Assert.Equal(["DictionarySource", "RecordedDecisions"], implementers);
        Assert.Equal(typeof(SyntheticCandidateRule).Assembly, Assembly.GetExecutingAssembly());
        Assert.DoesNotContain(product, a => a == typeof(SyntheticCandidateRule).Assembly);
    }

    [Fact]
    public void NoSourceFileOutsideTestsMentionsTheSyntheticRuleAndNothingRegistersADecider()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("SyntheticCandidateRule", text);
            Assert.DoesNotContain("SyntheticBaselineRule", text);
            Assert.DoesNotContain("synthetic-candidate", text);
            Assert.False(text.Contains("AddSingleton<IShadowDecider") || text.Contains("AddScoped<IShadowDecider") || text.Contains("AddTransient<IShadowDecider"), file);
        }
        Assert.EndsWith(Path.Combine("tests", "Trazo.UnitTests", "EngineConfig"), Path.GetDirectoryName(Path.GetFullPath(
            Directory.EnumerateFiles(Path.Combine(root, "tests"), "SyntheticCandidateRule.cs", SearchOption.AllDirectories).Single())));
    }

    [Fact]
    public void TheSyntheticRuleFilesAreFreeOfDatabaseClockRandomnessAndDisk()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var source = File.ReadAllText(Path.Combine(root, "tests", "Trazo.UnitTests", "EngineConfig", "SyntheticCandidateRule.cs"));
        foreach (var forbidden in new[] { "DateTime.", "DateTimeOffset.", "new Random", "Random.Shared", "File.", "Directory.", "HttpClient", "DbContext", "SaveChanges", "Guid.NewGuid" })
            Assert.DoesNotContain(forbidden, source);
    }

    /// <summary>Writes the report of the synthetic run when asked to (the dossier keeps it); a normal test run writes nothing anywhere.</summary>
    [Fact]
    public void WritesTheSyntheticReportWhenAskedTo()
    {
        var directory = Environment.GetEnvironmentVariable("TRAZO_F55_REPORT_DIR");
        if (string.IsNullOrWhiteSpace(directory)) return;
        var run = Run();
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "informe-regla-sintetica.txt"), run.ToText() + $"hash={run.Hash()}\n");
    }
}
