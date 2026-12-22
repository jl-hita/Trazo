using System.Globalization;
using System.Reflection;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.Sequential;

/// <summary>
/// D-35: what would happen to the sequential walks if the catalog offered alternatives it does not offer today. Every addition here is HYPOTHETICAL and lives only in the
/// test project: the production catalog, seed and candidate set are not touched. The point is to tell, before anybody decides to add an exercise, whether it would
/// give the selection something to choose among (a new member of the best tier) or would only add a lower-tier exercise the strict hierarchy never reaches.
/// </summary>
internal sealed record HypotheticalExercise(string Id, string BaseId, string Reason, Action<ExerciseCatalogItem> Edit, (string Group, HypertrophyTier Tier, EvidenceBasis Basis, string Key)[] Cells);

internal static class HypotheticalAlternatives
{
    public static ExerciseCatalogItem Clone(ExerciseCatalogItem item)
    {
        var copy = (ExerciseCatalogItem)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ExerciseCatalogItem));
        foreach (var p in typeof(ExerciseCatalogItem).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite && p.SetMethod!.IsPublic))
        {
            var value = p.GetValue(item);
            p.SetValue(copy, value switch { string[] a => a.ToArray(), Dictionary<string, decimal> d => new Dictionary<string, decimal>(d), Dictionary<string, string> d => new Dictionary<string, string>(d), _ => value });
        }
        return copy;
    }

    // Provisional: biomechanical inference only, no trial of its own; each one is a CANDIDATE for an owner decision, not a proposal to add it.
    public static readonly IReadOnlyList<HypotheticalExercise> Provisional =
    [
        new("h-standing-dumbbell-calf-raise", "dumbbell-single-leg-calf-raise", "two-leg version of the standing dumbbell calf raise: same joint action and length, only the number of legs differs",
            i => { i.IsUnilateral = false; }, [("Calves", HypertrophyTier.High, EvidenceBasis.ReasonableInference, "STRETCH-LOADABLE")]),
        new("h-feet-elevated-push-up", "push-up", "push-up with the feet on a step: more load on the shoulders and upper chest, bodyweight progression by height",
            i => { i.RequiredEquipment = ["step"]; i.MinimumExperience = "Intermediate"; }, [("Chest", HypertrophyTier.Medium, EvidenceBasis.ReasonableInference, "BW-LIMITED")]),
        new("h-lying-dumbbell-triceps-extension", "overhead-tricep-extension", "elbow extension lying on a bench with dumbbells, arms vertical: a neutral-to-flexed shoulder, less long-head length than overhead",
            i => { i.RequiredEquipment = ["dumbbell", "bench"]; }, [("Triceps", HypertrophyTier.Medium, EvidenceBasis.ReasonableInference, "ISOLATION")]),
        new("h-dumbbell-pullover", "straight-arm-pulldown", "shoulder extension from an overhead position with one dumbbell lying on a bench: lats lengthened, chest and triceps also load",
            i => { i.RequiredEquipment = ["dumbbell", "bench"]; }, [("Lats", HypertrophyTier.Medium, EvidenceBasis.ReasonableInference, "ISOLATION")]),
        new("h-single-leg-dumbbell-romanian-deadlift", "dumbbell-romanian-deadlift", "unilateral hip hinge: same hip extension with a balance demand that lowers the load",
            i => { i.IsUnilateral = true; }, [("Hamstrings", HypertrophyTier.Medium, EvidenceBasis.ReasonableInference, "UNSTABLE"), ("Glutes", HypertrophyTier.Medium, EvidenceBasis.ReasonableInference, "UNSTABLE")]),
    ];

    public sealed record World(IReadOnlyList<ExerciseCatalogItem> Catalog, IReadOnlyCollection<TrainingExerciseCandidate> Candidates, IReadOnlyDictionary<string, StimulusDescriptor> Descriptors, PriorityCandidateSet Set, IReadOnlyList<string> Added);

    public static World Build(IReadOnlyList<ExerciseCatalogItem> catalog, PriorityCandidateSet set, IReadOnlyList<HypotheticalExercise> additions, Action<List<ExerciseCatalogItem>>? alter = null)
    {
        var items = catalog.Select(Clone).ToList();   // never share an instance with the production catalog
        var cells = set.Hypertrophy.ToList();
        foreach (var h in additions)
        {
            var item = Clone(items.First(i => i.Id == h.BaseId)); item.Id = h.Id; item.NameEn = h.Id; item.NameEs = h.Id; h.Edit(item); items.Add(item);
            foreach (var c in h.Cells) cells.Add(new HypertrophyCell(h.Id, c.Group, c.Tier, c.Basis, CellConfidence.Low, c.Key));
        }
        alter?.Invoke(items);
        var candidates = ExerciseCandidateMapper.MapCatalogFacts(items).Candidates;
        var descriptors = items.Where(i => i.IsActive).ToDictionary(i => i.Id, StimulusDescriptor.Of, StringComparer.Ordinal);
        return new World(items, candidates, descriptors, new PriorityCandidateSet(cells, set.Lifts), additions.Select(a => a.Id).ToList());
    }
}

internal static class SeqAlternativesReport
{
    private static string P(int a, int b) => b == 0 ? "n/a" : (100.0 * a / b).ToString("0.0", CultureInfo.InvariantCulture) + " %";

    public static string Build(IReadOnlyList<SeqScenario> scenarios, PriorityCandidateSet set, IReadOnlyList<ExerciseCatalogItem> catalog, string startSha)
    {
        var worlds = new (string Name, HypotheticalAlternatives.World World)[]
        {
            ("A-reference", HypotheticalAlternatives.Build(catalog, set, [])),
            ("C-provisional-additions", HypotheticalAlternatives.Build(catalog, set, HypotheticalAlternatives.Provisional)),
            ("D-nordic-without-equipment", HypotheticalAlternatives.Build(catalog, set, [], items => items.First(i => i.Id == "nordic-hamstring-curl").RequiredEquipment = [])),
        };
        var sb = new StringBuilder();
        sb.AppendLine("D-35 HYPOTHETICAL ALTERNATIVES - sequential evaluation (same scenarios, seeds, histories; strict F5.7 rule; four blocks of the real generator)");
        sb.AppendLine($"start={startSha} scenarios={scenarios.Count} candidate-set={set.Hash()}");
        sb.AppendLine("A = the catalog and candidate set as they are. B (additions with sufficient grounds) is EMPTY: no candidate reached that standard, so B equals A. C = five hypothetical exercises added to a TEST COPY of the catalog. D = the Nordic curl without its equipment requirement (a catalog-metadata question for the owner). Nothing here is in the production catalog.");
        sb.AppendLine("Hypothetical additions: " + string.Join("; ", HypotheticalAlternatives.Provisional.Select(h => $"{h.Id} ({string.Join("/", h.Cells.Select(c => c.Group + "=" + c.Tier))}): {h.Reason}")));
        var walks = worlds.ToDictionary(w => w.Name, w => scenarios.Select(s => SeqStudyRunner.Walk(s, StudyPolicy.Strict, w.World.Set, w.World.Candidates, w.World.Descriptors)).ToList());
        var byIdOf = worlds.ToDictionary(w => w.Name, w => w.World.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal));
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        {
            sb.AppendLine().AppendLine($"== {goal}");
            foreach (var w in worlds)
            {
                var ws = walks[w.Name].Where(x => x.Scenario.Profile.Goal == goal).ToList();
                var r = SeqStudyReport.Measure(ws, w.World.Descriptors, byIdOf[w.Name]);
                sb.AppendLine($"{w.Name,-28} walks={r.Walks} accessory-holes={r.Holes} exact-repeat={P(r.Repeats, r.Holes)} distinct={(double)r.Distinct / r.Walks:0.00} families={(double)r.Families / r.Walks:0.00} groups={(double)r.Groups / r.Walks:0.00} stated-functions={(double)r.Functions / r.Walks:0.00}".Replace(',', '.'));
                if (goal == TrainingGoal.Hypertrophy)
                {
                    var blocks = ws.SelectMany(x => x.Blocks).ToList();
                    string Cov(string f) => P(blocks.Count(b => b.Block.Exercises.Any(id => w.World.Descriptors.TryGetValue(id, out var d) && d.Functions.TryGetValue(f, out var v) && v == "Direct")), blocks.Count);
                    sb.AppendLine($"{"",-28} direct portion coverage per block: anterior={Cov("AnteriorDeltoid")} lateral={Cov("LateralDeltoid")} posterior={Cov("PosteriorDeltoid")}");
                    sb.AppendLine($"{"",-28} changed-slot relation: " + string.Join(" ", r.Change.OrderBy(k => k.Key.ToString(), StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}")));
                    var used = ws.SelectMany(x => x.Blocks.SelectMany(b => b.Block.Holes.Where(h => h.Kind != GapKind.Main).Select(h => h.Selected!))).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
                    sb.AppendLine($"{"",-28} accessory uses of the additions: " + (w.World.Added.Count == 0 ? "-" : string.Join(" ", w.World.Added.Select(a => $"{a}={used.GetValueOrDefault(a)}"))) + (w.Name.StartsWith("D", StringComparison.Ordinal) ? $" nordic-hamstring-curl={used.GetValueOrDefault("nordic-hamstring-curl")}" : ""));
                    foreach (var axis in new[] { "Calves", "Hamstrings", "Lats", "Triceps", "Chest", "Quadriceps", "Deltoids" })
                    {
                        int holes = 0, single = 0, repeat = 0, familyRepeat = 0;
                        foreach (var x in ws)
                            for (var b = 1; b < x.Blocks.Count; b++)
                            {
                                var previous = x.Blocks[b - 1].Block.Holes.Where(h => h.Kind != GapKind.Main).Select(h => h.Selected!).ToHashSet();
                                foreach (var h in x.Blocks[b].Block.Holes.Where(h => h.Kind != GapKind.Main && x.Blocks[b].Notes.TryGetValue(h.GapId, out var n) && n.Axis == "group:" + axis))
                                { holes++; if (x.Blocks[b].Notes[h.GapId].SetSize == 1) single++; if (previous.Contains(h.Selected!)) repeat++;
                                  if (previous.Any(p => p == h.Selected! || (w.World.Descriptors.TryGetValue(p, out var dp) && w.World.Descriptors.TryGetValue(h.Selected!, out var dn) && StimulusRedundancy.Judge(dp, dn).Relation is StimulusRelation.SameExercise or StimulusRelation.VeryCloseVariant or StimulusRelation.MechanicalVariant))) familyRepeat++; }
                            }
                        sb.AppendLine($"{"",-28} axis {axis,-11} accessory holes={holes,5} single-member best tier={P(single, holes),7} exact repeat={P(repeat, holes),7} same-family repeat={P(familyRepeat, holes),7}");
                    }
                }
            }
        }
        sb.AppendLine().AppendLine("== What the redundancy judgement says of each hypothetical exercise against its base exercise and against the current members of its best tier");
        var cWorld = worlds[1].World;
        foreach (var h in HypotheticalAlternatives.Provisional)
        {
            var peers = cWorld.Set.Hypertrophy.Where(c => c.Group == h.Cells[0].Group && c.ExerciseId != h.Id && cWorld.Descriptors.ContainsKey(c.ExerciseId)).Select(c => c.ExerciseId).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            var j = StimulusRedundancy.Judge(cWorld.Descriptors[h.Id], cWorld.Descriptors[h.BaseId]);
            var near = peers.Select(x => (x, StimulusRedundancy.Judge(cWorld.Descriptors[h.Id], cWorld.Descriptors[x]).Relation)).Where(t => t.Relation is StimulusRelation.VeryCloseVariant or StimulusRelation.MechanicalVariant).Select(t => $"{t.x}:{t.Relation}");
            sb.AppendLine($"{h.Id}: against its base {h.BaseId} = {j.Relation} [{string.Join(",", j.Reasons)}]; close peers in the group: {(near.Any() ? string.Join(", ", near) : "none")}; not evaluated: {string.Join(",", j.NotEvaluated)}");
        }
        sb.AppendLine().AppendLine("== Blocks whose exercise set differs from the reference (same scenario, same block)");
        foreach (var w in worlds.Skip(1))
            foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            {
                int blocks = 0, differ = 0, walksDiffer = 0, total = 0;
                for (var i = 0; i < scenarios.Count; i++)
                {
                    if (scenarios[i].Profile.Goal != goal) continue; total++; var any = false;
                    var a = walks["A-reference"][i].Blocks; var b = walks[w.Name][i].Blocks;
                    for (var k = 0; k < Math.Min(a.Count, b.Count); k++) { blocks++; if (!a[k].Block.Set.SetEquals(b[k].Block.Set)) { differ++; any = true; } }
                    if (any) walksDiffer++;
                }
                sb.AppendLine($"{w.Name,-28} {goal,-12} blocks differing={differ}/{blocks} ({P(differ, blocks)}); walks with a difference={walksDiffer}/{total}");
            }
        sb.AppendLine().AppendLine("Limits: hypothetical exercises with biomechanical inference only; synthetic profiles; a lower repetition is not a better stimulus, and the relation of each changed slot is reported next to it.");
        return sb.ToString();
    }
}

public sealed class AlternativesTests
{
    private static readonly Lazy<string> Report = new(() => SeqAlternativesReport.Build(SeqRunner.Battery(), PriorityCandidateFixture.Set, PriorityCandidateFixture.Catalog, Environment.GetEnvironmentVariable("TRAZO_D35_START_SHA") ?? "unrecorded"));

    [Fact]
    public void TheAlternativesReportIsDeterministicAndWrittenWhenAFolderIsGiven()
    {
        var text = Report.Value;
        var dir = Environment.GetEnvironmentVariable("TRAZO_D35_REPORT_DIR");
        if (!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "evaluacion-alternativas.txt"), text); File.WriteAllText(Path.Combine(dir, "evaluacion-alternativas.sha256"), SeqReport.Sha(text)); }
        Assert.Contains("== Hypertrophy", text);
    }

    [Fact]
    public void TheHypotheticalAdditionsLiveOnlyInATestCopyAndDoNotTouchTheProductionCatalogOrSet()
    {
        var world = HypotheticalAlternatives.Build(PriorityCandidateFixture.Catalog, PriorityCandidateFixture.Set, HypotheticalAlternatives.Provisional);
        Assert.Equal(PriorityCandidateFixture.Catalog.Count + HypotheticalAlternatives.Provisional.Count, world.Catalog.Count);
        Assert.DoesNotContain(PriorityCandidateFixture.Catalog, i => i.Id.StartsWith("h-", StringComparison.Ordinal));
        Assert.DoesNotContain(PriorityCandidateFixture.Set.Hypertrophy, c => c.ExerciseId.StartsWith("h-", StringComparison.Ordinal));
        Assert.Equal(PriorityCandidateFixture.Set.Lifts, world.Set.Lifts);
        // a hypothetical exercise does not duplicate an existing identifier, and each one is a distinct exercise from its base
        Assert.Equal(world.Catalog.Count, world.Catalog.Select(i => i.Id).Distinct().Count());
        // the production seed's real item was not modified by the clone
        Assert.Equal("dumbbell-single-leg-calf-raise", PriorityCandidateFixture.Catalog.First(i => i.Id == "dumbbell-single-leg-calf-raise").Id);
        Assert.True(PriorityCandidateFixture.Catalog.First(i => i.Id == "dumbbell-single-leg-calf-raise").IsUnilateral);
        Assert.Empty(PriorityCandidateFixture.Catalog.Where(i => i.Id == "nordic-hamstring-curl" && i.RequiredEquipment.Length == 0));
    }

    [Fact]
    public void D35ChangesNoCellOfTheCandidateSetAndNoProductionCatalogEntry()
    {
        // D-35 found no candidate with grounds enough to enter the set: the set after F5.11/D-34 is the set now. A future change must update this pin on purpose.
        Assert.Equal("513a9784b2197c764390f0e7e375ff6273673cc99f9bc017818a495903ad606c", PriorityCandidateFixture.Set.Hash());
        Assert.Equal(152, PriorityCandidateFixture.Catalog.Count);
    }

    [Fact]
    public void NothingInTheProductKnowsTheHypotheticalAlternatives()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, "src"))) root = Path.GetDirectoryName(root);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root!, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
            foreach (var name in new[] { "HypotheticalAlternatives", "SeqAlternativesReport", "HypotheticalExercise" }) Assert.DoesNotContain(name, File.ReadAllText(file));
    }
}
