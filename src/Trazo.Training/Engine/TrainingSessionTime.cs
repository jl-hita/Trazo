namespace Trazo.Training;

/// <summary>
/// The duration a person is told: the allocation model plus what it leaves out. The approach sets count by what each exercise
/// prescribes (the fixed allowance of the session covers two; each one beyond takes <see cref="TrainingWarmupRamp.SecondsPerExtraSet"/>
/// seconds, which replaces the extra time the model gave the ramp of a heavy lift on its own) and an exercise done one side at a time
/// takes its work twice. A convention of the product, not a measurement of anybody's session.
/// </summary>
public static class TrainingSessionTime
{
    public static decimal ShownSeconds(
        decimal modelSeconds, IReadOnlyList<TrainingExercisePrescription> exercises, IReadOnlySet<string>? unilateral)
    {
        var seconds = modelSeconds;
        seconds -= exercises.Sum(e => TrainingWarmupRamp.ExtraSeconds(e.MaxRepetitions, e.RestSeconds, e.Role));
        seconds += Math.Max(0, exercises.Sum(e => e.WarmupSets ?? 0) - TrainingWarmupRamp.AllowedSets) * TrainingWarmupRamp.SecondsPerExtraSet;
        if (unilateral is not null)
            seconds += exercises.Where(e => unilateral.Contains(e.ExerciseId))
                .Sum(e => e.Sets * (e.MinRepetitions + e.MaxRepetitions) / 2m * TrainingProgramVolumeAllocator.SecondsPerRepEstimate);
        return seconds;
    }

    /// <summary>The same figure for a session that has no approach sets written yet: they are worked out in the order it has.</summary>
    internal static decimal PlanningSeconds(
        TrainingSessionPrescription session, IReadOnlySet<string> unilateral, IReadOnlySet<string> demanding)
    {
        var ordered = session.Exercises.OrderBy(e => e.Order).ToArray();
        var approach = TrainingApproachSets.For(ordered.Select(e => new ApproachSetInput(
            e.PrimaryMuscleGroups.Select(m => m.ToString()).ToArray(), e.MaxRepetitions, e.RestSeconds,
            demanding.Contains(e.ExerciseId), e.Role)).ToArray());
        var withApproach = ordered.Select((e, i) => e with { WarmupSets = approach[i]?.Sets }).ToArray();
        return ShownSeconds(TrainingProgramVolumeAllocator.EstimateDurationSeconds(session), withApproach, unilateral);
    }
}
