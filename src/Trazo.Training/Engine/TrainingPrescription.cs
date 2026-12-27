namespace Trazo.Training;

/// <summary>
/// Versioned, structured prescription contract for newly generated training plans.
/// Exercise names and catalog versions are snapshots so later catalog edits cannot silently rewrite history.
/// </summary>
public sealed record TrainingProgramPrescription(
    string EngineVersion,
    string Goal,
    DateOnly StartDate,
    int DurationWeeks,
    IReadOnlyList<TrainingSessionPrescription> Sessions,
    TrainingProgramQualityReport? QualityReport = null,
    TrainingProgramHistory? History = null);

/// <summary>Comparison with the previous block of the same plan (only filled by the server on previews/generation).</summary>
public sealed record TrainingProgramHistory(
    int PreviousBlockExerciseCount,
    bool ContinuesPreviousBlock,
    IReadOnlyList<TrainingHistoryExercise> Exercises);

/// <summary>Status is "kept" (also in the previous block), "new" (not used before) or "dropped" (used before, not now).</summary>
public sealed record TrainingHistoryExercise(string ExerciseId, string Name, string Status);

public sealed record TrainingSessionPrescription(
    int WeekNumber,
    DayOfWeek Day,
    string Title,
    int EstimatedDurationMinutes,
    IReadOnlyList<TrainingExercisePrescription> Exercises,
    // The supersets of a dense session; null in every other one.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<TrainingSupersetPair>? SupersetPairs = null);

public sealed record TrainingExercisePrescription(
    string ExerciseId,
    string CatalogVersion,
    string ExerciseNameSnapshot,
    int Order,
    int Sets,
    int MinRepetitions,
    int MaxRepetitions,
    decimal? TargetRepetitionsInReserve,
    int RestSeconds,
    TrainingProgressionRule ProgressionRule,
    string SelectionRationale,
    IReadOnlyList<TrainingMuscleGroup> PrimaryMuscleGroups,
    IReadOnlyList<TrainingMuscleGroup> SecondaryMuscleGroups,
    decimal? SmallestLoadIncrementKg = null,
    decimal? MaximumLoadIncreasePercent = null,
    int? WarmupSets = null,
    string? WarmupNote = null,
    decimal? TargetLoadKg = null,
    string? LoadBasis = null,
    // The secondary muscles that count as a set. Null only in prescriptions stored before the field existed.
    IReadOnlyList<TrainingMuscleGroup>? EffectiveSecondaryMuscleGroups = null,
    // Absent means straight sets; it is not written then, so prescriptions without a technique are stored as before.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    TrainingTechniquePrescription? Technique = null,
    // How much a set counts for each muscle, as the catalog said when the exercise was prescribed. Null in older prescriptions, which
    // count 1 for the primary muscles and TrainingStimulus.Indirect for the effective secondary ones.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<TrainingMuscleGroup, decimal>? MuscleContributions = null,
    // What the exercise is for in the session. Null (not written) in older prescriptions and in what the user wrote or added.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ExerciseRole? Role = null,
    // The muscles that take part with no reliable magnitude, as the catalog or the configuration said when the exercise was prescribed. They count nothing and are not a zero (TrainingStimulus).
    // Null (not written) in every prescription made before the state existed, so stored plans read and write exactly as before.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<TrainingMuscleGroup>? ParticipatingWithoutMagnitude = null,
    // The muscles whose participation the configuration declares unknown (D-129). They count nothing, are not a zero and take no default. Null (not written) when there are none.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<TrainingMuscleGroup>? ParticipationUnknown = null);

/// <summary>Controlled vocabulary for reviewed exercise muscle metadata.</summary>
public enum TrainingMuscleGroup
{
    Chest,
    Lats,
    UpperBack,
    Deltoids,
    Biceps,
    Triceps,
    Forearms,
    Abdominals,
    Obliques,
    ErectorSpinae,
    Glutes,
    Quadriceps,
    Hamstrings,
    Calves,
    Adductors,
    Abductors,
    HipFlexors,
    Serratus,
    TibialisAnterior,
    RotatorCuff
}

public enum TrainingProgressionRule
{
    None,
    DoubleProgression,
    IncreaseLoadWithinLimits
}

/// <summary>
/// Validates structural invariants before a generated plan can be persisted or presented.
/// It intentionally does not claim that an otherwise valid plan is physiologically optimal.
/// </summary>
public static class TrainingPrescriptionValidator
{
    public static IReadOnlyList<string> Validate(TrainingProgramPrescription? plan)
    {
        var errors = new List<string>();
        if (plan is null)
        {
            errors.Add("El plan es obligatorio.");
            return errors;
        }

        if (string.IsNullOrWhiteSpace(plan.EngineVersion) || plan.EngineVersion.Length > 40)
            errors.Add("La versión del motor debe tener entre 1 y 40 caracteres.");
        if (string.IsNullOrWhiteSpace(plan.Goal) || plan.Goal.Length > 80)
            errors.Add("El objetivo debe tener entre 1 y 80 caracteres.");
        if (plan.DurationWeeks is < 1 or > 52)
            errors.Add("La duración del plan debe estar entre 1 y 52 semanas.");
        if (plan.Sessions is null || plan.Sessions.Count == 0)
        {
            errors.Add("El plan debe contener al menos una sesión.");
            return errors;
        }

        var sessionKeys = new HashSet<(int Week, DayOfWeek Day)>();
        for (var sessionIndex = 0; sessionIndex < plan.Sessions.Count; sessionIndex++)
        {
            var session = plan.Sessions[sessionIndex];
            var prefix = $"Sesión {sessionIndex + 1}";

            if (session.WeekNumber < 1 || session.WeekNumber > plan.DurationWeeks)
                errors.Add($"{prefix}: la semana debe estar dentro de la duración del plan.");
            if (!Enum.IsDefined(session.Day))
                errors.Add($"{prefix}: el día de la semana no es válido.");
            if (!sessionKeys.Add((session.WeekNumber, session.Day)))
                errors.Add($"{prefix}: hay más de una sesión asignada al mismo día de esa semana.");
            if (string.IsNullOrWhiteSpace(session.Title) || session.Title.Length > 160)
                errors.Add($"{prefix}: el título debe tener entre 1 y 160 caracteres.");
            if (session.EstimatedDurationMinutes is < 1 or > 180)
                errors.Add($"{prefix}: la duración estimada debe estar entre 1 y 180 minutos.");
            if (session.Exercises is null || session.Exercises.Count == 0)
            {
                errors.Add($"{prefix}: debe contener al menos un ejercicio.");
                continue;
            }
            if (session.Exercises.Count > 20)
                errors.Add($"{prefix}: no puede contener más de 20 ejercicios.");

            var exerciseOrders = new HashSet<int>();
            for (var exerciseIndex = 0; exerciseIndex < session.Exercises.Count; exerciseIndex++)
            {
                var exercise = session.Exercises[exerciseIndex];
                var exercisePrefix = $"{prefix}, ejercicio {exerciseIndex + 1}";

                if (string.IsNullOrWhiteSpace(exercise.ExerciseId) || exercise.ExerciseId.Length > 100)
                    errors.Add($"{exercisePrefix}: el identificador estable del ejercicio es obligatorio (máximo 100 caracteres).");
                if (string.IsNullOrWhiteSpace(exercise.CatalogVersion) || exercise.CatalogVersion.Length > 40)
                    errors.Add($"{exercisePrefix}: la versión del catálogo es obligatoria (máximo 40 caracteres).");
                if (string.IsNullOrWhiteSpace(exercise.ExerciseNameSnapshot) || exercise.ExerciseNameSnapshot.Length > 160)
                    errors.Add($"{exercisePrefix}: el nombre histórico del ejercicio es obligatorio (máximo 160 caracteres).");
                if (exercise.Order < 1 || !exerciseOrders.Add(exercise.Order))
                    errors.Add($"{exercisePrefix}: el orden debe ser positivo y no repetirse.");
                if (exercise.Sets is < 1 or > 10)
                    errors.Add($"{exercisePrefix}: las series deben estar entre 1 y 10.");
                if (exercise.MinRepetitions is < 1 or > 30 ||
                    exercise.MaxRepetitions is < 1 or > 30 ||
                    exercise.MinRepetitions > exercise.MaxRepetitions)
                    errors.Add($"{exercisePrefix}: el rango de repeticiones debe ser válido entre 1 y 30.");
                if (exercise.TargetRepetitionsInReserve is < 0 or > 5)
                    errors.Add($"{exercisePrefix}: el RIR objetivo debe estar entre 0 y 5.");
                if (exercise.RestSeconds is < 0 or > 600)
                    errors.Add($"{exercisePrefix}: el descanso debe estar entre 0 y 600 segundos.");
                if (exercise.SmallestLoadIncrementKg is <= 0)
                    errors.Add($"{exercisePrefix}: el incremento mínimo de carga debe ser positivo cuando se especifica.");
                if (exercise.MaximumLoadIncreasePercent is <= 0 or > 10)
                    errors.Add($"{exercisePrefix}: el incremento máximo de carga debe ser mayor que 0 y no superar el 10 % cuando se especifica.");
                if (exercise.WarmupSets is < 0 or > TrainingWarmupRamp.MaximumSets || exercise.WarmupNote?.Length > 300)
                    errors.Add($"{exercisePrefix}: las series de aproximación deben estar entre 0 y 4 y la nota admite hasta 300 caracteres.");
                if (exercise.TargetLoadKg is <= 0 or > 1000 || exercise.LoadBasis?.Length > 300)
                    errors.Add($"{exercisePrefix}: la carga objetivo debe ser positiva (máximo 1000 kg) y su motivo admite hasta 300 caracteres.");
                if (!Enum.IsDefined(exercise.ProgressionRule))
                    errors.Add($"{exercisePrefix}: la regla de progresión no es válida.");
                if (string.IsNullOrWhiteSpace(exercise.SelectionRationale) || exercise.SelectionRationale.Length > 500)
                    errors.Add($"{exercisePrefix}: debe documentarse el motivo de selección (máximo 500 caracteres).");
                if (exercise.PrimaryMuscleGroups is null || exercise.PrimaryMuscleGroups.Count == 0)
                    errors.Add($"{exercisePrefix}: debe declarar al menos un grupo muscular principal revisado.");
                if (exercise.SecondaryMuscleGroups is null)
                    errors.Add($"{exercisePrefix}: la lista de grupos musculares secundarios es obligatoria, aunque esté vacía.");
                if (exercise.PrimaryMuscleGroups is not null)
                {
                    if (exercise.PrimaryMuscleGroups.Any(muscle => !Enum.IsDefined(muscle)))
                        errors.Add($"{exercisePrefix}: contiene un grupo muscular principal no válido.");
                    if (exercise.PrimaryMuscleGroups.Distinct().Count() != exercise.PrimaryMuscleGroups.Count)
                        errors.Add($"{exercisePrefix}: repite grupos musculares principales.");
                }
                if (exercise.ParticipatingWithoutMagnitude is { Count: > 0 } withoutMagnitude)
                {
                    if (withoutMagnitude.Any(muscle => !Enum.IsDefined(muscle)) || withoutMagnitude.Distinct().Count() != withoutMagnitude.Count)
                        errors.Add($"{exercisePrefix}: la lista de músculos que participan sin magnitud estimada no es válida.");
                    if (exercise.MuscleContributions is { } stated && withoutMagnitude.Any(stated.ContainsKey))
                        errors.Add($"{exercisePrefix}: un músculo no puede participar sin magnitud estimada y tener a la vez un coeficiente declarado.");
                }
                if (exercise.ParticipationUnknown is { Count: > 0 } unknownParticipation)
                {
                    if (unknownParticipation.Any(muscle => !Enum.IsDefined(muscle)) || unknownParticipation.Distinct().Count() != unknownParticipation.Count)
                        errors.Add($"{exercisePrefix}: la lista de músculos con participación desconocida no es válida.");
                    if (exercise.MuscleContributions is { } statedUnknown && unknownParticipation.Any(statedUnknown.ContainsKey))
                        errors.Add($"{exercisePrefix}: un músculo no puede tener participación desconocida y un coeficiente declarado a la vez.");
                    if (exercise.ParticipatingWithoutMagnitude is { } both && unknownParticipation.Any(both.Contains))
                        errors.Add($"{exercisePrefix}: un músculo no puede participar sin magnitud estimada y tener la participación desconocida a la vez.");
                }
                if (exercise.SecondaryMuscleGroups is not null)
                {
                    if (exercise.SecondaryMuscleGroups.Any(muscle => !Enum.IsDefined(muscle)))
                        errors.Add($"{exercisePrefix}: contiene un grupo muscular secundario no válido.");
                    if (exercise.SecondaryMuscleGroups.Distinct().Count() != exercise.SecondaryMuscleGroups.Count)
                        errors.Add($"{exercisePrefix}: repite grupos musculares secundarios.");
                    if (exercise.PrimaryMuscleGroups is not null &&
                        exercise.PrimaryMuscleGroups.Intersect(exercise.SecondaryMuscleGroups).Any())
                        errors.Add($"{exercisePrefix}: un grupo muscular no puede ser principal y secundario a la vez.");
                }
            }
        }

        return errors;
    }
}


/// <summary>
/// How much one working set of an exercise counts toward the weekly volume of each muscle: 1 for the primary muscles, a fraction for
/// the secondary ones with a meaningful dynamic contribution (0.5 in the reviewed catalog) and nothing for incidental or stabilising
/// work. The values are reviewed catalog data (<see cref="TrainingExerciseCandidate.MuscleContributions"/>, copied into every
/// prescription), never deduced from an exercise id. They are operative counting coefficients (the "fractional" counting that fitted
/// dose-response best in Pelland et al. 2026) and not a share of activation, of EMG or of growth. This is the ONLY definition of
/// effective volume: generation, balancing, adaptation, recovery, learning and statistics all read it.
/// </summary>
public static class TrainingStimulus
{
    /// <summary>A set of an exercise for its primary muscle (a direct set).</summary>
    public const decimal Direct = 1m;
    /// <summary>A meaningful secondary muscle when the data does not state its own coefficient (an indirect set).</summary>
    public const decimal Indirect = 0.5m;
    // The coefficients the catalog and the sealed sets admit are the eleven tenths from 0 to 1: MuscleContribution.OnScale / Refusal, the one definition. (Until delivery 3 of the decimal-contribution work the catalog had its own list of quarters here.)

    /// <summary>The muscles that count and by how much; muscles that do not count are absent.</summary>
    /// <param name="effectiveSecondary">The secondary muscles that count; all that a prescription stored before the coefficients says.</param>
    /// <param name="stated">The coefficients the exercise states. They win over the two defaults, including a zero.</param>
    /// <param name="participatingWithoutMagnitude">
    /// Muscles that take part with no reliable magnitude. A muscle named here counts nothing, and the default of the lists (1 for a primary, 0.5 for a counted secondary) is NOT applied to it: a default
    /// would invent a number the model does not have. It is not a stated zero either (see <see cref="Read"/>). A coefficient the set states for the same muscle still wins, which a validator reports as a
    /// contradiction. Null or empty changes nothing.
    /// </param>
    public static IReadOnlyDictionary<TrainingMuscleGroup, decimal> Of(
        IEnumerable<TrainingMuscleGroup> primary, IEnumerable<TrainingMuscleGroup>? effectiveSecondary,
        IReadOnlyDictionary<TrainingMuscleGroup, decimal>? stated = null,
        IReadOnlyCollection<TrainingMuscleGroup>? participatingWithoutMagnitude = null)
    {
        var result = new Dictionary<TrainingMuscleGroup, decimal>();
        var listed = new HashSet<TrainingMuscleGroup>();
        void Add(TrainingMuscleGroup muscle, decimal fallback)
        {
            listed.Add(muscle);
            if (participatingWithoutMagnitude is { Count: > 0 } && participatingWithoutMagnitude.Contains(muscle) && !(stated?.ContainsKey(muscle) ?? false)) return;
            var value = stated is not null && stated.TryGetValue(muscle, out var own) ? own : fallback;
            if (MuscleContribution.HasAny(value)) result.TryAdd(muscle, Math.Min(Direct, value));
        }
        foreach (var muscle in primary) Add(muscle, Direct);
        foreach (var muscle in effectiveSecondary ?? []) Add(muscle, Indirect);
        // V-X: a relation the set states for a muscle the lists do not name still counts. The lists give defaults and the role; the set, when it has a row, has the last word.
        if (stated is not null)
            foreach (var (muscle, value) in stated)
                if (!listed.Contains(muscle) && MuscleContribution.HasAny(value)) result.TryAdd(muscle, Math.Min(Direct, value));
        return result;
    }

    /// <summary>
    /// One muscle of one exercise, read in the questions that must not be mixed up: whether the set has a row (<see cref="RelationState"/>), how big the contribution is, and the role
    /// the catalog lists give it. A muscle with no row and no list has State NotStated and counts nothing.
    /// </summary>
    public static ContributionReading Read(
        IEnumerable<TrainingMuscleGroup> primary, IEnumerable<TrainingMuscleGroup>? effectiveSecondary,
        IReadOnlyDictionary<TrainingMuscleGroup, decimal>? stated, TrainingMuscleGroup muscle,
        IReadOnlyCollection<TrainingMuscleGroup>? participatingWithoutMagnitude = null,
        IReadOnlyCollection<TrainingMuscleGroup>? participationUnknown = null)
    {
        var state = stated is not null && stated.TryGetValue(muscle, out var own)
            ? (MuscleContribution.HasAny(own) ? RelationState.StatedPositive : RelationState.StatedZero)
            : participatingWithoutMagnitude is { Count: > 0 } && participatingWithoutMagnitude.Contains(muscle) ? RelationState.ParticipatesMagnitudeNotEstimated
            : participationUnknown is { Count: > 0 } && participationUnknown.Contains(muscle) ? RelationState.ParticipationUnknown
            : RelationState.NotStated;
        var value = Of(primary, effectiveSecondary, stated, Excluded(participatingWithoutMagnitude, participationUnknown)).GetValueOrDefault(muscle);
        return new ContributionReading(state, value, MuscleContribution.BandOf(value), primary.Contains(muscle), (effectiveSecondary ?? []).Contains(muscle));
    }

    /// <summary>The muscles that take no default and count nothing: those that participate without a magnitude and those whose participation is unknown. What differs between them is reported, not counted.</summary>
    public static IReadOnlyCollection<TrainingMuscleGroup>? Excluded(IReadOnlyCollection<TrainingMuscleGroup>? withoutMagnitude, IReadOnlyCollection<TrainingMuscleGroup>? unknown) =>
        withoutMagnitude is not { Count: > 0 } ? unknown : unknown is not { Count: > 0 } ? withoutMagnitude : withoutMagnitude.Concat(unknown).Distinct().ToList();

    public static IReadOnlyDictionary<TrainingMuscleGroup, decimal> Contributions(this TrainingExercisePrescription exercise) =>
        Of(exercise.PrimaryMuscleGroups, exercise.EffectiveSecondaryMuscleGroups, exercise.MuscleContributions, Excluded(exercise.ParticipatingWithoutMagnitude, exercise.ParticipationUnknown));

    public static IReadOnlyDictionary<TrainingMuscleGroup, decimal> Contributions(this TrainingExerciseCandidate exercise) =>
        Of(exercise.PrimaryMuscleGroups, exercise.EffectiveSecondaryMuscleGroups, exercise.MuscleContributions, Excluded(exercise.ParticipatingWithoutMagnitude, exercise.ParticipationUnknown));

    /// <summary>One muscle of one exercise read in all its states, including <see cref="RelationState.ParticipatesMagnitudeNotEstimated"/>.</summary>
    public static ContributionReading ReadingOf(this TrainingExercisePrescription exercise, TrainingMuscleGroup muscle) =>
        Read(exercise.PrimaryMuscleGroups, exercise.EffectiveSecondaryMuscleGroups, exercise.MuscleContributions, muscle, exercise.ParticipatingWithoutMagnitude, exercise.ParticipationUnknown);

    public static ContributionReading ReadingOf(this TrainingExerciseCandidate exercise, TrainingMuscleGroup muscle) =>
        Read(exercise.PrimaryMuscleGroups, exercise.EffectiveSecondaryMuscleGroups, exercise.MuscleContributions, muscle, exercise.ParticipatingWithoutMagnitude, exercise.ParticipationUnknown);

    /// <summary>What one set counts for a muscle; zero when it does not count.</summary>
    public static decimal Contribution(this TrainingExercisePrescription exercise, TrainingMuscleGroup muscle) =>
        exercise.Contributions().GetValueOrDefault(muscle);

    public static IReadOnlySet<TrainingMuscleGroup> StimulatedMuscles(this TrainingExercisePrescription exercise) =>
        exercise.Contributions().Keys.ToHashSet();

    public static IReadOnlySet<TrainingMuscleGroup> StimulatedMuscles(this TrainingExerciseCandidate exercise) =>
        exercise.Contributions().Keys.ToHashSet();

    /// <summary>Effective sets per muscle of the given exercises.</summary>
    public static IReadOnlyDictionary<TrainingMuscleGroup, decimal> Volume(IEnumerable<TrainingExercisePrescription> exercises)
    {
        var volume = new Dictionary<TrainingMuscleGroup, decimal>();
        foreach (var exercise in exercises)
            foreach (var (muscle, contribution) in exercise.Contributions())
                volume[muscle] = volume.GetValueOrDefault(muscle) + exercise.Sets * contribution;
        return volume;
    }

    /// <summary>The coefficients by muscle name, for the parts of the application that read the catalog and must agree with the plan.</summary>
    public static IReadOnlyDictionary<string, decimal> ByName(
        IEnumerable<string> primary, IEnumerable<string> effectiveSecondary, IReadOnlyDictionary<string, decimal>? stated = null,
        IEnumerable<string>? participatingWithoutMagnitude = null, IEnumerable<string>? participationUnknown = null)
    {
        static IEnumerable<TrainingMuscleGroup> Names(IEnumerable<string> names) =>
            names.Select(name => Enum.TryParse<TrainingMuscleGroup>(name, out var muscle) ? (TrainingMuscleGroup?)muscle : null)
                .Where(muscle => muscle is not null).Select(muscle => muscle!.Value);
        return Of(Names(primary), Names(effectiveSecondary), Parse(stated), Excluded(participatingWithoutMagnitude is null ? null : Names(participatingWithoutMagnitude).ToList(), participationUnknown is null ? null : Names(participationUnknown).ToList()))
            .ToDictionary(pair => pair.Key.ToString(), pair => pair.Value, StringComparer.Ordinal);
    }

    /// <summary>Coefficients stored by muscle name, in the engine's vocabulary; unknown names are dropped. Null when there are none.</summary>
    public static IReadOnlyDictionary<TrainingMuscleGroup, decimal>? Parse(IReadOnlyDictionary<string, decimal>? stated)
    {
        if (stated is null) return null;
        var result = new SortedDictionary<TrainingMuscleGroup, decimal>();
        foreach (var (name, value) in stated)
            if (Enum.TryParse<TrainingMuscleGroup>(name, out var muscle) && Enum.IsDefined(muscle)) result[muscle] = value;
        return result.Count == 0 ? null : result;
    }
}

/// <summary>An inclusive range of repetitions.</summary>
public sealed record TrainingRepetitionRange(int Min, int Max)
{
    public bool Contains(TrainingRepetitionRange other) => other.Min >= Min && other.Max <= Max;
}
