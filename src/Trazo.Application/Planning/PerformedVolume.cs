using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>What the configuration of a record says about one exercise that was really performed (the facts the volume needs, by muscle name).</summary>
public sealed record PerformedExerciseFacts(
    string ExerciseId, IReadOnlyList<string> PrimaryMuscles, IReadOnlyList<string> EffectiveSecondaryMuscles,
    IReadOnlyDictionary<string, decimal>? ProviderContributions = null, IReadOnlyList<string>? ParticipatingWithoutMagnitude = null, IReadOnlyList<string>? ParticipationUnknown = null);

/// <summary>One exercise of the planned session as it was prescribed when the workout was done. <see cref="SwappedFromExerciseId"/> is what the stored prescription says it replaced, when it says so.</summary>
public sealed record PrescribedSlot(string ExerciseId, int Sets, string? SwappedFromExerciseId = null);

/// <summary>How the sets of an exercise relate to what was prescribed.</summary>
public enum PerformedStatus
{
    /// <summary>Prescribed, and at least the prescribed sets were completed.</summary>
    AsPrescribed,
    /// <summary>Prescribed, and fewer sets than prescribed were completed (but some).</summary>
    Partial,
    /// <summary>Prescribed and not performed: no completed set. It contributes nothing and is listed so the gap is visible.</summary>
    NotPerformed,
    /// <summary>Performed and not in the prescription of the session: added or done instead by the person while logging. Which one, the log does not say.</summary>
    NotInPrescription
}

/// <summary>
/// One exercise of a performed workout. <see cref="Counted"/> is false when the configuration of the record does not know the exercise: its sets are reported (<see cref="CompletedSets"/>) and nothing is
/// credited to any muscle, because an exercise the configuration does not know is unknown, never zero. <see cref="AmbiguousSetNumbers"/> is true when the prescription holds the exercise in more than one slot, so the
/// set numbers of the log may collide and the completed count may be lower than the sets really done; the figure is not corrected, the doubt is shown.
/// </summary>
public sealed record PerformedExercise(
    string ExerciseId, PerformedStatus Status, int PrescribedSets, decimal CompletedSets, bool Counted, bool AmbiguousSetNumbers,
    string? ReplacedExerciseId, string? ReplacementAuthor);

/// <summary>The kind of work an exercise did for a muscle in the volume that was performed: the same vocabulary as the prescribed one (<see cref="VolumeWorkKind"/>).</summary>
public sealed record PerformedVolumeSource(string ExerciseId, VolumeWorkKind Kind, decimal Contribution, decimal Sets, decimal Credited);

/// <summary>
/// The volume of one muscle that was really performed, in parts. Same meaning as <see cref="MuscleVolume"/> with one difference: sets are effective sets (a main set counts 1 and the segments of a technique set
/// a fixed fraction more, <see cref="LoggedSets"/>), so they are decimal. <see cref="TotalEquivalent"/> is a counting unit of the model, not a measurement of anything the body received.
/// </summary>
public sealed record PerformedMuscleVolume(
    string Muscle, decimal DirectSets, decimal DirectCredited, decimal SecondarySets, decimal SecondaryCredited, decimal SetsParticipatingNotEstimated, decimal SetsParticipationUnknown,
    IReadOnlyList<PerformedVolumeSource> Sources)
{
    public decimal TotalEquivalent => DirectCredited + SecondaryCredited;
}

/// <summary>An exercise that was performed and that the configuration of the record does not know.</summary>
public sealed record UncoveredPerformed(string ExerciseId, decimal CompletedSets);

public sealed record PerformedVolumeReport(
    IReadOnlyList<PerformedMuscleVolume> Muscles, IReadOnlyList<PerformedExercise> Exercises, IReadOnlyList<UncoveredPerformed> Uncovered,
    int PrescribedSets, decimal CompletedSets);

/// <summary>
/// The volume of a workout that was really done (T4), read from the persisted log and not from the prescription: the muscles are credited with the exercise that was performed, whoever chose it, and the
/// prescription is read only to say what was expected. Pure and read-only: it creates nothing, changes nothing and has no clock.
/// <list type="bullet">
/// <item>Only completed sets count, with the one counting rule the rest of the application uses (<see cref="LoggedSets.EffectiveCount"/>).</item>
/// <item>A substitute is credited as itself. The exercise it replaced gets no credit and is listed as <see cref="PerformedStatus.NotPerformed"/> when nothing of it was done.</item>
/// <item>Who made a swap is never inferred: <see cref="PerformedExercise.ReplacementAuthor"/> is whatever the caller read from the stored trace (the plan adaptation of the swap), and null when it does not know.</item>
/// <item>The facts of an exercise come from the configuration of the record, per workout. An exercise it does not know is reported as uncovered and credited to nothing.</item>
/// <item>A muscle that takes part with no estimable magnitude, or whose participation is unknown, is reported beside the volume (never as zero, never inside the total).</item>
/// </list>
/// </summary>
public static class PerformedVolume
{
    public static PerformedVolumeReport Of(
        IEnumerable<WorkoutSetLog> sets, IReadOnlyList<PrescribedSlot> prescribed, IReadOnlyDictionary<string, PerformedExerciseFacts> facts,
        IReadOnlyDictionary<string, string>? swapAuthors = null)
    {
        var byExercise = sets.Where(s => s.Completed).GroupBy(s => s.ExerciseId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => LoggedSets.EffectiveCount(g), StringComparer.OrdinalIgnoreCase);
        var slotsOf = prescribed.GroupBy(p => p.ExerciseId, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var factsOf = new Dictionary<string, PerformedExerciseFacts>(facts, StringComparer.OrdinalIgnoreCase);

        var exercises = new List<PerformedExercise>();
        var uncovered = new List<UncoveredPerformed>();
        var muscleSources = new Dictionary<string, List<PerformedVolumeSource>>(StringComparer.Ordinal);

        foreach (var id in slotsOf.Keys.Concat(byExercise.Keys).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            slotsOf.TryGetValue(id, out var slots);
            var planned = slots?.Sum(s => s.Sets) ?? 0;
            var done = byExercise.GetValueOrDefault(id);
            var known = factsOf.TryGetValue(id, out var f);
            var status = slots is null ? PerformedStatus.NotInPrescription
                : done <= 0m ? PerformedStatus.NotPerformed
                : done < planned ? PerformedStatus.Partial : PerformedStatus.AsPrescribed;
            var replaced = slots?.Select(s => s.SwappedFromExerciseId).FirstOrDefault(x => !string.IsNullOrEmpty(x));
            string? author = null;
            if (replaced is not null) swapAuthors?.TryGetValue(id, out author);
            exercises.Add(new PerformedExercise(id, status, planned, done, known || done <= 0m, slots?.Count > 1, replaced, author));
            if (done <= 0m) continue;
            if (!known) { uncovered.Add(new UncoveredPerformed(id, done)); continue; }
            Credit(f!, done, muscleSources);
        }

        var muscles = muscleSources.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m =>
        {
            var list = m.Value.OrderBy(s => s.ExerciseId, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Kind).ToList();
            decimal Sets(VolumeWorkKind k) => list.Where(s => s.Kind == k).Sum(s => s.Sets);
            decimal Credited(VolumeWorkKind k) => list.Where(s => s.Kind == k).Sum(s => s.Credited);
            return new PerformedMuscleVolume(m.Key, Sets(VolumeWorkKind.Direct), Credited(VolumeWorkKind.Direct), Sets(VolumeWorkKind.Secondary), Credited(VolumeWorkKind.Secondary),
                Sets(VolumeWorkKind.ParticipatesNotEstimated), Sets(VolumeWorkKind.ParticipationUnknown), list);
        }).ToList();
        return new PerformedVolumeReport(muscles, exercises, uncovered, prescribed.Sum(p => p.Sets), exercises.Sum(e => e.CompletedSets));
    }

    private static void Credit(PerformedExerciseFacts facts, decimal sets, Dictionary<string, List<PerformedVolumeSource>> into)
    {
        static List<TrainingMuscleGroup> Groups(IEnumerable<string>? names) =>
            (names ?? []).Select(n => Enum.TryParse<TrainingMuscleGroup>(n, out var g) ? (TrainingMuscleGroup?)g : null).Where(g => g is not null).Select(g => g!.Value).ToList();
        var primary = Groups(facts.PrimaryMuscles); var secondary = Groups(facts.EffectiveSecondaryMuscles);
        var without = Groups(facts.ParticipatingWithoutMagnitude); var unknown = Groups(facts.ParticipationUnknown);
        var stated = TrainingStimulus.Parse(facts.ProviderContributions);
        var muscles = new HashSet<TrainingMuscleGroup>(TrainingStimulus.Of(primary, secondary, stated, TrainingStimulus.Excluded(without, unknown)).Keys);
        foreach (var m in without) muscles.Add(m);
        foreach (var m in unknown) muscles.Add(m);
        foreach (var muscle in muscles.OrderBy(m => m))
        {
            var reading = TrainingStimulus.Read(primary, secondary, stated, muscle, without, unknown);
            VolumeWorkKind kind; decimal value;
            if (reading.State == RelationState.ParticipatesMagnitudeNotEstimated) { kind = VolumeWorkKind.ParticipatesNotEstimated; value = 0m; }
            else if (reading.State == RelationState.ParticipationUnknown) { kind = VolumeWorkKind.ParticipationUnknown; value = 0m; }
            else if (!reading.Counts) continue;
            else { kind = primary.Contains(muscle) ? VolumeWorkKind.Direct : VolumeWorkKind.Secondary; value = reading.Value; }
            var name = muscle.ToString();
            if (!into.TryGetValue(name, out var list)) into[name] = list = [];
            list.Add(new PerformedVolumeSource(facts.ExerciseId, kind, value, sets, sets * value));
        }
    }
}
