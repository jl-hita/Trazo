namespace Trazo.Training;

/// <summary>
/// Pure search of replacement exercises for one prescribed exercise ("exercise swap").
/// It only proposes reviewed catalog exercises (or the owner's own) and never changes a plan itself.
///
/// Matching, in order of preference (internal product criteria, not literature thresholds):
///  1. Same movement pattern AND at least one shared primary muscle ("pattern" match). Ranked by the
///     share of the current primary muscles that the alternative also trains. Among the exercises the catalog rates about as
///     good as the best match, the one that keeps more of the current exercise's work muscle by muscle goes first (a hip
///     thrust shares the glutes with a deadlift but none of its hamstring and back work); then curated SelectionPriority.
///     Members of the curated rotation pool are flagged.
///  2. Only when there is no pattern match: exercises that train ALL the current primary muscles
///     whatever their pattern ("muscles" match), so a patient without the usual equipment still gets
///     an option that trains the same muscles.
///  3. Nothing suitable: an explicit message, never an invented or unreviewed suggestion.
/// Goal, minimum experience and available equipment (when the caller knows it) are always respected.
/// </summary>
public static class TrainingExerciseAlternativeFinder
{
    public const int DefaultLimit = 5;
    private const int RotationPoolSize = 3;
    private const int PoolPriorityWindow = 20;

    public const string NoAlternativeMessage =
        "No hay en el catálogo ningún ejercicio revisado que pueda sustituir a este con tu nivel, objetivo y material.";

    public static TrainingAlternativeResult Find(
        string currentExerciseId,
        IReadOnlyList<TrainingMuscleGroup> currentPrimaryMuscles,
        IReadOnlyCollection<TrainingExerciseCandidate> catalog,
        IReadOnlySet<string> excludedExerciseIds,
        TrainingGoal? goal,
        TrainingExperience? experience,
        IReadOnlyCollection<string>? availableEquipment = null,
        int limit = DefaultLimit,
        ISelectionObserver? observer = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var current = catalog.FirstOrDefault(candidate =>
            string.Equals(candidate.ExerciseId, currentExerciseId, StringComparison.OrdinalIgnoreCase));
        var primary = currentPrimaryMuscles.Count > 0 ? currentPrimaryMuscles : current?.PrimaryMuscleGroups ?? [];
        if (primary.Count == 0)
            return new([], NoAlternativeMessage);

        var equipment = new HashSet<string>(
            (availableEquipment ?? [])
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(TrainingProgramGenerator.NormalizeEquipmentToken),
            StringComparer.OrdinalIgnoreCase);

        var eligible = catalog.Where(candidate =>
                (candidate.IsReviewed || candidate.IsOwnedByCurrentProfessional)
                && !string.Equals(candidate.ExerciseId, currentExerciseId, StringComparison.OrdinalIgnoreCase)
                && !excludedExerciseIds.Contains(candidate.ExerciseId)
                // A goal or a level nobody said filters nothing.
                && (experience is not { } level || (int)candidate.MinimumExperience <= (int)level)
                && (goal is not { } wanted || candidate.SuitableGoals.Contains(wanted) || TrainingProgramGenerator.IsAccessoryGoalCompatible(candidate, wanted))
                && (equipment.Count == 0 || TrainingProgramGenerator.HasRequiredEquipment(candidate.RequiredEquipment, equipment)))
            .ToArray();

        decimal Overlap(TrainingExerciseCandidate candidate) =>
            (decimal)primary.Count(candidate.PrimaryMuscleGroups.Contains) / primary.Count;

        var matches = new List<(TrainingExerciseCandidate Candidate, string Level)>();
        if (current is not null)
            matches.AddRange(eligible
                .Where(candidate => candidate.MovementPattern == current.MovementPattern && Overlap(candidate) > 0m)
                .Select(candidate => (candidate, "pattern")));
        if (matches.Count == 0)
            matches.AddRange(eligible
                .Where(candidate => Overlap(candidate) >= 1m
                    && candidate.MovementPattern != TrainingMovementPattern.Core)
                .Select(candidate => (candidate, "muscles")));
        if (matches.Count == 0)
            return new([], NoAlternativeMessage);

        // How much of the current exercise's work, muscle by muscle, the alternative keeps (catalog contributions).
        var work = current?.Contributions().Where(part => part.Value > 0m).ToArray() ?? [];
        decimal Kept(TrainingExerciseCandidate candidate)
        {
            if (work.Length == 0) return 0m;
            var contributions = candidate.Contributions();
            return work.Sum(part => Math.Min(part.Value, contributions.GetValueOrDefault(part.Key))) / work.Sum(part => part.Value);
        }
        // Keeping more of the work never lifts a niche exercise (a deficit deadlift) over the usual ones.
        var usual = matches.Max(item => item.Candidate.SelectionPriority) - PoolPriorityWindow;

        // The direct functions of the current exercise the alternative does not serve directly (a rear fly for a lateral raise).
        static TrainingMuscleFunction[] DirectOf(TrainingExerciseCandidate exercise) =>
            exercise.Functions?.Where(f => f.Value == TrainingFunctionRole.Direct).Select(f => f.Key).Order().ToArray() ?? [];
        var currentDirect = current is null ? [] : DirectOf(current);
        int LostFunctions(TrainingExerciseCandidate candidate) => currentDirect.Except(DirectOf(candidate)).Count();

        // A hip thrust or a bridge and a deadlift share the hip extension of the glutes and little else: neither stands in for
        // the other, as the generator, which only ever adds a thrust next to the hinge.
        bool ThrustForHinge(TrainingExerciseCandidate candidate) =>
            current is not null && current.MovementPattern == TrainingMovementPattern.Hinge
            && candidate.MovementPattern == TrainingMovementPattern.Hinge
            && TrainingProgramGenerator.IsGluteOnlyHipExtension(current) != TrainingProgramGenerator.IsGluteOnlyHipExtension(candidate);

        var ranked = matches
            .OrderByDescending(item => Overlap(item.Candidate))
            .ThenBy(item => ThrustForHinge(item.Candidate))
            .ThenByDescending(item => item.Candidate.SelectionPriority >= usual)
            .ThenBy(item => LostFunctions(item.Candidate))
            // On an isolation exercise, one that cannot be loaded (a ball leg curl) goes after those that can.
            .ThenBy(item => current?.MovementPattern == TrainingMovementPattern.Accessory
                && Loadability(item.Candidate) < Loadability(current))
            .ThenByDescending(item => Kept(item.Candidate))
            .ThenByDescending(item => item.Candidate.SelectionPriority)
            .ThenBy(item => item.Candidate.ExerciseId, StringComparer.Ordinal)
            .ToArray();
        var bestPriority = ranked[0].Candidate.SelectionPriority;
        var poolIds = ranked.Take(RotationPoolSize)
            .Where(item => bestPriority - item.Candidate.SelectionPriority <= PoolPriorityWindow)
            .Select(item => item.Candidate.ExerciseId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        SelectionWatch.For(observer, 0)?.Emit(_ => new AlternativesRanked(currentExerciseId, SelectionWatch.Ids(eligible),
            ranked.Select(item => item.Candidate.ExerciseId).ToArray(), poolIds.ToArray()));
        return new(ranked.Take(Math.Clamp(limit, 1, 10)).Select(item => new TrainingExerciseAlternative(
            item.Candidate.ExerciseId,
            item.Candidate.CatalogVersion,
            item.Candidate.Name,
            item.Candidate.MovementPattern.ToString(),
            item.Candidate.PrimaryMuscleGroups.Select(muscle => muscle.ToString()).ToArray(),
            item.Candidate.SecondaryMuscleGroups.Select(muscle => muscle.ToString()).ToArray(),
            item.Candidate.RequiredEquipment.ToArray(),
            item.Level,
            poolIds.Contains(item.Candidate.ExerciseId))
        {
            Similarity = current is null ? null
                : ThrustForHinge(item.Candidate) ? TrainingAlternativeSimilarity.Different
                : Compare(current, item.Candidate, primary),
            LostMuscles = primary.Except(item.Candidate.PrimaryMuscleGroups).Select(muscle => muscle.ToString()).ToArray(),
            LostFunctions = currentDirect.Except(DirectOf(item.Candidate)).Select(function => function.ToString()).ToArray(),
            LessLoadable = current is not null && Loadability(item.Candidate) < Loadability(current)
        }).ToArray(), null);
    }

    // On an isolation exercise a machine, a cable and a dumbbell all take the load it needs, and one done with the body alone (a
    // ball leg curl) takes less than any of them; on a compound lift a barbell or a machine takes clearly more than a dumbbell.
    private static TrainingLoadTier Loadability(TrainingExerciseCandidate exercise)
    {
        var tier = TrainingExerciseSelection.LoadTier(exercise);
        if (exercise.MovementPattern != TrainingMovementPattern.Accessory) return tier;
        var most = TrainingExerciseSelection.TakesNoExternalLoad(exercise)
            ? TrainingLoadTier.Limited : TrainingLoadTier.Loadable;
        return tier < most ? tier : most;
    }

    /// <summary>
    /// How the replacement compares with what it replaces (docs/planning-engine.md). <see cref="TrainingAlternativeSimilarity.Same"/>
    /// only when everything the catalog can compare is equal: pattern, primary muscles, the sets each muscle is counted, the
    /// functions served and how far it can be loaded. It never means the loads carry over. Losing a primary muscle or a direct
    /// function changes the stimulus; anything in between is an acceptable alternative.
    /// </summary>
    private static string Compare(
        TrainingExerciseCandidate current, TrainingExerciseCandidate candidate, IReadOnlyList<TrainingMuscleGroup> primary)
    {
        static IEnumerable<(TrainingMuscleFunction, TrainingFunctionRole)> Functions(TrainingExerciseCandidate exercise) =>
            (exercise.Functions ?? new Dictionary<TrainingMuscleFunction, TrainingFunctionRole>())
            .Select(f => (f.Key, f.Value)).OrderBy(f => f.Key);
        static IEnumerable<(TrainingMuscleGroup, decimal)> Work(TrainingExerciseCandidate exercise) =>
            exercise.Contributions().Where(part => part.Value > 0m).Select(part => (part.Key, part.Value)).OrderBy(part => part.Key);

        var losesMuscle = primary.Except(candidate.PrimaryMuscleGroups).Any();
        var losesFunction = Functions(current).Any(f => f.Item2 == TrainingFunctionRole.Direct && !Functions(candidate).Contains(f));
        if (losesMuscle || losesFunction) return TrainingAlternativeSimilarity.Different;
        return current.MovementPattern == candidate.MovementPattern
            && current.PrimaryMuscleGroups.Order().SequenceEqual(candidate.PrimaryMuscleGroups.Order())
            && Work(current).SequenceEqual(Work(candidate))
            && Functions(current).SequenceEqual(Functions(candidate))
            && Loadability(candidate) >= Loadability(current)
                ? TrainingAlternativeSimilarity.Same
                : TrainingAlternativeSimilarity.Similar;
    }
}

public sealed record TrainingExerciseAlternative(
    string ExerciseId,
    string CatalogVersion,
    string Name,
    string MovementPattern,
    IReadOnlyList<string> PrimaryMuscleGroups,
    IReadOnlyList<string> SecondaryMuscleGroups,
    IReadOnlyList<string> RequiredEquipment,
    string MatchLevel,
    bool InRotationPool)
{
    /// <summary>One of <see cref="TrainingAlternativeSimilarity"/>; null when the replaced exercise is no longer in the catalog.</summary>
    public string? Similarity { get; init; }
    /// <summary>Primary muscles of the replaced exercise that this one does not have as primary.</summary>
    public IReadOnlyList<string> LostMuscles { get; init; } = [];
    /// <summary>Functions the replaced exercise serves directly that this one does not.</summary>
    public IReadOnlyList<string> LostFunctions { get; init; } = [];
    /// <summary>It can take clearly less load than the replaced exercise (a bodyweight squat for a barbell squat).</summary>
    public bool LessLoadable { get; init; }
}

public static class TrainingAlternativeSimilarity
{
    public const string Same = "same";
    public const string Similar = "similar";
    public const string Different = "different";
}

public sealed record TrainingAlternativeResult(
    IReadOnlyList<TrainingExerciseAlternative> Alternatives, string? Message);
