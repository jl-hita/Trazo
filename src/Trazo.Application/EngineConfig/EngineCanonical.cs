using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Trazo.Application.EngineConfig;

/// <summary>
/// The canonical form of the content of the engine configuration, and its hash. Keys are written in ordinal order, there are no
/// spaces, numbers have one spelling and the text is UTF-8, so equal content always gives equal bytes and an equal hash,
/// whatever order or runtime produced it.
/// </summary>
public static class EngineCanonical
{
    private static readonly JsonSerializerOptions Text = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Sha256Hex(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    public static string Quote(string value) => JsonSerializer.Serialize(value, Text);

    public static string Number(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>{"k":v,...} with the keys in ordinal order; the values are already canonical fragments.</summary>
    public static string Object(IEnumerable<KeyValuePair<string, string>> members) =>
        "{" + string.Join(",", members.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => Quote(m.Key) + ":" + m.Value)) + "}";
}

/// <summary>
/// What a contribution set declares for one muscle of one exercise WITHOUT a number (D-129). A number is the fifth answer (an explicit coefficient, zero included) and is not in this list.
/// Whether the muscle is not declared at all is the sixth, and it is the absence of a row, never one of these.
/// </summary>
public enum ContributionDeclaration
{
    /// <summary>The model states the muscle takes no part. For the engine it reads as an explicit zero; it is kept apart from a numeric zero so the set says WHY there is no number.</summary>
    NotParticipating,
    /// <summary>The muscle takes part and the model has no reliable magnitude: nothing is counted, nothing is invented, the default of the lists does not apply.</summary>
    ParticipatesMagnitudeNotEstimated,
    /// <summary>It is not known whether the muscle takes part: nothing is counted, it is not a zero and the default of the lists does not apply.</summary>
    ParticipationUnknown
}

/// <summary>The only spellings a stored set may use for a declaration. Anything else is refused by the reader, never mapped to the nearest meaning.</summary>
public static class ContributionDeclarations
{
    public const string NotParticipating = "notParticipating";
    public const string ParticipatesMagnitudeNotEstimated = "participatesMagnitudeNotEstimated";
    public const string ParticipationUnknown = "participationUnknown";

    public static string Name(ContributionDeclaration declaration) => declaration switch
    {
        ContributionDeclaration.NotParticipating => NotParticipating,
        ContributionDeclaration.ParticipatesMagnitudeNotEstimated => ParticipatesMagnitudeNotEstimated,
        ContributionDeclaration.ParticipationUnknown => ParticipationUnknown,
        _ => throw new ArgumentOutOfRangeException(nameof(declaration))
    };

    public static bool TryParse(string? name, out ContributionDeclaration declaration)
    {
        switch (name)
        {
            case NotParticipating: declaration = ContributionDeclaration.NotParticipating; return true;
            case ParticipatesMagnitudeNotEstimated: declaration = ContributionDeclaration.ParticipatesMagnitudeNotEstimated; return true;
            case ParticipationUnknown: declaration = ContributionDeclaration.ParticipationUnknown; return true;
            default: declaration = default; return false;
        }
    }
}

/// <summary>A stored contribution set that this reader cannot read as it is written. It is raised, never repaired: there is no fallback to a number, a default or a guess.</summary>
public sealed class ContributionContentException(string message) : FormatException(message);

/// <summary>
/// What the engine reads of a muscle-contribution set: for each exercise, a value per muscle group (the numbers) and, optionally, a declaration per muscle group that has no number (the states, D-129).
/// A muscle may have a number or a declaration, never both; a muscle with neither is not declared, which is not a zero. The states section is written only when there is one, so the canonical form
/// and the hash of every set without it are the ones they always had.
/// </summary>
public sealed record ContributionSetContent(
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> Exercises,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, ContributionDeclaration>>? States = null)
{
    public bool HasStates => States?.Any(e => e.Value.Count > 0) == true;

    /// <summary>Whether the set says anything about the exercise: a number or a declaration.</summary>
    public bool Knows(string exerciseId) => Exercises.ContainsKey(exerciseId) || (States?.ContainsKey(exerciseId) ?? false);

    /// <summary>The muscles of the exercise with the given declaration, in ordinal order.</summary>
    public IReadOnlyList<string> Declared(string exerciseId, ContributionDeclaration declaration) =>
        States is not null && States.TryGetValue(exerciseId, out var values)
            ? values.Where(v => v.Value == declaration).Select(v => v.Key).Order(StringComparer.Ordinal).ToList() : [];

    public string ToCanonicalJson()
    {
        var sections = new List<KeyValuePair<string, string>>
        {
            new("exercises", EngineCanonical.Object(Exercises.Select(e =>
                new KeyValuePair<string, string>(e.Key, EngineCanonical.Object(e.Value.Select(v => new KeyValuePair<string, string>(v.Key, EngineCanonical.Number(v.Value))))))))
        };
        if (HasStates)
            sections.Add(new("states", EngineCanonical.Object(States!.Where(e => e.Value.Count > 0).Select(e =>
                new KeyValuePair<string, string>(e.Key, EngineCanonical.Object(e.Value.Select(v =>
                    new KeyValuePair<string, string>(v.Key, EngineCanonical.Quote(ContributionDeclarations.Name(v.Value))))))))));
        return EngineCanonical.Object(sections);
    }

    public string Hash() => EngineCanonical.Sha256Hex(ToCanonicalJson());

    /// <summary>
    /// Reads stored content. A repeated exercise or group is an error of the content, not something to resolve silently. Content that is not in the vocabulary (a section nobody defined, a declaration with
    /// another spelling, a number where a declaration goes) raises <see cref="ContributionContentException"/>: the reader never ignores a part of what it was given.
    /// </summary>
    public static ContributionSetContent Parse(string json, out IReadOnlyList<string> duplicates)
    {
        var repeated = new List<string>();
        var result = new Dictionary<string, IReadOnlyDictionary<string, decimal>>(StringComparer.Ordinal);
        Dictionary<string, IReadOnlyDictionary<string, ContributionDeclaration>>? states = null;
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object) throw new ContributionContentException("the content is not an object");
        foreach (var section in document.RootElement.EnumerateObject())
            if (section.Name is not ("exercises" or "states")) throw new ContributionContentException($"unknown section '{section.Name}'");
        foreach (var exercise in document.RootElement.GetProperty("exercises").EnumerateObject())
        {
            var values = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var group in exercise.Value.EnumerateObject())
                if (!values.TryAdd(group.Name, group.Value.GetDecimal())) repeated.Add($"{exercise.Name}/{group.Name}");
            if (!result.TryAdd(exercise.Name, values)) repeated.Add(exercise.Name);
        }
        if (document.RootElement.TryGetProperty("states", out var stateSection))
        {
            states = new Dictionary<string, IReadOnlyDictionary<string, ContributionDeclaration>>(StringComparer.Ordinal);
            foreach (var exercise in stateSection.EnumerateObject())
            {
                var declared = new Dictionary<string, ContributionDeclaration>(StringComparer.Ordinal);
                foreach (var group in exercise.Value.EnumerateObject())
                {
                    if (group.Value.ValueKind != JsonValueKind.String || !ContributionDeclarations.TryParse(group.Value.GetString(), out var declaration))
                        throw new ContributionContentException($"{exercise.Name}/{group.Name}: '{group.Value}' is not a declaration this reader knows");
                    if (!declared.TryAdd(group.Name, declaration)) repeated.Add($"state {exercise.Name}/{group.Name}");
                }
                if (!states.TryAdd(exercise.Name, declared)) repeated.Add($"state {exercise.Name}");
            }
        }
        duplicates = repeated;
        return new ContributionSetContent(result, states);
    }
}

/// <summary>The legacy priority of every exercise (what the catalog and Android call <c>selectionPriority</c>) and its lift specificity.</summary>
public sealed record PriorityModelContent(IReadOnlyDictionary<string, int> LegacyPriority, IReadOnlyDictionary<string, string> LiftSpecificity, ObjectivePriorityContent? Objective = null)
{
    /// <summary>The objective section is written only when there is one, so the canonical form (and the hash) of every model without it is the one it always had.</summary>
    public string ToCanonicalJson() => EngineCanonical.Object([
        new("legacyPriority", EngineCanonical.Object(LegacyPriority.Select(p => new KeyValuePair<string, string>(p.Key, p.Value.ToString(CultureInfo.InvariantCulture))))),
        new("liftSpecificity", EngineCanonical.Object(LiftSpecificity.Select(p => new KeyValuePair<string, string>(p.Key, EngineCanonical.Quote(p.Value)))))
        , .. Objective is null ? [] : new[] { new KeyValuePair<string, string>("objectivePriorities", Objective.ToCanonicalJson()) }]);

    public string Hash() => EngineCanonical.Sha256Hex(ToCanonicalJson());

    public static PriorityModelContent Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        return new PriorityModelContent(
            root.GetProperty("legacyPriority").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32(), StringComparer.Ordinal),
            root.GetProperty("liftSpecificity").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? "", StringComparer.Ordinal),
            root.TryGetProperty("objectivePriorities", out var o)
                ? new ObjectivePriorityContent(
                    o.GetProperty("setId").GetString()!, o.GetProperty("ruleVersion").GetString()!, o.GetProperty("setHash").GetString()!,
                    o.GetProperty("contributionSetHash").GetString()!, o.GetProperty("catalogHash").GetString()!, o.GetProperty("cells").GetString()!)
                : null);
    }
}

/// <summary>The parameters of a selection rule. Rule 0 describes the code of the engine as it is; it does not replace it.</summary>
public sealed record SelectionRuleContent(string Rule, string EngineVersion, IReadOnlyDictionary<string, string> Parameters)
{
    public const string LegacyName = "legacy";

    public string ToCanonicalJson() => EngineCanonical.Object([
        new("engineVersion", EngineCanonical.Quote(EngineVersion)),
        new("parameters", EngineCanonical.Object(Parameters.Select(p => new KeyValuePair<string, string>(p.Key, EngineCanonical.Quote(p.Value))))),
        new("rule", EngineCanonical.Quote(Rule))]);

    public string Hash() => EngineCanonical.Sha256Hex(ToCanonicalJson());

    public static SelectionRuleContent Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        return new SelectionRuleContent(
            root.GetProperty("rule").GetString() ?? "", root.GetProperty("engineVersion").GetString() ?? "",
            root.GetProperty("parameters").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? "", StringComparer.Ordinal));
    }

    /// <summary>Rule 0: the selection of engine 0.42.0, written down. The first four are constants of the code (a test checks the two it can reach).</summary>
    public static SelectionRuleContent Legacy(string engineVersion) => new(LegacyName, engineVersion, new Dictionary<string, string>
    {
        ["poolPriorityWindow"] = "20", ["rotationPoolSize"] = "3", ["tieBreak"] = "fnv1a-avalanche",
        ["strengthBarbellBonus"] = "12", ["strengthBreadthBonusMax"] = "4", ["tolerancePriorityPenalty"] = "30"
    });
}

/// <summary>The manifest, without what does not identify it (when it was written, by whom, why). Its hash is the identity of the configuration.</summary>
public sealed record EngineConfigManifest(
    int ConfigId, int SchemaVersion, int ContributionSet, int PriorityModel, int SelectionRule, string EngineMin, int? ParentConfigId, string ChangeKind)
{
    public const int CurrentSchemaVersion = 1;
    public const int LegacyConfigId = 1;
    public static readonly string[] ChangeKinds = ["legacy", "selection", "priorities", "coefficients", CatalogAdditionKind];

    /// <summary>
    /// The only kind that may move the contribution set and the priority model in the same step, because adding an exercise needs both. It is not a loophole in V-E05: the
    /// validator accepts it only when the content proves that nothing existing changed (<see cref="CatalogAdditionValidator"/>) and the selection rule did not move. The name
    /// says what it does (it adds to the catalog) and not how big it is; "extension" was rejected because it would also describe changing what is already there.
    /// </summary>
    public const string CatalogAdditionKind = "catalog_addition";

    public string ToCanonicalJson() => EngineCanonical.Object([
        new("changeKind", EngineCanonical.Quote(ChangeKind)), new("configId", ConfigId.ToString(CultureInfo.InvariantCulture)),
        new("contributionSet", ContributionSet.ToString(CultureInfo.InvariantCulture)), new("engineMin", EngineCanonical.Quote(EngineMin)),
        new("parentConfigId", ParentConfigId?.ToString(CultureInfo.InvariantCulture) ?? "null"),
        new("priorityModel", PriorityModel.ToString(CultureInfo.InvariantCulture)),
        new("schemaVersion", SchemaVersion.ToString(CultureInfo.InvariantCulture)),
        new("selectionRule", SelectionRule.ToString(CultureInfo.InvariantCulture))]);

    public string Hash() => EngineCanonical.Sha256Hex(ToCanonicalJson());

    /// <summary>
    /// The engine the legacy configuration was sealed with. It is part of the hashes of its rule and manifest, which production already
    /// holds, so it does not follow the version of the running engine.
    /// </summary>
    public const string LegacyEngineVersion = "0.42.0";

    /// <summary>The configuration that reproduces engine 0.42.0 exactly: set 1, model 0, rule 0.</summary>
    public static EngineConfigManifest Legacy(string engineVersion) => new(LegacyConfigId, CurrentSchemaVersion, 1, 0, 0, engineVersion, null, "legacy");
}
