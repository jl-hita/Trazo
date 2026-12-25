using System.Globalization;
using System.Text;
using System.Text.Json;
using Trazo.UnitTests.Planning;

namespace Trazo.UnitTests.EngineConfig.EvidenceRegistry;

// F12.3 (research and review scope): a deterministic, explicit rule from inference to a coefficient PROPOSAL. A proposal is not an approved value and an approved value is not an
// activated one: this code touches no engine configuration, publishes nothing and cannot change set 1.

public sealed record ProposalInput(string ExerciseId, string Group, decimal? LegacyValue, decimal[]? PlausibleRange, decimal? ReferenceValue);

public sealed record Proposal(string Id, string InferenceId, string ExerciseId, string Group, string Class, string Foundation, decimal? LegacyValue, decimal? ReferenceValue,
    decimal? ProposedValue, string Decision, List<string> Reasons, decimal[]? PlausibleRange, string? ValueChoice, string State, string Hash);

public sealed record ReviewApproval(string ProposalId, string ProposalHash, string Reviewer, string ReviewedOn, string Decision, string? Note);

public static class ProposalRules
{
    public static readonly string[] EligibleFoundations = ["Solid", "Reasonable"];   // owner's threshold: Weak and Insufficient never modify a value
    /// <summary>
    /// An inference is traceable when at least one linked evidence is Direct or Indirect and comes from a source graded Moderate or High.
    /// A review may record that an Indirect link is an extrapolation too far to move a value (flag <c>extrapolation-held</c>): the link stays in the registry as context, the inference is not traceable and the rule proposes no change.
    /// </summary>
    public static bool Traceable(EvidenceRegistryData reg, RegistryInference inf) => !inf.Flags.Contains("extrapolation-held") && inf.EvidenceIds.Any(id =>
    {
        var e = reg.Evidence.First(x => x.Id == id);
        return e.Nature is "Direct" or "Indirect" && SourceGrading.Grade(reg.Sources.First(s => s.Id == e.SourceId)).QualityTier is "Moderate" or "High";
    });

    public static readonly string[] Decisions = ["Retain", "ProposeChange", "NotEligible", "NotEvaluable", "Contradiction", "PendingReview"];

    /// <summary>Band of values (tenths) each class may take. Principal is not necessarily 1.0, a synergist has no universal value, Marginal is not zero, Unknown has no band.</summary>
    public static (decimal Lo, decimal Hi)? Band(string cls) => cls switch
    {
        "Principal" => (0.7m, 1.0m), "RelevantSynergist" => (0.5m, 0.6m), "Marginal" => (0.1m, 0.4m), "NotInvolved" => (0m, 0m), _ => null
    };

    public static string ClassOf(decimal v) => v >= 0.7m ? "Principal" : v >= 0.5m ? "RelevantSynergist" : v > 0m ? "Marginal" : "NotInvolved";

    public static Proposal Derive(RegistryInference inf, ProposalInput input, string registryInferencesHash, bool traceable, string[]? eligible = null)
    {
        eligible ??= EligibleFoundations;
        var reasons = new List<string>();
        decimal? proposed = input.LegacyValue; string decision; string? choice = null;
        bool differs = input.ReferenceValue is { } rv && input.LegacyValue is { } lv && rv != lv;
        if (inf.CatalogStatus == "OutsideModel") { decision = "NotEvaluable"; reasons.Add("OUTSIDE_MODEL"); }
        else if (!eligible.Contains(inf.Foundation))
        {
            decision = "NotEligible"; reasons.Add("FOUNDATION_BELOW_THRESHOLD");
            if (input.LegacyValue is null) reasons.Add("NEW_RELATION_NO_LEGACY");
            if (differs) reasons.Add("REFERENCE_VALUE_NOT_APPLIED");
        }
        else if (inf.Class == "Unknown") { decision = "NotEligible"; reasons.Add("CLASS_UNKNOWN"); }
        else if (input.LegacyValue is null) { decision = "PendingReview"; reasons.Add("NEW_RELATION_NEEDS_REVIEW"); proposed = null; }
        else if (ClassOf(input.LegacyValue.Value) != inf.Class) { decision = "Contradiction"; reasons.Add("CLASS_CONTRADICTS_LEGACY"); }
        else if (input.PlausibleRange is not { Length: 2 } r) { decision = "Retain"; reasons.Add("NO_PLAUSIBLE_RANGE"); }
        else if (input.LegacyValue >= r[0] && input.LegacyValue <= r[1])
        {
            decision = "Retain"; reasons.Add("LEGACY_INSIDE_RANGE");   // the evidence cannot tell the legacy value from its neighbours inside the range
            if (differs) reasons.Add("REFERENCE_VALUE_NOT_APPLIED");
        }
        else
        {
            var value = input.ReferenceValue is { } v && v >= r[0] && v <= r[1] ? v : (input.LegacyValue < r[0] ? r[0] : r[1]);
            choice = value == input.ReferenceValue ? "ReasonedByProposal20261220" : "RangeEdge";
            var band = Band(inf.Class);
            if (!traceable) { decision = "PendingReview"; reasons.Add("NO_TRACEABLE_SOURCE"); choice = null; value = input.LegacyValue.Value; }   // a change must trace to a graded source, not to reasoning alone
            else if (band is null || value < band.Value.Lo || value > band.Value.Hi) { decision = "Contradiction"; reasons.Add("VALUE_OUTSIDE_CLASS_BAND"); choice = null; }
            else { decision = "ProposeChange"; reasons.Add("LEGACY_OUTSIDE_RANGE"); proposed = value; }
            if (decision == "PendingReview") proposed = input.LegacyValue;
        }
        var id = $"PRP-{inf.ExerciseId}-{inf.Group}";
        var hash = EvidenceRegistryData.Sha256OfText(string.Create(CultureInfo.InvariantCulture, $"{id}|{decision}|{proposed}|{input.LegacyValue}|{string.Join(',', reasons)}|{registryInferencesHash}"));
        return new Proposal(id, inf.Id, inf.ExerciseId, inf.Group, inf.Class, inf.Foundation, input.LegacyValue, input.ReferenceValue, proposed, decision, reasons, input.PlausibleRange, choice, "Proposed", hash);
    }
}

public sealed class ProposalSet
{
    public required string RegistryInferencesHash { get; init; }
    public required List<ProposalInput> Inputs { get; init; }
    public required List<Proposal> Proposals { get; init; }
    public required List<ReviewApproval> Approvals { get; init; }

    public static string Folder() => Path.Combine(EvidenceRegistryData.Folder(), "proposals");
    private static readonly JsonSerializerOptions Opt = new() { PropertyNameCaseInsensitive = true, WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static List<ProposalInput> LoadInputs()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder(), "inputs.json"), Encoding.UTF8));
        return doc.RootElement.GetProperty("relations").EnumerateArray().Select(e => new ProposalInput(
            e.GetProperty("exerciseId").GetString()!, e.GetProperty("group").GetString()!,
            e.GetProperty("legacyValue").ValueKind == JsonValueKind.Null ? null : Math.Round(e.GetProperty("legacyValue").GetDecimal(), 1),
            e.GetProperty("plausibleRange").ValueKind == JsonValueKind.Null ? null : e.GetProperty("plausibleRange").EnumerateArray().Select(x => Math.Round(x.GetDecimal(), 1)).ToArray(),
            e.GetProperty("referenceValue").ValueKind == JsonValueKind.Null ? null : Math.Round(e.GetProperty("referenceValue").GetDecimal(), 1))).ToList();
    }

    public static ProposalSet Derive(EvidenceRegistryData reg, string[]? eligible = null)
    {
        var inputs = LoadInputs().ToDictionary(i => (i.ExerciseId, i.Group));
        var hash = reg.Manifest.Files["inferences.json"];
        var props = reg.Inferences.OrderBy(i => i.Id, StringComparer.Ordinal).Select(i => ProposalRules.Derive(i, inputs[(i.ExerciseId, i.Group)], hash, ProposalRules.Traceable(reg, i), eligible)).ToList();
        return new ProposalSet { RegistryInferencesHash = hash, Inputs = inputs.Values.OrderBy(i => i.ExerciseId, StringComparer.Ordinal).ThenBy(i => i.Group, StringComparer.Ordinal).ToList(), Proposals = props, Approvals = LoadApprovals() };
    }

    public static List<ReviewApproval> LoadApprovals()
    {
        var path = Path.Combine(Folder(), "approvals.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
        return doc.RootElement.GetProperty("approvals").Deserialize<List<ReviewApproval>>(Opt)!;
    }

    public string ToJson() => JsonSerializer.Serialize(new { schemaVersion = 1, proposalSetVersion = 1, registryVersion = 1, registryInferencesHash = RegistryInferencesHash,
        rule = "F12.3-1: foundation Solid or Reasonable is the minimum; a change is proposed only when the legacy value lies outside the plausible range and the evidence traces to a source graded Moderate or High; otherwise the legacy value is retained.",
        proposals = Proposals }, Opt).ReplaceLineEndings("\n") + "\n";

    /// <summary>Legacy values, changed only where a reviewer approved a proposal whose hash still matches. Nothing is approved in version 1.</summary>
    public Dictionary<(string, string), decimal> ApprovedValues()
    {
        var result = Inputs.Where(i => i.LegacyValue is not null).ToDictionary(i => (i.ExerciseId, i.Group), i => i.LegacyValue!.Value);
        foreach (var a in Approvals.Where(a => a.Decision == "Approved"))
        {
            var p = Proposals.FirstOrDefault(x => x.Id == a.ProposalId);
            if (p is { Decision: "ProposeChange", ProposedValue: { } v } && p.Hash == a.ProposalHash) result[(p.ExerciseId, p.Group)] = v;
        }
        return result;
    }

    public List<string> Validate(IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> catalogValues)
    {
        var p = new List<string>();
        foreach (var g in Proposals.GroupBy(x => x.Id).Where(g => g.Count() > 1)) p.Add($"duplicate proposal {g.Key}");
        foreach (var x in Proposals)
        {
            if (!ProposalRules.Decisions.Contains(x.Decision)) p.Add($"{x.Id}: decision {x.Decision}");
            if (x.State != "Proposed") p.Add($"{x.Id}: a proposal is never born approved or active (state {x.State})");
            if (x.ProposedValue is { } v && (v < 0 || v > 1 || Math.Round(v, 1) != v)) p.Add($"{x.Id}: value {v} is not a tenth in [0, 1]");
            if (x.Decision is "NotEligible" or "NotEvaluable" or "Retain" && x.ProposedValue != x.LegacyValue) p.Add($"{x.Id}: {x.Decision} must keep the legacy value");
            if (x.Reasons.Contains("FOUNDATION_BELOW_THRESHOLD") && ProposalRules.EligibleFoundations.Contains(x.Foundation)) p.Add($"{x.Id}: eligible foundation reported as below threshold");
            if (x.Decision == "ProposeChange" && !ProposalRules.EligibleFoundations.Contains(x.Foundation)) p.Add($"{x.Id}: a {x.Foundation} foundation cannot modify a value");
            if (x.Class == "Unknown" && x.ProposedValue != x.LegacyValue) p.Add($"{x.Id}: an unknown class never produces a value");
            if (x.LegacyValue is { } l && catalogValues.TryGetValue(x.ExerciseId, out var cv) && cv.TryGetValue(x.Group, out var c) && c != l) p.Add($"{x.Id}: legacy value {l} differs from the catalog's {c}");
            if (x.LegacyValue is { } l2 && !catalogValues.ContainsKey(x.ExerciseId) && x.Decision != "NotEvaluable") p.Add($"{x.Id}: exercise unknown to the catalog");
        }
        foreach (var a in Approvals)
        {
            var pr = Proposals.FirstOrDefault(x => x.Id == a.ProposalId);
            if (pr is null) { p.Add($"approval of unknown proposal {a.ProposalId}"); continue; }
            if (pr.Hash != a.ProposalHash) p.Add($"approval of {a.ProposalId} refers to another version of the proposal");
            if (a.Decision is not ("Approved" or "Rejected")) p.Add($"approval of {a.ProposalId}: decision {a.Decision}");
            if (string.IsNullOrWhiteSpace(a.Reviewer) || !DateOnly.TryParse(a.ReviewedOn, CultureInfo.InvariantCulture, out _)) p.Add($"approval of {a.ProposalId}: reviewer and date are required");
            if (a.Decision == "Approved" && pr.Decision != "ProposeChange") p.Add($"approval of {a.ProposalId}: only a proposed change can be approved");
        }
        return p;
    }
}
