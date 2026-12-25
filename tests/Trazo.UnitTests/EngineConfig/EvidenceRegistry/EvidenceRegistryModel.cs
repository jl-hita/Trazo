using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Trazo.UnitTests.EngineConfig.EvidenceRegistry;

// F12.2 research registry: Evidence -> Inference -> (future) Coefficient proposal. It is DATA under docs/muscle-evidence-registry, independent of the selection engine, the priority model
// and the productive coefficients; this code only reads it, checks it and writes reports from it. Nothing here reaches production.

public sealed record RegistrySource(string Id, string? Authors, int? Year, string? Title, string? Journal, string? Doi, string? Pmid, string? StudyType, string? Population,
    List<string> Dimensions, string TextAccess, string? TextAccessNote, string? PublicationState, string? ObservedResult, string? Limitations, string? VerifiedOn, string Language, string Identification);

public sealed record RegistryEvidence(string Id, string SourceId, string ExerciseId, string Group, string Dimension, string Nature, string DocumentConsulted,
    string? Population, string? Design, string Supports, string GradedBy, string ReviewState);

public sealed record RegistryInference(string Id, string ExerciseId, string Group, string? Family, string? ResearchLevel, string CatalogStatus, string Class, string? ClassHint, string Foundation,
    string EvidenceState, List<string> EvidenceIds, List<string> RelevantDimensionsLacking, bool AnatomyReasoningUsed, string Basis, string? Limitations, List<string> Flags,
    JsonElement? CoefficientProposal, string ReviewState, int RegistryVersion, string EvaluatedOn);

public sealed record RegistryManifest(int RegistryVersion, int SchemaVersion, string CreatedOn, string Basis, bool CoefficientsIncluded, Dictionary<string, string> Files,
    Dictionary<string, int> Counts);

public sealed class EvidenceRegistryData
{
    public static readonly string[] Dimensions = ["LongitudinalHypertrophy", "Emg", "Biomechanics", "RomMuscleLength", "ResistanceProfile", "Loadability", "AnatomyFunction", "VariantParticularity", "Context"];
    public static readonly string[] Natures = ["Direct", "Indirect", "Inferred", "AbsentNotLocated", "NotEvaluated"];
    public static readonly string[] Classes = ["Principal", "RelevantSynergist", "Marginal", "NotInvolved", "Unknown"];
    public static readonly string[] Foundations = ["Solid", "Reasonable", "Weak", "Insufficient"];
    public static readonly string[] Accesses = ["FullText", "PartialText", "AbstractOnly", "MetadataOnly", "Secondary", "NotRead"];
    public static readonly string[] CatalogStatuses = ["InCatalog", "ProposedNewRelation", "OutsideModel"];

    public required RegistryManifest Manifest { get; init; }
    public required List<RegistrySource> Sources { get; init; }
    public required List<RegistryEvidence> Evidence { get; init; }
    public required List<RegistryInference> Inferences { get; init; }
    public required Dictionary<string, string> RawFiles { get; init; }

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static string Folder() => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "muscle-evidence-registry");

    /// <summary>The registry as it was in an earlier version (kept under history/ so the reports built on it stay reproducible); the current one when the version is the current one.</summary>
    public static EvidenceRegistryData LoadVersion(int registryVersion) =>
        registryVersion is 3 or 4 or 5 or 6 or 7 or 8 or 9 ? Load(Path.Combine(Folder(), "history", $"registry-v{registryVersion}")) : Load();

    public static EvidenceRegistryData Load(string? folder = null)
    {
        folder ??= Folder();
        string Text(string n) => File.ReadAllText(Path.Combine(folder, n), Encoding.UTF8);
        var raw = new Dictionary<string, string>();
        foreach (var n in new[] { "sources.json", "evidence.json", "inferences.json" }) raw[n] = Text(n);
        return new EvidenceRegistryData
        {
            Manifest = JsonSerializer.Deserialize<RegistryManifest>(Text("registry.json"), Json)!,
            Sources = JsonSerializer.Deserialize<List<RegistrySource>>(raw["sources.json"], Json)!,
            Evidence = JsonSerializer.Deserialize<List<RegistryEvidence>>(raw["evidence.json"], Json)!,
            Inferences = JsonSerializer.Deserialize<List<RegistryInference>>(raw["inferences.json"], Json)!,
            RawFiles = raw
        };
    }

    public static string Sha256OfText(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\n")))).ToLowerInvariant();
}

/// <summary>The integrity rules of the registry. It reports every problem and repairs nothing.</summary>
public static class EvidenceRegistryValidator
{
    private static readonly Regex DoiFormat = new(@"^10\.\d{4,9}/\S+$", RegexOptions.Compiled);
    private static readonly Regex PmidFormat = new(@"^\d{1,9}$", RegexOptions.Compiled);
    private static readonly Regex SourceId = new(@"^(REF|RX)-\d{4}$", RegexOptions.Compiled);

    /// <param name="catalog">exercise id -> groups it relates to in the operational catalog (read only; never copied into the registry)</param>
    public static List<string> Validate(EvidenceRegistryData r, IReadOnlyDictionary<string, IReadOnlySet<string>> catalog, bool checkManifest = true)
    {
        var p = new List<string>();
        void Dup<T>(IEnumerable<T> ids, string what) { foreach (var g in ids.GroupBy(x => x).Where(g => g.Count() > 1)) p.Add($"duplicate {what} id {g.Key}"); }
        Dup(r.Sources.Select(s => s.Id), "source"); Dup(r.Evidence.Select(e => e.Id), "evidence"); Dup(r.Inferences.Select(i => i.Id), "inference");
        Dup(r.Inferences.Select(i => (i.ExerciseId, i.Group)), "relation");

        var sources = r.Sources.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
        var evidence = r.Evidence.GroupBy(e => e.Id).ToDictionary(g => g.Key, g => g.First());
        foreach (var s in r.Sources)
        {
            if (!SourceId.IsMatch(s.Id)) p.Add($"source {s.Id}: id format");
            if (!EvidenceRegistryData.Accesses.Contains(s.TextAccess)) p.Add($"source {s.Id}: text access '{s.TextAccess}' is not a known state");
            if (s.Year is { } y && (y < 1950 || y > 2027)) p.Add($"source {s.Id}: year {y}");
            if (s.Doi is not null && !DoiFormat.IsMatch(s.Doi)) p.Add($"source {s.Id}: DOI format");
            if (s.Pmid is not null && !PmidFormat.IsMatch(s.Pmid)) p.Add($"source {s.Id}: PMID format");
            var identified = s.Doi is not null || s.Pmid is not null;
            if (identified != (s.Identification == "Verified")) p.Add($"source {s.Id}: identification '{s.Identification}' does not match its DOI/PMID");
            if (s.Dimensions.Count == 0 || s.Dimensions.Any(d => !EvidenceRegistryData.Dimensions.Contains(d))) p.Add($"source {s.Id}: dimensions");
            // A source never described as read beyond what was read: the note must not claim more than the normalised state.
            if (s.TextAccess is "AbstractOnly" or "MetadataOnly" or "NotRead" && s.TextAccessNote is not null && s.TextAccessNote.StartsWith("Texto completo", StringComparison.Ordinal)) p.Add($"source {s.Id}: note says full text, state says {s.TextAccess}");
        }

        foreach (var e in r.Evidence)
        {
            if (!sources.TryGetValue(e.SourceId, out var s)) { p.Add($"evidence {e.Id}: unknown source {e.SourceId}"); continue; }
            if (s.Identification != "Verified") p.Add($"evidence {e.Id}: source {s.Id} cannot be identified, so it cannot back evidence");
            if (e.DocumentConsulted != s.TextAccess) p.Add($"evidence {e.Id}: document consulted '{e.DocumentConsulted}' differs from the source's '{s.TextAccess}'");
            if (!EvidenceRegistryData.Dimensions.Contains(e.Dimension)) p.Add($"evidence {e.Id}: dimension {e.Dimension}");
            if (!EvidenceRegistryData.Natures.Contains(e.Nature) || e.Nature == "AbsentNotLocated") p.Add($"evidence {e.Id}: nature {e.Nature}");
            if (e.Nature is "Direct" or "Indirect" && s.TextAccess is "MetadataOnly" or "NotRead") p.Add($"evidence {e.Id}: graded {e.Nature} from a source of which only {s.TextAccess} was read");
            var inf = r.Inferences.FirstOrDefault(i => i.Id == e.Supports);
            if (inf is null) p.Add($"evidence {e.Id}: supports unknown inference {e.Supports}");
            else if (inf.ExerciseId != e.ExerciseId || inf.Group != e.Group) p.Add($"evidence {e.Id}: relation differs from the inference's");
            else if (!inf.EvidenceIds.Contains(e.Id)) p.Add($"evidence {e.Id}: not listed by the inference it supports");
        }

        foreach (var i in r.Inferences)
        {
            if (i.Id != $"INF-{i.ExerciseId}-{i.Group}") p.Add($"inference {i.Id}: id is not derived from its relation");
            if (!EvidenceRegistryData.Classes.Contains(i.Class)) p.Add($"inference {i.Id}: class {i.Class}");
            if (!EvidenceRegistryData.Foundations.Contains(i.Foundation)) p.Add($"inference {i.Id}: foundation {i.Foundation}");
            if (!EvidenceRegistryData.Natures.Contains(i.EvidenceState)) p.Add($"inference {i.Id}: evidence state {i.EvidenceState}");
            if (!EvidenceRegistryData.CatalogStatuses.Contains(i.CatalogStatus)) p.Add($"inference {i.Id}: catalog status {i.CatalogStatus}");
            var inCatalog = catalog.TryGetValue(i.ExerciseId, out var groups) && groups.Contains(i.Group);
            if (i.CatalogStatus == "InCatalog" && !inCatalog) p.Add($"inference {i.Id}: the relation is not in the catalog");
            if (i.CatalogStatus == "ProposedNewRelation" && inCatalog) p.Add($"inference {i.Id}: marked as a new relation but it already exists");
            if (i.CatalogStatus == "OutsideModel" && i.Class != "Unknown") p.Add($"inference {i.Id}: outside the model but classified");
            var links = i.EvidenceIds.Select(id => evidence.GetValueOrDefault(id)).ToList();
            if (links.Any(l => l is null)) { p.Add($"inference {i.Id}: unknown evidence id"); continue; }
            if (links.Any(l => l!.ExerciseId != i.ExerciseId || l.Group != i.Group)) p.Add($"inference {i.Id}: evidence of another relation");
            var dims = links.Select(l => l!.Dimension).ToHashSet();
            var best = links.Any(l => l!.Nature == "Direct") ? "Direct" : links.Any(l => l!.Nature == "Indirect") ? "Indirect" : links.Count > 0 ? "NotEvaluated" : i.AnatomyReasoningUsed ? "Inferred" : "AbsentNotLocated";
            if (best != i.EvidenceState) p.Add($"inference {i.Id}: evidence state {i.EvidenceState} but the evidence says {best}");
            // Absence of evidence is a state of its own: it never becomes "does not take part".
            if (i.Class == "NotInvolved" && (i.EvidenceState is "AbsentNotLocated" or "NotEvaluated" || i.Foundation == "Insufficient")) p.Add($"inference {i.Id}: absence of evidence read as no participation");
            if (i.Foundation == "Insufficient" && i.Class != "Unknown") p.Add($"inference {i.Id}: an insufficient foundation must keep the uncertainty (class Unknown)");
            if (i.Class == "Principal" && dims.Count > 0 && dims.IsSubsetOf(new[] { "Emg" })) p.Add($"inference {i.Id}: EMG alone cannot declare a principal role");
            if (i.Foundation == "Solid" && !links.Any(l => l!.Dimension == "LongitudinalHypertrophy" && l.Nature == "Direct")) p.Add($"inference {i.Id}: a solid foundation needs direct longitudinal hypertrophy evidence");
            if (!dims.Contains("LongitudinalHypertrophy") && !i.RelevantDimensionsLacking.Contains("LongitudinalHypertrophy")) p.Add($"inference {i.Id}: lacks longitudinal hypertrophy evidence but does not say so");
            if (i.CoefficientProposal is { ValueKind: not JsonValueKind.Null }) p.Add($"inference {i.Id}: carries a coefficient proposal (the registry assigns no values)");
        }

        if (checkManifest)
        {
            if (r.Manifest.CoefficientsIncluded) p.Add("manifest declares coefficients");
            if (r.Manifest.Counts["sources"] != r.Sources.Count || r.Manifest.Counts["evidence"] != r.Evidence.Count || r.Manifest.Counts["inferences"] != r.Inferences.Count) p.Add("manifest counts differ from the files");
            foreach (var (name, hash) in r.Manifest.Files)
                if (EvidenceRegistryData.Sha256OfText(r.RawFiles[name]) != hash) p.Add($"manifest hash of {name} differs from the file");
        }
        return p;
    }
}
