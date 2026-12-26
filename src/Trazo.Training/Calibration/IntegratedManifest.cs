using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Trazo.Training.Calibration;

// The integrated configuration manifest, schema 2 (F12.18). The manifest of schema 1 names a numeric contribution set, a priority model and a selection rule by number. Schema 2 adds the companion of the
// numeric set (participation, magnitude, resolution, evidence, potential, references) with its identifier, version, schema and hash, and states the hash of every component it names, so that the whole
// configuration can be checked and recovered without trusting a pointer.
//
// Nothing here reads a database, writes anything or is read by the generator: the reader works on a component source that is handed to it (a verified snapshot), and a configuration that fails to read
// is reported as failed. There is no fallback to the current configuration: the caller decides what to do with a failure, and the reader never substitutes a reading of its own.

/// <summary>A component of a configuration named by number and by the hash of its sealed content.</summary>
public sealed record ComponentRef(int Id, string Hash);

/// <summary>The companion of the numeric set as the manifest names it: identifier, version, schema and the hash of its canonical text.</summary>
public sealed record CompanionRef(string Id, int Version, string Schema, string Hash);

public sealed record IntegratedManifest(
    int ConfigId, int SchemaVersion, ComponentRef ContributionSet, ComponentRef PriorityModel, ComponentRef SelectionRule, CompanionRef? Companion,
    string EngineMin, int? ParentConfigId, string ChangeKind)
{
    public const int CurrentSchemaVersion = 2;
    /// <summary>The schema that has no companion. A manifest of this schema is read as it always was.</summary>
    public const int LegacySchemaVersion = 1;

    private static string E(string? s) => s is null ? "-" : s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("|", "\\|", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);
    private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary>The identity of the configuration. Every field that changes what is read is in it, in a fixed order.</summary>
    public string ToCanonicalText() => string.Join("\n",
        $"integrated-manifest/{I(SchemaVersion)}",
        $"config|{I(ConfigId)}|{E(ChangeKind)}|{E(EngineMin)}|{(ParentConfigId is { } p ? I(p) : "-")}",
        $"contributionSet|{I(ContributionSet.Id)}|{E(ContributionSet.Hash)}",
        $"priorityModel|{I(PriorityModel.Id)}|{E(PriorityModel.Hash)}",
        $"selectionRule|{I(SelectionRule.Id)}|{E(SelectionRule.Hash)}",
        Companion is null ? "companion|-" : $"companion|{E(Companion.Id)}|{I(Companion.Version)}|{E(Companion.Schema)}|{E(Companion.Hash)}") + "\n";

    public string Hash() => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ToCanonicalText()))).ToLowerInvariant();
}

/// <summary>A numeric contribution set as a source hands it over: its number, the hash it was sealed with and its values (exercise to muscle to value; an explicit zero is a zero).</summary>
public sealed record NumericSetComponent(
    int Id, string Hash, IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> Values,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? States = null);

/// <summary>
/// The spellings a numeric set uses to declare, for one muscle of one exercise, what it has no number for (D-129). They are the ones the engine's reader accepts (<c>ContributionDeclarations</c> in the application);
/// a test keeps the two lists equal, because this layer cannot reference that one.
/// </summary>
public static class DeclaredStates
{
    public const string NotParticipating = "notParticipating";
    public const string ParticipatesMagnitudeNotEstimated = "participatesMagnitudeNotEstimated";
    public const string ParticipationUnknown = "participationUnknown";
    public static readonly IReadOnlyList<string> All = [NotParticipating, ParticipatesMagnitudeNotEstimated, ParticipationUnknown];

    /// <summary>The declaration a companion relation without a number projects to, or null when the relation has a number (or says something no declaration can carry).</summary>
    public static string? For(RelationEstimate relation)
    {
        if (relation.Magnitude is not null) return null;
        if (relation.Participation == MuscleParticipation.Unknown) return ParticipationUnknown;
        if (relation.Participation == MuscleParticipation.NotInvolved) return NotParticipating;
        return relation.Resolution == MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable ? ParticipatesMagnitudeNotEstimated : null;
    }
}

/// <summary>A companion as it is stored: the identifier and version it is stored under, the hash it was stored with and its canonical text.</summary>
public sealed record StoredCompanion(string Id, int Version, string StoredHash, string CanonicalText);

public sealed record CatalogComponent(string CatalogId, IReadOnlyList<ShadowCatalogEntry> Entries);

/// <summary>
/// Where the reader finds the components. An implementation may be a verified snapshot, a test double or, later, a database reader; the reader depends on nothing else.
/// A component that is not there is reported as <c>null</c>; an implementation that cannot read throws and the reader reports the failure.
/// </summary>
public interface ICalibrationComponentSource
{
    NumericSetComponent? ContributionSet(int id);
    string? PriorityModelHash(int id);
    string? SelectionRuleHash(int id);
    StoredCompanion? Companion(string id, int version);
    CatalogComponent Catalog();
}

/// <summary>An immutable source built from values; it is what a verified snapshot of a configuration is.</summary>
public sealed class SnapshotComponentSource : ICalibrationComponentSource
{
    private readonly Dictionary<int, NumericSetComponent> sets = [];
    private readonly Dictionary<int, string> models = [];
    private readonly Dictionary<int, string> rules = [];
    private readonly Dictionary<(string, int), StoredCompanion> companions = [];
    private readonly CatalogComponent catalog;

    public SnapshotComponentSource(IEnumerable<NumericSetComponent> numericSets, IReadOnlyDictionary<int, string> priorityModelHashes, IReadOnlyDictionary<int, string> selectionRuleHashes,
        IEnumerable<StoredCompanion> storedCompanions, CatalogComponent catalog)
    {
        foreach (var s in numericSets) sets[s.Id] = s;
        foreach (var m in priorityModelHashes) models[m.Key] = m.Value;
        foreach (var r in selectionRuleHashes) rules[r.Key] = r.Value;
        foreach (var c in storedCompanions) companions[(c.Id, c.Version)] = c;
        this.catalog = catalog;
    }

    public NumericSetComponent? ContributionSet(int id) => sets.GetValueOrDefault(id);
    public string? PriorityModelHash(int id) => models.GetValueOrDefault(id);
    public string? SelectionRuleHash(int id) => rules.GetValueOrDefault(id);
    public StoredCompanion? Companion(string id, int version) => companions.GetValueOrDefault((id, version));
    public CatalogComponent Catalog() => catalog;
}

public enum ReadingMode
{
    /// <summary>Schema 1: no companion exists. The configuration is read as it always was and nothing newer is applied to it.</summary>
    LegacyNumericOnly,
    /// <summary>Schema 2 with a companion: the numeric set and its scientific states are read together.</summary>
    Integrated,
    /// <summary>The reading failed; no component is exposed.</summary>
    Failed
}

public sealed record ReadingFinding(string Severity, string Code, string Subject, string Message);

/// <summary>The outcome of reading a manifest. When it is not valid no component is exposed at all: a half-read configuration is not a configuration.</summary>
public sealed record IntegratedConfigReading(
    IntegratedManifest Manifest, ReadingMode Mode, NumericSetComponent? Numeric, RelationEstimateSet? Companion, IReadOnlyList<ReadingFinding> Findings)
{
    public bool Valid => Mode != ReadingMode.Failed;

    /// <summary>For a caller that cannot continue without a configuration: it gets the reading or an exception that names every error. It never gets a substitute.</summary>
    public IntegratedConfigReading RequireValid() => Valid
        ? this
        : throw new InvalidOperationException("the configuration could not be read: " + string.Join("; ", Findings.Where(f => f.Severity == "error").Select(f => $"{f.Code} {f.Subject}: {f.Message}")));
}

public static class IntegratedConfigReader
{
    public const string Version = "integrated-reader-1";

    /// <summary>
    /// Reads and validates a configuration. Codes: M01 schema; M02 numeric set missing; M03 its hash; M04 priority model; M05 selection rule; M06 incomplete companion reference; M07 companion missing;
    /// M08 stored hash differs from the declared one; M09 the text does not hash to the stored hash (altered after sealing); M10 companion schema; M11 companion unreadable; M12 companion invalid;
    /// M13 companion bound to another numeric set; M14 numeric set and scientific states disagree; M15 catalogue integrity; M16 the source failed.
    /// </summary>
    public static IntegratedConfigReading Read(IntegratedManifest manifest, ICalibrationComponentSource source)
    {
        var findings = new List<ReadingFinding>();
        void Error(string code, string subject, string message) => findings.Add(new("error", code, subject, message));
        NumericSetComponent? numeric = null; RelationEstimateSet? companion = null;
        try
        {
            if (manifest.SchemaVersion is not (IntegratedManifest.LegacySchemaVersion or IntegratedManifest.CurrentSchemaVersion))
            {
                Error("M01", "manifest", $"schema {manifest.SchemaVersion} is not supported (this reader reads 1 and 2)");
                return Fail(manifest, findings);
            }
            if (manifest.SchemaVersion == IntegratedManifest.LegacySchemaVersion && manifest.Companion is not null)
                Error("M01", "manifest", "a schema 1 manifest cannot name a companion");

            numeric = source.ContributionSet(manifest.ContributionSet.Id);
            if (numeric is null) Error("M02", $"contributionSet {manifest.ContributionSet.Id}", "the numeric contribution set does not exist");
            else if (!string.Equals(numeric.Hash, manifest.ContributionSet.Hash, StringComparison.Ordinal)) Error("M03", $"contributionSet {manifest.ContributionSet.Id}", "the hash of the set is not the one the manifest names");
            if (source.PriorityModelHash(manifest.PriorityModel.Id) is not { } modelHash) Error("M04", $"priorityModel {manifest.PriorityModel.Id}", "the priority model does not exist");
            else if (!string.Equals(modelHash, manifest.PriorityModel.Hash, StringComparison.Ordinal)) Error("M04", $"priorityModel {manifest.PriorityModel.Id}", "the hash of the model is not the one the manifest names");
            if (source.SelectionRuleHash(manifest.SelectionRule.Id) is not { } ruleHash) Error("M05", $"selectionRule {manifest.SelectionRule.Id}", "the selection rule does not exist");
            else if (!string.Equals(ruleHash, manifest.SelectionRule.Hash, StringComparison.Ordinal)) Error("M05", $"selectionRule {manifest.SelectionRule.Id}", "the hash of the rule is not the one the manifest names");

            var catalog = source.Catalog();
            if (numeric is not null) CatalogIntegrity(numeric, catalog, findings);
            if (numeric is not null) StatesIntegrity(numeric, manifest, findings);

            if (manifest.Companion is { } reference)
            {
                companion = ReadCompanion(source, reference, numeric, catalog, findings);
                if (companion is not null && numeric is not null) Coherence(numeric, companion, findings);
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // A source that cannot be read is a failure of the reading, never a reason to read something else.
            Error("M16", "source", e.GetType().Name + ": " + e.Message);
        }

        if (findings.Any(f => f.Severity == "error")) return Fail(manifest, findings);
        var mode = manifest.Companion is null ? ReadingMode.LegacyNumericOnly : ReadingMode.Integrated;
        if (mode == ReadingMode.LegacyNumericOnly)
            findings.Add(new("info", "M00", "manifest", "no companion: the configuration is read as it was written, nothing newer is applied to it"));
        return new IntegratedConfigReading(manifest, mode, numeric, companion, findings);
    }

    private static IntegratedConfigReading Fail(IntegratedManifest manifest, List<ReadingFinding> findings) => new(manifest, ReadingMode.Failed, null, null, findings);

    private static RelationEstimateSet? ReadCompanion(ICalibrationComponentSource source, CompanionRef reference, NumericSetComponent? numeric, CatalogComponent catalog, List<ReadingFinding> findings)
    {
        void Error(string code, string subject, string message) => findings.Add(new("error", code, subject, message));
        var subject = $"companion {reference.Id} v{reference.Version}";
        if (string.IsNullOrWhiteSpace(reference.Id) || reference.Version < 1 || string.IsNullOrWhiteSpace(reference.Schema) || string.IsNullOrWhiteSpace(reference.Hash))
        {
            Error("M06", "companion", "the reference is incomplete: identifier, version, schema and hash are all required");
            return null;
        }
        if (source.Companion(reference.Id, reference.Version) is not { } stored) { Error("M07", subject, "the companion does not exist"); return null; }
        if (!string.Equals(stored.StoredHash, reference.Hash, StringComparison.Ordinal)) { Error("M08", subject, "the hash the companion was stored with is not the one the manifest names"); return null; }
        var textHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stored.CanonicalText))).ToLowerInvariant();
        if (!string.Equals(textHash, stored.StoredHash, StringComparison.Ordinal)) { Error("M09", subject, "the stored text does not hash to the stored hash: it was altered after sealing"); return null; }
        if (!string.Equals(reference.Schema, RelationEstimateSet.SchemaId, StringComparison.Ordinal) || !stored.CanonicalText.StartsWith(reference.Schema + "\n", StringComparison.Ordinal))
        { Error("M10", subject, $"the schema {reference.Schema} is not the one this reader supports ({RelationEstimateSet.SchemaId}) or the text is not written in it"); return null; }
        RelationEstimateSet parsed;
        try { parsed = RelationEstimateSet.Parse(stored.CanonicalText); }
        catch (FormatException e) { Error("M11", subject, e.Message); return null; }
        if (!string.Equals(parsed.Hash(), reference.Hash, StringComparison.Ordinal)) { Error("M11", subject, "the companion does not read back to the text it was sealed with"); return null; }
        foreach (var problem in parsed.Validate()) Error("M12", subject, problem);
        if (numeric is not null)
        {
            if (parsed.ProjectedContributionSetHash is null) Error("M13", subject, "the companion is not bound to any numeric set");
            else if (!string.Equals(parsed.ProjectedContributionSetHash, numeric.Hash, StringComparison.Ordinal)) Error("M13", subject, "the companion is bound to another numeric set than the one the manifest names");
        }
        var known = catalog.Entries.Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal);
        foreach (var exercise in parsed.Relations.Select(r => r.ExerciseId).Distinct(StringComparer.Ordinal).Where(e => !known.Contains(e)))
            Error("M15", exercise, "the companion holds an exercise the catalogue does not have");
        return parsed;
    }

    /// <summary>
    /// The declarations of a numeric set (D-129). M17: a set with declarations may only be named by a manifest that has a companion, because the companion is where the science behind a declaration lives
    /// (a schema 1 manifest, and a schema 2 manifest without a companion, read a set that has none). M18: a declaration the reader does not know is refused, not mapped to the nearest meaning.
    /// M19: a muscle with a number and a declaration is two answers to one question. Nothing is repaired: the configuration fails.
    /// </summary>
    private static void StatesIntegrity(NumericSetComponent numeric, IntegratedManifest manifest, List<ReadingFinding> findings)
    {
        if (numeric.States is not { Count: > 0 } states) return;
        if (manifest.Companion is null)
            findings.Add(new("error", "M17", $"contributionSet {numeric.Id}", "the set declares muscles without a number and the manifest names no companion that says why"));
        foreach (var (exercise, declared) in states.OrderBy(x => x.Key, StringComparer.Ordinal))
            foreach (var (muscle, state) in declared.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                if (!DeclaredStates.All.Contains(state)) findings.Add(new("error", "M18", $"{exercise}/{muscle}", $"'{state}' is not a declaration this reader knows"));
                if (numeric.Values.TryGetValue(exercise, out var values) && values.ContainsKey(muscle)) findings.Add(new("error", "M19", $"{exercise}/{muscle}", "the muscle has a number and a declaration"));
            }
    }

    private static void CatalogIntegrity(NumericSetComponent numeric, CatalogComponent catalog, List<ReadingFinding> findings)
    {
        var known = catalog.Entries.Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal);
        foreach (var exercise in numeric.Values.Keys.OrderBy(x => x, StringComparer.Ordinal).Where(e => !known.Contains(e)))
            findings.Add(new("error", "M15", exercise, "the numeric set holds an exercise the catalogue does not have"));
    }

    /// <summary>
    /// The numeric set and the scientific states must tell the same story. A relation with a number must carry the same number; a relation that does not participate must not carry one; an explicit zero must not
    /// contradict a participation; a number the companion does not declare for an exercise it covers is undeclared. A participation without a magnitude may keep its historical number (the explicit fallback)
    /// and that is reported, because a consumer must know it is a historical value and not an estimate. An absent numeric relation is never read as zero.
    /// </summary>
    private static void Coherence(NumericSetComponent numeric, RelationEstimateSet companion, List<ReadingFinding> findings)
    {
        var covered = companion.Relations.Select(r => r.ExerciseId).ToHashSet(StringComparer.Ordinal);
        var declared = new HashSet<(string, string)>();
        var fallback = 0;
        var silent = 0;
        string? StateOf(string exercise, string muscle) =>
            numeric.States is not null && numeric.States.TryGetValue(exercise, out var d) && d.TryGetValue(muscle, out var s) ? s : null;
        foreach (var r in companion.Relations.Where(r => r.Portion is null))
        {
            declared.Add((r.ExerciseId, r.Muscle));
            var has = numeric.Values.TryGetValue(r.ExerciseId, out var muscles) && muscles.TryGetValue(r.Muscle, out var value);
            var number = has ? muscles![r.Muscle] : (decimal?)null;
            var id = $"{r.ExerciseId}/{r.Muscle}";
            // D-129: the declaration of the numeric set must be the one the companion's science projects to, relation by relation; a declaration the companion does not back, or one that says something else, fails.
            var state = StateOf(r.ExerciseId, r.Muscle);
            var expected = DeclaredStates.For(r);
            if (state is not null && state != expected)
                findings.Add(new("error", "M14", id, $"the numeric set declares '{state}' and the companion's relation projects to {(expected is null ? "a number or to nothing" : $"'{expected}'")}"));
            else if (state is null && expected is not null && !has) silent++;
            if (r.Magnitude is { } m)
            {
                if (number != m.Value) findings.Add(new("error", "M14", id, $"the companion says {m.Value.ToString("0.0", CultureInfo.InvariantCulture)} and the numeric set {(number is { } n ? n.ToString("0.0", CultureInfo.InvariantCulture) : "nothing")}"));
            }
            else if (r.Participation == MuscleParticipation.NotInvolved)
            {
                if (number is > 0m) findings.Add(new("error", "M14", id, "the muscle is reasoned as not involved and the numeric set gives it a number"));
            }
            else if (r.Resolution == MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable)
            {
                // Participates (or is indicated to) and the magnitude is not estimable: the numeric set may keep its historical number, which is then a fallback and not an estimate.
                if (number == 0m && r.Participation is MuscleParticipation.Principal or MuscleParticipation.RelevantSynergist) findings.Add(new("error", "M14", id, "an explicit zero contradicts a participation that is shown"));
                else if (number is > 0m) fallback++;
            }
            else if (r.Participation is MuscleParticipation.Principal or MuscleParticipation.RelevantSynergist)
            {
                if (number == 0m) findings.Add(new("error", "M14", id, "an explicit zero contradicts a participation that is shown"));
            }
            else if (number is > 0m)
                findings.Add(new("warning", "M14", id, "the participation is unknown and the numeric set holds a number the companion does not value"));
        }
        if (numeric.States is not null)
            foreach (var (exercise, states) in numeric.States.OrderBy(x => x.Key, StringComparer.Ordinal))
                foreach (var muscle in states.Keys.OrderBy(x => x, StringComparer.Ordinal))
                    if (!companion.Relations.Any(r => r.ExerciseId == exercise && r.Muscle == muscle && r.Portion is null))
                        findings.Add(new("error", "M14", $"{exercise}/{muscle}", "the numeric set declares a state the companion does not hold"));
        foreach (var (exercise, muscles) in numeric.Values.OrderBy(x => x.Key, StringComparer.Ordinal))
            foreach (var (muscle, value) in muscles.OrderBy(x => x.Key, StringComparer.Ordinal))
                if (value > 0m && covered.Contains(exercise) && !declared.Contains((exercise, muscle)) && !companion.Relations.Any(r => r.ExerciseId == exercise && r.Muscle == muscle))
                    findings.Add(new("error", "M14", $"{exercise}/{muscle}", "the numeric set holds a number the companion does not declare"));
        // M20 (a warning, by design under the historical fallback): a relation the companion cannot give a number has neither a number nor a declaration in the numeric set, so an engine that reads only the set would
        // fall back to the defaults of the catalog lists for it. Zero of them is one of the conditions to leave the fallback.
        if (silent > 0) findings.Add(new("warning", "M20", "companion", $"{silent} relations have no number and no declaration in the numeric set: the engine would read them with the defaults of the lists"));
        if (fallback > 0) findings.Add(new("info", "M14", "companion", $"{fallback} relations participate without a magnitude and keep their historical number as an explicit fallback"));
    }
}
