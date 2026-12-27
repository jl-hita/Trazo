namespace Trazo.Training;

/// <summary>
/// What kind of work one exercise does for one muscle, in the vocabulary of the volume (F12.19). It is a reading of the prescription, never a new classification:
/// <list type="bullet">
/// <item><term>Direct</term><description>the muscle is a primary of the exercise and the model counts a set for it (<see cref="TrainingStimulus"/> gives a value above 0).</description></item>
/// <item><term>Secondary</term><description>the muscle is not a primary and the model credits a fraction of a set (a counted secondary, or a relation the set states for a muscle the lists do not name).</description></item>
/// <item><term>ParticipatesNotEstimated</term><description>the muscle takes part but the model has no reliable magnitude: nothing is credited and nothing is invented.</description></item>
/// </list>
/// A muscle the exercise does not touch, a stated zero and a relation nobody evaluated have no entry: they are three different statements (see <see cref="RelationState"/>) and none of them is work.
/// </summary>
public enum VolumeWorkKind
{
    Direct, Secondary, ParticipatesNotEstimated,
    /// <summary>The configuration declares that it is not known whether the muscle takes part (D-129). Reported beside the volume, never added to it and never read as zero.</summary>
    ParticipationUnknown
}

/// <summary>One exercise's share of the volume of one muscle. <see cref="Sets"/> adds the sets of every appearance of the exercise (one exercise listed once, whatever the number of sessions).</summary>
public sealed record VolumeSource(string ExerciseId, VolumeWorkKind Kind, decimal Contribution, int Sets, decimal Credited);

/// <summary>
/// The volume of one muscle, with its parts kept apart. <see cref="TotalEquivalent"/> is a counting convention of the model (<see cref="TrainingStimulus"/>: sets times coefficient): it is not a measurement
/// of the stimulus the person received, and it is the only figure that has ever been called "effective volume". <see cref="DirectSets"/> are sets of exercises that have the muscle as primary and count for it;
/// they are sets, not credited sets. <see cref="SecondaryCredited"/> is credited volume from exercises where the muscle is not a primary. <see cref="SetsParticipatingNotEstimated"/> is exposure the model
/// cannot turn into volume: it is reported beside the volume and is never added to it.
/// </summary>
public sealed record MuscleVolume(
    TrainingMuscleGroup Muscle, int DirectSets, decimal DirectCredited, int SecondarySets, decimal SecondaryCredited, int SetsParticipatingNotEstimated, IReadOnlyList<VolumeSource> Sources, int SetsParticipationUnknown = 0)
{
    /// <summary>The credited volume: direct plus secondary. The same number <see cref="TrainingStimulus.Volume"/> gives.</summary>
    public decimal TotalEquivalent => DirectCredited + SecondaryCredited;
    /// <summary>Share of the credited volume that comes from secondary work; null when there is no credited volume.</summary>
    public decimal? SecondaryShare => TotalEquivalent == 0m ? null : SecondaryCredited / TotalEquivalent;
}

/// <summary>
/// Reads the weekly (or per-session, or per-block: it is the caller's choice of exercises) volume of every muscle with its direct, secondary and not-estimated parts, and the exercise responsible for each.
/// Pure: it reads the exercises it is given and the one definition of a contribution (<see cref="TrainingStimulus"/>), nothing else.
/// <para>Aggregation: each exercise appearance contributes its sets once to each muscle, in exactly one kind. Appearances of the same exercise with the same kind and contribution are summed into one
/// <see cref="VolumeSource"/>; the credited volume of a muscle is the sum of its sources. A set is never counted twice in the same category, and the kinds are exclusive for one appearance and one muscle.</para>
/// </summary>
public static class TrainingVolumeBreakdown
{
    public static IReadOnlyDictionary<TrainingMuscleGroup, MuscleVolume> Of(IEnumerable<TrainingExercisePrescription> exercises)
    {
        var sources = new Dictionary<TrainingMuscleGroup, Dictionary<(string Id, VolumeWorkKind Kind, decimal Contribution), int>>();
        foreach (var exercise in exercises)
        {
            // Every muscle the exercise says anything about, in the vocabulary of the contribution reading.
            var muscles = new HashSet<TrainingMuscleGroup>(exercise.Contributions().Keys);
            foreach (var m in exercise.ParticipatingWithoutMagnitude ?? []) muscles.Add(m);
            foreach (var m in exercise.ParticipationUnknown ?? []) muscles.Add(m);
            foreach (var muscle in muscles)
            {
                var reading = exercise.ReadingOf(muscle);
                VolumeWorkKind kind; decimal value;
                if (reading.State == RelationState.ParticipatesMagnitudeNotEstimated) { kind = VolumeWorkKind.ParticipatesNotEstimated; value = 0m; }
                else if (reading.State == RelationState.ParticipationUnknown) { kind = VolumeWorkKind.ParticipationUnknown; value = 0m; }
                else if (!reading.Counts) continue;
                else { kind = exercise.PrimaryMuscleGroups.Contains(muscle) ? VolumeWorkKind.Direct : VolumeWorkKind.Secondary; value = reading.Value; }
                if (!sources.TryGetValue(muscle, out var bag)) sources[muscle] = bag = [];
                var key = (exercise.ExerciseId, kind, value);
                bag[key] = bag.GetValueOrDefault(key) + exercise.Sets;
            }
        }
        var result = new SortedDictionary<TrainingMuscleGroup, MuscleVolume>();
        foreach (var (muscle, bag) in sources)
        {
            var list = bag.OrderBy(p => p.Key.Id, StringComparer.Ordinal).ThenBy(p => p.Key.Kind).ThenBy(p => p.Key.Contribution)
                .Select(p => new VolumeSource(p.Key.Id, p.Key.Kind, p.Key.Contribution, p.Value, p.Value * p.Key.Contribution)).ToList();
            result[muscle] = new MuscleVolume(muscle,
                list.Where(s => s.Kind == VolumeWorkKind.Direct).Sum(s => s.Sets), list.Where(s => s.Kind == VolumeWorkKind.Direct).Sum(s => s.Credited),
                list.Where(s => s.Kind == VolumeWorkKind.Secondary).Sum(s => s.Sets), list.Where(s => s.Kind == VolumeWorkKind.Secondary).Sum(s => s.Credited),
                list.Where(s => s.Kind == VolumeWorkKind.ParticipatesNotEstimated).Sum(s => s.Sets), list,
                list.Where(s => s.Kind == VolumeWorkKind.ParticipationUnknown).Sum(s => s.Sets));
        }
        return result;
    }
}

/// <summary>Who made a change. The strings are the ones the stored records already use (<c>PrescriptionSources</c> in the domain); a test keeps them equal.</summary>
public static class VolumeAuthors
{
    public const string Engine = "engine";
    public const string User = "user";
    public const string Administrator = "admin";
}

/// <summary>What happened to one exercise between two readings of the same muscle.</summary>
public enum ExerciseChangeKind { Added, Removed, SetsChanged, ContributionChanged, SetsAndContributionChanged, Replaced }

/// <summary>
/// One exercise's part in a change of the volume of one muscle, each part of the change apart: the sets, the contribution (a different relation: the exercise changed kind or value), the direct sets, the
/// credited direct and secondary volume and the total. <see cref="ReplacedExerciseId"/> is set on the exercise that took the place of another (the swap); the exercise it replaced is listed as its own
/// change of kind <see cref="ExerciseChangeKind.Removed"/>, so the figures of both are visible and sum to the change of the muscle.
/// </summary>
public sealed record ExerciseVolumeChange(
    string ExerciseId, ExerciseChangeKind Kind, string? ReplacedExerciseId, int SetsBefore, int SetsAfter, decimal ContributionBefore, decimal ContributionAfter,
    int DirectSetsDelta, decimal DirectCreditedDelta, decimal SecondaryCreditedDelta, decimal TotalDelta, int NotEstimatedSetsDelta);

/// <summary>The change of one muscle between two readings, with the exercises responsible. <see cref="Before"/> and <see cref="After"/> are null when the muscle has no work in that reading.</summary>
public sealed record MuscleVolumeChange(
    TrainingMuscleGroup Muscle, MuscleVolume? Before, MuscleVolume? After, int DirectSetsDelta, decimal DirectCreditedDelta, decimal SecondaryCreditedDelta, decimal TotalDelta,
    int NotEstimatedSetsDelta, decimal? RelativeTotal, IReadOnlyList<ExerciseVolumeChange> Exercises);

/// <summary>
/// The change of volume between two lists of exercises that were really recorded, by muscle, with the author of the change. <see cref="Author"/> says who made the change (the engine, the user, an
/// administrator) and nothing here judges it: a change in credited volume is not an improvement, a reduction is not a loss, and a swap made by the user is never described as the engine's choice.
/// </summary>
public sealed record VolumeChange(string? Author, IReadOnlyList<MuscleVolumeChange> Muscles)
{
    /// <summary>
    /// <paramref name="replacedBy"/> maps an exercise that took another's place (key) to the one it replaced (value), as the stored record says (<c>swappedFromExerciseId</c>); it only labels the change, it
    /// never alters a figure. Every figure comes from the two prescriptions.
    /// </summary>
    public static VolumeChange Between(
        IReadOnlyList<TrainingExercisePrescription> before, IReadOnlyList<TrainingExercisePrescription> after, string? author = null,
        IReadOnlyDictionary<string, string>? replacedBy = null)
    {
        var b = TrainingVolumeBreakdown.Of(before); var a = TrainingVolumeBreakdown.Of(after);
        var muscles = new SortedSet<TrainingMuscleGroup>(b.Keys.Concat(a.Keys));
        var changes = new List<MuscleVolumeChange>();
        foreach (var muscle in muscles)
        {
            b.TryGetValue(muscle, out var mb); a.TryGetValue(muscle, out var ma);
            var exercises = new List<ExerciseVolumeChange>();
            var ids = new SortedSet<string>((mb?.Sources ?? []).Select(s => s.ExerciseId).Concat((ma?.Sources ?? []).Select(s => s.ExerciseId)), StringComparer.Ordinal);
            foreach (var id in ids)
            {
                var sb = (mb?.Sources ?? []).Where(s => s.ExerciseId == id).ToList(); var sa = (ma?.Sources ?? []).Where(s => s.ExerciseId == id).ToList();
                int Direct(IEnumerable<VolumeSource> l) => l.Where(s => s.Kind == VolumeWorkKind.Direct).Sum(s => s.Sets);
                decimal Credit(IEnumerable<VolumeSource> l, VolumeWorkKind k) => l.Where(s => s.Kind == k).Sum(s => s.Credited);
                int NotEst(IEnumerable<VolumeSource> l) => l.Where(s => s.Kind == VolumeWorkKind.ParticipatesNotEstimated).Sum(s => s.Sets);
                var setsB = sb.Sum(s => s.Sets); var setsA = sa.Sum(s => s.Sets);
                // The contribution a set of the exercise counted for the muscle (0 when it does not count or it is not estimated); an exercise whose relation moved between readings is a different relation.
                decimal Rep(List<VolumeSource> l) => l.Count == 0 ? 0m : l.Max(s => s.Contribution);
                var kindsB = sb.Select(s => s.Kind).Distinct().OrderBy(k => k).ToArray(); var kindsA = sa.Select(s => s.Kind).Distinct().OrderBy(k => k).ToArray();
                var contributionMoved = sb.Count > 0 && sa.Count > 0 && (Rep(sb) != Rep(sa) || !kindsB.SequenceEqual(kindsA));
                var setsMoved = setsB != setsA;
                if (sb.Count > 0 && sa.Count > 0 && !contributionMoved && !setsMoved) continue;
                var kind = sb.Count == 0 ? ExerciseChangeKind.Added : sa.Count == 0 ? ExerciseChangeKind.Removed
                    : contributionMoved && setsMoved ? ExerciseChangeKind.SetsAndContributionChanged : contributionMoved ? ExerciseChangeKind.ContributionChanged : ExerciseChangeKind.SetsChanged;
                string? replaced = null;
                if (sb.Count == 0 && replacedBy is not null && replacedBy.TryGetValue(id, out var from)) { kind = ExerciseChangeKind.Replaced; replaced = from; }
                exercises.Add(new ExerciseVolumeChange(id, kind, replaced, setsB, setsA, Rep(sb), Rep(sa), Direct(sa) - Direct(sb),
                    Credit(sa, VolumeWorkKind.Direct) - Credit(sb, VolumeWorkKind.Direct), Credit(sa, VolumeWorkKind.Secondary) - Credit(sb, VolumeWorkKind.Secondary),
                    sa.Where(s => s.Kind != VolumeWorkKind.ParticipatesNotEstimated).Sum(s => s.Credited) - sb.Where(s => s.Kind != VolumeWorkKind.ParticipatesNotEstimated).Sum(s => s.Credited),
                    NotEst(sa) - NotEst(sb)));
            }
            var total = (ma?.TotalEquivalent ?? 0m) - (mb?.TotalEquivalent ?? 0m);
            if (exercises.Count == 0 && total == 0m) continue;
            changes.Add(new MuscleVolumeChange(muscle, mb, ma, (ma?.DirectSets ?? 0) - (mb?.DirectSets ?? 0), (ma?.DirectCredited ?? 0m) - (mb?.DirectCredited ?? 0m),
                (ma?.SecondaryCredited ?? 0m) - (mb?.SecondaryCredited ?? 0m), total, (ma?.SetsParticipatingNotEstimated ?? 0) - (mb?.SetsParticipatingNotEstimated ?? 0),
                mb is null || mb.TotalEquivalent == 0m ? null : total / mb.TotalEquivalent, exercises));
        }
        return new VolumeChange(author, changes);
    }
}
