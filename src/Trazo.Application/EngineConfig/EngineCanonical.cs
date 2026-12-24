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

/// <summary>What the engine reads of a muscle-contribution set: for each exercise, a value per muscle group.</summary>
public sealed record ContributionSetContent(IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> Exercises)
{
    public string ToCanonicalJson() => EngineCanonical.Object([new("exercises", EngineCanonical.Object(Exercises.Select(e =>
        new KeyValuePair<string, string>(e.Key, EngineCanonical.Object(e.Value.Select(v =>
            new KeyValuePair<string, string>(v.Key, EngineCanonical.Number(v.Value))))))))]);

    public string Hash() => EngineCanonical.Sha256Hex(ToCanonicalJson());

    /// <summary>Reads stored content. A repeated exercise or group is an error of the content, not something to resolve silently.</summary>
    public static ContributionSetContent Parse(string json, out IReadOnlyList<string> duplicates)
    {
        var repeated = new List<string>();
        var result = new Dictionary<string, IReadOnlyDictionary<string, decimal>>(StringComparer.Ordinal);
        using var document = JsonDocument.Parse(json);
        foreach (var exercise in document.RootElement.GetProperty("exercises").EnumerateObject())
        {
            var values = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var group in exercise.Value.EnumerateObject())
                if (!values.TryAdd(group.Name, group.Value.GetDecimal())) repeated.Add($"{exercise.Name}/{group.Name}");
            if (!result.TryAdd(exercise.Name, values)) repeated.Add(exercise.Name);
        }
        duplicates = repeated;
        return new ContributionSetContent(result);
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
    public static readonly string[] ChangeKinds = ["legacy", "selection", "priorities", "coefficients"];

    public string ToCanonicalJson() => EngineCanonical.Object([
        new("changeKind", EngineCanonical.Quote(ChangeKind)), new("configId", ConfigId.ToString(CultureInfo.InvariantCulture)),
        new("contributionSet", ContributionSet.ToString(CultureInfo.InvariantCulture)), new("engineMin", EngineCanonical.Quote(EngineMin)),
        new("parentConfigId", ParentConfigId?.ToString(CultureInfo.InvariantCulture) ?? "null"),
        new("priorityModel", PriorityModel.ToString(CultureInfo.InvariantCulture)),
        new("schemaVersion", SchemaVersion.ToString(CultureInfo.InvariantCulture)),
        new("selectionRule", SelectionRule.ToString(CultureInfo.InvariantCulture))]);

    public string Hash() => EngineCanonical.Sha256Hex(ToCanonicalJson());

    /// <summary>The configuration that reproduces engine 0.42.0 exactly: set 1, model 0, rule 0.</summary>
    public static EngineConfigManifest Legacy(string engineVersion) => new(LegacyConfigId, CurrentSchemaVersion, 1, 0, 0, engineVersion, null, "legacy");
}
