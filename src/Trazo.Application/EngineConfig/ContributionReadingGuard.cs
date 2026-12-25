using Trazo.Training;
namespace Trazo.Application.EngineConfig;

/// <summary>A relation above zero that a sealed set states and no catalog list names.</summary>
public sealed record RelationOnlyInTheSet(string ExerciseId, string Muscle, decimal Value);

/// <summary>
/// The one case in which reading a record with the decimal chain (V-X) differs from reading it before: a set that states a relation above zero for a muscle that no catalog list names.
/// Before V-X such a relation was ignored, now it counts. A set with none reads identically under both rules, for every exercise, so the history stamped with it is reproduced exactly;
/// a set with some is reported here, read-only, so it can be reviewed before it is integrated, sealed or activated. Nothing in this class changes a set, a catalog or a configuration.
/// </summary>
public static class ContributionReadingGuard
{
    /// <param name="catalogLists">For each exercise id: its primary muscles and the secondary muscles that count (the catalog lists).</param>
    public static IReadOnlyList<RelationOnlyInTheSet> RelationsOnlyTheSetStates(
        ContributionSetContent set, IReadOnlyDictionary<string, (IReadOnlyList<string> Primary, IReadOnlyList<string> EffectiveSecondary)> catalogLists)
    {
        var found = new List<RelationOnlyInTheSet>();
        foreach (var (id, values) in set.Exercises.OrderBy(e => e.Key, StringComparer.Ordinal))
        {
            catalogLists.TryGetValue(id, out var lists);
            foreach (var (muscle, value) in values.OrderBy(v => v.Key, StringComparer.Ordinal))
                if (MuscleContribution.HasAny(value) && !(lists.Primary?.Contains(muscle) ?? false) && !(lists.EffectiveSecondary?.Contains(muscle) ?? false))
                    found.Add(new RelationOnlyInTheSet(id, muscle, value));
        }
        return found;
    }
}
