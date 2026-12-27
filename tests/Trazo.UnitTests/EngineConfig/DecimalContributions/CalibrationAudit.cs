using System.Text;
using System.Text.Json;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The calibration audit of the eighth research round (F12.15). It reads the estimates of version 2 (registry version 10, edition 8) and adds an AUXILIARY classification of
/// each positive relation, the calibration state A to E, which says how far the number of the relation has been calibrated and is independent of the F12.3 class of
/// participation, of the inference categories of the registry, of the foundation and of the priority tier. It also audits the priority classification of every muscle group.
/// Nothing here is read by the engine and no value moves.
/// </summary>
internal static class CalibrationAudit
{
    /// <summary>Sources that report the stimulus of an exercise as a RATIO to a comparator (Mannarino 2021, row against curl; Gentil 2015, pulldown against curl).</summary>
    internal static readonly string[] RatioSources = ["RX-0028", "RX-0029"];

    internal static readonly string[] States = ["A", "B", "C", "D", "E"];
    internal static readonly IReadOnlyDictionary<string, string> StateMeaning = new Dictionary<string, string>
    {
        ["A"] = "Quantitatively supported: the exercise itself was measured against a comparator and a ratio exists (imprecise: the range does not distinguish tenths).",
        ["B"] = "Relative estimate reasoned from evidence of sufficient foundation, without calibration against a direct reference.",
        ["C"] = "Functional participation shown by indirect evidence or by a non-hypertrophy dimension; the hypertrophic magnitude is uncertain.",
        ["D"] = "Inherited provisional value: the working value the evidence neither demonstrates nor excludes (reasoned from anatomy, or sources not graded for the relation).",
        ["E"] = "Not evaluable with the information available: no evidence located for the relation."
    };

    internal sealed record Row(string ExerciseId, string Group, string Name, int Percent, string Class, string Foundation, string Confidence, string EvidenceType, string Directness,
        bool InheritedValue, string InheritedStatus, bool QuantitativeJustification, bool DefensibleRelativeEstimate, int? IntervalLow, int? IntervalHigh, string IntervalKind,
        string State, string MainLimitation, string InferenceId);

    /// <summary>The relations whose inherited value lies outside the judgement range the class gives it: the evidence suggests the value is overstated (or understated) and the foundation is too weak to move it.</summary>
    internal static List<StimulusEstimatesV2.Estimate2> OutsideRange(Built b) =>
        b.V2.Estimates.Where(e => e.Base.Percent < e.Base.IntervalLow || e.Base.Percent > e.Base.IntervalHigh)
            .OrderBy(e => e.Base.ExerciseId, StringComparer.Ordinal).ThenBy(e => e.Base.Group, StringComparer.Ordinal).ToList();

    internal sealed record Built(StimulusEstimatesV2.Built V2, List<Row> Rows, List<GroupAudit> Groups, Dictionary<string, int> TierByPercent,
        Dictionary<string, int> TierBySupport, Dictionary<string, int> TierByClass, Dictionary<string, int> TierByState, int RelationsAt100WithoutTier, int RelationsAt50WithTier, string[] SamePercentManyRoles);

    internal sealed record GroupAudit(string Group, int Exercises, int Relations, int Priority, int Alternative, int LowerPriority, int NotEvaluated, int NotGraded, int Supported, int Provisional,
        int Families, int RedundantRelations, int PriorityProvisional, int[] StateCounts);

    private static string Directness(string evidenceType) =>
        evidenceType.StartsWith("Direct hypertrophy", StringComparison.Ordinal) ? "DirectHypertrophy"
        : evidenceType.StartsWith("Direct on a non-hypertrophy", StringComparison.Ordinal) ? "DirectOtherDimension"
        : evidenceType.StartsWith("Indirect", StringComparison.Ordinal) ? "Indirect" : "None";

    internal static string StateOf(bool ratio, string support, string evidenceType) =>
        ratio ? "A"
        : support == "Supported" ? "B"
        : evidenceType.StartsWith("No evidence", StringComparison.Ordinal) ? "E"
        : evidenceType.StartsWith("Reasoned", StringComparison.Ordinal) || evidenceType.StartsWith("Linked", StringComparison.Ordinal) ? "D"
        : "C";

    private static string First(string? s)
    {
        s = (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        var cut = s.IndexOf(". ", StringComparison.Ordinal);
        s = cut > 20 ? s[..(cut + 1)] : s;
        return s.Length > 240 ? s[..237] + "..." : s;
    }

    internal static Built Build()
    {
        var v2 = StimulusEstimatesV2.Build();
        var reg = v2.Registry;
        var ratioKeys = reg.Evidence.Where(e => RatioSources.Contains(e.SourceId) && e.Nature == "Direct" && e.Dimension == "LongitudinalHypertrophy").Select(e => (e.ExerciseId, e.Group)).ToHashSet();
        var inf = reg.Inferences.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var rows = new List<Row>();
        foreach (var e in v2.Estimates.OrderBy(x => x.Base.ExerciseId, StringComparer.Ordinal).ThenBy(x => x.Base.Group, StringComparer.Ordinal))
        {
            var b = e.Base;
            var state = StateOf(ratioKeys.Contains((b.ExerciseId, b.Group)), b.Support, e.EvidenceType);
            var shows = state is "A" or "B" or "C";
            rows.Add(new Row(b.ExerciseId, b.Group, b.Name, b.Percent, b.Class, b.Foundation, b.Confidence, e.EvidenceType, Directness(e.EvidenceType),
                true, b.Support == "Supported" ? "InheritedAndChecked" : "InheritedUnchecked", state == "A", state is "A" or "B",
                shows ? b.IntervalLow : null, shows ? b.IntervalHigh : null,
                shows ? "judgement range of the class under rule F12.3, not a statistical interval" : "none: the evidence does not justify a range for this relation",
                state, First(inf[b.InferenceId].Limitations), b.InferenceId));
        }

        var groups = new List<GroupAudit>();
        foreach (var g in StimulusEstimates.GroupOrder)
        {
            var l = v2.Estimates.Where(e => e.Base.Group == g).ToList();
            var gr = rows.Where(r => r.Group == g).ToList();
            groups.Add(new GroupAudit(g, l.Select(e => e.Base.ExerciseId).Distinct().Count(), l.Count,
                l.Count(e => e.SelectionRole == "Priority"), l.Count(e => e.SelectionRole == "Alternative"), l.Count(e => e.SelectionRole == "Lower priority"),
                l.Count(e => e.SelectionRole == "Not evaluated"), l.Count(e => e.SelectionRole == "Not graded"),
                l.Count(e => e.Base.Support == "Supported"), l.Count(e => e.Base.Support == "Provisional"),
                l.Where(e => e.Base.Family != "-").Select(e => e.Base.Family).Distinct().Count(), l.Count(e => e.RedundantWith.Length > 0),
                l.Count(e => e.SelectionRole == "Priority" && e.Base.Support == "Provisional"),
                States.Select(s => gr.Count(r => r.State == s)).ToArray()));
        }

        Dictionary<string, int> Cross(Func<StimulusEstimatesV2.Estimate2, string> key) =>
            v2.Estimates.GroupBy(e => e.SelectionRole + " | " + key(e)).OrderBy(x => x.Key, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.Count());
        var stateOf = rows.ToDictionary(r => r.InferenceId, r => r.State, StringComparer.Ordinal);
        var samePercent = v2.Estimates.GroupBy(e => e.Base.Percent).Where(x => x.Select(e => e.SelectionRole).Distinct().Count() > 1)
            .Select(x => $"{x.Key} %: " + string.Join(", ", x.GroupBy(e => e.SelectionRole).OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => $"{r.Key} {r.Count()}"))).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        return new Built(v2, rows, groups, Cross(e => e.Base.Percent + " %"), Cross(e => e.Base.Support), Cross(e => e.Base.Class), Cross(e => stateOf[e.Base.InferenceId]),
            v2.Estimates.Count(e => e.Base.Percent == 100 && e.SelectionRole == "Not graded"), v2.Estimates.Count(e => e.Base.Percent == 50 && e.SelectionRole != "Not graded"), samePercent);
    }

    internal static string ToJson(Built b) =>
        JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            kind = "calibration audit of the positive relations (research, nothing approved, not read by the engine)",
            registryVersion = b.V2.Registry.Manifest.RegistryVersion,
            registryInferencesHash = b.V2.Registry.Manifest.Files["inferences.json"],
            proposalEdition = 8,
            stateMeaning = StateMeaning,
            stateCounts = States.ToDictionary(s => s, s => b.Rows.Count(r => r.State == s)),
            ratioSources = RatioSources,
            relations = b.Rows,
            groups = b.Groups,
            priorityCrossTabs = new { byPercent = b.TierByPercent, bySupport = b.TierBySupport, byClass = b.TierByClass, byCalibrationState = b.TierByState },
            scopeCoupling = new { relationsAt100WithoutTier = b.RelationsAt100WithoutTier, relationsAt50WithTier = b.RelationsAt50WithTier },
            inheritedValueOutsideItsRange = OutsideRange(b).Select(e => new { e.Base.ExerciseId, e.Base.Group, e.Base.Percent, e.Base.IntervalLow, e.Base.IntervalHigh, e.Base.Class, e.Base.Foundation }),
            samePercentDifferentRoles = b.SamePercentManyRoles
        }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).ReplaceLineEndings("\n") + "\n";

    internal static string Tables(Built b)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Audit tables, eighth round (generated)");
        sb.AppendLine();
        sb.AppendLine("Generated by `CalibrationAudit` from the estimates of version 2 (registry version " + b.V2.Registry.Manifest.RegistryVersion + ", edition 8); `proposal/CALIBRATION-AUDIT.json` holds the 273 relations. The calibration states A to E are an auxiliary classification (see [HYPERTROPHIC-CALIBRATION-FRAMEWORK.md](../HYPERTROPHIC-CALIBRATION-FRAMEWORK.md)); they are independent of the class of participation, the inference categories, the foundation and the priority tier. No value moves.");
        sb.AppendLine();
        sb.AppendLine("## Calibration state of the " + b.Rows.Count + " positive relations");
        sb.AppendLine();
        sb.AppendLine("| State | Meaning | Relations |");
        sb.AppendLine("|---|---|---:|");
        foreach (var s in States) sb.AppendLine($"| {s} | {StateMeaning[s]} | {b.Rows.Count(r => r.State == s)} |");
        sb.AppendLine();
        sb.AppendLine("## By muscle group (relations above zero)");
        sb.AppendLine();
        sb.AppendLine("| Muscle group | Relations | A | B | C | D | E | Share without a calibrated estimate (C+D+E) |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var g in b.Groups.Where(x => x.Relations > 0))
            sb.AppendLine($"| {StimulusEstimates.GroupNames[g.Group]} | {g.Relations} | {g.StateCounts[0]} | {g.StateCounts[1]} | {g.StateCounts[2]} | {g.StateCounts[3]} | {g.StateCounts[4]} | {(g.StateCounts[2] + g.StateCounts[3] + g.StateCounts[4]) * 100 / g.Relations} % |");
        sb.AppendLine();
        sb.AppendLine("## Priority classification by muscle group (relations above zero)");
        sb.AppendLine();
        sb.AppendLine("| Muscle group | Exercises | Priority (High) | Alternative (Medium) | Lower priority (Low) | Not evaluated | Not graded | Supported | Provisional | Families | Relations with a redundant twin | Priority and provisional |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var g in b.Groups.Where(x => x.Relations > 0))
            sb.AppendLine($"| {StimulusEstimates.GroupNames[g.Group]} | {g.Exercises} | {g.Priority} | {g.Alternative} | {g.LowerPriority} | {g.NotEvaluated} | {g.NotGraded} | {g.Supported} | {g.Provisional} | {g.Families} | {g.RedundantRelations} | {g.PriorityProvisional} |");
        sb.AppendLine();
        sb.AppendLine("Groups of the twenty with no positive relation in the active catalogue: " + string.Join(", ", b.Groups.Where(x => x.Relations == 0).Select(x => StimulusEstimates.GroupNames[x.Group])) + ".");
        sb.AppendLine();
        void Cross(string title, Dictionary<string, int> d)
        {
            sb.AppendLine("### " + title);
            sb.AppendLine();
            sb.AppendLine("| Role | Category | Relations |");
            sb.AppendLine("|---|---|---:|");
            foreach (var (k, v) in d) { var p = k.Split(" | "); sb.AppendLine($"| {p[0]} | {p[1]} | {v} |"); }
            sb.AppendLine();
        }
        sb.AppendLine("## Independence of the priority role");
        sb.AppendLine();
        Cross("Role by percentage", b.TierByPercent);
        Cross("Role by support", b.TierBySupport);
        Cross("Role by class of participation", b.TierByClass);
        Cross("Role by calibration state", b.TierByState);
        sb.AppendLine($"Scope: relations at 100 % without a priority cell: **{b.RelationsAt100WithoutTier}**; relations at 50 % with a priority cell: **{b.RelationsAt50WithTier}**.");
        sb.AppendLine();
        var outside = OutsideRange(b);
        sb.AppendLine("## Inherited values outside their own judgement range");
        sb.AppendLine();
        sb.AppendLine($"{outside.Count} relations (all provisional, all with the legacy value above the range of their class); the rule moves a value only when the foundation is sufficient, so none moves: {string.Join(", ", outside.Select(e => $"`{e.Base.ExerciseId}`/{e.Base.Group} {e.Base.Percent} % (range {e.Base.IntervalLow}-{e.Base.IntervalHigh}, {e.Base.Class})"))}.");
        sb.AppendLine();
        sb.AppendLine("Percentages that carry more than one role:");
        sb.AppendLine();
        foreach (var s in b.SamePercentManyRoles) sb.AppendLine("* " + s);
        return sb.ToString().ReplaceLineEndings("\n");
    }
}
