using System.Globalization;

namespace Trazo.Training;

// F5.2, delivery 4: the values the main-slot events carry. Everything here describes what the slot already did; nothing decides anything and nothing runs without an observer.

/// <summary>How the rotation arranged a pool, as RotateCuratedPool reports it to the trace.</summary>
internal sealed record RotationTrace(RotationMode Mode, IReadOnlyList<string> Group, IReadOnlyList<string> Families, int? Offset, IReadOnlyList<string> PreviousUsed);

/// <summary>
/// What a main slot had in hand when it chose: <see cref="Ordered"/> (the list the choice read), <see cref="PoolOrder"/> (the same candidates in pool order, before any rotation),
/// the declared-lift pool and the priority window when those branches were used, the choice, the weekly counters before it, and how the rotation was applied.
/// </summary>
internal sealed record MainSlotFacts(
    IReadOnlyList<TrainingExerciseCandidate> Ordered, IReadOnlyList<TrainingExerciseCandidate> PoolOrder, IReadOnlyList<TrainingExerciseCandidate>? DeclaredPool,
    IReadOnlyList<TrainingExerciseCandidate>? InWindow, TrainingExerciseCandidate Chosen, bool Leads, IReadOnlyDictionary<string, int>? UsesBefore, RotationMode Rotation);

internal static class TrainingSelectionRows
{
    /// <summary>The rows of <c>ORD.POOL</c> (Score, TieBreak, ExerciseId) for a list the slot holds in pool order. <c>SeparatedBy</c> is read off the values themselves.</summary>
    public static OrderingRow[] Pool(IReadOnlyList<TrainingExerciseCandidate> list, Func<TrainingExerciseCandidate, int> score, Func<string, uint> tieBreak)
    {
        var rows = new OrderingRow[list.Count];
        string[]? previous = null;
        for (var i = 0; i < list.Count; i++)
        {
            var values = new[]
            {
                score(list[i]).ToString(CultureInfo.InvariantCulture), tieBreak(list[i].ExerciseId).ToString(CultureInfo.InvariantCulture), list[i].ExerciseId
            };
            rows[i] = new OrderingRow(list[i].ExerciseId, values, previous is null ? null : FirstDifference(previous, values));
            previous = values;
        }
        return rows;
    }

    private static int FirstDifference(string[] a, string[] b)
    {
        for (var k = 0; k < a.Length; k++)
            if (!string.Equals(a[k], b[k], StringComparison.Ordinal)) return k;
        return -1;
    }

    /// <summary>The end of a main slot that chose: who, by which of the generator's branches, which rule made the difference and who lost for which reason.</summary>
    public static GapResolved MainSlotResolved(
        int attempt, string gapId, string via, string? substitutedBy, MainSlotFacts f, Func<TrainingExerciseCandidate, int> score, Func<string, uint> tieBreak)
    {
        var chosen = f.Chosen;
        var considered = f.DeclaredPool ?? f.Ordered;
        // The first key of ORD.POOL (0 score, 1 seed tie-break, 2 id) on which two candidates differ.
        int PoolKey(TrainingExerciseCandidate a, TrainingExerciseCandidate b) =>
            score(a) != score(b) ? 0 : tieBreak(a.ExerciseId) != tieBreak(b.ExerciseId) ? 1 : 2;
        (string Rule, string Criterion) PoolRule(int key) => key switch { 0 => ("P-07", "IntrinsicPriority"), 1 => ("T-02", "TieBreak"), _ => ("P-08", "TieBreak") };
        int PoolRank(TrainingExerciseCandidate x) => IndexOf(f.PoolOrder, x);
        Loser ByPool(TrainingExerciseCandidate x)
        {
            var key = PoolKey(chosen, x);
            return new Loser(x.ExerciseId, key == 1 ? SelectionDisposition.LostByTieBreak : SelectionDisposition.LostByOrdering, PoolRule(key).Rule, key);
        }

        ObservationState state;
        string? rule = null, criterion = null;
        var losers = new List<Loser>();
        if (f.DeclaredPool is not null)
        {
            (state, rule, criterion) = (ObservationState.Observed, "M-09", "LiftSpecificity");
            // The declared lift was taken straight from its own pool: the others of that pool were left by the same reduction that picked it,
            // and so were the candidates of the slot's list that never entered that pool (they would otherwise vanish from the trace).
            foreach (var x in considered.Where(x => !ReferenceEquals(x, chosen)))
                losers.Add(new Loser(x.ExerciseId, SelectionDisposition.ExcludedByReduction, "M-09", null));
            foreach (var x in f.Ordered.Where(x => !considered.Any(c => ReferenceEquals(c, x))))
                losers.Add(new Loser(x.ExerciseId, SelectionDisposition.ExcludedByReduction, "M-09", null));
        }
        else if (f.InWindow is null)
        {
            // The slot leads: the first of its list.
            if (considered.Count < 2) state = ObservationState.NotApplicable;
            else { state = ObservationState.Observed; (rule, criterion) = PoolRule(PoolKey(considered[0], considered[1])); }
            foreach (var x in considered.Where(x => !ReferenceEquals(x, chosen))) losers.Add(ByPool(x));
        }
        else
        {
            var members = f.InWindow;
            var uses = f.UsesBefore!;
            int UsesOf(TrainingExerciseCandidate x) => uses.GetValueOrDefault(x.ExerciseId);
            if (considered.Count < 2) state = ObservationState.NotApplicable;
            else if (members.Count == 1) (state, rule, criterion) = (ObservationState.Observed, "T-01", "IntrinsicPriority");
            else if (!ReferenceEquals(chosen, members[0])) (state, rule, criterion) = (ObservationState.Observed, "M-13", "WeeklyVariety");
            else if (!ReferenceEquals(chosen, f.PoolOrder[0]))
                (state, rule, criterion) = (ObservationState.Observed, "M-12", f.Rotation == RotationMode.Continuity ? "Continuity" : "Rotation");
            else { state = ObservationState.Observed; (rule, criterion) = PoolRule(PoolKey(chosen, members[1])); }

            foreach (var x in considered.Where(x => !ReferenceEquals(x, chosen)))
            {
                if (!members.Any(m => ReferenceEquals(m, x))) losers.Add(new Loser(x.ExerciseId, SelectionDisposition.LostByOrdering, "T-01", null));
                else if (UsesOf(x) > UsesOf(chosen)) losers.Add(new Loser(x.ExerciseId, SelectionDisposition.LostByWeeklyUse, "M-13", null));
                // Equal use: the order decided. It was the rotation when the loser would have come first without it.
                else if (PoolRank(x) < PoolRank(chosen)) losers.Add(new Loser(x.ExerciseId, SelectionDisposition.LostByRotation, "M-12", null));
                else losers.Add(ByPool(x));
            }
        }

        return new GapResolved(attempt, gapId, substitutedBy is null ? GapOutcome.Chosen : GapOutcome.Substituted, chosen.ExerciseId, via, state, rule, criterion,
            SelectionWatch.Ids(considered), losers, substitutedBy);
    }

    private static int IndexOf(IReadOnlyList<TrainingExerciseCandidate> list, TrainingExerciseCandidate x)
    {
        for (var i = 0; i < list.Count; i++)
            if (ReferenceEquals(list[i], x)) return i;
        return int.MaxValue;
    }
}
