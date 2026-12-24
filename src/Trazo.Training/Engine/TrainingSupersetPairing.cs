namespace Trazo.Training;

/// <summary>
/// Dense sessions: how the engine pairs exercises into supersets BEFORE giving out the sets, so the time a superset frees is part
/// of the time budget instead of something looked for afterwards. Only a request that asks for density uses it.
/// <list type="bullet">
/// <item>Eligible: exercises the catalog admits a technique on (stable and safe to take close to failure). Of the compounds only
/// upper-body pushes and pulls that admit a drop set, that is, guided or supported ones: never a squat, a hinge, a single-leg lift,
/// a barbell press or a pull-up.</item>
/// <item>Compatible: no muscle counts for half a set or more in both; two compounds only as a push with a pull.</item>
/// <item>Order of preference: push with pull, opposing isolations, unrelated isolations, a compound with an unrelated isolation.</item>
/// </list>
/// Deterministic. The rests are internal product choices, not demonstrated recommendations.
/// </summary>
public static class TrainingSupersetPairing
{
    public const int RestBetweenSeconds = 15;
    public const int MinimumRestAfterRoundSeconds = 60;
    // The partner exercise already rests the muscle that long: it is taken from the longer prescribed rest of the two.
    private const int PartnerRestSeconds = 30;

    private static readonly (TrainingMuscleGroup First, TrainingMuscleGroup Second)[] Opposing =
    [
        (TrainingMuscleGroup.Biceps, TrainingMuscleGroup.Triceps), (TrainingMuscleGroup.Chest, TrainingMuscleGroup.UpperBack),
        (TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats), (TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Hamstrings)
    ];

    private static bool IsPush(TrainingMovementPattern pattern) =>
        pattern is TrainingMovementPattern.HorizontalPush or TrainingMovementPattern.VerticalPush;

    private static bool IsPull(TrainingMovementPattern pattern) =>
        pattern is TrainingMovementPattern.HorizontalPull or TrainingMovementPattern.VerticalPull;

    public static bool IsEligible(TrainingExerciseCandidate exercise)
    {
        if (exercise.AllowedTechniques is not { Count: > 0 } allowed) return false;
        if (exercise.MovementPattern == TrainingMovementPattern.Accessory) return true;
        return (IsPush(exercise.MovementPattern) || IsPull(exercise.MovementPattern)) &&
               allowed.Contains(TrainingTechniqueType.DropSet);
    }

    /// <summary>The preference of a pair (lower is better); null when the two exercises must not be alternated.</summary>
    public static int? Rank(TrainingExerciseCandidate first, TrainingExerciseCandidate second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (!IsEligible(first) || !IsEligible(second)) return null;
        var other = second.Contributions();
        if (first.Contributions().Any(pair => MuscleContribution.IsRelevant(pair.Value) &&
                MuscleContribution.IsRelevant(other.GetValueOrDefault(pair.Key)))) return null;
        var compounds = (first.MovementPattern != TrainingMovementPattern.Accessory ? 1 : 0) +
                        (second.MovementPattern != TrainingMovementPattern.Accessory ? 1 : 0);
        if (compounds == 2)
            return IsPush(first.MovementPattern) && IsPull(second.MovementPattern) ||
                   IsPull(first.MovementPattern) && IsPush(second.MovementPattern) ? 0 : null;
        if (compounds == 1) return 3;
        return Opposing.Any(o =>
            first.PrimaryMuscleGroups.Contains(o.First) && second.PrimaryMuscleGroups.Contains(o.Second) ||
            first.PrimaryMuscleGroups.Contains(o.Second) && second.PrimaryMuscleGroups.Contains(o.First)) ? 1 : 2;
    }

    /// <summary>The supersets of a session: each exercise in one at most.</summary>
    /// <param name="unpaired">Exercises never alternated (recent pain).</param>
    public static IReadOnlyList<TrainingSupersetPair> Pair(
        IReadOnlyList<TrainingExercisePrescription> exercises,
        IReadOnlyDictionary<string, TrainingExerciseCandidate> catalog, IReadOnlySet<string> unpaired)
    {
        ArgumentNullException.ThrowIfNull(exercises);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(unpaired);
        var usable = exercises.OrderBy(e => e.Order)
            .Where(e => !unpaired.Contains(e.ExerciseId) && catalog.ContainsKey(e.ExerciseId)).ToArray();
        var options = (from i in Enumerable.Range(0, usable.Length)
                       from j in Enumerable.Range(i + 1, usable.Length - i - 1)
                       let rank = Rank(catalog[usable[i].ExerciseId], catalog[usable[j].ExerciseId])
                       where rank is not null
                       orderby rank, usable[i].Order, usable[j].Order
                       select (First: usable[i], Second: usable[j])).ToArray();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pairs = new List<TrainingSupersetPair>();
        foreach (var (first, second) in options)
        {
            if (taken.Contains(first.ExerciseId) || taken.Contains(second.ExerciseId)) continue;
            taken.Add(first.ExerciseId);
            taken.Add(second.ExerciseId);
            var rest = Math.Max(MinimumRestAfterRoundSeconds, Math.Max(first.RestSeconds, second.RestSeconds) - PartnerRestSeconds);
            pairs.Add(new(first.ExerciseId, second.ExerciseId, RestBetweenSeconds, rest));
        }
        return pairs;
    }

    /// <summary>The same exercises with the second of each pair right after the first, the pairs in the order of the session.</summary>
    public static TrainingSessionPrescription PlaceTogether(TrainingSessionPrescription session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.SupersetPairs is not { Count: > 0 } pairs) return session;
        var ordered = session.Exercises.OrderBy(e => e.Order).ToList();
        var placed = new List<TrainingSupersetPair>();
        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var exercise in ordered.ToArray())
        {
            if (done.Contains(exercise.ExerciseId)) continue;
            var pair = pairs.FirstOrDefault(p => p.FirstExerciseId == exercise.ExerciseId || p.SecondExerciseId == exercise.ExerciseId);
            if (pair is null) continue;
            var partnerId = pair.FirstExerciseId == exercise.ExerciseId ? pair.SecondExerciseId : pair.FirstExerciseId;
            var partner = ordered.First(e => e.ExerciseId == partnerId);
            ordered.Remove(partner);
            ordered.Insert(ordered.IndexOf(exercise) + 1, partner);
            placed.Add(pair with { FirstExerciseId = exercise.ExerciseId, SecondExerciseId = partnerId });
            done.Add(exercise.ExerciseId);
            done.Add(partnerId);
        }
        return session with { Exercises = ordered.Select((e, i) => e with { Order = i + 1 }).ToArray(), SupersetPairs = placed };
    }
}

/// <summary>Two exercises of a session alternated by rounds.</summary>
public sealed record TrainingSupersetPair(
    string FirstExerciseId, string SecondExerciseId, int RestBetweenSeconds, int RestAfterRoundSeconds);

/// <summary>Asks the generator for dense sessions.</summary>
/// <param name="Supersets">False holds every superset back (recent pain); the other density rules still apply.</param>
/// <param name="UnpairedExerciseIds">Exercises never put in a superset.</param>
public sealed record TrainingDensityRequest(
    bool Supersets = true,
    IReadOnlyList<string>? UnpairedExerciseIds = null,
    // Advanced density may prefer an almost equally suitable pairable compound. Intermediate density must not.
    bool PreferPairableExercises = true);
