using System.Globalization;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Training;
using Trazo.Training;
using Trazo.Domain.Engine;
using Trazo.Application.Planning;
using Trazo.Infrastructure.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F5.7: the candidate compared with the configuration in force, offline, in two ways that answer different questions:
/// (1) CATALOG-LEVEL gaps through the F5.0 runner: what each rule ranks first for a muscle group or a lift, given goal, level and material;
/// (2) the REAL generator through the F5.4 evaluator, with the candidate projected onto the engine's integer model, once per goal.
/// Neither is a measure of whether the candidate is better. They say what changes and which rule explains it. Nothing here changes a training.
/// </summary>
public sealed class PriorityCandidateShadowTests
{
    private static readonly IReadOnlyList<ShadowGap> Gaps = PriorityCandidateFixture.Gaps();

    private static ShadowRunResult Run(IShadowDecider? current = null, IShadowDecider? alternative = null, IEnumerable<ShadowGap>? gaps = null) =>
        ShadowRunner.Run(new("f5.7-gaps", (gaps ?? Gaps).ToList(), new PriorityGapSource(), current ?? new LegacyIntegerReference(), alternative ?? new PriorityCandidateDecider()));

    // ---- catalog-level gaps

    [Fact]
    public void TheGridIsReproducibleAndCoversBothGoals()
    {
        Assert.Equal(Gaps.Select(g => g.Key).Distinct().Count(), Gaps.Count);
        Assert.Equal(Gaps.Count, PriorityCandidateFixture.Gaps().Count);
        Assert.Contains(Gaps, g => g.CaseName.StartsWith("hyp:Chest", StringComparison.Ordinal));
        foreach (var lift in PriorityLifts.All.Keys) Assert.Contains(Gaps, g => g.CaseName == $"str:{lift}:leader");
        Assert.True(Gaps.Count > 400);
    }

    [Fact]
    public void TheLegacyReferenceAgainstItselfHasNoDifference()
    {
        var run = Run(new LegacyIntegerReference("a"), new LegacyIntegerReference("b"));
        Assert.Equal(0, run.Comparison.Summary.Changed);
        Assert.Empty(run.Issues.Where(i => i.Kind == ShadowIssueKind.DeciderFailed));
    }

    [Fact]
    public void TheCandidateAgainstItselfHasNoDifference()
    {
        var run = Run(new PriorityCandidateDecider(), new PriorityCandidateDecider());
        Assert.Equal(0, run.Comparison.Summary.Changed);
    }

    [Fact]
    public void TheComparisonIsValidDeterministicAndEveryDifferenceHasAClassAndAnExplanationOrIsSaidToHaveNone()
    {
        var run = Run();
        Assert.True(run.Valid);
        Assert.Equal(Gaps.Count, run.Comparison.Summary.Gaps);
        Assert.Equal(run.ToText(), Run().ToText());
        Assert.Equal(run.Hash(), Run().Hash());
        Assert.Empty(run.Issues.Where(i => i.Kind is ShadowIssueKind.DeciderFailed or ShadowIssueKind.SourceFailed));
        Assert.Equal(run.Comparison.Summary.Changed, run.Comparison.Summary.ByKind.Where(k => k.Key != DifferenceKind.NoDifference).Sum(k => k.Value));
        // No technical error: the candidate rule never throws on a real gap.
        Assert.Equal(0, run.Comparison.Summary.ByKind.GetValueOrDefault(DifferenceKind.TechnicalError));
        // The candidate is not the legacy order: it must change something, and not everything.
        Assert.InRange(run.Comparison.Summary.Changed, 1, Gaps.Count - 1);
    }

    [Fact]
    public void ADifferenceIsNeverExplainedByWhatTheCandidateDidNotDeclare()
    {
        var run = Run();
        // The legacy side declares the integer; the candidate declares its own criterion. A difference with a candidate declaration is classified by it.
        foreach (var d in run.Comparison.Differences.Where(d => d.Kind != DifferenceKind.NoDifference && d.Kind != DifferenceKind.UnknownData))
            Assert.NotEqual(DifferenceKind.Unexplained, d.Kind);
        Assert.Equal(0, run.Comparison.Summary.Unexplained);
    }

    [Fact]
    public void ChangingTheClassificationOfOneCellMovesTheDecisionItBelongsToAndNoOther()
    {
        var gap = Gaps.First(g => g.CaseName == "hyp:Chest" && g.Level == "Advanced" && g.Equipment == "full-gym" && g.Seed == 1);
        var source = new PriorityGapSource();
        var facts = source.GetCandidates(gap);
        var before = new PriorityCandidateDecider().Decide(gap, facts);
        var best = before.SelectedExerciseId!;
        var worse = new PriorityCandidateSet(PriorityCandidateFixture.Set.Hypertrophy.Select(c => c.ExerciseId == best && c.Group == "Chest" ? c with { Tier = HypertrophyTier.Low } : c).ToList(), PriorityCandidateFixture.Set.Lifts);
        var eligible = facts.Where(f => f.DiscardedBy is null).Select(f => new PriorityCandidateFact(f.ExerciseId, 0)).ToArray();
        var after = PriorityCandidateSelector.Decide(worse, PriorityCandidateFixture.AxisOf(gap), eligible);
        Assert.NotEqual(best, after.SelectedId);
        // A different group's gap is untouched by that cell.
        var other = Gaps.First(g => g.CaseName == "hyp:Lats" && g.Level == "Advanced" && g.Equipment == "full-gym" && g.Seed == 1);
        var otherFacts = source.GetCandidates(other).Where(f => f.DiscardedBy is null).Select(f => new PriorityCandidateFact(f.ExerciseId, 0)).ToArray();
        Assert.Equal(PriorityCandidateSelector.Decide(PriorityCandidateFixture.Set, PriorityCandidateFixture.AxisOf(other), otherFacts).SelectedId,
            PriorityCandidateSelector.Decide(worse, PriorityCandidateFixture.AxisOf(other), otherFacts).SelectedId);
    }

    [Fact]
    public void StrengthLeadersAreTheCompetitionExerciseWheneverTheMaterialAllowsIt()
    {
        var run = Run();
        var competition = PriorityCandidateFixture.Set.Lifts.Where(c => c.Specificity == LiftSpecificityLevel.Competition).ToDictionary(c => c.Lift, c => c.ExerciseId);
        var checkedGaps = 0;
        foreach (var gap in Gaps.Where(g => g.CaseName.EndsWith(":leader", StringComparison.Ordinal)))
        {
            var lift = gap.CaseName.Split(':')[1];
            var facts = new PriorityGapSource().GetCandidates(gap);
            var competitionFact = facts.FirstOrDefault(f => f.ExerciseId == competition[lift]);
            if (competitionFact is null || competitionFact.DiscardedBy is not null || !PriorityCandidateFixture.IsHighAptitude(competition[lift])) continue;
            checkedGaps++;
            Assert.Equal(competition[lift], new PriorityCandidateDecider().Decide(gap, facts).SelectedExerciseId);
        }
        Assert.True(checkedGaps >= 8, $"checked {checkedGaps}");
        Assert.NotNull(run);
    }

    [Fact]
    public void HoleSizeIsReported_ASingleCandidateHoleCannotChange()
    {
        var run = Run();
        foreach (var d in run.Comparison.Differences.Where(d => d.EligibleCurrent <= 1))
            Assert.Equal(DifferenceKind.NoDifference, d.Kind);
    }

    // ---- the real generator, with the candidate projected onto the integer model (one run per goal)

    private static async Task<(EngineSnapshot Active, EngineSnapshot Candidate)> SnapshotsAsync(Func<PriorityModelContent, PriorityModelContent> project)
    {
        var seed = await Trazo.Infrastructure.Seeding.ExerciseSeed.LoadAsync(EngineConfigTestSupport.SeedFolder());
        var (set, model, _) = EngineConfigPublisher.LegacyContent(seed.Entries);
        EngineSnapshot Make(PriorityModelContent m, int id, ConfigSource source) => new(
            new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(m)),
            new EngineConfigStamp(id, 1, id == 1 ? 0 : 1, 0, new string(id == 1 ? 'a' : 'b', 64), source.ToString()),
            new ConfigResolution(id, source));
        return (Make(model, 1, ConfigSource.Activation), Make(project(model), 2, ConfigSource.Shadow));
    }

    private static IReadOnlyList<ShadowScenario> GoalGrid(TrainingGoal goal) => ShadowGrid.Standard().Where(s => s.Profile.Goal == goal).ToArray();

    [Fact]
    public async Task TheProjectedCandidateRunsTheWholeGridOnTheRealGeneratorWithoutAFailureAndDeterministically()
    {
        var (active, candidate) = await SnapshotsAsync(m => PriorityCandidateProjection.ForHypertrophy(PriorityCandidateFixture.Set, m));
        var grid = GoalGrid(TrainingGoal.Hypertrophy);
        Assert.Equal(36, grid.Count);
        var report = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(active, candidate), PriorityCandidateFixture.Catalog, grid, "f5.7-hypertrophy");
        Assert.Equal(36, report.ComparedScenarios);
        Assert.False(report.SelfComparison);
        Assert.Equal(0, report.Run!.Comparison.Summary.ByKind.GetValueOrDefault(DifferenceKind.TechnicalError));
        Assert.Equal(report.ToText(), OfflineShadowEvaluator.Run(new ShadowSnapshotPair(active, candidate), PriorityCandidateFixture.Catalog, grid, "f5.7-hypertrophy").ToText());
        // The active side is the sealed legacy model: a run of it against itself is zero difference (the instrument is quiet when nothing changes).
        var self = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(active, active), PriorityCandidateFixture.Catalog, grid, "self");
        Assert.Equal(0, self.Run!.Comparison.Summary.Changed);
    }

    [Fact]
    public async Task TheProjectedStrengthCandidateRunsTheWholeGridOnTheRealGenerator()
    {
        var (active, candidate) = await SnapshotsAsync(m => PriorityCandidateProjection.ForStrength(PriorityCandidateFixture.Set, m, PriorityCandidateFixture.PatternOf));
        var report = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(active, candidate), PriorityCandidateFixture.Catalog, GoalGrid(TrainingGoal.Strength), "f5.7-strength");
        Assert.Equal(36, report.ComparedScenarios);
        Assert.Equal(0, report.Run!.Comparison.Summary.ByKind.GetValueOrDefault(DifferenceKind.TechnicalError));
    }

    // ---- the reports (only when asked to, so the suite writes nothing by itself)

    [Fact]
    public async Task WritesTheF57ReportsWhenAskedTo()
    {
        var dir = Environment.GetEnvironmentVariable("TRAZO_F57_REPORT_DIR");
        if (string.IsNullOrWhiteSpace(dir)) return;
        Directory.CreateDirectory(dir);

        var run = Run();
        File.WriteAllText(Path.Combine(dir, "comparacion-huecos-catalogo.txt"), run.ToText(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "resumen-huecos-catalogo.txt"), Breakdown(run), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "conjunto-candidato.txt"), PriorityCandidateFixture.Set.ToCanonicalText() + "\n", new UTF8Encoding(false));

        var (aH, cH) = await SnapshotsAsync(m => PriorityCandidateProjection.ForHypertrophy(PriorityCandidateFixture.Set, m));
        var hyp = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(aH, cH), PriorityCandidateFixture.Catalog, GoalGrid(TrainingGoal.Hypertrophy), "f5.7-hypertrophy");
        File.WriteAllText(Path.Combine(dir, "generador-hipertrofia.txt"), hyp.ToText(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "generador-hipertrofia-desglose.txt"), Scenarios(hyp) + Breakdown(hyp.Run!), new UTF8Encoding(false));
        var (aS, cS) = await SnapshotsAsync(m => PriorityCandidateProjection.ForStrength(PriorityCandidateFixture.Set, m, PriorityCandidateFixture.PatternOf));
        var str = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(aS, cS), PriorityCandidateFixture.Catalog, GoalGrid(TrainingGoal.Strength), "f5.7-strength");
        File.WriteAllText(Path.Combine(dir, "generador-fuerza.txt"), str.ToText(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "generador-fuerza-desglose.txt"), Scenarios(str) + Breakdown(str.Run!), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "efecto-no-evaluado.txt"), NotEvaluatedEffect(), new UTF8Encoding(false));
    }

    private static string Pct(int part, int whole) => whole == 0 ? "n/a" : (100m * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    private static string Breakdown(ShadowRunResult run)
    {
        var text = new StringBuilder();
        void Line(string s) => text.Append(s).Append('\n');
        var diffs = run.Comparison.Differences;
        Line($"gaps={diffs.Count} changed={diffs.Count(d => d.Kind != DifferenceKind.NoDifference)} first-choice-changed={diffs.Count(d => d.FirstCandidateChanged)}");
        Line("by-kind: " + string.Join(", ", run.Comparison.Summary.ByKind.OrderBy(k => k.Key.ToString(), StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}")));
        Line("by-severity: " + string.Join(", ", run.Comparison.Summary.SeverityCounts.OrderBy(k => k.Key.ToString(), StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}")));
        void Group(string title, Func<ShadowDifference, string> key)
        {
            Line($"-- {title}");
            foreach (var g in diffs.GroupBy(key).OrderBy(g => g.Key, StringComparer.Ordinal))
                Line($"{g.Key}: gaps={g.Count()} first-choice-changed={g.Count(d => d.FirstCandidateChanged)} ({Pct(g.Count(d => d.FirstCandidateChanged), g.Count())}) positions-moved={g.Sum(d => d.CandidatesWhosePositionChanged)}/{g.Sum(d => Math.Max(d.EligibleCurrent, d.EligibleAlternative))}");
        }
        Group("by axis / pattern", d => d.Gap.CaseName.Length > 0 && d.Gap.CaseName.Contains(':') ? d.Gap.CaseName : d.Gap.Pattern);
        Group("by kind", d => d.Kind.ToString());
        Group("by severity", d => d.Severity.ToString());
        Group("by goal", d => d.Gap.Goal);
        Group("by level", d => d.Gap.Level);
        Group("by equipment", d => d.Gap.Equipment);
        Line("-- first choices that changed");
        foreach (var d in diffs.Where(d => d.FirstCandidateChanged && d.Gap.Seed == 1).OrderBy(d => d.Gap.Key, StringComparer.Ordinal))
            Line($"{d.Gap.CaseName} {d.Gap.Level} {d.Gap.Equipment}: {d.Current} -> {d.Alternative} [{d.Kind}/{d.Criterion}]");
        return text.ToString();
    }

    /// <summary>How many catalog-level decisions rest on a NotEvaluated cell, and what the set sizes are: the price of unknown being neutral.</summary>
    private static string NotEvaluatedEffect()
    {
        var text = new StringBuilder();
        var source = new PriorityGapSource();
        int total = 0, provisional = 0, loneUnevaluated = 0;
        var sizes = new List<int>();
        foreach (var gap in Gaps)
        {
            var eligible = source.GetCandidates(gap).Where(f => f.DiscardedBy is null).Select(f => new PriorityCandidateFact(f.ExerciseId, 0, PriorityCandidateFixture.IsHighAptitude(f.ExerciseId))).ToArray();
            var d = PriorityCandidateSelector.Decide(PriorityCandidateFixture.Set, PriorityCandidateFixture.AxisOf(gap), eligible);
            if (d.SelectedId is null) continue;
            total++;
            sizes.Add(d.EquivalenceSet.Count);
            if (d.Provisional) provisional++;
            if (d.Decisive == DecisiveCriterion.UnevaluatedData) loneUnevaluated++;
        }
        text.Append(CultureInfo.InvariantCulture, $"decisions={total} provisional={provisional} ({Pct(provisional, total)}) decided-by-unevaluated-data={loneUnevaluated}\n");
        text.Append(CultureInfo.InvariantCulture, $"equivalence-set-size: mean={(sizes.Count == 0 ? 0 : sizes.Average()):0.00} median={(sizes.Count == 0 ? 0 : sizes.OrderBy(x => x).ElementAt(sizes.Count / 2))} max={(sizes.Count == 0 ? 0 : sizes.Max())} single={sizes.Count(x => x == 1)} ({Pct(sizes.Count(x => x == 1), sizes.Count)})\n");
        var cells = PriorityCandidateFixture.Set.Hypertrophy;
        text.Append($"hypertrophy-cells={cells.Count} " + string.Join(" ", cells.GroupBy(c => c.Tier).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}")) + "\n");
        text.Append($"hypertrophy-basis: " + string.Join(" ", cells.GroupBy(c => c.Basis).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}")) + "\n");
        var lifts = PriorityCandidateFixture.Set.Lifts;
        text.Append($"lift-cells={lifts.Count} " + string.Join(" ", lifts.GroupBy(c => c.Role).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}")) + "\n");
        return text.ToString();
    }

    private static string Scenarios(OfflineShadowReport report)
    {
        var text = new StringBuilder();
        foreach (var s in report.Scenarios)
            text.Append(CultureInfo.InvariantCulture, $"{s.Name} only-current={s.ExercisesOnlyInCurrent} only-candidate={s.ExercisesOnlyInAlternative}\n");
        return text.ToString();
    }
}
