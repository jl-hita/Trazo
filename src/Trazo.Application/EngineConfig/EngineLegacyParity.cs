namespace Trazo.Application.EngineConfig;

/// <summary>One exercise as the catalog table holds it.</summary>
public sealed record CatalogEngineFields(string Id, IReadOnlyDictionary<string, decimal> Contributions, int SelectionPriority, string LiftSpecificity);

/// <summary>
/// Compares the catalog table (what the seeder writes, and what the engine reads while the legacy configuration is in force) with the
/// sealed legacy configuration. Any line is a drift: the seed changed a coefficient or a priority without a new configuration.
/// </summary>
public static class EngineLegacyParity
{
    public static IReadOnlyList<string> Differences(
        ContributionSetContent set, PriorityModelContent model, IEnumerable<CatalogEngineFields> catalog)
    {
        var lines = new List<string>();
        foreach (var row in catalog.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            if (!set.Exercises.TryGetValue(row.Id, out var sealedValues))
            { lines.Add($"{row.Id}: not in the sealed set"); continue; }
            if (sealedValues.Count != row.Contributions.Count ||
                sealedValues.Any(p => !row.Contributions.TryGetValue(p.Key, out var value) || value != p.Value))
                lines.Add($"{row.Id}: contributions differ from the sealed set");
            if (!model.LegacyPriority.TryGetValue(row.Id, out var priority) || priority != row.SelectionPriority)
                lines.Add($"{row.Id}: selectionPriority differs from the sealed model");
            model.LiftSpecificity.TryGetValue(row.Id, out var lift);
            if ((lift ?? "") != (row.LiftSpecificity ?? ""))
                lines.Add($"{row.Id}: lift specificity differs from the sealed model");
        }
        return lines;
    }
}
