namespace Trazo.Training;

/// <summary>
/// What the approach-set rule needs to know of one exercise of a session, in the order it is done. <paramref name="Demanding"/> is
/// true for a lift that asks for approach sets even when its muscles are already warm (see <see cref="TrainingApproachSets.IsDemanding"/>).
/// </summary>
public sealed record ApproachSetInput(
    IReadOnlyList<string> PrimaryMuscles, int MaxRepetitions, int RestSeconds, bool Demanding = false, ExerciseRole? Role = null);

/// <summary>The approach sets one exercise gets and what they say.</summary>
public sealed record ApproachSetPrescription(int Sets, string Note);

/// <summary>
/// The single rule for approach sets, used by the generator and by every operation that changes a pending session. In order, an
/// exercise whose primary muscles are not warm yet gets them (two sets the first time, one after); a heavy low-repetition lift gets
/// the ramp of <see cref="TrainingWarmupRamp"/> instead; core-only exercises get none. A demanding lift always gets at least one,
/// even after another exercise warmed its muscles. This is an internal product convention, not a figure taken from a guideline.
/// </summary>
public static class TrainingApproachSets
{
    private static readonly string[] HeavyImplements = ["barbell", "trap-bar", "smith-machine"];

    /// <summary>
    /// PROVISIONAL (decision D-P01, to be validated by a professional): a squat or hinge pattern done with a barbell, a trap bar or a
    /// smith machine is demanding enough to want its own approach sets whatever came before. It is the definition the engine baseline
    /// already uses for "heavy lower body lift"; other lifts are left as they were until the professional review (Phase 2 reads roles).
    /// </summary>
    public static bool IsDemanding(TrainingExerciseCandidate candidate) =>
        candidate.MovementPattern is TrainingMovementPattern.Squat or TrainingMovementPattern.Hinge
        && candidate.RequiredEquipment.Any(equipment => HeavyImplements.Contains(TrainingProgramGenerator.NormalizeEquipmentToken(equipment)));

    /// <summary>The demanding exercises of a catalog, by id.</summary>
    public static IReadOnlySet<string> DemandingIds(IEnumerable<TrainingExerciseCandidate> catalog) =>
        catalog.Where(IsDemanding).Select(candidate => candidate.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);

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
            if (TrainingWarmupRamp.Applies(exercise.MaxRepetitions, exercise.RestSeconds, exercise.Role))
            {
                isFirst = false;
                var (rampSets, rampNote) = TrainingWarmupRamp.For(exercise.RestSeconds);
                result[index] = new(rampSets, rampNote);
                continue;
            }
            if (cold.Length == 0 && !exercise.Demanding) continue;
            var sets = isFirst ? 2 : 1;
            isFirst = false;
            // Warm muscles of a demanding lift: the sets are for the lift itself, named by the muscles it works.
            var named = cold.Length > 0 ? cold : exercise.PrimaryMuscles.ToArray();
            result[index] = new(sets,
                $"Haz {sets} serie(s) de aproximación muy fáciles y lejos del fallo antes de las series de trabajo, para preparar {string.Join(", ", named.Select(TrainingMuscleNames.InText))}. No cuentan como series de trabajo.");
        }
        return result;
    }
}
