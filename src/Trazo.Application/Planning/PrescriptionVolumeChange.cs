using System.Text.Json.Nodes;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// The change of volume that a stored operation made, read from the prescriptions the operation really recorded (<see cref="SessionChange"/>: the exact prescription of each touched session before and after).
/// Nothing is recomputed from today's catalogue, configuration or rules: each exercise carries the relations it had when it was prescribed, so a record keeps its meaning when a new configuration is activated.
/// The unit is the sets of the sessions the operation touched, added over those sessions (not a weekly figure: a weekly figure needs the whole week and is the caller's to ask for).
/// </summary>
public static class PrescriptionVolumeChange
{
    /// <summary>
    /// <paramref name="author"/> is the stored <c>Source</c> of the adaptation row (<c>PrescriptionSources</c>: engine, user, admin) or null when the row has none (older rows): the author is never guessed.
    /// A session that was created has no "before" and a session that was removed has no "after"; both are read as no exercises.
    /// </summary>
    public static VolumeChange Of(IEnumerable<SessionChange> changes, string? author)
    {
        var before = new List<TrainingExercisePrescription>(); var after = new List<TrainingExercisePrescription>();
        var replacedBy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var change in changes)
        {
            if (change.Before is not null) before.AddRange(PrescriptionJson.Read(change.Before));
            if (change.After is null) continue;
            after.AddRange(PrescriptionJson.Read(change.After));
            foreach (var exercise in PrescriptionJson.Read(change.After))
                if (PrescriptionJson.SwappedFrom(change.After, exercise.ExerciseId) is { Length: > 0 } from && !string.Equals(from, exercise.ExerciseId, StringComparison.Ordinal))
                    replacedBy[exercise.ExerciseId] = from;
        }
        return VolumeChange.Between(before, after, author, replacedBy);
    }

    /// <summary>The same reading for a stored <c>PlanAdaptation.ChangesJson</c>.</summary>
    public static VolumeChange Of(string changesJson, string? author) => Of(PrescriptionChangeTrace.Read(changesJson), author);

    /// <summary>Whether a stored author is one the product knows; an unknown one is reported as is and never mapped to another.</summary>
    public static bool IsKnownAuthor(string? source) => source is VolumeAuthors.Engine or VolumeAuthors.User or VolumeAuthors.Administrator;
}
