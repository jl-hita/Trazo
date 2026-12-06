using Trazo.Application.Planning;
using Trazo.Training;

namespace Trazo.UnitTests.Planning.Baseline;

/// <summary>
/// Which way an indicator is read when two versions are compared. <c>Neutral</c> ones are only reported as changed: more or less
/// of them is not better by itself. None of them is a target for the engine, a threshold or an acceptance criterion.
/// </summary>
internal enum MetricDirection { Neutral, LowerIsBetter, HigherIsBetter }

/// <summary>
/// Indicators of a run, computed from the stored routines. They are computed when comparing, with the same code for both sides,
/// so an indicator added later also reads old snapshots.
/// </summary>
internal static class BaselineMetrics
{
    private static readonly string[] Muscles =
        ["Chest", "Lats", "UpperBack", "Deltoids", "Biceps", "Triceps", "Quadriceps", "Hamstrings", "Glutes", "Calves"];
    private static readonly string[] Major = ["Chest", "Lats", "Quadriceps", "Hamstrings", "Glutes", "Deltoids"];
    private static readonly string[] HeavyImplements = ["barbell", "trap-bar", "smith-machine"];

    /// <summary>Technical limits a generated block must respect. The tests block on them.</summary>
    public const string Technical = "technical.";

    public static MetricDirection DirectionOf(string metric) =>
        metric.StartsWith(Technical, StringComparison.Ordinal) || metric.StartsWith("defect.", StringComparison.Ordinal)
            ? MetricDirection.LowerIsBetter
            : metric.StartsWith("presence.", StringComparison.Ordinal) || metric.StartsWith("priority.", StringComparison.Ordinal)
                ? MetricDirection.HigherIsBetter
                : MetricDirection.Neutral;

    private static IEnumerable<BaselineSession> MeasuredWeek(BaselineRun run)
    {
        // Routes only have the first week; a block is read at the week of its phase.
        var week = run.Kind.StartsWith("route:", StringComparison.Ordinal) ? 1 : BaselineMatrix.SlotOf(run.Phase).Week;
        return run.Sessions.Where(s => s.Week == week);
    }

    /// <summary>
    /// The duration the person should be told, worked out again from the stored routine: the engine's model, without the extra time it
    /// gave a heavy lift's ramp, plus the approach sets beyond the two the session allows for (90 s each) and the second side of the
    /// one-sided exercises. Written apart from the closure on purpose, so a route that skips the closure shows up.
    /// </summary>
    private static decimal DisplayedMinutes(BaselineSession session, IReadOnlyDictionary<string, BaselineCatalogEntry> catalog)
    {
        var seconds = session.ModelMinutes * 60m;
        seconds -= session.Exercises.Sum(e => TrainingWarmupRamp.ExtraSeconds(e.Max, e.Rest));
        seconds += Math.Max(0, session.Exercises.Sum(e => e.Warmup) - 2) * 90m;
        seconds += session.Exercises.Where(e => catalog.TryGetValue(e.Id, out var c) && c.Unilateral)
            .Sum(e => e.Sets * (e.Min + e.Max) / 2m * 2.5m);
        return seconds / 60m;
    }

    private static decimal Volume(
        IEnumerable<BaselineExercise> exercises, string muscle, IReadOnlyDictionary<string, BaselineCatalogEntry> catalog) =>
        exercises.Sum(e => catalog.TryGetValue(e.Id, out var entry) ? e.Sets * entry.Contributions.GetValueOrDefault(muscle) : 0m);

    /// <param name="catalog">The attributes of the snapshot the run belongs to.</param>
    /// <param name="reference">The coefficients both sides are also counted with, so a change of accounting is not read as more work.</param>
    /// <param name="twin">The run of the same profile without priorities, when the profile has them.</param>
    public static SortedDictionary<string, decimal> Of(
        BaselineRun run, BaselineProfile profile, IReadOnlyDictionary<string, BaselineCatalogEntry> catalog,
        IReadOnlyDictionary<string, BaselineCatalogEntry> reference, BaselineRun? twin = null)
    {
        var result = new SortedDictionary<string, decimal>(StringComparer.Ordinal)
        {
            [Technical + "generationFailed"] = run.Ok ? 0 : 1
        };
        if (!run.Ok) return result;

        var all = run.Sessions.SelectMany(s => s.Exercises.Select(e => (Session: s, Exercise: e))).ToList();
        var available = profile.Equipment.Select(TrainingProgramGenerator.NormalizeEquipmentToken).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var banned = BannedFor(profile, run, catalog);

        // ---- every week
        result[Technical + "emptySession"] = run.Sessions.Count(s => s.Exercises.Count == 0);
        result[Technical + "invalidPrescription"] = all.Count(x => x.Exercise.Sets < 1 || x.Exercise.Min < 1 || x.Exercise.Max < x.Exercise.Min
            || x.Exercise.Rest < 0 || x.Exercise.Rir < 0);
        result[Technical + "repeatedExercise"] = run.Sessions.Count(s => s.Exercises.Select(e => e.Id).Distinct().Count() != s.Exercises.Count);
        result[Technical + "unknownExercise"] = all.Count(x => !catalog.ContainsKey(x.Exercise.Id));
        // The limit is judged on what the engine decided with. What the person is told can be longer (see defect.displayedOverDeclaredTime).
        result[Technical + "overDeclaredTime"] = run.Sessions.Count(s => s.ModelMinutes > profile.Minutes);
        // The routes add what the user asks for, so material and exclusions are only judged for what the engine chose.
        if (!run.Kind.StartsWith("route:", StringComparison.Ordinal))
        {
            result[Technical + "equipmentNotAvailable"] = available.Count == 0 ? 0 : all.Count(x =>
                catalog.TryGetValue(x.Exercise.Id, out var c) && !TrainingProgramGenerator.HasRequiredEquipment(c.Equipment, available));
        }
        result[Technical + "excludedByLimitation"] = all.Count(x => banned.Contains(x.Exercise.Id));
        result[Technical + "pressNotProtected"] = !profile.Limitations.Contains("Shoulder") && run.Kind != "route:limitation-Shoulder" ? 0
            : all.Count(x => catalog.TryGetValue(x.Exercise.Id, out var c) && c.Pattern is "HorizontalPush" or "VerticalPush"
                && (x.Exercise.Min < LimitationRules.ShoulderPressMinimumRepetitions || x.Exercise.Rir is null or < 2m));

        // Known defects of today's engine (see the incident register): reported, never blocking.
        result["defect.modelOverDeclaredTime"] = run.Sessions.Count(s => s.ModelMinutes > profile.Minutes);
        // What is stored is what the person is told: the engine's model plus the approach sets and the second side of one-sided exercises.
        result["defect.displayedOverDeclaredTime"] = run.Sessions.Count(s => s.Minutes > profile.Minutes);
        result["defect.storedDurationOutdated"] = run.Sessions.Count(s => Math.Abs(Math.Ceiling(DisplayedMinutes(s, catalog)) - s.Minutes) > 1);
        result["defect.rampTextOnMoreThanSixReps"] = all.Count(x => x.Exercise.Ramp && x.Exercise.Max > 6);
        result["defect.heavyLowerWithoutApproach"] = all.Count(x => x.Exercise.Warmup == 0 && catalog.TryGetValue(x.Exercise.Id, out var c)
            && c.Pattern is "Squat" or "Hinge" && c.Equipment.Any(HeavyImplements.Contains));

        // ---- the measured week
        var sessions = MeasuredWeek(run).ToList();
        var week = sessions.SelectMany(s => s.Exercises).ToList();
        BaselineCatalogEntry? Entry(BaselineExercise e) => catalog.GetValueOrDefault(e.Id);

        result["week.sessions"] = sessions.Count;
        result["week.exercises"] = week.Count;
        result["week.sets"] = week.Sum(e => e.Sets);
        result["week.approachSets"] = week.Sum(e => e.Warmup);
        result["week.setsInExercisesOfFiveOrMore"] = week.Where(e => e.Sets >= 5).Sum(e => e.Sets);
        result["week.maxSetsOneExercise"] = week.GroupBy(e => e.Id).Select(g => g.Sum(e => e.Sets)).DefaultIfEmpty(0).Max();
        result["week.warnings"] = run.Warnings.Count;
        if (sessions.Count > 0)
        {
            result["time.useMean"] = Math.Round(sessions.Average(s => s.ModelMinutes / profile.Minutes), 3);
            result["time.useMin"] = Math.Round(sessions.Min(s => s.ModelMinutes / profile.Minutes), 3);
            // Sensitivity, not a measurement: the second side of unilateral work, and 1.5 minutes per approach set beyond two.
            result["time.sensitivityOverLimit"] = sessions.Count(s => s.ModelMinutes
                + s.Exercises.Where(e => Entry(e)?.Unilateral ?? false).Sum(e => e.Sets * (e.Min + e.Max) / 2m * 2.5m) / 60m
                + Math.Max(0, s.Exercises.Sum(e => e.Warmup) - 2) * 1.5m > profile.Minutes);
        }

        foreach (var muscle in Muscles)
        {
            result["sets." + muscle] = Volume(week, muscle, reference);
            result["nominalSets." + muscle] = Volume(week, muscle, catalog);
            result["exposures." + muscle] = sessions.Count(s => Volume(s.Exercises, muscle, reference) > 0);
        }
        foreach (var muscle in Major) result["presence." + muscle] = Volume(week, muscle, catalog) > 0 ? 1 : 0;

        var kneeFlexion = week.Where(e => Entry(e) is { Pattern: "Accessory" } c && c.Primary.Contains("Hamstrings")).Sum(e => e.Sets);
        var lateral = week.Where(e => Entry(e)?.LateralDelt ?? false).Sum(e => e.Sets);
        result["coverage.kneeFlexionSets"] = kneeFlexion;
        result["coverage.lateralDeltSets"] = lateral;
        result["presence.kneeFlexion"] = kneeFlexion > 0 ? 1 : 0;
        result["presence.lateralDelt"] = lateral > 0 ? 1 : 0;
        result["coverage.hipExtensionWithoutHamstringSets"] = week.Where(e => Entry(e) is { Pattern: "Hinge" } c
            && !c.Contributions.ContainsKey("Hamstrings") && c.Contributions.ContainsKey("Glutes")).Sum(e => e.Sets);

        foreach (var pattern in Enum.GetNames<TrainingMovementPattern>())
        {
            result["pattern.sets." + pattern] = week.Where(e => Entry(e)?.Pattern == pattern).Sum(e => e.Sets);
            result["pattern.distinct." + pattern] = week.Where(e => Entry(e)?.Pattern == pattern).Select(e => e.Id).Distinct().Count();
            result["opener." + pattern] = sessions.Count(s => s.Exercises.Count > 0 && Entry(s.Exercises[0])?.Pattern == pattern);
        }
        result["order.singleLegBeforeCompound"] = sessions.Count(s =>
        {
            var patterns = s.Exercises.Select(e => Entry(e)?.Pattern).ToList();
            var single = patterns.IndexOf("SingleLeg");
            return single >= 0 && patterns.Skip(single + 1).Any(p => p is "Squat" or "Hinge");
        });

        // What an emphasis adds to its muscle compared with the same person without it.
        if (twin is { Ok: true } && profile.Priorities is not null)
        {
            var without = MeasuredWeek(twin).SelectMany(s => s.Exercises).ToList();
            foreach (var (muscle, priority) in profile.Priorities)
            {
                var delta = Volume(week, muscle.ToString(), reference) - Volume(without, muscle.ToString(), reference);
                var name = priority == TrainingMusclePriority.Emphasize ? "priority.addedSets." : "maintenance.addedSets.";
                result[name + muscle] = delta;
            }
        }
        return result;
    }

    private static HashSet<string> BannedFor(
        BaselineProfile profile, BaselineRun run, IReadOnlyDictionary<string, BaselineCatalogEntry> catalog)
    {
        const string route = "route:limitation-";
        var areas = profile.Limitations.ToList();
        if (run.Kind.StartsWith(route, StringComparison.Ordinal)) areas = [run.Kind[route.Length..]];
        // The other editing routes are not judged against the limitations: the user's own choices are part of them.
        else if (run.Kind.StartsWith("route:", StringComparison.Ordinal)) return [];
        if (areas.Count == 0) return [];
        // Read from the areas the catalog declares, so the check does not rest on the function that applied them.
        return catalog.Values.Where(c => c.LimitationAreas.Any(areas.Contains)).Select(c => c.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
