using System.Globalization;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.EvidenceRegistry;

// Decimal coefficient PROPOSAL (research and review scope). One record per relation of the evidence registry, built only from what the registry and the F12.3 rule already say: the legacy value,
// the class and foundation of the inference, the plausible range and the reference value of the 2026-12-20 proposal. Nothing is approved, published, sealed or activated; no catalog row,
// set or configuration is read or written. A value moves only where the owner's rule moves it (foundation Solid or Reasonable); everything else keeps its legacy value and says why.

/// <summary>What a relation is in the proposal. The five states are never merged: an inherited value is not a finding, a pending relation is not zero and a non-evaluable one is not scored.</summary>
public enum RelationStatus
{
    /// <summary>The legacy value is kept and the evidence supports its neighbourhood (the legacy value lies inside the plausible range of a sufficiently founded relation).</summary>
    InheritedKeptSupported,
    /// <summary>The legacy value is kept only because nothing sufficient says otherwise; it is a working value, not a finding.</summary>
    InheritedProvisional,
    /// <summary>The rule proposes a new value.</summary>
    ProposedNew,
    /// <summary>A different value is on the table (2026-12-20 reference, or a relation not in the catalog yet) but the foundation does not allow adopting it.</summary>
    PendingEvidence,
    /// <summary>The relation lies outside the model (for instance an exercise the engine does not plan). No value is proposed.</summary>
    NotEvaluable
}

public sealed record RelationRecord(
    string ExerciseId, string Group, string Status,
    decimal? LegacyValue, decimal? ProposedValue, decimal? ReferenceValue, decimal? SufficientOnlyValue, decimal[]? PlausibleRange,
    string EvidenceType, List<string> Dimensions, List<string> References, List<string> ReferencesAbstractOnly,
    string InferenceLevel, string Class, string Foundation, string Confidence,
    string Justification, string Limitations, string Reason, string Decision);

public static class DecimalCoefficientProposal
{
    public static string Confidence(string foundation) => foundation switch { "Solid" => "High", "Reasonable" => "Medium", "Weak" => "Low", _ => "Very low" };

    public static List<RelationRecord> Build(EvidenceRegistryData reg, ProposalSet set)
    {
        var inputs = set.Inputs.ToDictionary(i => (i.ExerciseId, i.Group));
        var evidence = reg.Evidence.ToDictionary(e => e.Id);
        var sources = reg.Sources.ToDictionary(s => s.Id);
        var inferences = reg.Inferences.ToDictionary(i => i.Id);
        var result = new List<RelationRecord>();
        foreach (var p in set.Proposals.OrderBy(x => x.ExerciseId, StringComparer.Ordinal).ThenBy(x => x.Group, StringComparer.Ordinal))
        {
            var inf = inferences[p.InferenceId];
            var input = inputs[(p.ExerciseId, p.Group)];
            var links = inf.EvidenceIds.Select(id => evidence[id]).ToList();
            var refs = links.Select(l => l.SourceId).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var abstractOnly = refs.Where(r => sources[r].TextAccess is "AbstractOnly" or "MetadataOnly" or "NotRead").ToList();
            var dims = links.Select(l => l.Dimension).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var sufficient = ProposalRules.EligibleFoundations.Contains(p.Foundation);
            var differs = p.ReferenceValue is { } rv && (p.LegacyValue is null || rv != p.LegacyValue);

            var status = p.Decision switch
            {
                "NotEvaluable" => RelationStatus.NotEvaluable,
                "ProposeChange" => RelationStatus.ProposedNew,
                "PendingReview" => RelationStatus.PendingEvidence,
                _ when p.LegacyValue is null => RelationStatus.PendingEvidence,
                _ when differs && !sufficient => RelationStatus.PendingEvidence,
                "Retain" => RelationStatus.InheritedKeptSupported,
                _ => RelationStatus.InheritedProvisional
            };
            // D: the reference value, but only where the foundation is sufficient, the rule kept the legacy value (Retain), and the value keeps the class the evidence gave.
            decimal? sufficientOnly = p.LegacyValue;
            if (sufficient && p.LegacyValue is not null && p.ReferenceValue is { } r && p.Decision == "Retain" && ProposalRules.ClassOf(r) == p.Class) sufficientOnly = r;   // a relation the rule holds as PendingReview (no traceable source) is not moved
            if (p.Decision == "ProposeChange") sufficientOnly = p.ProposedValue;

            result.Add(new RelationRecord(p.ExerciseId, p.Group, status.ToString(), p.LegacyValue, p.ProposedValue, p.ReferenceValue, sufficientOnly, p.PlausibleRange,
                EvidenceTypeOf(inf, links), dims, refs, abstractOnly, InferenceLevel(inf), inf.Class, inf.Foundation, Confidence(inf.Foundation),
                Justification(inf, p, input, links.Count), inf.Limitations ?? "", Reason(p, status), p.Decision));
        }
        return result;
    }

    private static string EvidenceTypeOf(RegistryInference inf, List<RegistryEvidence> links)
    {
        var direct = links.Count(l => l.Dimension == "LongitudinalHypertrophy" && l.Nature == "Direct");
        var emg = links.Count(l => l.Dimension == "Emg");
        var other = links.Count - direct - emg;
        return inf.EvidenceState switch
        {
            "Direct" => direct > 0 ? "Direct hypertrophy evidence" + (emg > 0 || other > 0 ? " with supporting EMG or biomechanics" : "") : "Direct on a non-hypertrophy dimension (EMG or biomechanics; not proof of growth)",
            "Indirect" => "Indirect evidence (biomechanics, muscle length or resistance profile)",
            "Inferred" => "Reasoned inference (anatomy and function); no source measures the relation",
            "NotEvaluated" => "Linked sources not graded for this relation",
            _ => "No evidence located (absence is not zero)"
        };
    }

    private static string InferenceLevel(RegistryInference inf) => inf.Basis switch
    {
        "ProposalReviewed" or "ProposalReviewedPlusD38" => "Reviewed proposal of 2026-12-20" + (inf.AnatomyReasoningUsed ? " with anatomical reasoning" : ""),
        "LegacyAssignmentRetained" => "Legacy assignment retained as a working value",
        "NewRelationProposal" => "New relation proposed (not in the catalog)",
        _ => inf.Basis
    };

    private static string Justification(RegistryInference inf, Proposal p, ProposalInput input, int links)
    {
        var range = input.PlausibleRange is { Length: 2 } r ? $"plausible range {r[0].ToString("0.0", CultureInfo.InvariantCulture)} to {r[1].ToString("0.0", CultureInfo.InvariantCulture)}" : "no plausible range recorded";
        var legacy = p.LegacyValue is { } l ? $"legacy {l.ToString("0.0", CultureInfo.InvariantCulture)}" : "no legacy value";
        return $"Class {inf.Class} on a {inf.Foundation} foundation from {links} linked evidence ({inf.EvidenceState}); {legacy}; {range}.";
    }

    private static string Reason(Proposal p, RelationStatus status) => status switch
    {
        RelationStatus.ProposedNew => "The legacy value lies outside the plausible range of a sufficiently founded relation and the change traces to a source graded Moderate or High.",
        RelationStatus.InheritedKeptSupported => p.Reasons.Contains("REFERENCE_VALUE_NOT_APPLIED")
            ? "Kept: the legacy value lies inside the plausible range, so the evidence cannot tell it from the 2026-12-20 reference value."
            : "Kept: the legacy value lies inside the plausible range of a sufficiently founded relation.",
        RelationStatus.InheritedProvisional => "Kept provisionally: the foundation is below the owner's threshold (Reasonable) or the class is unknown; the legacy value is a working value, not a finding.",
        RelationStatus.PendingEvidence => p.LegacyValue is null
            ? "Pending: a relation the catalog does not have yet; the foundation does not allow adding it."
            : p.Decision == "PendingReview" ? "Pending: a change was indicated but no source graded Moderate or High supports it."
            : "Pending: the 2026-12-20 reference value differs from the legacy value but the foundation is below the owner's threshold, so the legacy value stays.",
        _ => "Not evaluable: the relation lies outside the model."
    };

    // -------------------------------------------------------------------------------------------------------------------------- reports

    private static string F(decimal? v) => v is { } x ? x.ToString("0.0", CultureInfo.InvariantCulture) : "-";
    private static readonly JsonSerializerOptions Opt = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string ToJson(EvidenceRegistryData reg, ProposalSet set, List<RelationRecord> records) =>
        JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            kind = "decimal-coefficient-proposal",
            approved = false,
            basis = "Built from the evidence registry and the F12.3 rule. A PROPOSAL for review: nothing is approved, published, sealed or activated. A value moves only where the owner's rule moves it; every other relation keeps its legacy value and says why.",
            registryInferencesHash = set.RegistryInferencesHash,
            relations = records
        }, Opt).ReplaceLineEndings("\n") + "\n";

    public static string ToMarkdown(EvidenceRegistryData reg, ProposalSet set, List<RelationRecord> records, int edition = 1)
    {
        var sb = new StringBuilder();
        var sources = reg.Sources.ToDictionary(s => s.Id);
        sb.AppendLine($"# Decimal coefficient proposal (v{edition})");
        sb.AppendLine();
        sb.AppendLine("Generated by `DecimalCoefficientProposalTests`; do not edit (run with `TRAZO_DECIMALPROPOSAL_WRITE=1`). A PROPOSAL for review: nothing here is approved, published, sealed or activated, set 1 is untouched, the real catalog coefficients are not changed, and no value is adopted in the owner's name.");
        sb.AppendLine();
        sb.AppendLine("The proposal is the registry read through the owner's rule (F12.3-1): a foundation of Solid or Reasonable is the minimum to modify a value, a value moves only when the legacy value lies outside the plausible range and the change traces to a source graded Moderate or High, and every other relation keeps its legacy value with its reason. Evidence level is never converted into a coefficient, EMG alone never decides one, an unknown relation is never turned into zero, and nothing here touches the priority model, the selection rule or any strength criterion.");
        sb.AppendLine();
        sb.AppendLine($"Relations: {records.Count} (of the registry; {records.Count(r => r.LegacyValue is not null)} have a legacy value and {records.Count(r => r.LegacyValue is null)} are relations the catalog does not have). Scale: 0.0 to 1.0 in tenths.");
        sb.AppendLine();
        sb.AppendLine("## Status of the relations");
        sb.AppendLine();
        sb.AppendLine("| Status | Relations | Meaning |");
        sb.AppendLine("|---|---|---|");
        foreach (var (s, meaning) in new[]
        {
            (RelationStatus.InheritedKeptSupported, "legacy value kept; the evidence supports its neighbourhood"),
            (RelationStatus.InheritedProvisional, "legacy value kept as a working value; evidence insufficient"),
            (RelationStatus.ProposedNew, "the rule proposes a new value"),
            (RelationStatus.PendingEvidence, "a different value is on the table but the foundation does not allow it"),
            (RelationStatus.NotEvaluable, "outside the model")
        })
            sb.AppendLine($"| {s} | {records.Count(r => r.Status == s.ToString())} | {meaning} |");
        sb.AppendLine();
        sb.AppendLine("## Proposed changes");
        sb.AppendLine();
        sb.AppendLine("| Relation | Legacy | Proposed | Class | Foundation | Plausible range | References | Text read |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var r in records.Where(r => r.Status == nameof(RelationStatus.ProposedNew)))
            sb.AppendLine($"| {r.ExerciseId} / {r.Group} | {F(r.LegacyValue)} | {F(r.ProposedValue)} | {r.Class} | {r.Foundation} | {(r.PlausibleRange is { Length: 2 } p ? F(p[0]) + " to " + F(p[1]) : "-")} | {string.Join(", ", r.References)} | {string.Join(", ", r.References.Select(x => sources[x].TextAccess))} |");
        sb.AppendLine();
        sb.AppendLine("## Distribution of evidence and confidence");
        sb.AppendLine();
        sb.AppendLine("| Class | Solid | Reasonable | Weak | Insufficient | Total |");
        sb.AppendLine("|---|---|---|---|---|---|");
        foreach (var cls in EvidenceRegistryData.Classes)
        {
            var row = records.Where(r => r.Class == cls).ToList();
            if (row.Count == 0) continue;
            sb.AppendLine($"| {cls} | {row.Count(r => r.Foundation == "Solid")} | {row.Count(r => r.Foundation == "Reasonable")} | {row.Count(r => r.Foundation == "Weak")} | {row.Count(r => r.Foundation == "Insufficient")} | {row.Count} |");
        }
        sb.AppendLine();
        sb.AppendLine("| Evidence type | Relations |");
        sb.AppendLine("|---|---|");
        foreach (var g in records.GroupBy(r => r.EvidenceType).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal))
            sb.AppendLine($"| {g.Key} | {g.Count()} |");
        sb.AppendLine();
        sb.AppendLine("| Confidence | Relations |");
        sb.AppendLine("|---|---|");
        foreach (var c in new[] { "High", "Medium", "Low", "Very low" })
            sb.AppendLine($"| {c} | {records.Count(r => r.Confidence == c)} |");
        sb.AppendLine();
        sb.AppendLine("## Values that other readings would take (not adopted)");
        sb.AppendLine();
        var blocked = records.Where(r => r.Status == nameof(RelationStatus.PendingEvidence) && r.LegacyValue is not null && r.ReferenceValue is not null && r.ReferenceValue != r.LegacyValue).ToList();
        var sufficientOnly = records.Where(r => r.SufficientOnlyValue != r.LegacyValue).ToList();
        sb.AppendLine($"* Reference value of 2026-12-20 differs from the legacy value in {records.Count(r => r.ReferenceValue is not null && r.ReferenceValue != r.LegacyValue)} relations ({records.Count(r => r.LegacyValue is null && r.ReferenceValue is not null)} of them new relations). The foundation blocks {blocked.Count} of the changes to existing relations; they stay pending.");
        sb.AppendLine($"* A variant that applies the reference value to every sufficiently founded relation (the sufficient-only variant) changes {sufficientOnly.Count} relations: {records.Count(r => r.Status == nameof(RelationStatus.ProposedNew))} is the rule's own proposal and {sufficientOnly.Count - records.Count(r => r.Status == nameof(RelationStatus.ProposedNew))} lie inside the plausible range of their legacy value (the evidence cannot tell them apart).");
        sb.AppendLine();
        sb.AppendLine("## Sources: what has been read and what has not");
        sb.AppendLine();
        var linked = reg.Evidence.Select(e => e.SourceId).ToHashSet(StringComparer.Ordinal);
        sb.AppendLine("| Text read | Sources | Of them linked to a relation |");
        sb.AppendLine("|---|---|---|");
        foreach (var a in EvidenceRegistryData.Accesses)
        {
            var group = reg.Sources.Where(s => s.TextAccess == a).ToList();
            if (group.Count == 0) continue;
            sb.AppendLine($"| {a} | {group.Count} | {group.Count(s => linked.Contains(s.Id))} |");
        }
        sb.AppendLine();
        var hypertrophyAbstracts = reg.Evidence.Where(e => e.Dimension == "LongitudinalHypertrophy" && e.Nature == "Direct" && sources[e.SourceId].TextAccess is "AbstractOnly")
            .GroupBy(e => e.SourceId).Select(g => (Source: g.Key, Links: g.Count())).OrderByDescending(x => x.Links).ThenBy(x => x.Source, StringComparer.Ordinal).ToList();
        sb.AppendLine($"Sources with full or partial text: {reg.Sources.Count(s => s.TextAccess is "FullText" or "PartialText")}. Sources still known only by abstract: {reg.Sources.Count(s => s.TextAccess is "AbstractOnly")}; {hypertrophyAbstracts.Count} of them back direct longitudinal-hypertrophy links and are the first to obtain in full:");
        sb.AppendLine();
        sb.AppendLine("| Source | Direct hypertrophy links backed by the abstract alone |");
        sb.AppendLine("|---|---|");
        foreach (var (source, links) in hypertrophyAbstracts.Take(15))
            sb.AppendLine($"| {source} ({sources[source].Authors?.Split(';')[0].Trim()} {sources[source].Year}) | {links} |");
        sb.AppendLine();
        sb.AppendLine($"Sources not linked to any relation: {reg.Sources.Count(s => !linked.Contains(s.Id))} ({string.Join(", ", reg.Sources.Where(s => !linked.Contains(s.Id)).Select(s => s.Id).OrderBy(x => x, StringComparer.Ordinal))}); they inform the method, not a relation.");
        sb.AppendLine();
        var abstractCount = reg.Sources.Count(s => s.TextAccess == "AbstractOnly");
        sb.AppendLine("## Limits");
        sb.AppendLine();
        sb.AppendLine("* A tenth is a position on a scale of operative counting, not a measurement: where the plausible range is wider than 0.3 the evidence cannot resolve a difference of one tenth, and the table says so by keeping the legacy value.");
        sb.AppendLine("* Evidence of EMG, biomechanics, anatomy, muscle length, range of motion, resistance profile or loadability informs a relation but does not demonstrate hypertrophy; the evidence type column says which of them a relation rests on.");
        sb.AppendLine($"* {abstractCount} of the {reg.Sources.Count} sources are known by abstract only; confidence reflects that. No expert review is awaited: the proposal states its inferences and stays provisional until a reviewer records a decision in `approvals.json`.");
        sb.AppendLine("* Contribution is not priority: the proposal does not change which exercises are preferred for hypertrophy or strength, and no strength criterion enters a coefficient.");
        return sb.ToString().ReplaceLineEndings("\n");
    }
}

public sealed record WithdrawnRow(string ExerciseId, string Group, decimal CurrentValue, decimal WithdrawnValue, int[] Editions, string Foundation, string Reason, string Approval);

/// <summary>
/// The values an earlier edition proposed and the current edition does not: the relation, the value in force (the inherited provisional value), the withdrawn value, the editions that proposed it, why and the state of approval.
/// A withdrawn proposal is kept so it can be traced; it is not an approved value and it was never activated.
/// </summary>
public static class WithdrawnValues
{
    public static List<WithdrawnRow> Rows()
    {
        var editions = new[] { 3, 4, 5, 6, 7, 8, 9 }.Select(v => DecimalCoefficientProposal.Build(EvidenceRegistryData.LoadVersion(v), ProposalSet.Derive(EvidenceRegistryData.LoadVersion(v)))).ToList();
        var reg = EvidenceRegistryData.LoadVersion(10);
        var current = DecimalCoefficientProposal.Build(reg, ProposalSet.Derive(reg)).ToDictionary(r => (r.ExerciseId, r.Group));
        var rows = new List<WithdrawnRow>();
        foreach (var (key, now) in current.OrderBy(p => p.Key.ExerciseId, StringComparer.Ordinal).ThenBy(p => p.Key.Group, StringComparer.Ordinal))
        {
            var earlier = editions.Select((e, i) => (Edition: i + 1, Record: e.FirstOrDefault(r => (r.ExerciseId, r.Group) == key))).Where(x => x.Record is not null && x.Record.ProposedValue != x.Record.LegacyValue).ToList();
            if (earlier.Count == 0 || now.ProposedValue != now.LegacyValue) continue;
            var inf = reg.Inferences.Single(i => i.Id == $"INF-{key.ExerciseId}-{key.Group}");
            var owner = inf.Flags.Contains("owner-decision-2026-12-25");
            rows.Add(new WithdrawnRow(key.ExerciseId, key.Group, now.LegacyValue!.Value, earlier[0].Record!.ProposedValue!.Value, earlier.Select(x => x.Edition).ToArray(), now.Foundation,
                owner ? "The trial that supported it (Kinoshita 2023) measured different responses of the gastrocnemii and the soleus and does not calibrate a contribution coefficient; the ratio of the growth of the whole triceps surae is not a contribution coefficient; the foundation of the value is Weak"
                      : "The relation no longer has a foundation that the rule allows to change a value",
                owner ? "Withdrawal approved by the owner on 2026-12-25; the inherited 1.0 stays as a provisional, undemonstrated value; 0.4 not adopted" : "Withdrawn by the rule; no owner decision recorded"));
        }
        return rows;
    }

    public static string ToJson() => System.Text.Json.JsonSerializer.Serialize(Rows(), new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).ReplaceLineEndings("\n");

    public static string ToMarkdown()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Values proposed by an earlier edition and withdrawn");
        sb.AppendLine();
        sb.AppendLine("A withdrawn value is kept here so it can be traced. It was never approved by a reviewer, published, sealed or activated: the value in force is the inherited value of set 1, which stays provisional where the evidence does not support a change.");
        sb.AppendLine();
        sb.AppendLine("| Relation | Value in force (set 1, provisional) | Withdrawn value | Editions that proposed it | Foundation now | Reason | Approval state |");
        sb.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var r in Rows())
            sb.AppendLine($"| {r.ExerciseId} / {r.Group} | {r.CurrentValue.ToString("0.0", CultureInfo.InvariantCulture)} | {r.WithdrawnValue.ToString("0.0", CultureInfo.InvariantCulture)} | {string.Join(", ", r.Editions)} | {r.Foundation} | {r.Reason} | {r.Approval} |");
        sb.AppendLine();
        sb.AppendLine("Vocabulary: value in force = the coefficient of the active set (set 1, unchanged); inherited provisional value = a value of that set that the registry does not demonstrate; proposed value = what an edition would change under F12.3 (none in edition 8); withdrawn value = a proposed value an edition no longer proposes.");
        return sb.ToString().ReplaceLineEndings("\n");
    }
}

public sealed class DecimalCoefficientProposalTests
{
    private static string Folder => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "proposal");

    private static (EvidenceRegistryData Reg, ProposalSet Set, List<RelationRecord> Records) Load(int registryVersion = 3)
    {
        var reg = EvidenceRegistryData.LoadVersion(registryVersion);
        var set = ProposalSet.Derive(reg);
        return (reg, set, DecimalCoefficientProposal.Build(reg, set));
    }

    [Fact]
    public void TheProposalIsDeterministicAndTheCommittedCopiesAreTheOnesARunProduces()
    {
        var (reg, set, records) = Load();
        var json = DecimalCoefficientProposal.ToJson(reg, set, records);
        var md = DecimalCoefficientProposal.ToMarkdown(reg, set, records);
        var other = Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL_WRITE") == "1")
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V1.json"), json);
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V1.md"), md);
            return;
        }
        Assert.Equal(json, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V1.json")).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V1.md")).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void TheSecondEditionBuiltOnRegistryVersion4IsDeterministicAndTheCommittedCopiesAreTheOnesARunProduces()
    {
        var (reg, set, records) = Load(4);
        var json = DecimalCoefficientProposal.ToJson(reg, set, records);
        var md = DecimalCoefficientProposal.ToMarkdown(reg, set, records, 2);
        var other = Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL2_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL2_WRITE") == "1")
        {
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V2.json"), json);
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V2.md"), md);
            return;
        }
        Assert.Equal(json, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V2.json")).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V2.md")).ReplaceLineEndings("\n"));
        // The registry of version 4 and the proposal of edition 2 refer to each other: the proposal carries the hash of the inferences it was built from.
        Assert.Contains(reg.Manifest.Files["inferences.json"], json);
    }

    [Fact]
    public void TheThirdEditionBuiltOnRegistryVersion5IsDeterministicAndTheCommittedCopiesAreTheOnesARunProduces()
    {
        var (reg, set, records) = Load(5);
        var json = DecimalCoefficientProposal.ToJson(reg, set, records);
        var md = DecimalCoefficientProposal.ToMarkdown(reg, set, records, 3);
        var other = Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL3_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL3_WRITE") == "1")
        {
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V3.json"), json);
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V3.md"), md);
            return;
        }
        Assert.Equal(json, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V3.json")).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V3.md")).ReplaceLineEndings("\n"));
        Assert.Contains(reg.Manifest.Files["inferences.json"], json);
    }

    [Fact]
    public void TheFourthEditionBuiltOnRegistryVersion6IsDeterministicAndTheCommittedCopiesAreTheOnesARunProduces()
    {
        var (reg, set, records) = Load(6);
        var json = DecimalCoefficientProposal.ToJson(reg, set, records);
        var md = DecimalCoefficientProposal.ToMarkdown(reg, set, records, 4);
        var other = Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL4_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL4_WRITE") == "1")
        {
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V4.json"), json);
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V4.md"), md);
            return;
        }
        Assert.Equal(json, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V4.json")).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V4.md")).ReplaceLineEndings("\n"));
        Assert.Contains(reg.Manifest.Files["inferences.json"], json);
    }

    [Fact]
    public void TheFourthEditionProposesNoChangeBecauseNoRelationWithASufficientFoundationMovesAndNeedsNoHold()
    {
        var (reg, set, records) = Load(6);
        // The seated calf raises: the trial points to about 0.4 of the standing change for the whole triceps surae, not to 0.7; the foundation of the value is Weak.
        foreach (var id in new[] { "INF-seated-calf-raise-Calves", "INF-seated-dumbbell-calf-raise-Calves" })
        {
            var inf = reg.Inferences.Single(i => i.Id == id);
            Assert.Equal("Weak", inf.Foundation);
            var r = records.Single(x => $"INF-{x.ExerciseId}-{x.Group}" == id);
            Assert.Equal(r.LegacyValue, r.ProposedValue);
        }
        Assert.Equal(0, records.Count(r => r.ProposedValue != r.LegacyValue));
        Assert.DoesNotContain(set.Proposals, p => p.Decision == "ProposeChange");
        // The hold of the second round is not what keeps any value in this edition: a relation with a sufficient foundation never carries it.
        Assert.DoesNotContain(reg.Inferences, i => i.Flags.Contains("extrapolation-held") && ProposalRules.EligibleFoundations.Contains(i.Foundation));
        // The rule, the thresholds and the bands are those of F12.3.
        Assert.Equal(["Solid", "Reasonable"], ProposalRules.EligibleFoundations);
    }

    [Fact]
    public void TheFifthEditionBuiltOnRegistryVersion7IsDeterministicAndTheCommittedCopiesAreTheOnesARunProduces()
    {
        var (reg, set, records) = Load(7);
        var json = DecimalCoefficientProposal.ToJson(reg, set, records);
        var md = DecimalCoefficientProposal.ToMarkdown(reg, set, records, 5);
        var other = Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL5_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL5_WRITE") == "1")
        {
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V5.json"), json);
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V5.md"), md);
            return;
        }
        Assert.Equal(json, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V5.json")).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V5.md")).ReplaceLineEndings("\n"));
        Assert.Contains(reg.Manifest.Files["inferences.json"], json);
    }

    [Fact]
    public void TheFifthEditionProposesNoChangeKeepsEveryInheritedValueAndTheRuleIsTheOneOfF123()
    {
        var (reg, set, records) = Load(7);
        Assert.Equal(0, records.Count(r => r.ProposedValue != r.LegacyValue));
        Assert.DoesNotContain(set.Proposals, p => p.Decision == "ProposeChange");
        Assert.Equal(["Solid", "Reasonable"], ProposalRules.EligibleFoundations);
        Assert.Equal((0.7m, 1.0m), ProposalRules.Band("Principal"));
        Assert.Equal((0.5m, 0.6m), ProposalRules.Band("RelevantSynergist"));
        Assert.Equal((0.1m, 0.4m), ProposalRules.Band("Marginal"));
        Assert.Null(ProposalRules.Band("Unknown"));          // Unknown is not zero: it has no band and its legacy value stays
        foreach (var r in records.Where(r => r.Class == "Unknown")) Assert.Equal(r.LegacyValue, r.ProposedValue);
        // The owner's decision on the seated calf raises: 1.0 stays, 0.7 is withdrawn, 0.4 is not adopted.
        foreach (var id in new[] { "seated-calf-raise", "seated-dumbbell-calf-raise" })
        {
            var r = records.Single(x => x.ExerciseId == id && x.Group == "Calves");
            Assert.Equal(1.0m, r.LegacyValue); Assert.Equal(1.0m, r.ProposedValue);
            Assert.Contains("owner-decision-2026-12-25", reg.Inferences.Single(i => i.Id == $"INF-{id}-Calves").Flags);
        }
    }

    [Fact]
    public void TheSixthEditionBuiltOnRegistryVersion8IsDeterministicAndTheCommittedCopiesAreTheOnesARunProduces()
    {
        var (reg, set, records) = Load(8);
        var json = DecimalCoefficientProposal.ToJson(reg, set, records);
        var md = DecimalCoefficientProposal.ToMarkdown(reg, set, records, 6);
        var other = Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL6_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL6_WRITE") == "1")
        {
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V6.json"), json);
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V6.md"), md);
            return;
        }
        Assert.Equal(json, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V6.json")).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V6.md")).ReplaceLineEndings("\n"));
        Assert.Contains(reg.Manifest.Files["inferences.json"], json);
    }

    [Fact]
    public void TheSixthEditionProposesNoChangeAndKeepsEveryInheritedValueAndTheRuleIsTheOneOfF123()
    {
        var (reg, set, records) = Load(8);
        Assert.Equal(0, records.Count(r => r.ProposedValue != r.LegacyValue));
        Assert.DoesNotContain(set.Proposals, p => p.Decision == "ProposeChange");
        Assert.Equal(["Solid", "Reasonable"], ProposalRules.EligibleFoundations);
        Assert.Equal((0.7m, 1.0m), ProposalRules.Band("Principal"));
        Assert.Equal((0.5m, 0.6m), ProposalRules.Band("RelevantSynergist"));
        Assert.Equal((0.1m, 0.4m), ProposalRules.Band("Marginal"));
        Assert.Null(ProposalRules.Band("Unknown"));
        foreach (var r in records.Where(r => r.Class == "Unknown")) Assert.Equal(r.LegacyValue, r.ProposedValue);
        foreach (var id in new[] { "seated-calf-raise", "seated-dumbbell-calf-raise" })
        {
            var r = records.Single(x => x.ExerciseId == id && x.Group == "Calves");
            Assert.Equal(1.0m, r.LegacyValue); Assert.Equal(1.0m, r.ProposedValue);
        }
    }

    [Fact]
    public void TheSeventhEditionBuiltOnRegistryVersion9IsDeterministicAndTheCommittedCopiesAreTheOnesARunProduces()
    {
        var (reg, set, records) = Load(9);
        var json = DecimalCoefficientProposal.ToJson(reg, set, records);
        var md = DecimalCoefficientProposal.ToMarkdown(reg, set, records, 7);
        var other = Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL7_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL7_WRITE") == "1")
        {
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V7.json"), json);
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V7.md"), md);
            return;
        }
        Assert.Equal(json, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V7.json")).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V7.md")).ReplaceLineEndings("\n"));
        Assert.Contains(reg.Manifest.Files["inferences.json"], json);
    }

    [Fact]
    public void TheSeventhEditionProposesNoChangeAndKeepsEveryInheritedValueAndTheRuleIsTheOneOfF123()
    {
        var (reg, set, records) = Load(9);
        Assert.Equal(0, records.Count(r => r.ProposedValue != r.LegacyValue));
        Assert.DoesNotContain(set.Proposals, p => p.Decision == "ProposeChange");
        Assert.Equal(["Solid", "Reasonable"], ProposalRules.EligibleFoundations);
        Assert.Equal((0.7m, 1.0m), ProposalRules.Band("Principal"));
        Assert.Equal((0.5m, 0.6m), ProposalRules.Band("RelevantSynergist"));
        Assert.Equal((0.1m, 0.4m), ProposalRules.Band("Marginal"));
        Assert.Null(ProposalRules.Band("Unknown"));
        foreach (var r in records.Where(r => r.Class == "Unknown")) Assert.Equal(r.LegacyValue, r.ProposedValue);
        foreach (var id in new[] { "seated-calf-raise", "seated-dumbbell-calf-raise" })
        {
            var r = records.Single(x => x.ExerciseId == id && x.Group == "Calves");
            Assert.Equal(1.0m, r.LegacyValue); Assert.Equal(1.0m, r.ProposedValue);
        }
    }

    [Fact]
    public void TheEighthEditionBuiltOnRegistryVersion10IsDeterministicAndTheCommittedCopiesAreTheOnesARunProduces()
    {
        var (reg, set, records) = Load(10);
        var json = DecimalCoefficientProposal.ToJson(reg, set, records);
        var md = DecimalCoefficientProposal.ToMarkdown(reg, set, records, 8);
        var other = Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL8_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DECIMALPROPOSAL8_WRITE") == "1")
        {
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V8.json"), json);
            File.WriteAllText(Path.Combine(Folder, "COEFFICIENTS-V8.md"), md);
            return;
        }
        Assert.Equal(json, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V8.json")).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(Path.Combine(Folder, "COEFFICIENTS-V8.md")).ReplaceLineEndings("\n"));
        Assert.Contains(reg.Manifest.Files["inferences.json"], json);
    }

    [Fact]
    public void TheEighthEditionProposesNoChangeAndKeepsEveryInheritedValueAndTheRuleIsTheOneOfF123()
    {
        var (reg, set, records) = Load(10);
        Assert.Equal(0, records.Count(r => r.ProposedValue != r.LegacyValue));
        Assert.DoesNotContain(set.Proposals, p => p.Decision == "ProposeChange");
        Assert.Equal(["Solid", "Reasonable"], ProposalRules.EligibleFoundations);
        Assert.Equal((0.7m, 1.0m), ProposalRules.Band("Principal"));
        Assert.Equal((0.5m, 0.6m), ProposalRules.Band("RelevantSynergist"));
        Assert.Equal((0.1m, 0.4m), ProposalRules.Band("Marginal"));
        Assert.Null(ProposalRules.Band("Unknown"));
        foreach (var r in records.Where(r => r.Class == "Unknown")) Assert.Equal(r.LegacyValue, r.ProposedValue);
        foreach (var id in new[] { "seated-calf-raise", "seated-dumbbell-calf-raise" })
        {
            var r = records.Single(x => x.ExerciseId == id && x.Group == "Calves");
            Assert.Equal(1.0m, r.LegacyValue); Assert.Equal(1.0m, r.ProposedValue);
        }
    }

    [Fact]
    public void TheLedgerOfWithdrawnValuesIsDeterministicTiesEveryWithdrawalToAnEarlierEditionAndKeepsTheLegacyValue()
    {
        var md = WithdrawnValues.ToMarkdown();
        var json = WithdrawnValues.ToJson();
        var other = Environment.GetEnvironmentVariable("TRAZO_WITHDRAWN_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_WITHDRAWN_WRITE") == "1")
        {
            File.WriteAllText(Path.Combine(Folder, "WITHDRAWN-VALUES.json"), json);
            File.WriteAllText(Path.Combine(Folder, "WITHDRAWN-VALUES.md"), md);
            return;
        }
        Assert.Equal(json, File.ReadAllText(Path.Combine(Folder, "WITHDRAWN-VALUES.json")).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(Path.Combine(Folder, "WITHDRAWN-VALUES.md")).ReplaceLineEndings("\n"));
        var rows = WithdrawnValues.Rows();
        Assert.Equal(["seated-calf-raise/Calves", "seated-dumbbell-calf-raise/Calves"], rows.Select(r => $"{r.ExerciseId}/{r.Group}").OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.All(rows, r => { Assert.Equal(1.0m, r.CurrentValue); Assert.Equal(0.7m, r.WithdrawnValue); Assert.NotEmpty(r.Editions); });
    }

    [Fact]
    public void AnExtrapolationTheReviewHeldProposesNoChangeAndNoOtherRuleOrThresholdWasTouched()
    {
        var (reg, set, records) = Load(5);
        var held = reg.Inferences.Where(i => i.Flags.Contains("extrapolation-held")).ToList();
        Assert.Equal(["INF-seated-dumbbell-calf-raise-Calves"], held.Select(i => i.Id).ToArray());
        foreach (var h in held)
        {
            var r = records.Single(x => $"INF-{x.ExerciseId}-{x.Group}" == h.Id);
            Assert.Equal(r.LegacyValue, r.ProposedValue);                 // the legacy value stays
            Assert.NotEqual(nameof(RelationStatus.ProposedNew), r.Status);
            Assert.Contains(h.EvidenceIds, id => reg.Evidence.First(e => e.Id == id).Nature == "Indirect");   // the link stays as context
        }
        // The same relation without the hold would have been proposed: the hold is the only reason (the rule itself is unchanged).
        var without = reg.Inferences.Select(i => i.Id == "INF-seated-dumbbell-calf-raise-Calves" ? i with { Flags = i.Flags.Where(f => f != "extrapolation-held").ToList() } : i).ToList();
        var regWithout = new EvidenceRegistryData { Manifest = reg.Manifest, Sources = reg.Sources, Evidence = reg.Evidence, Inferences = without, RawFiles = reg.RawFiles };
        Assert.Equal("ProposeChange", ProposalSet.Derive(regWithout).Proposals.Single(p => p.InferenceId == "INF-seated-dumbbell-calf-raise-Calves").Decision);
        Assert.Equal(["Solid", "Reasonable"], ProposalRules.EligibleFoundations);
    }

    [Fact]
    public void EveryRelationHasOneRecordAndTheValuesAreTenthsThatTheRuleAllows()
    {
        foreach (var version in new[] { 5, 6, 7, 8, 9, 10 })
        {
        var (reg, set, records) = Load(version);
        Assert.Equal(reg.Inferences.Count, records.Count);
        Assert.Equal(records.Count, records.Select(r => (r.ExerciseId, r.Group)).Distinct().Count());
        foreach (var r in records)
        {
            foreach (var v in new[] { r.LegacyValue, r.ProposedValue, r.ReferenceValue, r.SufficientOnlyValue })
                if (v is { } x) Assert.True(Trazo.Training.MuscleContribution.OnScale(x), $"{r.ExerciseId}/{r.Group}: {x}");
            Assert.False(string.IsNullOrWhiteSpace(r.Reason));
            Assert.False(string.IsNullOrWhiteSpace(r.Justification));
            // The owner's rule: only a sufficiently founded relation changes, and nothing unknown becomes zero.
            if (r.ProposedValue != r.LegacyValue) Assert.Equal(nameof(RelationStatus.ProposedNew), r.Status);
            if (r.ProposedValue != r.LegacyValue) Assert.Contains(r.Foundation, ProposalRules.EligibleFoundations);
            if (r.Class == "Unknown") Assert.Equal(r.LegacyValue, r.ProposedValue);
            if (r.Status == nameof(RelationStatus.NotEvaluable)) Assert.Equal(r.LegacyValue, r.ProposedValue);
            // The sufficient-only variant never moves a relation whose foundation is insufficient.
            if (r.SufficientOnlyValue != r.LegacyValue) Assert.Contains(r.Foundation, ProposalRules.EligibleFoundations);
            // Confidence is a label of the foundation, never a coefficient.
            Assert.Equal(DecimalCoefficientProposal.Confidence(r.Foundation), r.Confidence);
        }
        Assert.Empty(set.ApprovedValues().Where(p => p.Value != set.Inputs.First(i => (i.ExerciseId, i.Group) == p.Key).LegacyValue));
        }
    }
}
