using System.Globalization;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.Sequential;

/// <summary>F5.11: the same sequential walks (real generator, four blocks, same scenarios, seeds, histories and constraints) under the catalog classification before and after the curation, to say what changes and what does not.</summary>
internal static class CurationVariants
{
    /// <summary>The cells as they were before F5.11 (the two curls of the biceps).</summary>
    public static readonly (string Id, string Group, HypertrophyTier Tier, EvidenceBasis Basis, CellConfidence Confidence, string Key)[] Originals =
    [
        ("preacher-curl", "Biceps", HypertrophyTier.Medium, EvidenceBasis.ReasonableInference, CellConfidence.Low, "ISOLATION"),
        ("incline-db-curl", "Biceps", HypertrophyTier.High, EvidenceBasis.IndirectEvidence, CellConfidence.Low, "STRETCH-LOADABLE"),
    ];

    /// <summary>F5.11 as first delivered, kept as history: both curls High with the trial as direct evidence (superseded by D-34).</summary>
    public static readonly (string Id, string Group, HypertrophyTier Tier, EvidenceBasis Basis, CellConfidence Confidence, string Key)[] FirstDelivery =
    [
        ("preacher-curl", "Biceps", HypertrophyTier.High, EvidenceBasis.DirectEvidence, CellConfidence.Low, "REGION-BICEPS"),
        ("incline-db-curl", "Biceps", HypertrophyTier.High, EvidenceBasis.DirectEvidence, CellConfidence.Low, "REGION-BICEPS"),
    ];

    /// <summary>The proposal that was evaluated and NOT applied: the dumbbell lateral raise ranked with the cable one (one equivalence trial, Larsen 2025).</summary>
    public static readonly (string Id, string Group, HypertrophyTier Tier, EvidenceBasis Basis, CellConfidence Confidence, string Key)[] RejectedProposal =
    [
        ("lateral-raise", "Deltoids", HypertrophyTier.High, EvidenceBasis.DirectEvidence, CellConfidence.Low, "LATERAL-EQUIV"),
    ];

    private static PriorityCandidateSet Replace(PriorityCandidateSet set, (string Id, string Group, HypertrophyTier Tier, EvidenceBasis Basis, CellConfidence Confidence, string Key)[] cells) =>
        new(set.Hypertrophy.Select(c => cells.FirstOrDefault(o => o.Id == c.ExerciseId && o.Group == c.Group) is { Id: not null } o ? new HypertrophyCell(o.Id, o.Group, o.Tier, o.Basis, o.Confidence, o.Key) : c).ToList(), set.Lifts);

    public static IReadOnlyList<(string Name, PriorityCandidateSet Set)> All(PriorityCandidateSet curated) =>
    [
        ("original", Replace(curated, Originals)),
        ("curated", curated),
        ("first-delivery-both-high", Replace(curated, FirstDelivery)),
        ("curated+rejected-deltoid-proposal", Replace(curated, RejectedProposal)),
    ];
}

internal static class SeqCurationReport
{
    private static string P(int a, int b) => b == 0 ? "n/a" : (100.0 * a / b).ToString("0.0", CultureInfo.InvariantCulture) + " %";

    internal static string Direct(IReadOnlyList<StudyWalk> walks, IReadOnlyDictionary<string, StimulusDescriptor> d, string portion)
    {
        var blocks = walks.SelectMany(w => w.Blocks).ToList();
        return P(blocks.Count(b => b.Block.Exercises.Any(id => d.TryGetValue(id, out var x) && x.Functions.TryGetValue(portion, out var f) && f == "Direct")), blocks.Count);
    }

    public static string Build(IReadOnlyList<SeqScenario> scenarios, PriorityCandidateSet curated, IReadOnlyCollection<TrainingExerciseCandidate> candidates, IReadOnlyDictionary<string, StimulusDescriptor> d, string startSha)
    {
        var byId = candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var variants = CurationVariants.All(curated);
        var walks = variants.ToDictionary(v => v.Name, v => scenarios.Select(s => SeqStudyRunner.Walk(s, StudyPolicy.Strict, v.Set, candidates, d)).ToList());
        var sb = new StringBuilder();
        sb.AppendLine("F5.11 CATALOG CURATION - sequential evaluation (same scenarios, seeds, histories and constraints; the strict F5.7 rule; four blocks of the real generator)");
        sb.AppendLine($"start={startSha} scenarios={scenarios.Count} candidate-set={curated.Hash()}");
        sb.AppendLine("Variants: original = classification before F5.11; curated = what F5.11 applies after D-34 (incline curl High, preacher curl Medium, out of prudence); first-delivery-both-high = F5.11 as first delivered (both curls High), kept as history; curated+rejected-deltoid-proposal = the same plus the dumbbell lateral raise ranked with the cable one, evaluated and NOT applied. Both biceps cells are provisional and low confidence; the curated tiers equal the original tiers (the cells differ in basis and rationale only).");
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        {
            sb.AppendLine().AppendLine($"== {goal}");
            foreach (var v in variants)
            {
                var ws = walks[v.Name].Where(w => w.Scenario.Profile.Goal == goal).ToList();
                var r = SeqStudyReport.Measure(ws, d, byId);
                var single = ws.SelectMany(w => w.Blocks.Skip(1).SelectMany(b => b.Notes.Values)).Count(n => !n.Principal && n.SetSize == 1);
                var all = ws.SelectMany(w => w.Blocks.Skip(1).SelectMany(b => b.Notes.Values)).Count(n => !n.Principal);
                sb.AppendLine($"{v.Name,-34} walks={r.Walks} accessory-holes={r.Holes} exact-repeat={P(r.Repeats, r.Holes)} single-member-best-tier={P(single, all)} distinct={r.Distinct / (double)r.Walks:0.00} families={r.Families / (double)r.Walks:0.00} groups={r.Groups / (double)r.Walks:0.00} stated-functions={r.Functions / (double)r.Walks:0.00}"
                    .Replace(',', '.'));
                if (goal == TrainingGoal.Hypertrophy)
                    sb.AppendLine($"{"",-34} direct portion coverage per block: anterior={Direct(ws, d, "AnteriorDeltoid")} lateral={Direct(ws, d, "LateralDeltoid")} posterior={Direct(ws, d, "PosteriorDeltoid")}");
                var used = ws.SelectMany(w => w.Blocks.SelectMany(b => b.Block.Holes.Where(h => h.Kind != GapKind.Main).Select(h => h.Selected!))).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
                sb.AppendLine($"{"",-34} accessory uses: " + string.Join(" ", new[] { "incline-db-curl", "preacher-curl", "lateral-raise", "cable-lateral-raise", "seated-dumbbell-lateral-raise" }.Select(x => $"{x}={used.GetValueOrDefault(x)}")));
            }
        }
        sb.AppendLine().AppendLine("== What changes against the original (same scenario, same block): blocks whose exercise set differs, by goal and family of scenario");
        foreach (var name in new[] { "curated", "first-delivery-both-high", "curated+rejected-deltoid-proposal" })
            foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            {
                int blocks = 0, differ = 0, walksDiffer = 0, walksTotal = 0;
                for (var i = 0; i < scenarios.Count; i++)
                {
                    if (scenarios[i].Profile.Goal != goal) continue;
                    walksTotal++; var any = false;
                    var a = walks["original"][i].Blocks; var b = walks[name][i].Blocks;
                    for (var k = 0; k < Math.Min(a.Count, b.Count); k++) { blocks++; if (!a[k].Block.Set.SetEquals(b[k].Block.Set)) { differ++; any = true; } }
                    if (any) walksDiffer++;
                }
                sb.AppendLine($"{name,-34} {goal,-12} blocks differing={differ}/{blocks} ({P(differ, blocks)}); walks with a difference={walksDiffer}/{walksTotal}");
            }
        sb.AppendLine().AppendLine("== Sensitivity: exact accessory repetition by family of scenario (hypertrophy)");
        foreach (var fam in scenarios.Where(s => s.Profile.Goal == TrainingGoal.Hypertrophy).Select(s => s.Family).Distinct().OrderBy(x => x, StringComparer.Ordinal))
        {
            var cells = variants.Select(v => { var ws = walks[v.Name].Where(w => w.Scenario.Profile.Goal == TrainingGoal.Hypertrophy && w.Scenario.Family == fam).ToList(); var r = SeqStudyReport.Measure(ws, d, byId); return $"{v.Name}={P(r.Repeats, r.Holes)}"; });
            sb.AppendLine($"{fam,-28} {string.Join("  ", cells)}");
        }
        sb.AppendLine().AppendLine("== Sensitivity: by seed (hypertrophy, exact repetition)");
        foreach (var seed in scenarios.Where(s => s.Profile.Goal == TrainingGoal.Hypertrophy).Select(s => s.Seed).Distinct().OrderBy(x => x))
        {
            var cells = variants.Select(v => { var ws = walks[v.Name].Where(w => w.Scenario.Profile.Goal == TrainingGoal.Hypertrophy && w.Scenario.Seed == seed).ToList(); var r = SeqStudyReport.Measure(ws, d, byId); return $"{v.Name}={P(r.Repeats, r.Holes)}"; });
            sb.AppendLine($"seed {seed}: {string.Join("  ", cells)}");
        }
        sb.AppendLine().AppendLine("Limits: synthetic profiles; one-trial evidence behind every change; the study measures the effect of the classification on the real generator, not whether anyone gains more muscle.");
        return sb.ToString();
    }
}

public sealed class CurationTests
{
    private static readonly Lazy<string> Report = new(() => SeqCurationReport.Build(SeqRunner.Battery(), PriorityCandidateFixture.Set, SeqShared.Candidates, SeqShared.Descriptors, Environment.GetEnvironmentVariable("TRAZO_F511_START_SHA") ?? "unrecorded"));

    [Fact]
    public void TheCurationReportIsDeterministicAndWrittenWhenAFolderIsGiven()
    {
        var text = Report.Value;
        var dir = Environment.GetEnvironmentVariable("TRAZO_F511_REPORT_DIR");
        if (!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "evaluacion-curacion.txt"), text); File.WriteAllText(Path.Combine(dir, "evaluacion-curacion.sha256"), SeqReport.Sha(text)); }
        Assert.Contains("== Hypertrophy", text);
    }

    [Fact]
    public void TheInclineCurlStaysHighAndThePreacherCurlIsMediumOutOfPrudenceWithTheLimitsOfTheTrialWrittenInTheCells()
    {
        var set = PriorityCandidateFixture.Set;
        var incline = set.HypertrophyOf("incline-db-curl", "Biceps")!; var preacher = set.HypertrophyOf("preacher-curl", "Biceps")!;
        Assert.Equal(HypertrophyTier.High, incline.Tier); Assert.Equal(EvidenceBasis.IndirectEvidence, incline.Basis); Assert.Equal(CellConfidence.Low, incline.Confidence);
        Assert.Equal(HypertrophyTier.Medium, preacher.Tier); Assert.Equal(EvidenceBasis.ProgrammingHeuristic, preacher.Basis); Assert.Equal(CellConfidence.Low, preacher.Confidence);
        Assert.Equal("REGION-BICEPS", incline.RationaleKey); Assert.Equal("REGION-BICEPS", preacher.RationaleKey);
        Assert.DoesNotContain("REGION-BICEPS", PriorityCandidateData.CitedKeys);   // no cell claims the trial as direct evidence of its tier
        var text = PriorityCandidateData.Rationales["REGION-BICEPS"];
        foreach (var limit in new[] { "abstract only", "young women", "does not show that either is better", "prudence", "not a finding that it is inferior", "0.08 cm", "0.10 cm", "provisionally" }) Assert.Contains(limit, text);
        Assert.DoesNotContain("2026", text);   // the secondhand MRI report is not evidence
        // everything else is as before: only the two cells above differ from the original classification, and the tiers are the original tiers
        var original = CurationVariants.All(set).First(v => v.Name == "original").Set;
        var changed = set.Hypertrophy.Where(c => original.HypertrophyOf(c.ExerciseId, c.Group) != c).Select(c => c.ExerciseId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(["incline-db-curl", "preacher-curl"], changed);
        Assert.All(set.Hypertrophy.Where(c => c.Group == "Biceps"), c => Assert.Equal(original.HypertrophyOf(c.ExerciseId, c.Group)!.Tier, c.Tier));
        Assert.Equal(original.Lifts, set.Lifts);
        Assert.Equal(HypertrophyTier.Medium, set.HypertrophyOf("lateral-raise", "Deltoids")!.Tier);
        Assert.Equal(HypertrophyTier.Medium, set.HypertrophyOf("cable-lateral-raise", "Deltoids")!.Tier); // D-43: equalised with the dumbbell lateral raise
        Assert.Empty(PriorityCandidateValidator.Validate(set, PriorityCandidateFixture.PrimaryPairs.ToList(), PriorityCandidateFixture.Catalog.Select(i => i.Id).ToList(), PriorityCandidateFixture.PatternOf));
    }

    [Fact]
    public void TheCurationKeepsTheMuscleCoverageAndTheStrengthWalksAndTheRejectedProposalCostsPosteriorDeltoidCoverage()
    {
        var text = Report.Value;
        var hyp = text[text.IndexOf("== Hypertrophy", StringComparison.Ordinal)..text.IndexOf("== Strength", StringComparison.Ordinal)];
        string Coverage(string variant, string portion) { var at = hyp.IndexOf(variant + " ", StringComparison.Ordinal); var line = hyp[hyp.IndexOf("direct portion coverage", at, StringComparison.Ordinal)..]; line = line[..line.IndexOf('\n')]; var from = line.IndexOf(portion + "=", StringComparison.Ordinal) + portion.Length + 1; return line[from..line.IndexOf(" %", from, StringComparison.Ordinal)]; }
        foreach (var portion in new[] { "anterior", "lateral", "posterior" }) Assert.Equal(Coverage("original", portion), Coverage("curated", portion));
        Assert.True(double.Parse(Coverage("curated+rejected-deltoid-proposal", "posterior"), System.Globalization.CultureInfo.InvariantCulture) < double.Parse(Coverage("curated", "posterior"), System.Globalization.CultureInfo.InvariantCulture));
        Assert.Contains("curated                            Strength     blocks differing=0/276", text);
        Assert.Contains("curated                            Hypertrophy  blocks differing=0/260", text);   // the tiers are the original tiers: nothing moves
        Assert.Contains("first-delivery-both-high           Strength     blocks differing=0/276", text);
    }

    [Fact]
    public void NothingInTheProductKnowsTheCurationEvaluation()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, "src"))) root = Path.GetDirectoryName(root);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root!, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
            foreach (var name in new[] { "CurationVariants", "SeqCurationReport", "CatalogGapMap" }) Assert.DoesNotContain(name, File.ReadAllText(file));
    }
}
