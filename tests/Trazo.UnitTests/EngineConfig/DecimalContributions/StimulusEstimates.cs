using System.Globalization;
using System.Text;
using System.Text.Json;
using Trazo.Application.EngineConfig;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The relative hypertrophic stimulus estimates of edition 7 and the exercise priorities per muscle group, read from three things that already exist and nothing else: the decimal proposal of edition 7 (the
/// contribution, its plausible range, class, foundation and confidence), the candidate priority set of F5.7 (the intrinsic tier per exercise and group) and the catalog seed (names, primary muscles, muscle
/// functions). Nothing here is read by the engine and nothing changes a coefficient or a priority: the priority is copied from the candidate cells and the contribution from the proposal, and the two are never
/// combined into one number. A relation the priority model does not grade for that group has the tier NotGraded; a cell it could not justify has NotEvaluated.
/// </summary>
internal static class StimulusEstimates
{
    internal sealed record Estimate(string ExerciseId, string Name, string Group, int Percent, int IntervalLow, int IntervalHigh, string Class, string Foundation, string Confidence, string Support,
        string Priority, string PriorityBasis, string PriorityConfidence, string Role, string Family, string Status, string InferenceId, string[] References, string[] ReferencesAbstractOnly, string Note);

    internal static readonly string[] GroupOrder =
    [
        "Chest", "Lats", "UpperBack", "Deltoids", "Biceps", "Triceps", "Forearms", "Abdominals", "Obliques", "ErectorSpinae", "Glutes", "Quadriceps", "Hamstrings", "Adductors", "Abductors",
        "Calves", "TibialisAnterior", "HipFlexors", "Serratus", "RotatorCuff"
    ];

    internal static readonly IReadOnlyDictionary<string, string> GroupNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Chest"] = "Chest (pectoral)", ["Lats"] = "Lats (dorsal)", ["UpperBack"] = "Upper back (trapezius and rhomboids)", ["Deltoids"] = "Deltoids (shoulders)", ["Biceps"] = "Biceps (elbow flexors)",
        ["Triceps"] = "Triceps", ["Forearms"] = "Forearms", ["Abdominals"] = "Abdominals", ["Obliques"] = "Obliques", ["ErectorSpinae"] = "Erector spinae", ["Glutes"] = "Glutes", ["Quadriceps"] = "Quadriceps",
        ["Hamstrings"] = "Hamstrings", ["Adductors"] = "Adductors", ["Abductors"] = "Hip abductors", ["Calves"] = "Calves", ["TibialisAnterior"] = "Tibialis anterior", ["HipFlexors"] = "Hip flexors",
        ["Serratus"] = "Serratus anterior", ["RotatorCuff"] = "Rotator cuff"
    };

    internal sealed record SeedExercise(string Id, string Name, string[] Primary, bool Active, Dictionary<string, string> Functions, Dictionary<string, decimal> Contributions);

    private static List<SeedExercise> Seed()
    {
        var path = Path.Combine(EngineConfigTestSupport.SeedFolder(), "exercise-catalog.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var list = new List<SeedExercise>();
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            var functions = new Dictionary<string, string>(StringComparer.Ordinal);
            if (e.TryGetProperty("muscleFunctions", out var mf) && mf.ValueKind == JsonValueKind.Object) foreach (var p in mf.EnumerateObject()) functions[p.Name] = p.Value.GetString() ?? "";
            var contributions = e.GetProperty("muscleContributions").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetDecimal(), StringComparer.Ordinal);
            list.Add(new SeedExercise(e.GetProperty("id").GetString()!, e.GetProperty("nameEn").GetString()!, e.GetProperty("primaryMuscles").EnumerateArray().Select(x => x.GetString()!).ToArray(), e.GetProperty("isActive").GetBoolean(), functions, contributions));
        }
        return list;
    }

    internal static (EvidenceRegistryData Registry, List<Estimate> Estimates, List<SeedExercise> Catalog) Build()
    {
        var reg = EvidenceRegistryData.Load();
        var records = DecimalCoefficientProposal.Build(reg, ProposalSet.Derive(reg));
        var catalog = Seed();
        var names = catalog.ToDictionary(c => c.Id, c => c.Name, StringComparer.Ordinal);
        var primary = catalog.ToDictionary(c => c.Id, c => (IReadOnlyList<string>)c.Primary.ToList(), StringComparer.Ordinal);
        var cells = PriorityCandidateData.HypertrophyCells(primary).ToDictionary(c => (c.ExerciseId, c.Group));
        var infs = reg.Inferences.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var sources = reg.Sources.ToDictionary(s => s.Id, StringComparer.Ordinal);
        var result = new List<Estimate>();
        foreach (var r in records)
        {
            if (r.ProposedValue is not { } value || value <= 0m || !names.ContainsKey(r.ExerciseId)) continue;
            var inf = infs[$"INF-{r.ExerciseId}-{r.Group}"];
            cells.TryGetValue((r.ExerciseId, r.Group), out var cell);
            var tier = cell is null ? "NotGraded" : cell.Tier.ToString();
            var role = value >= 0.7m ? tier switch { "High" => "Priority", "Medium" or "Low" => "Alternative", _ => "Unclassified" } : "Complementary";
            var range = r.PlausibleRange ?? [value, value];
            var supported = ProposalRules.EligibleFoundations.Contains(r.Foundation);
            var notes = new List<string>();
            if (inf.Flags.Contains("reasonable-without-hypertrophy-evidence")) notes.Add("Participation inferred from EMG and biomechanics; no hypertrophy trial of this exercise.");
            else if (!supported && r.Status == nameof(RelationStatus.InheritedProvisional)) notes.Add("Inherited working value; the evidence does not demonstrate it.");
            if (r.Class == "Unknown") notes.Add("Class of participation undetermined.");
            if ((int)Math.Round(value * 100m) is var pct && (pct < (int)Math.Round(range[0] * 100m) || pct > (int)Math.Round(range[^1] * 100m))) notes.Add("The inherited value lies outside the plausible interval: pending evidence, kept provisionally.");
            if (r.ReferencesAbstractOnly.Count > 0) notes.Add("† abstract only.");
            result.Add(new Estimate(r.ExerciseId, names[r.ExerciseId], r.Group, (int)Math.Round(value * 100m), (int)Math.Round(range[0] * 100m), (int)Math.Round(range[^1] * 100m), r.Class, r.Foundation, r.Confidence,
                supported ? "Supported" : "Provisional", tier, cell?.Basis.ToString() ?? "-", cell?.Confidence.ToString() ?? "-", role, inf.Family ?? "-", r.Status, inf.Id,
                r.References.Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray(), r.ReferencesAbstractOnly.Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray(), string.Join(" ", notes)));
        }
        static int RoleRank(string r) => r switch { "Priority" => 0, "Alternative" => 1, "Complementary" => 2, _ => 3 };
        static int TierRank(string t) => t switch { "High" => 0, "Medium" => 1, "Low" => 2, "NotEvaluated" => 3, _ => 4 };
        var ordered = result.OrderBy(e => Array.IndexOf(GroupOrder, e.Group)).ThenBy(e => RoleRank(e.Role)).ThenBy(e => TierRank(e.Priority)).ThenByDescending(e => e.Percent)
            .ThenBy(e => e.Support == "Supported" ? 0 : 1).ThenBy(e => e.ExerciseId, StringComparer.Ordinal).ToList();
        return (reg, ordered, catalog);
    }

    internal static string ToJson(EvidenceRegistryData reg, List<Estimate> estimates) =>
        JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            kind = "relative hypertrophic stimulus estimates (research, nothing approved, not read by the engine)",
            registryVersion = reg.Manifest.RegistryVersion,
            registryInferencesHash = reg.Manifest.Files["inferences.json"],
            proposalEdition = 7,
            meaning = "percent = the proposed contribution of the relation x 100: the stimulus one set of the exercise gives the muscle, relative to one set of direct work for that muscle; it is not a growth percentage",
            estimates
        }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).ReplaceLineEndings("\n") + "\n";

    private static string Cite(EvidenceRegistryData reg, string id)
    {
        var s = reg.Sources.Single(x => x.Id == id);
        var first = (s.Authors ?? "").Split(';')[0].Trim().Split(' ')[0];
        return $"{first} {s.Year} [{id}]";
    }

    private static string Evidence(EvidenceRegistryData reg, Estimate e)
    {
        var all = e.References.Select(x => (Id: x, Abstract: false)).Concat(e.ReferencesAbstractOnly.Select(x => (Id: x, Abstract: true))).DistinctBy(x => x.Id).ToList();
        if (all.Count == 0) return "none located";
        var shown = all.Take(3).Select(x => Cite(reg, x.Id) + (x.Abstract ? "†" : ""));
        return string.Join("; ", shown) + (all.Count > 3 ? $"; +{all.Count - 3}" : "");
    }

    private static string Cell(string s) => s.Replace("|", "/");

    internal static string PrioritiesMarkdown(EvidenceRegistryData reg, List<Estimate> estimates, List<SeedExercise> catalog)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Hypertrophic exercise priorities and relative stimulus by muscle group");
        sb.AppendLine();
        sb.AppendLine("Status: **research output, nothing approved.** This document is generated from the decimal proposal of edition 7 (registry version " + reg.Manifest.RegistryVersion + "), the candidate priority set of F5.7 and the catalog seed. It is not read by the engine, it changes no coefficient and no priority, and it does not authorise the activation of any set. The method is defined in [HYPERTROPHIC-STIMULUS-METHODOLOGY.md](HYPERTROPHIC-STIMULUS-METHODOLOGY.md); the evaluation of its coherence is in [HYPERTROPHIC-STIMULUS-EVALUATION.md](HYPERTROPHIC-STIMULUS-EVALUATION.md); every row is in [proposal/STIMULUS-ESTIMATES-V1.json](proposal/STIMULUS-ESTIMATES-V1.json) with its inference id.");
        sb.AppendLine();
        sb.AppendLine("## How to read the tables");
        sb.AppendLine();
        sb.AppendLine("* **Relative stimulus** is the proposed contribution of the relation as a percentage: the stimulus that **one set** of the exercise gives the muscle, relative to one set of direct work for that muscle taken near failure through a useful range. It is not the percentage of growth a set produces, and two exercises with the same percentage do not give the same adaptation. The scale has eleven values (0 to 100 in steps of 10); the interval is the plausible range of the relation under the F12.3 rule, not a confidence interval.");
        sb.AppendLine("* **Priority** is the intrinsic hypertrophy tier of the candidate set of F5.7 for that exercise and that muscle: High, Medium, Low, or NotEvaluated when the set could not justify a grade. **NotGraded** means the priority model has no cell for the pair (it grades an exercise for its primary groups). The tier is copied, not computed here, and it is never derived from the percentage.");
        sb.AppendLine("* **Role** is a reading aid made from the two columns, not a score: *Priority* = percentage 70 or more and tier High; *Alternative* = percentage 70 or more and tier Medium or Low; *Complementary* = percentage below 70 (the muscle is trained as a secondary participant); *Unclassified* = percentage 70 or more and no justified tier. Within a role the rows are ordered by tier, then percentage, then by the support of the estimate and then by name: **the order inside a group of equal rows is not a scientific ranking** and the table does not claim a total order.");
        sb.AppendLine("* **Support**: *Supported* = the relation has a Solid or Reasonable foundation (a traceable link to a source graded Moderate or High); *Provisional* = the value is the inherited working value and the evidence does not demonstrate it. A provisional percentage is a working estimate with a wide interval, not a finding. Missing direct evidence does not lower a percentage.");
        sb.AppendLine("* **Confidence** is the confidence the proposal gives the relation (High, Medium, Low, Very low), set by its foundation. **†** marks a source read as abstract only.");
        sb.AppendLine();

        var byGroup = GroupOrder.ToDictionary(g => g, g => estimates.Where(e => e.Group == g).ToList(), StringComparer.Ordinal);
        sb.AppendLine("## Synthesis");
        sb.AppendLine();
        sb.AppendLine("| Muscle group | Priority | Alternative | Complementary | Unclassified | Supported | Exercises with the role Priority (first four) |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---|");
        foreach (var g in GroupOrder)
        {
            var l = byGroup[g];
            var pri = l.Where(e => e.Role == "Priority").Take(4).Select(e => $"{e.Name} ({e.Percent} %)");
            sb.AppendLine($"| {GroupNames[g]} | {l.Count(e => e.Role == "Priority")} | {l.Count(e => e.Role == "Alternative")} | {l.Count(e => e.Role == "Complementary")} | {l.Count(e => e.Role == "Unclassified")} | {l.Count(e => e.Support == "Supported")} of {l.Count} | {(l.Any(e => e.Role == "Priority") ? string.Join("; ", pri) : "none graded High")} |");
        }
        sb.AppendLine();
        var thin = GroupOrder.Where(g => byGroup[g].Count(e => e.Role == "Priority") < 2).ToList();
        sb.AppendLine("Groups with fewer than two exercises of the role Priority: " + string.Join(", ", thin.Select(g => $"{GroupNames[g]} ({byGroup[g].Count(e => e.Role == "Priority")})")) + ". That is a statement about what the priority model grades, not a claim that the catalog lacks exercises: the catalog gaps that the data support are listed at the end.");
        sb.AppendLine();

        foreach (var g in GroupOrder)
        {
            var l = byGroup[g];
            sb.AppendLine($"## {GroupNames[g]}");
            sb.AppendLine();
            sb.AppendLine($"{l.Count} relations with a contribution above zero; {l.Count(e => e.Support == "Supported")} supported, {l.Count(e => e.Support == "Provisional")} provisional. Tiers: High {l.Count(e => e.Priority == "High")}, Medium {l.Count(e => e.Priority == "Medium")}, Low {l.Count(e => e.Priority == "Low")}, NotEvaluated {l.Count(e => e.Priority == "NotEvaluated")}, NotGraded {l.Count(e => e.Priority == "NotGraded")}.");
            sb.AppendLine();
            sb.AppendLine("| Exercise | Role | Priority | Relative stimulus | Interval | Foundation | Confidence | Main evidence | Notes |");
            sb.AppendLine("|---|---|---|---:|---|---|---|---|---|");
            foreach (var e in l)
            {
                var twins = l.Where(o => o.ExerciseId != e.ExerciseId && o.Family == e.Family && o.Family != "-" && o.Priority == e.Priority && o.Percent == e.Percent).Select(o => o.ExerciseId).ToList();
                var notes = e.Note + (twins.Count > 0 ? (e.Note.Length > 0 ? " " : "") + $"Same family, tier and value as {twins.Count} other{(twins.Count == 1 ? "" : "s")}: redundant for selection." : "");
                sb.AppendLine($"| {Cell(e.Name)} (`{e.ExerciseId}`) | {e.Role} | {e.Priority} | {e.Percent} % | {e.IntervalLow}-{e.IntervalHigh} % | {e.Foundation} | {e.Confidence} | {Cell(Evidence(reg, e))} | {Cell(notes)} |");
            }
            sb.AppendLine();
            if (g == "Deltoids")
            {
                sb.AppendLine("### The three heads of the deltoid");
                sb.AppendLine();
                sb.AppendLine("The model has one group, Deltoids, and no coefficient per head: the percentages above are for the group. The catalog states, per exercise, which head it works *directly* or *partially* (`muscleFunctions`); that is information about the region, not a number. The lists below only regroup the rows above by that statement; a head has no estimate of its own and no priority of its own (NotEvaluated).");
                sb.AppendLine();
                foreach (var head in new[] { "AnteriorDeltoid", "LateralDeltoid", "PosteriorDeltoid" })
                {
                    var direct = catalog.Where(c => c.Active && c.Functions.GetValueOrDefault(head) == "Direct").Select(c => c.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
                    var partial = catalog.Where(c => c.Active && c.Functions.GetValueOrDefault(head) == "Partial").Select(c => c.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
                    string Lst(List<string> ids) => ids.Count == 0 ? "none" : string.Join("; ", ids.Select(id => { var e = l.FirstOrDefault(x => x.ExerciseId == id); return e is null ? $"`{id}`" : $"`{id}` ({e.Percent} % of the group, {e.Priority})"; }));
                    sb.AppendLine($"* **{head.Replace("Deltoid", " deltoid")}**: directly: {Lst(direct)}. Partially: {Lst(partial)}.");
                }
                sb.AppendLine();
            }
        }

        sb.AppendLine("## Catalog gaps the data support");
        sb.AppendLine();
        var gaps = new List<string>();
        foreach (var g in GroupOrder)
        {
            var l = byGroup[g];
            var primaryCount = catalog.Count(c => c.Active && c.Primary.Contains(g));
            if (primaryCount <= 2) gaps.Add($"* {GroupNames[g]}: {primaryCount} active exercise{(primaryCount == 1 ? "" : "s")} list it as primary; {l.Count(e => e.Role == "Priority")} of them graded High with a percentage of 70 or more. With so few, the table cannot say which is better; that is a coverage limit of the catalog and of the evidence, not a ranking.");
            else if (!l.Any(e => e.Role == "Priority")) gaps.Add($"* {GroupNames[g]}: no exercise is graded High with a percentage of 70 or more; the priority model grades the exercises of this group Medium, Low or NotEvaluated, so the table offers alternatives only.");
        }
        sb.AppendLine(gaps.Count == 0 ? "None." : string.Join("\n", gaps));
        sb.AppendLine();
        var missing = catalog.Where(c => c.Active).SelectMany(c => c.Primary.Where(g => !estimates.Any(e => e.ExerciseId == c.Id && e.Group == g)).Select(g => (c, g))).OrderBy(x => x.c.Id, StringComparer.Ordinal).ToList();
        if (missing.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("### Active exercises that list a group as primary and have no estimate");
            sb.AppendLine();
            foreach (var (c, g) in missing)
                sb.AppendLine(c.Contributions.GetValueOrDefault(g) == 0m
                    ? $"* `{c.Id}` / {GroupNames[g]}: the catalogue assigns no contribution (0 means none assigned, not demonstrated absence); no estimate is made."
                    : $"* `{c.Id}` / {GroupNames[g]}: the catalogue assigns {c.Contributions[g].ToString("0.0", CultureInfo.InvariantCulture)} but the exercise has no record in the evidence registry (added to the catalogue after it); the relation is NotEvaluated and no estimate is made.");
        }
        sb.AppendLine();
        sb.AppendLine("No exercise has been added to the table to complete a group, and no priority was raised for popularity or variety.");
        return sb.ToString().ReplaceLineEndings("\n");
    }
}
