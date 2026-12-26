namespace Trazo.Application.Planning;

/// <summary>The work done (or prescribed) on one exercise, reduced to what dose needs.</summary>
public sealed record DoseExercise(
    string ExerciseId, IReadOnlyList<string> PrimaryMuscles, IReadOnlyList<string> EffectiveSecondaryMuscles, decimal Sets,
    IReadOnlyDictionary<string, decimal>? MuscleContributions = null, IReadOnlyList<string>? ParticipatingWithoutMagnitude = null,
    IReadOnlyList<string>? ParticipationUnknown = null);

/// <summary>A workout that really happened: its instant and what was done.</summary>
public sealed record DoseWorkout(DateTimeOffset PerformedAt, IReadOnlyList<DoseExercise> Exercises);

/// <summary>
/// Effective sets of one muscle and in how many workouts (or sessions) it was meaningfully worked. <paramref name="DirectSets"/> is the
/// part from exercises that have it as a primary muscle; <paramref name="IndirectSets"/> the fraction that comes from the others.
/// <paramref name="NotEstimatedSets"/> and <paramref name="UnknownSets"/> are exposure, in sets, that the model cannot turn into volume (the muscle takes part with no estimable magnitude, or it is not known
/// whether it takes part): they are NOT in <paramref name="Sets"/>, and a value of null means there is none (never "zero volume").
/// </summary>
public sealed record MuscleDoseView(string Muscle, decimal Sets, decimal Exposures, decimal DirectSets = 0m, decimal IndirectSets = 0m, decimal? NotEstimatedSets = null, decimal? UnknownSets = null);

/// <summary>
/// The dose of training a muscle receives, measured separately from the structure of the plan. A plan week (or, in a sequence plan, a
/// rotation) is a group of sessions, not an amount of time: five sessions done in six days and the same five done in ten days have the
/// same volume per rotation and very different doses per seven days. These functions never use the period number as time; they read
/// instants and sets.
/// <list type="bullet">
/// <item><b>Volume per session</b>: the sets of one session (read from the prescription or the log).</item>
/// <item><b>Volume per rotation</b>: the sum over the sessions of one period (<c>WeekLoadView</c>).</item>
/// <item><b>Exposure</b>: a workout that works a muscle with at least <see cref="MeaningfulSets"/> effective sets.</item>
/// <item><b>Dose per seven days</b>: the effective sets and exposures received in a real window of seven days (<see cref="Dose"/>).</item>
/// <item><b>Accumulated dose</b>: the same over any interval, by passing the workouts of that interval.</item>
/// </list>
/// Counting: a set counts for each muscle by the exercise's coefficient (<c>TrainingStimulus</c>: 1 for primary muscles, a fraction for the
/// secondary ones with a meaningful dynamic contribution), exactly as the generator counts the plan, so planned and real dose are comparable
/// and the engine's 20-set review ceiling applies to both. It is a planning convention, not a measurement of stimulus.
/// </summary>
public static class LoadMetrics
{
    /// <summary>A muscle worked with fewer effective sets than this in a session did not really receive a stimulus (same limit as recovery).</summary>
    public const decimal MeaningfulSets = 2m;

    /// <summary>Workouts of the last four weeks are the evidence for the observed pace; fewer than this many say nothing reliable.</summary>
    public const int PaceWindowDays = 28;
    public const int MinimumWorkoutsForPace = 4;
    public const int MinimumSpanDaysForPace = 5;

    /// <summary>Effective sets per muscle of one session or workout.</summary>
    public static IReadOnlyDictionary<string, decimal> Effective(IEnumerable<DoseExercise> exercises)
    {
        var total = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var exercise in exercises)
            foreach (var (muscle, contribution) in Coefficients(exercise))
                total[muscle] = total.GetValueOrDefault(muscle) + exercise.Sets * contribution;
        return total;
    }

    /// <summary>The direct part of <see cref="Effective"/>: sets of the exercises that have the muscle as primary.</summary>
    public static IReadOnlyDictionary<string, decimal> Direct(IEnumerable<DoseExercise> exercises)
    {
        var total = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var exercise in exercises)
            foreach (var (muscle, contribution) in Coefficients(exercise))
                if (exercise.PrimaryMuscles.Contains(muscle))
                    total[muscle] = total.GetValueOrDefault(muscle) + exercise.Sets * contribution;
        return total;
    }

    private static IReadOnlyDictionary<string, decimal> Coefficients(DoseExercise exercise) =>
        Trazo.Training.TrainingStimulus.ByName(exercise.PrimaryMuscles, exercise.EffectiveSecondaryMuscles, exercise.MuscleContributions, exercise.ParticipatingWithoutMagnitude, exercise.ParticipationUnknown);

    /// <summary>Sets per muscle that the model cannot count: (takes part with no estimable magnitude, participation unknown). Never added to <see cref="Effective"/>.</summary>
    public static IReadOnlyDictionary<string, (decimal NotEstimated, decimal Unknown)> UncountedExposure(IEnumerable<DoseExercise> exercises)
    {
        var total = new Dictionary<string, (decimal NotEstimated, decimal Unknown)>(StringComparer.Ordinal);
        foreach (var exercise in exercises)
        {
            foreach (var muscle in exercise.ParticipatingWithoutMagnitude ?? [])
                if (!(exercise.MuscleContributions?.ContainsKey(muscle) ?? false)) { var t = total.GetValueOrDefault(muscle); total[muscle] = (t.NotEstimated + exercise.Sets, t.Unknown); }
            foreach (var muscle in exercise.ParticipationUnknown ?? [])
                if (!(exercise.MuscleContributions?.ContainsKey(muscle) ?? false)) { var t = total.GetValueOrDefault(muscle); total[muscle] = (t.NotEstimated, t.Unknown + exercise.Sets); }
        }
        return total;
    }

    /// <summary>Dose received over the given workouts: effective sets and exposures per muscle, most worked first.</summary>
    public static IReadOnlyList<MuscleDoseView> Dose(IEnumerable<DoseWorkout> workouts) => Accumulate(workouts.Select(w => w.Exercises));

    /// <summary>
    /// What the program prescribes per seven days: the sessions of the given block, divided by the nominal weeks they span
    /// (<paramref name="nominalWeeks"/> = periods of the block, each period being the sessions the user planned for seven days).
    /// It is the prescription, not a forecast of what the user will do.
    /// </summary>
    public static IReadOnlyList<MuscleDoseView> PrescribedPerSevenDays(IEnumerable<IReadOnlyList<DoseExercise>> sessions, decimal nominalWeeks)
    {
        if (nominalWeeks <= 0m) return [];
        return Accumulate(sessions).Select(d => new MuscleDoseView(d.Muscle, Math.Round(d.Sets / nominalWeeks, 1), Math.Round(d.Exposures / nominalWeeks, 1),
            Math.Round(d.DirectSets / nominalWeeks, 1), Math.Round(d.IndirectSets / nominalWeeks, 1),
            d.NotEstimatedSets is { } ne ? Math.Round(ne / nominalWeeks, 1) : null, d.UnknownSets is { } un ? Math.Round(un / nominalWeeks, 1) : null)).ToList();
    }

    /// <summary>
    /// The pace at which the user has really been training: sessions per seven days, measured between the first and the last of the
    /// workouts of the last <see cref="PaceWindowDays"/> days. It is <c>null</c> when the evidence is not enough (fewer than
    /// <see cref="MinimumWorkoutsForPace"/> workouts or a span under <see cref="MinimumSpanDaysForPace"/> days): a number is never made up.
    /// It describes the recent past; it does not say that the user is still training.
    /// </summary>
    public static decimal? ObservedSessionsPerSevenDays(IReadOnlyCollection<DateTimeOffset> performedAt, DateTimeOffset now)
    {
        var recent = performedAt.Where(at => at <= now && at > now.AddDays(-PaceWindowDays)).OrderBy(at => at).ToList();
        if (recent.Count < MinimumWorkoutsForPace) return null;
        var spanDays = (recent[^1] - recent[0]).TotalDays;
        if (spanDays < MinimumSpanDaysForPace) return null;
        return Math.Round((decimal)((recent.Count - 1) / spanDays * 7), 1);
    }

    private static List<MuscleDoseView> Accumulate(IEnumerable<IReadOnlyList<DoseExercise>> sessions)
    {
        var sets = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var exposures = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var direct = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var uncounted = new Dictionary<string, (decimal NotEstimated, decimal Unknown)>(StringComparer.Ordinal);
        foreach (var session in sessions)
        {
            foreach (var (muscle, exposure) in UncountedExposure(session))
            {
                var t = uncounted.GetValueOrDefault(muscle);
                uncounted[muscle] = (t.NotEstimated + exposure.NotEstimated, t.Unknown + exposure.Unknown);
            }
            foreach (var (muscle, amount) in Direct(session)) direct[muscle] = direct.GetValueOrDefault(muscle) + amount;
            foreach (var (muscle, weighted) in Effective(session))
            {
                sets[muscle] = sets.GetValueOrDefault(muscle) + weighted;
                if (weighted >= MeaningfulSets) exposures[muscle] = exposures.GetValueOrDefault(muscle) + 1;
            }
        }
        // A muscle that has only uncounted exposure is listed too, with zero counted sets: it has been worked in a way the model cannot count, which is not the same as not worked.
        foreach (var muscle in uncounted.Keys) sets.TryAdd(muscle, 0m);
        return sets.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new MuscleDoseView(p.Key, p.Value, exposures.GetValueOrDefault(p.Key),
                direct.GetValueOrDefault(p.Key), p.Value - direct.GetValueOrDefault(p.Key),
                uncounted.TryGetValue(p.Key, out var u) && u.NotEstimated > 0m ? u.NotEstimated : null,
                u.Unknown > 0m ? u.Unknown : null)).ToList();
    }
}
