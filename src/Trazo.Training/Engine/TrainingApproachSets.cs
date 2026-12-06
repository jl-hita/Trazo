namespace Trazo.Training;

/// <summary>What the approach-set rule needs to know of one exercise of a session, in the order it is done.</summary>
public sealed record ApproachSetInput(IReadOnlyList<string> PrimaryMuscles, int MaxRepetitions, int RestSeconds);

/// <summary>The approach sets one exercise gets and what they say.</summary>
public sealed record ApproachSetPrescription(int Sets, string Note);

/// <summary>
/// The single rule for approach sets, used by the generator and by every operation that changes a pending session. In order, an
/// exercise whose primary muscles are not warm yet gets them (two sets the first time, one after); a heavy low-repetition lift gets
/// the ramp of <see cref="TrainingWarmupRamp"/> instead; core-only exercises get none. This is an internal product convention, not
/// a figure taken from a guideline.
/// </summary>
public static class TrainingApproachSets
{
    /// <summary>One entry per exercise, in the order given; null where the exercise gets no approach sets.</summary>
    public static IReadOnlyList<ApproachSetPrescription?> For(IReadOnlyList<ApproachSetInput> inOrder)
    {
        var warmed = new HashSet<string>(StringComparer.Ordinal);
        var isFirst = true;
        var result = new ApproachSetPrescription?[inOrder.Count];
        for (var index = 0; index < inOrder.Count; index++)
        {
            var exercise = inOrder[index];
            var coreOnly = exercise.PrimaryMuscles.All(name => name is "Abdominals" or "Obliques");
            var cold = exercise.PrimaryMuscles.Where(name => !warmed.Contains(name)).ToArray();
            warmed.UnionWith(exercise.PrimaryMuscles);
            if (coreOnly) continue;
            if (TrainingWarmupRamp.Applies(exercise.MaxRepetitions, exercise.RestSeconds))
            {
                isFirst = false;
                var (rampSets, rampNote) = TrainingWarmupRamp.For(exercise.RestSeconds);
                result[index] = new(rampSets, rampNote);
                continue;
            }
            if (cold.Length == 0) continue;
            var sets = isFirst ? 2 : 1;
            isFirst = false;
            result[index] = new(sets,
                $"Haz {sets} serie(s) de aproximación muy fáciles y lejos del fallo antes de las series de trabajo, para preparar {string.Join(", ", cold.Select(TrainingMuscleNames.InText))}. No cuentan como series de trabajo.");
        }
        return result;
    }
}
