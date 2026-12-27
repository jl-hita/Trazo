using System.Globalization;
using System.Text.Json;
using Trazo.Training;

namespace Trazo.Application.EngineConfig;

/// <summary>
/// One exercise that a catalog addition adds, with EVERYTHING the engine reads about it declared by a person: the contributions (at least one, each on the
/// published scale), the priority, the lift specificity (<c>none</c> is a statement, not an omission) and whether it is active. Nothing is inferred from the
/// catalog row, the name or a neighbour; the catalog row is only compared with the declaration afterwards.
/// </summary>
public sealed record CatalogAdditionEntry(string Id, bool IsActive, IReadOnlyDictionary<string, decimal> Contributions, int Priority, string LiftSpecificity);

/// <summary>A reviewed declaration of the exercises a configuration adds to the one before it, identified by <see cref="AdditionId"/>.</summary>
public sealed record CatalogAdditionDeclaration(string AdditionId, string Basis, IReadOnlyList<CatalogAdditionEntry> Entries)
{
    public string ToCanonicalJson() => EngineCanonical.Object([
        new("additionId", EngineCanonical.Quote(AdditionId)),
        new("basis", EngineCanonical.Quote(Basis)),
        new("entries", "[" + string.Join(",", Entries.OrderBy(e => e.Id, StringComparer.Ordinal).Select(e => EngineCanonical.Object([
            new("contributions", EngineCanonical.Object(e.Contributions.Select(c => new KeyValuePair<string, string>(c.Key, EngineCanonical.Number(c.Value))))),
            new("id", EngineCanonical.Quote(e.Id)),
            new("isActive", e.IsActive ? "true" : "false"),
            new("liftSpecificity", EngineCanonical.Quote(e.LiftSpecificity)),
            new("selectionPriority", e.Priority.ToString(CultureInfo.InvariantCulture))]))) + "]")]);

    public string Hash() => EngineCanonical.Sha256Hex(ToCanonicalJson());

    /// <summary>
    /// Strict reader. A missing property, an unknown property, a repeated exercise, an empty list of contributions or a value outside the vocabulary is an
    /// issue, never a default: a declaration that is not complete is not a declaration.
    /// </summary>
    public static (CatalogAdditionDeclaration? Declaration, IReadOnlyList<ConfigIssue> Issues) Parse(string json)
    {
        var issues = new List<ConfigIssue>();
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); } catch (JsonException e) { return (null, [new("V-A10", "the declaration is not valid JSON: " + e.Message)]); }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return (null, [new("V-A10", "the declaration must be an object")]);
            string? Text(JsonElement o, string name, string where)
            {
                if (!o.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(p.GetString())) { issues.Add(new("V-A10", $"{where}: '{name}' is required")); return null; }
                return p.GetString();
            }
            void Only(JsonElement o, string where, params string[] allowed)
            {
                foreach (var p in o.EnumerateObject()) if (!allowed.Contains(p.Name)) issues.Add(new("V-A10", $"{where}: '{p.Name}' is not part of the declaration"));
            }
            Only(root, "declaration", "additionId", "basis", "entries");
            var additionId = Text(root, "additionId", "declaration");
            var basis = Text(root, "basis", "declaration");
            var entries = new List<CatalogAdditionEntry>();
            if (!root.TryGetProperty("entries", out var list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
                issues.Add(new("V-A10", "declaration: 'entries' must list at least one exercise"));
            else
                foreach (var e in list.EnumerateArray())
                {
                    if (e.ValueKind != JsonValueKind.Object) { issues.Add(new("V-A10", "an entry must be an object")); continue; }
                    Only(e, "entry", "id", "isActive", "contributions", "selectionPriority", "liftSpecificity");
                    var id = Text(e, "id", "entry");
                    var lift = Text(e, "liftSpecificity", $"entry {id}");
                    var where = $"entry {id}";
                    if (!e.TryGetProperty("isActive", out var active) || active.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) issues.Add(new("V-A10", $"{where}: 'isActive' must be true or false"));
                    if (!e.TryGetProperty("selectionPriority", out var pr) || !pr.TryGetInt32(out var priority)) { priority = -1; issues.Add(new("V-A10", $"{where}: 'selectionPriority' must be an integer")); }
                    var values = new Dictionary<string, decimal>(StringComparer.Ordinal);
                    if (!e.TryGetProperty("contributions", out var c) || c.ValueKind != JsonValueKind.Object || !c.EnumerateObject().Any())
                        issues.Add(new("V-A10", $"{where}: 'contributions' must state at least one muscle group"));
                    else
                        foreach (var m in c.EnumerateObject())
                        {
                            if (!m.Value.TryGetDecimal(out var v)) { issues.Add(new("V-A10", $"{where}/{m.Name}: the value must be a number")); continue; }
                            if (!values.TryAdd(m.Name, v)) issues.Add(new("V-A10", $"{where}/{m.Name}: repeated"));
                        }
                    if (id is not null && lift is not null)
                        entries.Add(new(id, active.ValueKind == JsonValueKind.True, values, priority, lift));
                }
            if (additionId is null || basis is null || issues.Count > 0) return (null, issues);
            return (new CatalogAdditionDeclaration(additionId, basis, entries), []);
        }
    }
}

public sealed record CatalogAdditionBuild(ContributionSetContent Set, PriorityModelContent Model, IReadOnlyList<ConfigIssue> Issues);

/// <summary>
/// Builds the content of a catalog addition: the parent content untouched plus the declared exercises. Pure. It never reads a catalog and never decides a value.
/// </summary>
public static class CatalogAdditionBuilder
{
    private static readonly HashSet<string> Groups = Enum.GetNames<TrainingMuscleGroup>().ToHashSet(StringComparer.Ordinal);
    private static readonly HashSet<string> Lifts = Enum.GetNames<LiftSpecificity>().Append("none").ToHashSet(StringComparer.Ordinal);

    public static CatalogAdditionBuild Build(ContributionSetContent parentSet, PriorityModelContent parentModel, CatalogAdditionDeclaration declaration)
    {
        var issues = new List<ConfigIssue>();
        var exercises = parentSet.Exercises.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        var priorities = parentModel.LegacyPriority.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        var lifts = parentModel.LiftSpecificity.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in declaration.Entries.OrderBy(e => e.Id, StringComparer.Ordinal))
        {
            if (!seen.Add(entry.Id)) { issues.Add(new("V-A03", $"{entry.Id}: declared more than once")); continue; }
            if (parentSet.Knows(entry.Id) || parentModel.LegacyPriority.ContainsKey(entry.Id) || parentModel.LiftSpecificity.ContainsKey(entry.Id))
            { issues.Add(new("V-A02", $"{entry.Id}: the configuration before already knows this exercise; a catalog addition only adds new ones")); continue; }
            foreach (var (group, value) in entry.Contributions)
            {
                if (!Groups.Contains(group)) issues.Add(new("V-A04", $"{entry.Id}/{group}: unknown muscle group"));
                if (!EngineConfigValidator.OnContributionScale(value)) issues.Add(new("V-A04", $"{entry.Id}/{group}: {EngineCanonical.Number(value)} is not on the contribution scale"));
            }
            if (entry.Contributions.Count == 0) issues.Add(new("V-A04", $"{entry.Id}: no contribution declared"));
            if (entry.Priority is < 0 or > 100) issues.Add(new("V-A05", $"{entry.Id}: priority {entry.Priority} is outside 0..100"));
            if (!Lifts.Contains(entry.LiftSpecificity)) issues.Add(new("V-A06", $"{entry.Id}: lift specificity '{entry.LiftSpecificity}' is not a known value or 'none'"));
            exercises[entry.Id] = entry.Contributions.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            priorities[entry.Id] = entry.Priority;
            if (!string.Equals(entry.LiftSpecificity, "none", StringComparison.Ordinal)) lifts[entry.Id] = entry.LiftSpecificity;
        }
        if (declaration.Entries.Count == 0) issues.Add(new("V-A01", "a catalog addition adds at least one exercise"));
        var set = new ContributionSetContent(exercises.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, decimal>)p.Value, StringComparer.Ordinal), parentSet.States);
        var model = new PriorityModelContent(priorities, lifts, parentModel.Objective);
        return new(set, model, issues);
    }
}

/// <summary>
/// The rules a catalog addition must meet, checked on the CONTENT (so they hold for what is stored, not only for what the builder produced). Codes V-A.
/// This is what the strict exception to V-E05 stands on: a configuration of this kind may change the contribution set and the priority model together only if every
/// one of these holds, and the selection rule never.
/// </summary>
public static class CatalogAdditionValidator
{
    public static IReadOnlyList<ConfigIssue> Check(
        ContributionSetContent parentSet, PriorityModelContent parentModel, ContributionSetContent set, PriorityModelContent model, CatalogAdditionDeclaration declaration)
    {
        var issues = new List<ConfigIssue>();
        var declared = declaration.Entries.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);

        // Nothing that existed is touched: not removed, not changed, in the canonical form that the hash is made of.
        foreach (var (id, values) in parentSet.Exercises)
        {
            if (!set.Exercises.TryGetValue(id, out var now)) { issues.Add(new("V-A20", $"{id}: removed from the contribution set")); continue; }
            if (Canonical(values) != Canonical(now)) issues.Add(new("V-A21", $"{id}: its contributions changed"));
        }
        if (CanonicalStates(parentSet.States) != CanonicalStates(set.States)) issues.Add(new("V-A22", "the declared states of the contribution set changed"));
        foreach (var (id, p) in parentModel.LegacyPriority)
        {
            if (!model.LegacyPriority.TryGetValue(id, out var now)) issues.Add(new("V-A23", $"{id}: removed from the priority model"));
            else if (now != p) issues.Add(new("V-A24", $"{id}: its priority changed from {p} to {now}"));
        }
        foreach (var (id, l) in parentModel.LiftSpecificity)
        {
            if (!model.LiftSpecificity.TryGetValue(id, out var now)) issues.Add(new("V-A25", $"{id}: its lift specificity was removed"));
            else if (now != l) issues.Add(new("V-A26", $"{id}: its lift specificity changed from {l} to {now}"));
        }
        // The rules that are global to the model (the objective section) are not part of an addition.
        if (parentModel.Objective?.ToCanonicalJson() != model.Objective?.ToCanonicalJson()) issues.Add(new("V-A27", "the global priority rules (objective section) changed"));

        // What was added is exactly what was declared, in both contents, and nothing else.
        var addedSet = set.Exercises.Keys.Except(parentSet.Exercises.Keys, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        var addedModel = model.LegacyPriority.Keys.Except(parentModel.LegacyPriority.Keys, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if (!addedSet.SetEquals(declared)) issues.Add(new("V-A30", $"the contribution set adds {string.Join(",", addedSet.Order())} but the declaration lists {string.Join(",", declared.Order())}"));
        if (!addedModel.SetEquals(declared)) issues.Add(new("V-A31", $"the priority model adds {string.Join(",", addedModel.Order())} but the declaration lists {string.Join(",", declared.Order())}"));
        var addedLifts = model.LiftSpecificity.Keys.Except(parentModel.LiftSpecificity.Keys, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if (!addedLifts.IsSubsetOf(declared)) issues.Add(new("V-A32", "a lift specificity was added for an exercise that is not declared"));
        foreach (var e in declaration.Entries)
        {
            if (set.Exercises.TryGetValue(e.Id, out var values) && Canonical(values) != Canonical(e.Contributions)) issues.Add(new("V-A33", $"{e.Id}: the contributions are not the declared ones"));
            if (model.LegacyPriority.TryGetValue(e.Id, out var p) && p != e.Priority) issues.Add(new("V-A34", $"{e.Id}: the priority is not the declared one"));
            var lift = model.LiftSpecificity.TryGetValue(e.Id, out var l) ? l : "none";
            if (lift != e.LiftSpecificity) issues.Add(new("V-A35", $"{e.Id}: the lift specificity is not the declared one"));
        }
        return issues;

        static string Canonical(IReadOnlyDictionary<string, decimal> v) => EngineCanonical.Object(v.Select(p => new KeyValuePair<string, string>(p.Key, EngineCanonical.Number(p.Value))));
        static string CanonicalStates(IReadOnlyDictionary<string, IReadOnlyDictionary<string, ContributionDeclaration>>? s) =>
            s is null ? "" : EngineCanonical.Object(s.Where(e => e.Value.Count > 0).Select(e => new KeyValuePair<string, string>(e.Key,
                EngineCanonical.Object(e.Value.Select(v => new KeyValuePair<string, string>(v.Key, EngineCanonical.Quote(ContributionDeclarations.Name(v.Value))))))));
    }
}
