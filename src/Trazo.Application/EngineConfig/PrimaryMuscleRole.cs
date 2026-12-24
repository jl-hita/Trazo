using Trazo.Training;
namespace Trazo.Application.EngineConfig;

/// <summary>
/// Which muscles of an exercise are its primary muscles, as far as a contribution set is concerned.
///
/// The role is the one the catalog states explicitly (its primary-muscle list); a coefficient is the QUANTITY of work that muscle receives and never decides the role. A primary muscle
/// takes part (a contribution above zero: cardio is the one pattern whose primary muscles may count nothing) and a muscle that is not in the list is not primary whatever its value.
/// Reading "primary" as "coefficient equal to 1.0" tied the role to a number that a decimal model no longer keeps: a principal relation of 0.7 or 0.8 would have stopped counting.
///
/// For the contribution set in force (values 0, 0.5 and 1.0) the result is exactly the muscles whose value is 1.0, so nothing observable changes; a test proves it over the whole catalog.
/// Consumers that mean "how much" (volume, delivery, the half-set relevance threshold) keep reading the coefficient. This class is about the role only.
/// </summary>
public static class PrimaryMuscleRole
{
    /// <summary>Lowest value a principal relation may take in a decimal set (the lower edge of the Principal band of the muscle evidence documentation).</summary>
    public const decimal PrincipalMinimum = MuscleContribution.PrincipalMinimum;

    /// <summary>Primary groups of one exercise, in ordinal order: the listed primaries that take part.</summary>
    public static IReadOnlyList<string> Groups(IReadOnlyDictionary<string, decimal> contributions, IReadOnlyList<string> primaryMuscles) =>
        primaryMuscles.Where(m => MuscleContribution.HasAny(contributions.GetValueOrDefault(m))).Distinct(StringComparer.Ordinal).OrderBy(m => m, StringComparer.Ordinal).ToArray();

    /// <summary>
    /// Primary groups of every active exercise of the catalog. An entry without its primary-muscle list is refused: there is no silent return to the old numeric reading.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> OfCatalog(ContributionSetContent contributions, IReadOnlyDictionary<string, CatalogEntry> catalog)
    {
        var result = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var (id, values) in contributions.Exercises.Where(e => catalog.TryGetValue(e.Key, out var c) && c.Active))
        {
            var entry = catalog[id];
            if (entry.PrimaryMuscles is null) throw new InvalidOperationException($"Catalog entry {id} does not carry its primary muscles.");
            result[id] = Groups(values, entry.PrimaryMuscles);
        }
        return result;
    }

    /// <summary>
    /// What must hold for a set to be read this way: every active entry carries its primary list. Nothing about the SIZE of a coefficient is required: a primary muscle may count 0.7, 0.5
    /// or 0.2, and a muscle that is not primary may count 0.7 (the role is the catalog's explicit classification, the coefficient is the quantity; V-X, delivery 2). It reports every
    /// problem and repairs nothing.
    /// </summary>
    public static IReadOnlyList<string> Consistency(ContributionSetContent contributions, IReadOnlyDictionary<string, CatalogEntry> catalog)
    {
        var problems = new List<string>();
        foreach (var (id, _) in contributions.Exercises.Where(e => catalog.TryGetValue(e.Key, out var c) && c.Active).OrderBy(e => e.Key, StringComparer.Ordinal))
            if (catalog[id].PrimaryMuscles is null) problems.Add($"{id}: the catalog entry does not carry its primary muscles");
        return problems;
    }

    /// <summary>
    /// Where the size of a coefficient and the role disagree: a listed primary that counts less than the principal minimum, and a muscle that is not primary but counts as much. These are
    /// legitimate in a decimal set (a synergist may be principal in size; a primary may be small) and are NOT errors; the list is for reports and reviews, never for validation or repair.
    /// </summary>
    public static IReadOnlyList<string> Observations(ContributionSetContent contributions, IReadOnlyDictionary<string, CatalogEntry> catalog)
    {
        var notes = new List<string>();
        foreach (var (id, values) in contributions.Exercises.Where(e => catalog.TryGetValue(e.Key, out var c) && c.Active && c.PrimaryMuscles is not null).OrderBy(e => e.Key, StringComparer.Ordinal))
            foreach (var (group, value) in values.OrderBy(v => v.Key, StringComparer.Ordinal))
            {
                var listed = catalog[id].PrimaryMuscles!.Contains(group);
                if (listed && MuscleContribution.HasAny(value) && !MuscleContribution.IsPrincipal(value)) notes.Add($"{id}/{group}: primary by role, counts {value} (below principal {PrincipalMinimum})");
                if (!listed && MuscleContribution.IsPrincipal(value)) notes.Add($"{id}/{group}: counts {value} (principal in size), not primary by role");
            }
        return notes;
    }
}
