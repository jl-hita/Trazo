using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trazo.Application.Planning;

/// <summary>How a stored set of engine facts reads: nothing stored, valid, or stored but not understood (never turned into an answer).</summary>
public enum EngineFactsReadState { Absent, Valid, Unreadable }

public sealed record EngineFactsReading(EngineFactsReadState State, EngineSelectionFacts? Facts, string? Problem);

/// <summary>
/// The stored form of <see cref="EngineSelectionFacts"/> (schema <see cref="Schema"/>). A closed reader: an unknown field, a wrong type or an unknown schema is "unreadable" and
/// the explanation then says "not recorded"; the facts are never completed or guessed. An aspect that is absent in the JSON is null (the engine recorded nothing for it).
/// </summary>
public static class EngineFactsStore
{
    public const string Schema = "engine-facts/1";
    public const int SchemaVersion = 1;
    private static readonly string[] Aspects = ["intrinsicPriority", "programmaticNeed", "choiceAgainstOthers", "constraints", "continuity"];
    private static readonly string[] Allowed = ["schema", "truncated", .. Aspects];

    public static string Serialize(EngineSelectionFacts facts)
    {
        var node = new JsonObject { ["schema"] = Schema, ["truncated"] = facts.Truncated };
        Put(node, "intrinsicPriority", facts.IntrinsicPriority);
        Put(node, "programmaticNeed", facts.ProgrammaticNeed);
        Put(node, "choiceAgainstOthers", facts.ChoiceAgainstOthers);
        Put(node, "constraints", facts.Constraints);
        Put(node, "continuity", facts.Continuity);
        return node.ToJsonString();
    }

    /// <summary>True when the recorder found at least one aspect worth storing: a row with nothing in it would only look like an explanation.</summary>
    public static bool HasAnyAspect(EngineSelectionFacts facts) =>
        new[] { facts.IntrinsicPriority, facts.ProgrammaticNeed, facts.ChoiceAgainstOthers, facts.Constraints, facts.Continuity }.Any(a => a is { Count: > 0 });

    private static void Put(JsonObject node, string name, IReadOnlyList<ExplanationFact>? facts)
    {
        if (facts is null) return;
        node[name] = new JsonArray(facts.Select(f => (JsonNode)new JsonObject
        {
            ["code"] = f.Code,
            ["values"] = new JsonObject(f.Values.OrderBy(v => v.Key, StringComparer.Ordinal).Select(v => KeyValuePair.Create(v.Key, (JsonNode?)JsonValue.Create(v.Value))))
        }).ToArray());
    }

    public static EngineFactsReading Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new(EngineFactsReadState.Absent, null, null);
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root) return Bad("not an object");
            if (root.Any(p => !Allowed.Contains(p.Key))) return Bad("unknown field");
            if (root["schema"]?.GetValue<string>() != Schema) return Bad("unknown schema");
            var truncated = root["truncated"]?.GetValue<bool>() ?? throw new JsonException("truncated");
            var parsed = new IReadOnlyList<ExplanationFact>?[Aspects.Length];
            for (var i = 0; i < Aspects.Length; i++) parsed[i] = Facts(root[Aspects[i]]);
            return new(EngineFactsReadState.Valid, new EngineSelectionFacts(parsed[0], parsed[1], parsed[2], parsed[3], parsed[4], truncated), null);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException) { return Bad(ex.Message); }
    }

    private static EngineFactsReading Bad(string problem) => new(EngineFactsReadState.Unreadable, null, problem);

    private static IReadOnlyList<ExplanationFact>? Facts(JsonNode? node)
    {
        if (node is null) return null;
        if (node is not JsonArray array) throw new JsonException("aspect is not a list");
        return array.Select(item =>
        {
            if (item is not JsonObject o || o.Count != 2 || o["code"] is null || o["values"] is not JsonObject values) throw new JsonException("fact");
            return new ExplanationFact(o["code"]!.GetValue<string>(), values.ToDictionary(v => v.Key, v => v.Value!.GetValue<string>()));
        }).ToList();
    }
}
