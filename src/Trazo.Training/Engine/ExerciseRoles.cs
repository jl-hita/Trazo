using System.Text.Json.Serialization;

namespace Trazo.Training;

/// <summary>
/// What an exercise is for in its session. It is decided by the generator when it fills the session, stored with the prescription and
/// never worked out again from the position of the exercise. Absent in sessions generated before engine 0.32.0, in the user's own
/// plans and in exercises the user adds: nothing is assumed about those.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ExerciseRole>))]
public enum ExerciseRole
{
    /// <summary>The lift a strength session is built around.</summary>
    PrimaryLift,
    /// <summary>A compound trained for general strength.</summary>
    StrengthDevelopment,
    /// <summary>Work meant to build muscle.</summary>
    MuscleDevelopment,
    /// <summary>Core and supporting work.</summary>
    Complementary
}

/// <summary>Whether an exercise suits being the lead lift of a strength session. Only <see cref="High"/> takes the low repetitions.</summary>
public enum StrengthAptitude { High, Moderate, None }

/// <summary>
/// PROVISIONAL (not validated by a professional): which exercises of the catalog suit leading a strength session. It is stated here,
/// exercise by exercise, apart from the selection score, so that one can be corrected without touching how exercises are chosen. The
/// starting values reproduce what the engine did before the table existed (a barbell or a machine is High); in particular the inverted
/// rows are High only because their bar counts as a barbell, which is left for the professional review.
/// </summary>
public static class StrengthAptitudes
{
    private const StrengthAptitude H = StrengthAptitude.High;
    private const StrengthAptitude M = StrengthAptitude.Moderate;
    private const StrengthAptitude N = StrengthAptitude.None;
    private const TrainingImplementClass Bar = TrainingImplementClass.Barbell;
    private const TrainingImplementClass Mac = TrainingImplementClass.Machine;
    private const TrainingImplementClass Cab = TrainingImplementClass.Cable;
    private const TrainingImplementClass Free = TrainingImplementClass.FreeWeight;
    private const TrainingImplementClass Body = TrainingImplementClass.Bodyweight;

    private static readonly Dictionary<string, (StrengthAptitude Aptitude, TrainingImplementClass Implement)> Table =
        new (string Id, StrengthAptitude Aptitude, TrainingImplementClass Implement)[]
    {
        // Squat
        ("front-squat", H, Bar), ("hack-squat", H, Mac), ("horizontal-leg-press", H, Mac), ("leg-press", H, Mac),
        ("pause-squat", H, Bar), ("smith-machine-squat", H, Mac), ("squat", H, Bar), ("zercher-squat", H, Bar),
        ("bodyweight-squat", N, Body), ("db-squat", N, Free), ("goblet-squat", N, Free),
        // Hinge
        ("barbell-glute-bridge", H, Bar), ("deadlift", H, Bar), ("deficit-deadlift", H, Bar), ("good-morning", H, Bar),
        ("hex-bar-deadlift", H, Bar), ("hip-thrust", H, Bar), ("machine-back-extension", H, Mac),
        ("plate-loaded-glute-drive", H, Mac), ("rack-pull", H, Bar), ("romanian-deadlift", H, Bar), ("sumo-deadlift", H, Bar),
        ("dumbbell-romanian-deadlift", M, Free), ("glute-bridge", N, Body), ("single-leg-glute-bridge", N, Body),
        // HorizontalPush
        ("bench-press", H, Bar), ("chest-press-machine", H, Mac), ("close-grip-bench-press", H, Bar),
        ("incline-bench-press", H, Bar), ("paused-bench-press", H, Bar), ("smith-machine-bench-press", H, Mac),
        ("smith-machine-incline-bench-press", H, Mac), ("db-bench-press", M, Free), ("incline-db-press", M, Free),
        ("parallel-bar-dips", M, Body), ("weighted-dip", M, Free), ("incline-push-ups", N, Body), ("knee-push-ups", N, Body),
        ("push-up", N, Body),
        // VerticalPush
        ("machine-shoulder-press", H, Mac), ("ohp", H, Bar), ("push-press", H, Bar), ("seated-barbell-overhead-press", H, Bar),
        ("z-press", H, Bar), ("arnold-press", M, Free), ("dumbbell-shoulder-press", M, Free), ("handstand-push-up", M, Body),
        ("pike-push-up", M, Body), ("band-shoulder-press", N, Body), ("elevated-pike-push-up", N, Body),
        // HorizontalPull
        ("barbell-row", H, Bar), ("bent-knee-inverted-row", H, Bar), ("chest-supported-machine-row", H, Mac),
        ("chest-supported-t-bar-row", H, Bar), ("inverted-row", H, Bar), ("pendlay-row", H, Bar), ("t-bar-row", H, Bar),
        ("chest-supported-db-row", M, Free), ("chest-supported-kettlebell-row", M, Free), ("dumbbell-bent-over-row", M, Free),
        ("kneeling-cable-row", M, Cab), ("one-arm-seated-cable-row", M, Cab), ("seated-cable-row", M, Cab),
        ("single-arm-db-row", M, Free), ("wide-grip-seated-cable-row", M, Cab), ("band-row", N, Body),
        // VerticalPull
        ("assisted-pull-ups", H, Mac), ("lat-pulldown", H, Mac), ("v-bar-lat-pulldown", H, Mac), ("chin-ups", M, Body),
        ("pull-up", M, Body), ("weighted-pull-up", M, Free), ("band-lat-pulldown", N, Body), ("negative-pull-up", N, Body),
        // SingleLeg
        ("barbell-bulgarian-split-squat", H, Bar), ("bulgarian-split-squat", M, Free), ("pistol-squat", M, Body),
        ("reverse-lunge", M, Free), ("walking-lunge", M, Free), ("bodyweight-reverse-lunge", N, Body), ("step-ups", N, Body)
    }.ToDictionary(row => row.Id, row => (row.Aptitude, row.Implement), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// What the candidate states, else the table, else what its equipment allows. A row of the table speaks of the exercise done with one
    /// kind of implement: when the catalog describes it with another (or it is an own or unknown exercise), the equipment decides.
    /// </summary>
    public static StrengthAptitude Of(TrainingExerciseCandidate candidate) =>
        candidate.StrengthAptitude
        ?? (Table.TryGetValue(candidate.ExerciseId, out var row) && row.Implement == TrainingExerciseSelection.ImplementClass(candidate)
            ? row.Aptitude
            : FromEquipment(candidate));

    internal static bool IsHigh(TrainingExerciseCandidate candidate) => Of(candidate) == StrengthAptitude.High;

    internal static StrengthAptitude FromEquipment(TrainingExerciseCandidate candidate) =>
        TrainingExerciseSelection.LoadTier(candidate) switch
        {
            TrainingLoadTier.Heavy => StrengthAptitude.High,
            TrainingLoadTier.Loadable => StrengthAptitude.Moderate,
            _ => StrengthAptitude.None
        };
}

public static class ExerciseRoles
{
    private static readonly Version FirstEngineWithRoles = new(0, 32, 0);

    /// <summary>
    /// Whether a block was generated by an engine without roles. Its sessions keep those rules when they are generated again (the user
    /// changes the training days): what has already started is not reinterpreted.
    /// </summary>
    public static bool Predates(string? engineVersion) => !Version.TryParse(engineVersion, out var version) || version < FirstEngineWithRoles;

    /// <summary>The role of an exercise a generated session is filled with. <paramref name="leads"/>: the slot the session is built around.</summary>
    public static ExerciseRole For(TrainingGoal goal, TrainingMovementPattern pattern, bool leads)
    {
        if (pattern == TrainingMovementPattern.Core) return ExerciseRole.Complementary;
        var supporting = pattern is TrainingMovementPattern.Accessory or TrainingMovementPattern.SingleLeg;
        return goal switch
        {
            TrainingGoal.Strength => leads ? ExerciseRole.PrimaryLift
                : supporting ? ExerciseRole.MuscleDevelopment : ExerciseRole.StrengthDevelopment,
            TrainingGoal.Hypertrophy => ExerciseRole.MuscleDevelopment,
            _ => supporting ? ExerciseRole.Complementary : ExerciseRole.StrengthDevelopment
        };
    }

    /// <summary>
    /// Whether this is the lift a strength session is built around. Sessions without roles keep how they were read before: the first one.
    /// </summary>
    internal static bool IsLeadLift(TrainingExercisePrescription exercise) =>
        exercise.Role is { } role ? role == ExerciseRole.PrimaryLift : exercise.Order == 1;
}
