namespace Trazo.Training;

/// <summary>
/// A function of a muscle group that the set count of the group does not tell apart: the three parts of the deltoids, hip extension and
/// abduction of the glutes, and the two actions of the hamstrings. A function is a yes/no question of coverage ("does the plan train it
/// directly?"), never a second volume: it is not added to the effective sets of the group, and it has no coefficient.
/// </summary>
public enum TrainingMuscleFunction
{
    AnteriorDeltoid,
    LateralDeltoid,
    PosteriorDeltoid,
    GluteHipExtension,
    HipAbduction,
    HamstringHipExtension,
    KneeFlexion
}

/// <summary>
/// How an exercise serves a function. <c>Direct</c>: the movement is built around it. <c>Partial</c>: it takes a real, loaded part in it,
/// but the evidence does not justify treating it as covering the function (most of these are biomechanical inferences). Not listed:
/// stabilising, incidental or unknown.
/// </summary>
public enum TrainingFunctionRole
{
    Direct,
    Partial
}

public static class TrainingMuscleFunctions
{
    /// <summary>The muscle group each function belongs to.</summary>
    public static TrainingMuscleGroup MuscleOf(TrainingMuscleFunction function) => function switch
    {
        TrainingMuscleFunction.AnteriorDeltoid or TrainingMuscleFunction.LateralDeltoid or TrainingMuscleFunction.PosteriorDeltoid =>
            TrainingMuscleGroup.Deltoids,
        TrainingMuscleFunction.GluteHipExtension => TrainingMuscleGroup.Glutes,
        TrainingMuscleFunction.HipAbduction => TrainingMuscleGroup.Abductors,
        TrainingMuscleFunction.HamstringHipExtension or TrainingMuscleFunction.KneeFlexion => TrainingMuscleGroup.Hamstrings,
        _ => throw new ArgumentOutOfRangeException(nameof(function), function, null)
    };

    /// <summary>
    /// Whether an exercise with these muscles can serve the function that way. A direct function needs its group as a primary muscle. A
    /// partial one needs the group to count for the exercise, except for the deltoids: their total deliberately does not count presses and
    /// rows, and the functions are where that partial work is recorded.
    /// </summary>
    public static bool Fits(
        TrainingMuscleFunction function, TrainingFunctionRole role, IReadOnlyCollection<string> primary,
        IReadOnlyDictionary<string, decimal> contributions)
    {
        var muscle = MuscleOf(function);
        if (role == TrainingFunctionRole.Direct) return primary.Contains(muscle.ToString(), StringComparer.OrdinalIgnoreCase);
        return muscle == TrainingMuscleGroup.Deltoids
            || contributions.Any(c => MuscleContribution.HasAny(c.Value) && string.Equals(c.Key, muscle.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The stored names as the engine reads them; what it does not recognise is left out.</summary>
    public static IReadOnlyDictionary<TrainingMuscleFunction, TrainingFunctionRole>? Parse(IReadOnlyDictionary<string, string>? stored)
    {
        if (stored is null || stored.Count == 0) return null;
        var result = new Dictionary<TrainingMuscleFunction, TrainingFunctionRole>();
        foreach (var (name, value) in stored)
            if (Enum.TryParse<TrainingMuscleFunction>(name, out var function) && Enum.IsDefined(function)
                && Enum.TryParse<TrainingFunctionRole>(value, out var role) && Enum.IsDefined(role))
                result[function] = role;
        return result;
    }

    /// <summary>
    /// What the sessions give each function: the sets of the exercises that serve it directly and partially, kept apart and never added
    /// to each other or to the volume of the group. Sets of a group with functions from an exercise that states none for it (a custom
    /// or imported one) are counted as not assessed, so that an unknown is not read as missing work.
    /// </summary>
    public static TrainingFunctionCoverage Cover(
        IEnumerable<TrainingSessionPrescription> sessions, IEnumerable<TrainingExerciseCandidate> catalog)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(catalog);
        var byId = catalog.GroupBy(c => c.ExerciseId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var functions = Enum.GetValues<TrainingMuscleFunction>();
        var direct = functions.ToDictionary(f => f, _ => 0);
        var partial = functions.ToDictionary(f => f, _ => 0);
        var exposures = functions.ToDictionary(f => f, _ => 0);
        var unassessed = new SortedDictionary<TrainingMuscleGroup, int>();
        var subdivided = functions.Select(MuscleOf).ToHashSet();
        foreach (var session in sessions)
        {
            var trainedHere = new HashSet<TrainingMuscleFunction>();
            foreach (var exercise in session.Exercises)
            {
                var stated = byId.GetValueOrDefault(exercise.ExerciseId)?.Functions;
                foreach (var (function, role) in stated ?? new Dictionary<TrainingMuscleFunction, TrainingFunctionRole>())
                {
                    if (role == TrainingFunctionRole.Direct)
                    {
                        direct[function] += exercise.Sets;
                        trainedHere.Add(function);
                    }
                    else partial[function] += exercise.Sets;
                }
                foreach (var muscle in exercise.Contributions().Keys.Where(subdivided.Contains))
                    if (stated is null || !stated.Keys.Any(f => MuscleOf(f) == muscle))
                        unassessed[muscle] = unassessed.GetValueOrDefault(muscle) + exercise.Sets;
            }
            foreach (var function in trainedHere) exposures[function]++;
        }
        return new TrainingFunctionCoverage(
            functions.Select(f => new TrainingFunctionSets(f, direct[f], partial[f], exposures[f])).ToArray(), unassessed);
    }
}

/// <param name="DirectSessions">Sessions with at least one direct set.</param>
public sealed record TrainingFunctionSets(TrainingMuscleFunction Function, int DirectSets, int PartialSets, int DirectSessions);

public sealed record TrainingFunctionCoverage(
    IReadOnlyList<TrainingFunctionSets> Functions, IReadOnlyDictionary<TrainingMuscleGroup, int> UnassessedSets);

public sealed record TrainingWeeklyFunctionCoverage(int WeekNumber, TrainingFunctionCoverage Coverage);
