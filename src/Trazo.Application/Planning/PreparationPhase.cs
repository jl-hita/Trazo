using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>How ready for training the user says they are when the plan is created.</summary>
public enum TrainingReadiness
{
    /// <summary>Trains regularly: no preparation.</summary>
    Regular,
    /// <summary>New to the gym.</summary>
    New,
    /// <summary>Comes back after a break.</summary>
    Returning
}

/// <summary>How a preparation eases somebody in: the share of the generated sets it keeps and how far from failure it asks to stop.</summary>
/// <param name="Name">Stable name of the profile, shown in the generation notes and tests.</param>
/// <param name="FirstWeekVolume">Fraction of the generated sets kept in the first week.</param>
/// <param name="LastWeekVolume">Fraction kept in the last week; the weeks in between ramp linearly.</param>
/// <param name="FirstWeeksRir">Repetitions in reserve asked of every week but the last.</param>
/// <param name="LastWeekRir">Repetitions in reserve asked of the last week of a preparation longer than one week.</param>
public sealed record PreparationProfile(string Name, decimal FirstWeekVolume, decimal LastWeekVolume, decimal FirstWeeksRir, decimal LastWeekRir);

/// <summary>
/// The first weeks of a plan for somebody who is new or comes back after a break: a few weeks of little volume, far from failure,
/// before the plan proper (accumulation, intensification, deloads) starts. The engine generates the block as accumulation and this
/// lowers it, the same way <see cref="IntensificationPhase"/> raises the intensity of its block; the shared engine is untouched.
///
/// Three profiles, chosen from what the user says (starting point, break length) and the level they declared. Every figure is a
/// product decision, NOT a figure prescribed by a guideline; docs/preparation-evidence.md lists what the literature does and does not
/// support. The direction it supports: little volume is enough to progress when untrained; strength is kept better than muscle size
/// through a break and returns faster than it was gained, so an experienced lifter needs a shorter and lighter easing-in than a
/// newcomer; the first sessions after a long gap carry most of the soreness, which the repeated-bout effect attenuates afterwards; and
/// people who are new to training judge their reserve poorly, which is why they stay further from failure.
/// </summary>
public static class PreparationPhase
{
    public const string PhaseType = "preparation";
    public const int MinimumWeeks = 1;
    public const int MaximumWeeks = 4;
    public const int NewWeeks = 2;
    public const int ReturningShortBreakWeeks = 2;
    public const int ReturningLongBreakWeeks = 3;
    /// <summary>The break, in months, from which the suggestion for somebody coming back goes from two weeks to three.</summary>
    public const int LongBreakMonths = 3;
    /// <summary>Weeks of the plan proper that must remain after the preparation.</summary>
    public const int MinimumWeeksAfter = PlanProfileParser.MinimumTotalWeeks;

    /// <summary>Never trained, or a beginner coming back: the gentlest start. Half the sets, four repetitions in reserve.</summary>
    public static readonly PreparationProfile Novice = new("novice", 0.5m, 0.75m, 4m, 3m);
    /// <summary>
    /// Experienced and back after a long break: strength returns quickly (the adaptations of earlier training are partly kept) but
    /// soreness and the feel for the loads do not, so the reserve is as large as a newcomer's while the volume climbs faster.
    /// </summary>
    public static readonly PreparationProfile ExperiencedLongBreak = new("experienced-long-break", 0.6m, 0.85m, 4m, 3m);
    /// <summary>Experienced and back after a short break: a refresher, close to ordinary training, so nobody feels they lose time.</summary>
    public static readonly PreparationProfile ExperiencedShortBreak = new("experienced-short-break", 0.75m, 0.9m, 3m, 3m);

    /// <summary>
    /// Somebody new, or who declares themselves a beginner, gets the novice profile whatever the break; an experienced lifter coming
    /// back gets one of the other two by the length of the break.
    /// </summary>
    public static PreparationProfile ProfileFor(TrainingReadiness readiness, TrainingExperience experience, bool longBreak) =>
        readiness == TrainingReadiness.New || experience == TrainingExperience.Beginner ? Novice
        : longBreak ? ExperiencedLongBreak : ExperiencedShortBreak;

    /// <summary>Weeks suggested when the client sends none: new 2, coming back 2 (3 after a long break).</summary>
    public static int DefaultWeeks(TrainingReadiness readiness, bool longBreak = false) => readiness switch
    {
        TrainingReadiness.New => NewWeeks,
        TrainingReadiness.Returning => longBreak ? ReturningLongBreakWeeks : ReturningShortBreakWeeks,
        _ => 0
    };

    /// <summary>Fraction of the generated sets that week <paramref name="week"/> (1-based) of a preparation of <paramref name="weeks"/> keeps.</summary>
    public static decimal VolumeFactor(PreparationProfile profile, int week, int weeks) =>
        weeks <= 1 ? profile.FirstWeekVolume
            : profile.FirstWeekVolume + (profile.LastWeekVolume - profile.FirstWeekVolume) * (Math.Clamp(week, 1, weeks) - 1) / (weeks - 1);

    /// <summary>Repetitions in reserve asked of week <paramref name="week"/>: far from failure, a little closer in the last week.</summary>
    public static decimal RepetitionsInReserve(PreparationProfile profile, int week, int weeks) =>
        weeks > 1 && week >= weeks ? profile.LastWeekRir : profile.FirstWeeksRir;

    /// <summary>
    /// Lowers one session. The sets are scaled as a whole, not exercise by exercise: rounding each exercise on its own would leave a
    /// two-set lift untouched at 75 % and keep two of three sets at 50 %, so the volume asked for would not be the volume delivered.
    /// The session keeps its rounded total (ties go down) and takes the sets from the exercises that have most (the last of them on a tie, which are
    /// the accessories), never going below one set per exercise. A session of few exercises with few sets may not be reducible further:
    /// the floor of one set wins over the percentage.
    /// </summary>
    public static IReadOnlyList<TrainingExercisePrescription> Apply(
        IReadOnlyList<TrainingExercisePrescription> exercises, int week, int weeks, PreparationProfile profile)
    {
        var rir = RepetitionsInReserve(profile, week, weeks);
        var sets = exercises.Select(e => e.Sets).ToArray();
        var total = sets.Sum();
        // A tie rounds down: at 90 % five sets are four and a half, and rounding that up would leave the session as it was.
        var target = Math.Clamp((int)Math.Ceiling(total * VolumeFactor(profile, week, weeks) - 0.5m), Math.Min(total, sets.Length), total);
        for (var remove = total - target; remove > 0; remove--)
        {
            var from = -1;
            for (var i = 0; i < sets.Length; i++)
                if (sets[i] > 1 && (from < 0 || sets[i] >= sets[from])) from = i;
            if (from < 0) break;
            sets[from]--;
        }
        return exercises.Select((e, i) => e with
        {
            Sets = Math.Max(1, sets[i]),
            TargetRepetitionsInReserve = Math.Max(e.TargetRepetitionsInReserve ?? 0m, rir)
        }).ToList();
    }

    public static string Objective =>
        "Fase de puesta a punto: menos series y parando con unas repeticiones de margen. El entrenamiento normal empieza cuando termina esta fase.";
}
