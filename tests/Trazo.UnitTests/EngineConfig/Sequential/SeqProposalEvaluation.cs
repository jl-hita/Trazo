using System.Globalization;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.Sequential;

/// <summary>
/// F12.4 integrated evaluation, in isolation: the strict F5.7 walk on the current catalog (A), on a copy of the catalog with only the changes the F12.3 rule proposes (B), and on a copy
/// with the whole proposal of 2026-12-20 (C, shown only to size what the foundation threshold and the plausible ranges hold back). Same scenarios, seeds and histories. It is a
/// simulation of the selector on synthetic scenarios, not a physiological result; it changes no catalog, set or configuration.
/// </summary>
internal static class ProposalEvaluation
{
    public sealed record World(string Name, IReadOnlyList<ExerciseCatalogItem> Catalog, IReadOnlyCollection<TrainingExerciseCandidate> Candidates, IReadOnlyDictionary<string, StimulusDescriptor> Descriptors, PriorityCandidateSet Set);

    public static World Build(string name, IReadOnlyDictionary<(string, string), decimal> changes, bool role = false)
    {
        var items = RealCatalog.Items().Select(HypotheticalAlternatives.Clone).ToList();
        foreach (var i in items) foreach (var g in i.MuscleContributions.Keys.ToList()) if (changes.TryGetValue((i.Id, g), out var v)) i.MuscleContributions[g] = v;
        var patternOf = items.ToDictionary(i => i.Id, i => i.MovementPattern, StringComparer.Ordinal);
        // role = false is the reading the engine had before F12.6 (a contribution of exactly 1.0); role = true reads the catalog's primary list.
        var primary = items.ToDictionary(i => i.Id, i => role
            ? PrimaryMuscleRole.Groups(i.MuscleContributions, i.PrimaryMuscles)
            : (IReadOnlyList<string>)i.MuscleContributions.Where(c => c.Value == 1m).Select(c => c.Key).OrderBy(g => g, StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        var set = new PriorityCandidateSet(PriorityCandidateData.HypertrophyCells(primary).ToList(), PriorityCandidateData.LiftCells(patternOf));
        return new World(name, items, ExerciseCandidateMapper.MapCatalogFacts(items).Candidates, items.ToDictionary(i => i.Id, StimulusDescriptor.Of, StringComparer.Ordinal), set);
    }

    public static string Report(EvidenceRegistryData reg, ProposalSet proposals, string startSha)
    {
        var rule = proposals.Proposals.Where(p => p.Decision == "ProposeChange").ToDictionary(p => (p.ExerciseId, p.Group), p => p.ProposedValue!.Value);
        var reference = proposals.Proposals.Where(p => p.LegacyValue is not null && p.ReferenceValue is not null && p.ReferenceValue != p.LegacyValue).ToDictionary(p => (p.ExerciseId, p.Group), p => p.ReferenceValue!.Value);
        var none = new Dictionary<(string, string), decimal>();
        var worlds = new[] { Build("A current catalog", none), Build("A2 A + role semantics", none, true), Build("B rule F12.3", rule), Build("B2 B + role semantics", rule, true), Build("C proposal 2026-12-20 whole", reference), Build("C2 C + role semantics", reference, true) };
        var scenarios = SeqRunner.Battery().Where(s => s.Profile.Goal == TrainingGoal.Hypertrophy).ToList();
        var walks = worlds.ToDictionary(w => w.Name, w => scenarios.Select(s => SeqStudyRunner.Walk(s, StudyPolicy.Strict, w.Set, w.Candidates, w.Descriptors)).ToList());
        var sb = new StringBuilder();
        sb.AppendLine("F12.4 INTEGRATED EVALUATION (isolated simulation; strict F5.7 rule; synthetic scenarios; four blocks of the real generator; hypertrophy only)");
        sb.AppendLine($"start={startSha} scenarios={scenarios.Count}");
        sb.AppendLine("A = current catalog read as before F12.6 (primary = exactly 1.0). A2 = the same catalog with the role semantics of F12.6 (must equal A: it is the semantics-only attribution). B = A with only the changes the F12.3 rule proposes. C = A with every difference of the 2026-12-20 proposal (B2 and C2 repeat B and C with the role semantics, so the effect of the coefficients is separated from the effect of the semantics; sizes what the foundation threshold and the plausible ranges hold back). Nothing is applied to any catalog, set or configuration.");
        sb.AppendLine("Under the 1.0 reading a value below 1.0 removes the exercise from the candidates of that muscle's holes (B, C). Under the role semantics a principal relation stays a candidate whatever its decimal value (B2, C2).");
        sb.AppendLine($"changes: B={rule.Count} relations ({string.Join(", ", rule.OrderBy(k => k.Key).Select(k => $"{k.Key.Item1}/{k.Key.Item2}={k.Value.ToString("0.0", CultureInfo.InvariantCulture)}"))}); C={reference.Count} relations of which {reference.Count(k => proposals.Inputs.First(i => (i.ExerciseId, i.Group) == k.Key).LegacyValue == 1m && k.Value < 1m)} leave 1.0");
        sb.AppendLine();
        var baseWalks = walks[worlds[0].Name];
        foreach (var w in worlds)
        {
            var wk = walks[w.Name];
            var blocks = wk.SelectMany(x => x.Blocks).ToList();
            int differing = 0, total = 0;
            for (var s = 0; s < wk.Count; s++)
                for (var b = 0; b < wk[s].Blocks.Count; b++) { total++; if (!wk[s].Blocks[b].Block.Exercises.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(baseWalks[s].Blocks[b].Block.Exercises.OrderBy(x => x, StringComparer.Ordinal))) differing++; }
            var distinct = wk.Average(x => x.Blocks.SelectMany(b => b.Block.Exercises).Distinct().Count());
            var holes = blocks.SelectMany(b => b.Block.Holes).ToList();
            sb.AppendLine($"{w.Name,-30} blocks={blocks.Count} blocks-with-another-exercise-list-than-A={differing} ({(total == 0 ? 0 : 100.0 * differing / total).ToString("0.0", CultureInfo.InvariantCulture)} %) distinct-exercises-per-scenario={distinct.ToString("0.00", CultureInfo.InvariantCulture)} faults={blocks.Sum(b => b.Block.Faults)}");
        }
        sb.AppendLine();
        var touched = rule.Keys.Concat(reference.Keys).Select(k => k.Item2).Distinct().OrderBy(g => g, StringComparer.Ordinal).ToList();
        sb.AppendLine("Blocks that train each touched group with an exercise of contribution 0.7 or more in that world (so a change of degree inside the principal band is counted as still principal):");
        foreach (var g in touched)
        {
            var parts = worlds.Select(w =>
            {
                var contrib = w.Catalog.ToDictionary(i => i.Id, i => i.MuscleContributions.GetValueOrDefault(g), StringComparer.Ordinal);
                var blocks = walks[w.Name].SelectMany(x => x.Blocks).ToList();
                var n = blocks.Count(b => b.Block.Exercises.Any(e => contrib.GetValueOrDefault(e) >= 0.7m));
                return $"{w.Name.Split(' ')[0]}={(100.0 * n / blocks.Count).ToString("0.0", CultureInfo.InvariantCulture)} %";
            });
            sb.AppendLine($"  {g,-14} {string.Join("  ", parts)}");
        }
        sb.AppendLine();
        sb.AppendLine("Exercises selected most often in A and in B/C, only where the count differs (instances over all blocks):");
        var count = worlds.ToDictionary(w => w.Name, w => walks[w.Name].SelectMany(x => x.Blocks).SelectMany(b => b.Block.Exercises).GroupBy(e => e).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal));
        foreach (var w in worlds.Skip(1))
        {
            var a = count[worlds[0].Name];
            var delta = w.Name.Split(' ')[0] + ": " + string.Join(", ", count[w.Name].Keys.Concat(a.Keys).Distinct().Select(k => (k, d: count[w.Name].GetValueOrDefault(k) - a.GetValueOrDefault(k))).Where(x => x.d != 0).OrderByDescending(x => Math.Abs(x.d)).ThenBy(x => x.k, StringComparer.Ordinal).Take(10).Select(x => $"{x.k} {x.d:+#;-#}"));
            sb.AppendLine("  " + delta);
        }
        sb.AppendLine().AppendLine("Limits: a simulation of the selector on synthetic scenarios, not a physiological outcome; the candidate priority cells are derived from primary groups exactly as the current set is; the changes are attributed separately (B and C each against A). No coefficient, catalog, set or configuration was changed.");
        return sb.ToString().ReplaceLineEndings("\n");
    }
}

public sealed class ProposalEvaluationTests
{
    [Fact]
    public void TheIntegratedEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var reg = EvidenceRegistryData.Load(); var proposals = ProposalSet.Derive(reg);
        var first = ProposalEvaluation.Report(reg, proposals, "e5db218f");
        Assert.Equal(first, ProposalEvaluation.Report(reg, proposals, "e5db218f"));
        var path = Path.Combine(ProposalSet.Folder(), "EVALUATION.txt");
        if (Environment.GetEnvironmentVariable("TRAZO_F123_WRITE") == "1") { File.WriteAllText(path, first); return; }
        Assert.True(File.Exists(path), "EVALUATION.txt is missing: run once with TRAZO_F123_WRITE=1");
        Assert.Equal(first, File.ReadAllText(path).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void TheSimulationNeverTouchesTheCatalogTheSetOrTheEngine()
    {
        var before = PriorityCandidateFixture.Set.Hash();
        var catalogBefore = RealCatalog.Items().First(i => i.Id == "seated-calf-raise").MuscleContributions["Calves"];
        var w = ProposalEvaluation.Build("t", new Dictionary<(string, string), decimal> { [("seated-calf-raise", "Calves")] = 0.7m });
        Assert.Equal(0.7m, w.Catalog.First(i => i.Id == "seated-calf-raise").MuscleContributions["Calves"]);
        Assert.Equal(catalogBefore, RealCatalog.Items().First(i => i.Id == "seated-calf-raise").MuscleContributions["Calves"]);
        Assert.Equal(before, PriorityCandidateFixture.Set.Hash());
        Assert.Null(w.Set.HypertrophyOf("seated-calf-raise", "Calves"));   // below 1.0 the exercise is no longer a candidate for the calf holes: the finding the report quantifies
    }
}
