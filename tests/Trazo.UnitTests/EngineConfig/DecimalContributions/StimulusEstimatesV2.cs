using System.Globalization;
using System.Text;
using System.Text.Json;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// Version 2 of the relative stimulus estimates and of the classification of exercises by muscle group (seventh round, registry version 10, edition 8). It reads what version 1 read (the proposal, the F5.7
/// candidate cells, the catalogue) and changes how they are shown: the selection role is a function of the intrinsic priority tier ALONE (never of the percentage), inactive exercises are not tabulated, the
/// interval is labelled as a judgement range (the F12.3 band of the class, not a statistical interval), the kind of evidence is stated, and the contributions of zero are told apart: no contribution (reasoned),
/// not evaluated, marginal participation indicated by the registry but none assigned, exercise not evaluated, relation not included. Nothing here is read by the engine and nothing changes a value.
/// </summary>
internal static class StimulusEstimatesV2
{
    internal sealed record Estimate2(StimulusEstimates.Estimate Base, string SelectionRole, string EvidenceType, string IntervalKind, string[] RedundantWith);
    internal sealed record Zero(string ExerciseId, string Name, string Group, string Category, string Class, string Foundation, string InferenceId);

    internal static string RoleOfTier(string tier) => tier switch
    {
        "High" => "Priority", "Medium" => "Alternative", "Low" => "Lower priority", "NotEvaluated" => "Not evaluated", _ => "Not graded"
    };

    internal static readonly string[] ZeroCategories = ["NoContribution", "NotEvaluated", "MarginalIndicatedNoneAssigned", "ExerciseNotEvaluated"];

    internal sealed record Built(EvidenceRegistryData Registry, List<Estimate2> Estimates, List<Zero> Zeros, int PairsNotIncluded, List<string> NoCatalogueValue, List<string> Inactive, List<string> ExercisesNotInRegistry,
        List<StimulusEstimates.SeedExercise> Catalog);

    internal static Built Build()
    {
        var (reg, v1, catalog) = StimulusEstimates.Build();
        var records = DecimalCoefficientProposal.Build(reg, ProposalSet.Derive(reg)).ToDictionary(r => (r.ExerciseId, r.Group));
        var active = catalog.Where(c => c.Active).ToDictionary(c => c.Id, StringComparer.Ordinal);
        var inactive = catalog.Where(c => !c.Active).Select(c => c.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var kept = v1.Where(e => active.ContainsKey(e.ExerciseId)).ToList();
        var estimates = new List<Estimate2>();
        foreach (var e in kept)
        {
            var r = records[(e.ExerciseId, e.Group)];
            var twins = kept.Where(o => o.ExerciseId != e.ExerciseId && o.Group == e.Group && o.Family == e.Family && o.Family != "-" && o.Priority == e.Priority && o.Percent == e.Percent)
                .Select(o => o.ExerciseId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            estimates.Add(new Estimate2(e, StimulusEstimatesV2.RoleOfTier(e.Priority), r.EvidenceType, "judgement range of the class under rule F12.3, not a statistical interval", twins));
        }
        var inRegistry = reg.Inferences.Select(i => i.ExerciseId).ToHashSet(StringComparer.Ordinal);
        var notInRegistry = active.Keys.Where(k => !inRegistry.Contains(k)).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var zeros = new List<Zero>();
        foreach (var i in reg.Inferences.Where(i => active.ContainsKey(i.ExerciseId)).OrderBy(i => i.ExerciseId, StringComparer.Ordinal).ThenBy(i => i.Group, StringComparer.Ordinal))
        {
            var r = records[(i.ExerciseId, i.Group)];
            if (r.ProposedValue is not 0m) continue;
            var category = i.Class switch { "NotInvolved" => "NoContribution", "Unknown" => "NotEvaluated", _ => "MarginalIndicatedNoneAssigned" };
            zeros.Add(new Zero(i.ExerciseId, active[i.ExerciseId].Name, i.Group, category, i.Class, i.Foundation, i.Id));
        }
        var listedPairs = reg.Inferences.Count(i => active.ContainsKey(i.ExerciseId));
        var notIncluded = active.Count * StimulusEstimates.GroupOrder.Length - listedPairs;
        var noValue = reg.Inferences.Where(i => active.ContainsKey(i.ExerciseId) && records[(i.ExerciseId, i.Group)].ProposedValue is null).Select(i => i.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        return new Built(reg, estimates, zeros, notIncluded, noValue, inactive, notInRegistry, catalog);
    }

    internal static string ToJson(Built b) =>
        JsonSerializer.Serialize(new
        {
            schemaVersion = 2,
            kind = "relative hypertrophic stimulus estimates, version 2 (research, nothing approved, not read by the engine)",
            registryVersion = b.Registry.Manifest.RegistryVersion,
            registryInferencesHash = b.Registry.Manifest.Files["inferences.json"],
            proposalEdition = 8,
            meaning = "percent = the proposed contribution of the relation x 100: the stimulus one set of the exercise gives the muscle, relative to one set of direct work for that muscle; it is not a growth percentage",
            selectionRole = "a function of the intrinsic priority tier alone: High=Priority, Medium=Alternative, Low=Lower priority, NotEvaluated=Not evaluated, no cell=Not graded; it never depends on the percentage",
            estimates = b.Estimates.Select(e => new
            {
                e.Base.ExerciseId, e.Base.Name, e.Base.Group, e.Base.Percent, e.Base.IntervalLow, e.Base.IntervalHigh, e.IntervalKind, e.Base.Class, e.Base.Foundation, e.Base.Confidence, e.Base.Support,
                e.EvidenceType, PriorityTier = e.Base.Priority, e.Base.PriorityBasis, e.Base.PriorityConfidence, e.SelectionRole, e.Base.Family, e.Base.InferenceId, e.Base.References, e.Base.ReferencesAbstractOnly,
                e.RedundantWith, e.Base.Note
            }),
            zeros = b.Zeros,
            relationsNotIncluded = b.PairsNotIncluded,
            relationsInTheRegistryWithoutACatalogueValue = b.NoCatalogueValue,
            exercisesNotInRegistry = b.ExercisesNotInRegistry,
            inactiveExercisesNotTabulated = b.Inactive
        }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).ReplaceLineEndings("\n") + "\n";

    private static string Cite(EvidenceRegistryData reg, string id)
    {
        var s = reg.Sources.Single(x => x.Id == id);
        return $"{(s.Authors ?? "").Split(';')[0].Trim().Split(' ')[0]} {s.Year} [{id}]";
    }
    private static string Cell(string s) => s.Replace("|", "/");

    internal static string PrioritiesMarkdown(Built b)
    {
        var reg = b.Registry; var sb = new StringBuilder();
        sb.AppendLine("# Hypertrophic exercise priorities and relative stimulus by muscle group, version 2");
        sb.AppendLine();
        sb.AppendLine("Status: **research output, nothing approved.** Generated from the decimal proposal of edition 8 (registry version " + reg.Manifest.RegistryVersion + "), the candidate priority set of F5.7 and the catalogue seed. It is not read by the engine, it changes no coefficient and no priority, and it does not authorise the activation of any set. Version 1 ([HYPERTROPHIC-EXERCISE-PRIORITIES.md](HYPERTROPHIC-EXERCISE-PRIORITIES.md)) is kept as it was. The method is in [HYPERTROPHIC-STIMULUS-METHODOLOGY.md](HYPERTROPHIC-STIMULUS-METHODOLOGY.md), the scale diagnosis in [research/SCALE-DIAGNOSTIC.md](research/SCALE-DIAGNOSTIC.md), the evaluation in [HYPERTROPHIC-STIMULUS-EVALUATION-V2.md](HYPERTROPHIC-STIMULUS-EVALUATION-V2.md) and every row, with its inference id, in [proposal/STIMULUS-ESTIMATES-V2.json](proposal/STIMULUS-ESTIMATES-V2.json).");
        sb.AppendLine();
        sb.AppendLine("## What changed from version 1");
        sb.AppendLine();
        sb.AppendLine("* The **role** now depends only on the intrinsic priority tier. In version 1 the role also read the percentage (below 70 meant *Complementary*), which mixed dimension A (contribution) with dimension B (intrinsic potential). A secondary participant is now *Not graded* because the priority model grades an exercise for its primary groups only; the percentage is shown next to it, never folded into it.");
        sb.AppendLine("* Inactive exercises are not tabulated (" + string.Join(", ", b.Inactive.Select(x => $"`{x}`")) + ").");
        sb.AppendLine("* The interval is labelled **judgement range**: it is the band the F12.3 rule gives the class of participation, widened to the values the evidence cannot tell apart. No relation has an empirical interval, because no trial gives the dispersion of a set-for-set ratio.");
        sb.AppendLine("* The **kind of evidence** is stated per row, and the relations of zero are told apart in each group (no contribution, not evaluated, marginal participation indicated but none assigned) and in the closing section (exercise not evaluated, relation not included).");
        sb.AppendLine("* The numbers are those of edition 7: **no percentage changed**; the proposal of edition 8 moves no value.");
        sb.AppendLine();
        sb.AppendLine("## How to read the tables");
        sb.AppendLine();
        sb.AppendLine("* **Relative stimulus**: the proposed contribution as a percentage: the stimulus that one set of the exercise gives the muscle relative to one set of direct work for that muscle. It is not a percentage of growth, and equal percentages are not equal adaptations. The scale has eleven values; the catalogue uses two today (see the scale diagnosis).");
        sb.AppendLine("* **Priority tier** (dimension B) is the intrinsic hypertrophy tier of the F5.7 candidate set for that exercise and that muscle: High, Medium, Low, NotEvaluated; *Not graded* means the model has no cell for the pair. It is copied, not computed here. **Role** is the same information in words (Priority, Alternative, Lower priority, Not evaluated, Not graded): a 100 % relation can sit with a Medium tier, and two relations with the same percentage can sit with different tiers, because the percentage counts sets and the tier says how good the exercise is at growing the muscle.");
        sb.AppendLine("* **Support**: *Supported* = Solid or Reasonable foundation (a traceable link to a source graded Moderate or High); *Provisional* = the inherited working value that the evidence does not demonstrate. A provisional value is a working estimate with a wide range, not a finding, and missing direct evidence does not lower it.");
        sb.AppendLine("* **Evidence type** is the registry's description of what the estimate rests on. **†** marks a source read as abstract only. The conditions of application are those of the sources: mostly untrained young adults, 8 to 12 weeks, one muscle measured by ultrasound or MRI.");
        sb.AppendLine("* Within a role the rows are ordered by percentage, support and name; **the order is not a scientific ranking** and no total order is claimed.");
        sb.AppendLine();

        var byGroup = StimulusEstimates.GroupOrder.ToDictionary(g => g, g => b.Estimates.Where(e => e.Base.Group == g).ToList(), StringComparer.Ordinal);
        sb.AppendLine("## Synthesis: the exercises to consider first");
        sb.AppendLine();
        sb.AppendLine("The exercises of the tier High for each group, with their percentage (and **p** when the value is provisional). Alphabetical within a group; nothing is ranked inside the list. An empty list means the model grades no exercise High for the group, not that none is good.");
        sb.AppendLine();
        sb.AppendLine("| Muscle group | Priority (tier High) | Alternative (Medium) | Lower priority (Low) | Not evaluated | Not graded |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var g in StimulusEstimates.GroupOrder)
        {
            string List(string role)
            {
                var l = byGroup[g].Where(e => e.SelectionRole == role).OrderBy(e => e.Base.Name, StringComparer.Ordinal).ToList();
                return l.Count == 0 ? "-" : string.Join("; ", l.Take(8).Select(e => $"{e.Base.Name} {e.Base.Percent} %{(e.Base.Support == "Provisional" ? "p" : "")}")) + (l.Count > 8 ? $"; +{l.Count - 8} more" : "");
            }
            sb.AppendLine($"| {StimulusEstimates.GroupNames[g]} | {List("Priority")} | {byGroup[g].Count(e => e.SelectionRole == "Alternative")} | {byGroup[g].Count(e => e.SelectionRole == "Lower priority")} | {byGroup[g].Count(e => e.SelectionRole == "Not evaluated")} | {byGroup[g].Count(e => e.SelectionRole == "Not graded")} |");
        }
        sb.AppendLine();

        foreach (var g in StimulusEstimates.GroupOrder)
        {
            var l = byGroup[g].OrderBy(e => e.SelectionRole switch { "Priority" => 0, "Alternative" => 1, "Lower priority" => 2, "Not evaluated" => 3, _ => 4 }).ThenByDescending(e => e.Base.Percent)
                .ThenBy(e => e.Base.Support == "Supported" ? 0 : 1).ThenBy(e => e.Base.ExerciseId, StringComparer.Ordinal).ToList();
            var zeros = b.Zeros.Where(z => z.Group == g).ToList();
            sb.AppendLine($"## {StimulusEstimates.GroupNames[g]}");
            sb.AppendLine();
            sb.AppendLine($"{l.Count} relations with a contribution above zero ({l.Count(e => e.Base.Support == "Supported")} supported, {l.Count(e => e.Base.Support == "Provisional")} provisional); tiers: High {l.Count(e => e.Base.Priority == "High")}, Medium {l.Count(e => e.Base.Priority == "Medium")}, Low {l.Count(e => e.Base.Priority == "Low")}, NotEvaluated {l.Count(e => e.Base.Priority == "NotEvaluated")}, not graded {l.Count(e => e.Base.Priority == "NotGraded")}. Percentages present: {(l.Count == 0 ? "none" : string.Join(", ", l.Select(e => e.Base.Percent).Distinct().OrderByDescending(x => x).Select(x => x + " %")))}.");
            sb.AppendLine();
            if (l.Count > 0)
            {
                sb.AppendLine("| Exercise | Role (tier) | Relative stimulus | Judgement range | Support | Foundation, confidence | Evidence type | Main reference | Notes |");
                sb.AppendLine("|---|---|---:|---|---|---|---|---|---|");
                foreach (var e in l)
                {
                    var refs = e.Base.References.Select(x => (Id: x, Abs: false)).Concat(e.Base.ReferencesAbstractOnly.Select(x => (Id: x, Abs: true))).DistinctBy(x => x.Id).ToList();
                    var main = refs.Count == 0 ? "none located" : string.Join("; ", refs.Take(2).Select(x => Cite(reg, x.Id) + (x.Abs ? "†" : ""))) + (refs.Count > 2 ? $"; +{refs.Count - 2}" : "");
                    var notes = e.Base.Note + (e.RedundantWith.Length > 0 ? (e.Base.Note.Length > 0 ? " " : "") + $"Same family, tier and value as {e.RedundantWith.Length} other{(e.RedundantWith.Length == 1 ? "" : "s")}: redundant for selection." : "");
                    sb.AppendLine($"| {Cell(e.Base.Name)} (`{e.Base.ExerciseId}`) | {e.SelectionRole} ({(e.Base.Priority == "NotGraded" ? "-" : e.Base.Priority)}) | {e.Base.Percent} % | {e.Base.IntervalLow}-{e.Base.IntervalHigh} % | {e.Base.Support} | {e.Base.Foundation}, {e.Base.Confidence} | {Cell(e.EvidenceType)} | {Cell(main)} | {Cell(notes)} |");
                }
                sb.AppendLine();
            }
            var nz = zeros.GroupBy(z => z.Category).ToDictionary(x => x.Key, x => x.ToList());
            sb.AppendLine($"Relations of zero in this group: no contribution (reasoned) {nz.GetValueOrDefault("NoContribution")?.Count ?? 0}; not evaluated (the catalogue assigns none and the registry could not evaluate it) {nz.GetValueOrDefault("NotEvaluated")?.Count ?? 0}; marginal participation indicated but none assigned {nz.GetValueOrDefault("MarginalIndicatedNoneAssigned")?.Count ?? 0}.");
            if (nz.TryGetValue("MarginalIndicatedNoneAssigned", out var marg))
                sb.AppendLine("The last are the relations where the registry's class (Marginal, a band of 0.1 to 0.4) says the muscle takes part and the catalogue assigns none: " + string.Join(", ", marg.Take(12).Select(z => $"`{z.ExerciseId}`")) + (marg.Count > 12 ? $", +{marg.Count - 12} more" : "") + ". A zero here means *none assigned*, not *demonstrated absence*.");
            sb.AppendLine();
        }

        sb.AppendLine("## Zeros, absences and what is not evaluated");
        sb.AppendLine();
        sb.AppendLine("| Case | Count | Meaning |");
        sb.AppendLine("|---|---:|---|");
        sb.AppendLine($"| No contribution (class NotInvolved) | {b.Zeros.Count(z => z.Category == "NoContribution")} | The registry reasons that the muscle is not involved; the zero is a conclusion, with its foundation. |");
        sb.AppendLine($"| Not evaluated (class Unknown) | {b.Zeros.Count(z => z.Category == "NotEvaluated")} | The catalogue lists the relation with zero and the registry has no basis to say more; the zero means none assigned. |");
        sb.AppendLine($"| Marginal participation indicated, none assigned | {b.Zeros.Count(z => z.Category == "MarginalIndicatedNoneAssigned")} | The registry's class says 0.1 to 0.4 and the catalogue assigns 0; the foundation is Weak apart from one relation, so no value is proposed (see the scale diagnosis). |");
        sb.AppendLine($"| Exercise not evaluated | {b.ExercisesNotInRegistry.Count} | Active exercise with no record in the registry: {(b.ExercisesNotInRegistry.Count == 0 ? "none" : string.Join(", ", b.ExercisesNotInRegistry.Select(x => $"`{x}`")))} (added to the catalogue after the registry). |");
        sb.AppendLine($"| Registry relation without a catalogue value | {b.NoCatalogueValue.Count} | The registry evaluates the relation and the catalogue has no entry for the muscle: {string.Join(", ", b.NoCatalogueValue.Select(x => $"`{x.Replace("INF-", "")}`"))}; no value exists to read. |");
        sb.AppendLine($"| Relation not included | {b.PairsNotIncluded} | Pairs of an active exercise and a muscle group that neither the catalogue nor the registry list; nothing is asserted about them. |");
        sb.AppendLine();
        sb.AppendLine("No exercise has been added to the tables to complete a group, and no priority was raised for popularity, variety or anatomical plausibility.");
        return sb.ToString().ReplaceLineEndings("\n");
    }
}
