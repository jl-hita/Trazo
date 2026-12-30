using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.Sequential;

/// <summary>F5.13: which pairs of active exercises the stimulus judgement calls very close variants, to find those that differ in body position or joint set-up.</summary>
public sealed class PositionSurveyTests
{
    [Fact]
    public void ThePairsCalledVeryCloseVariantsAreListed()
    {
        var items = RealCatalog.Items().OrderBy(i => i.Id, StringComparer.Ordinal).ToList();
        var d = items.ToDictionary(i => i.Id, StimulusDescriptor.Of);
        var sb = new StringBuilder();
        var counts = new Dictionary<StimulusRelation, int>();
        for (var i = 0; i < items.Count; i++)
            for (var j = i + 1; j < items.Count; j++)
            {
                var r = StimulusRedundancy.Judge(d[items[i].Id], d[items[j].Id]);
                counts[r.Relation] = counts.GetValueOrDefault(r.Relation) + 1;
                if (r.Relation == StimulusRelation.VeryCloseVariant)
                    sb.AppendLine($"{items[i].Id} ({items[i].NameEn}; {string.Join("+", items[i].RequiredEquipment)}) ~ {items[j].Id} ({items[j].NameEn}; {string.Join("+", items[j].RequiredEquipment)}) [{string.Join("+", d[items[i].Id].Primary)}]");
            }
        var groups = items.ToDictionary(i => i.Id, i => (IReadOnlyList<string>)i.MuscleContributions.Where(c => c.Value >= 1m).Select(c => c.Key).OrderBy(g => g, StringComparer.Ordinal).ToArray());
        var tier = PriorityCandidateData.HypertrophyCells(groups).GroupBy(c => c.ExerciseId).ToDictionary(g => g.Key, g => string.Join("/", g.Select(c => c.Group + "=" + c.Tier).OrderBy(x => x, StringComparer.Ordinal)));
        string[] position = ["seated", "lying", "standing", "incline", "decline", "overhead", "kneeling", "prone", "supported", "single", "flat", "reverse", "close", "wide", "hack", "front", "low", "high", "neutral", "bent", "stiff", "straight", "hammer", "preacher", "chest-supported", "one-arm", "unilateral"];
        HashSet<string> Tokens(string n) => position.Where(t => n.Contains(t, StringComparison.OrdinalIgnoreCase)).ToHashSet(StringComparer.Ordinal);
        sb.AppendLine().AppendLine("== very close pairs whose names differ in a position word");
        for (var i = 0; i < items.Count; i++)
            for (var j = i + 1; j < items.Count; j++)
            {
                if (StimulusRedundancy.Judge(d[items[i].Id], d[items[j].Id]).Relation != StimulusRelation.VeryCloseVariant) continue;
                var a = Tokens(items[i].NameEn); var b = Tokens(items[j].NameEn);
                if (a.SetEquals(b)) continue;
                var same = tier.GetValueOrDefault(items[i].Id) == tier.GetValueOrDefault(items[j].Id);
                sb.AppendLine($"{(same ? "SAME-TIER " : "TIER-DIFFERS")} {items[i].Id} [{tier.GetValueOrDefault(items[i].Id)}] ~ {items[j].Id} [{tier.GetValueOrDefault(items[j].Id)}]  words: {string.Join(",", a.Except(b).Concat(b.Except(a)))}");
            }
        sb.AppendLine().AppendLine(string.Join("; ", counts.OrderBy(c => c.Key).Select(c => $"{c.Key}={c.Value}")));
        var dir = Environment.GetEnvironmentVariable("TRAZO_F513_REPORT_DIR");
        if (!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "pares-variante-muy-cercana.txt"), sb.ToString()); }
    }

    // The only two body-position contrasts with a longitudinal trial in the catalog's own exercises. Test-only: nothing under src reads this.
    //   hip position of the leg curl: Maeo et al., Med Sci Sports Exerc 2021;53:825-837 (seated, hip flexed, vs prone, hip neutral).
    //   knee position of the calf raise: Kinoshita et al., Front Physiol 2023;14:1272106 (standing, knee extended, vs seated, knee flexed).
    private static readonly Dictionary<string, string> Position = new(StringComparer.Ordinal)
    {
        ["seated-leg-curl"] = "hip-flexed", ["leg-curl"] = "hip-neutral",
        ["seated-calf-raise"] = "knee-flexed", ["seated-dumbbell-calf-raise"] = "knee-flexed",
        ["machine-calf-raise"] = "knee-extended", ["smith-machine-calf-raise"] = "knee-extended", ["barbell-standing-calf-raise"] = "knee-extended",
        ["leg-press-calf-raise"] = "knee-extended", ["dumbbell-single-leg-calf-raise"] = "knee-extended", ["bodyweight-calf-raise"] = "knee-extended",
    };

    private static bool PositionDiffers(string a, string b) =>
        Position.TryGetValue(a, out var x) && Position.TryGetValue(b, out var y) && x != y
        && (a.Contains("calf", StringComparison.Ordinal) == b.Contains("calf", StringComparison.Ordinal));

    /// <summary>What a position tag would change in the descriptive judgement, and how often the walks of the F5.9 battery pass through such a pair. Descriptive only: no selection reads the tag.</summary>
    [Fact]
    public void TheDescriptiveEffectOfAPositionTagIsMeasured()
    {
        var first = Measure();
        Assert.Equal(first, Measure());
        Assert.Contains("pairs with a known, different position: 13; judged very close variants today: 1; would change label: 1", first);
        Assert.Contains("battery: 402 block-to-block steps; steps in which an exercise is replaced by one of a position-different pair: 207; of them judged very close today: 72", first);
        var dir = Environment.GetEnvironmentVariable("TRAZO_F513_REPORT_DIR");
        if (!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "efecto-etiqueta-posicion.txt"), first); File.WriteAllText(Path.Combine(dir, "efecto-etiqueta-posicion.sha256"), SeqReport.Sha(first)); }
    }

    private static string Measure()
    {
        var catalog = AuthorizedAdditions.Original();
        var items = RealCatalog.Items().ToDictionary(i => i.Id, StringComparer.Ordinal);
        var d = items.ToDictionary(i => i.Key, i => StimulusDescriptor.Of(i.Value), StringComparer.Ordinal);
        var ids = items.Keys.Order(StringComparer.Ordinal).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("F5.13 - effect of a test-only position tag (leg curl hip position, calf raise knee position) on the descriptive judgement");
        int pairs = 0, veryClose = 0, relabelled = 0;
        var relabelledPairs = new List<string>();
        var tagged = new List<string>();
        for (var i = 0; i < ids.Count; i++)
            for (var j = i + 1; j < ids.Count; j++)
            {
                if (!PositionDiffers(ids[i], ids[j])) continue;
                pairs++;
                var rel = StimulusRedundancy.Judge(d[ids[i]], d[ids[j]]).Relation;
                tagged.Add($"{ids[i]} ~ {ids[j]}: {rel}");
                if (rel == StimulusRelation.VeryCloseVariant) { veryClose++; relabelled++; relabelledPairs.Add($"{ids[i]} ~ {ids[j]}"); }
            }
        sb.AppendLine($"pairs with a known, different position: {pairs}; judged very close variants today: {veryClose}; would change label: {relabelled}");
        foreach (var t in tagged) sb.AppendLine("  " + t);

        // The walks: how many block-to-block changes of accessory pass between two exercises of a position-different pair.
        var original = AuthorizedAdditions.Build("O", false, true);
        int steps = 0, passes = 0, passesVeryClose = 0;
        foreach (var sc in SeqRunner.Battery())
        {
            IReadOnlyList<string>? previous = null;
            for (var n = 1; n <= 4; n++)
            {
                var profile = sc.EquipmentByBlock is { } byBlock ? sc.Profile with { AvailableEquipment = byBlock[Math.Min(n - 1, byBlock.Count - 1)] } : sc.Profile;
                var g = MesocycleGenerator.Generate(profile, sc.Seed, new MesocycleSlot(n, n, "accumulation", 1 + 4 * (n - 1), 4), original.Candidates, previous, rulesBeforeSpecificity: true);
                if (!g.Succeeded) { previous = null; continue; }
                var now = g.Sessions.SelectMany(x => PrescriptionJson.Read(x.PrescriptionJson).Select(e => e.ExerciseId)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
                if (previous is not null)
                {
                    steps++;
                    var left = previous.Except(now).ToList(); var came = now.Except(previous).ToList();
                    foreach (var a in left) foreach (var b in came)
                        if (PositionDiffers(a, b) && d.ContainsKey(a) && d.ContainsKey(b))
                        {
                            passes++;
                            if (StimulusRedundancy.Judge(d[a], d[b]).Relation == StimulusRelation.VeryCloseVariant) passesVeryClose++;
                        }
                }
                previous = now;
            }
        }
        sb.AppendLine($"battery: {steps} block-to-block steps; steps in which an exercise is replaced by one of a position-different pair: {passes}; of them judged very close today: {passesVeryClose}");
        return sb.ToString();
    }

    /// <summary>Why no attribute is added: the position of the two directly studied contrasts is already in the exercise's identity and in its candidate cell. These tests keep it so.</summary>
    [Fact]
    public void PositionIsAlreadyInTheIdentityAndInTheCellOfTheExercise()
    {
        var items = RealCatalog.Items().ToDictionary(i => i.Id, StringComparer.Ordinal);
        Assert.Equal("Lying Leg Curl", items["leg-curl"].NameEn);
        Assert.Equal("Curl de Piernas Tumbado", items["leg-curl"].NameEs);
        Assert.Equal("Seated Leg Curl", items["seated-leg-curl"].NameEn);
        foreach (var id in new[] { "seated-calf-raise", "seated-dumbbell-calf-raise" }) Assert.StartsWith("Seated", items[id].NameEn, StringComparison.Ordinal);
        var groups = items.ToDictionary(i => i.Key, i => (IReadOnlyList<string>)i.Value.MuscleContributions.Where(c => c.Value >= 1m).Select(c => c.Key).OrderBy(g => g, StringComparer.Ordinal).ToArray());
        var cells = PriorityCandidateData.HypertrophyCells(groups).ToDictionary(c => c.ExerciseId + "|" + c.Group, c => c.Tier);
        // (The enum lists High first, so a smaller value is a higher tier.) Seated (hip flexed) above lying; knee-extended raise above the knee-flexed one: the candidate rule already ranks the contrast the trials found.
        Assert.True(cells["seated-leg-curl|Hamstrings"] < cells["leg-curl|Hamstrings"]);
        Assert.True(cells["machine-calf-raise|Calves"] < cells["seated-calf-raise|Calves"]);
        Assert.True(cells["machine-calf-raise|Calves"] < cells["seated-dumbbell-calf-raise|Calves"]);
    }

    [Fact]
    public void NoProductFileReadsThePositionTable()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, "src"))) root = Path.GetDirectoryName(root);
        Assert.NotNull(root);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root!, "src"), "*.cs", SearchOption.AllDirectories))
            Assert.DoesNotContain("PositionDiffers", File.ReadAllText(file));
    }
}
