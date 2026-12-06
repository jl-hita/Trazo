using Trazo.Application.Planning;
using Trazo.Training;

namespace Trazo.UnitTests.Planning.Baseline;

/// <summary>
/// The pure functions that change a stored session, applied to the first week of an accumulation block: exercise swap, shoulder,
/// knee and lower back limitations declared mid-plan, the user's own adjustments and the automatic adaptations that change a
/// pending session (fewer sets, sets given back, a lighter session, more reserve, one set more). The service orchestration around
/// them (which needs a database) is not measured here. As the service does, every route ends with the single closure of the
/// session (<see cref="SessionClosure"/>): the approach sets follow the one rule and the stored minutes the one model. The
/// extra seconds some operations still report are not used.
/// </summary>
internal static class BaselineRoutes
{
    public static IEnumerable<BaselineRun> Of(BaselineProfile profile, int seed, IReadOnlyCollection<TrainingExerciseCandidate> catalog)
    {
        var generation = MesocycleGenerator.Generate(
            BaselineMatrix.PlanProfileOf(profile), seed, BaselineMatrix.SlotOf("accumulation").Slot, catalog);
        if (!generation.Succeeded) yield break;
        var demanding = TrainingApproachSets.DemandingIds(catalog);
        var week = generation.Sessions.Where(s => s.WeekNumber == 1).ToList();

        BaselineRun Run(string route, Func<GeneratedSession, (string Json, int ExtraSeconds)> change)
        {
            var sessions = week.Select((session, index) =>
            {
                var (json, _) = change(session);
                var closed = SessionClosure.Close(json, SessionModel.Generated, demanding);
                return BaselineSnapshot.SessionOf(1, index + 1, session.Title, closed.Minutes, closed.Json);
            }).ToList();
            return new($"route:{route}#{profile.Id}#accumulation#{seed}", "route:" + route, profile.Id, "accumulation", seed, true, [], [], sessions);
        }

        yield return Run("swap-first", s => (Swap(profile, s.PrescriptionJson, catalog, first: true), 0));
        yield return Run("swap-last", s => (Swap(profile, s.PrescriptionJson, catalog, first: false), 0));

        var presses = LimitationRules.PressIds(catalog);
        foreach (var area in new[] { "Shoulder", "Knee", "LowerBack" })
        {
            var excluded = LimitationRules.ExcludedExerciseIds([area], catalog, profile.Equipment).ToHashSet(StringComparer.OrdinalIgnoreCase);
            yield return Run("limitation-" + area, s =>
            {
                var json = s.PrescriptionJson;
                var extra = 0;
                foreach (var id in PrescriptionJson.Read(json).Select(e => e.ExerciseId).Where(excluded.Contains).ToList())
                {
                    var without = LimitationRules.Withdraw(json, id, catalog);
                    json = without.Json;
                    extra += without.ExtraSeconds;
                }
                return (LimitationRules.ProtectStored(json, [area], presses), extra);
            });
        }

        yield return Run("adjust-remove-and-more-sets", s =>
        {
            var exercises = PrescriptionJson.Read(s.PrescriptionJson).OrderBy(e => e.Order).ToList();
            var adjusted = UserAdjustments.Apply(s.PrescriptionJson, new SessionAdjustment(
                    [exercises[^1].ExerciseId], [new ExercisePin(exercises[0].ExerciseId, Sets: exercises[0].Sets + 1)]),
                catalog, new HashSet<string>());
            return (adjusted.Json, adjusted.ExtraSeconds);
        });

        foreach (var (route, change) in Adaptations())
            yield return Run(route, s => (change(s), 0));

        yield return Run("adjust-add", s =>
        {
            var used = PrescriptionJson.Read(s.PrescriptionJson).Select(e => e.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var added = catalog.Where(c => c.MovementPattern == TrainingMovementPattern.Accessory && !used.Contains(c.ExerciseId)
                    && (profile.Equipment.Length == 0 || TrainingProgramGenerator.HasRequiredEquipment(
                        c.RequiredEquipment, profile.Equipment.ToHashSet(StringComparer.OrdinalIgnoreCase))))
                .OrderBy(c => c.ExerciseId, StringComparer.Ordinal).First();
            var adjusted = UserAdjustments.Apply(s.PrescriptionJson,
                new SessionAdjustment([], [new ExercisePin(added.ExerciseId, Added: true, Sets: 3)]), catalog, new HashSet<string>());
            return (adjusted.Json, adjusted.ExtraSeconds);
        });
    }

    /// <summary>
    /// The automatic adaptations of a pending session, as the pure functions leave it; the service then closes the session.
    /// </summary>
    private static IEnumerable<(string Route, Func<GeneratedSession, string> Change)> Adaptations()
    {
        static IReadOnlySet<string> FirstTwo(string json) => PrescriptionJson.Read(json).OrderBy(e => e.Order)
            .Take(2).Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal);

        static string Reduce(string json) =>
            TrainingAdaptationPrescriptionAdjuster.TryReduceSets(json, FirstTwo(json), out var reduced, out _) ? reduced : json;

        yield return ("adapt-reduce-sets", s => Reduce(s.PrescriptionJson));
        yield return ("adapt-restore-sets", s =>
        {
            var reduced = Reduce(s.PrescriptionJson);
            return TrainingAdaptationPrescriptionAdjuster.TryRestoreSets(reduced, FirstTwo(reduced), out var restored, out _, out _) ? restored : reduced;
        });
        yield return ("adapt-deload", s =>
            TrainingAdaptationPrescriptionAdjuster.TryApplyDeload(s.PrescriptionJson, out var light, out _) ? light : s.PrescriptionJson);
        yield return ("adapt-raise-reserve", s =>
            TrainingAdaptationPrescriptionAdjuster.TryRaiseReserve(s.PrescriptionJson, out var more, out _) ? more : s.PrescriptionJson);
        yield return ("adapt-add-set", s =>
        {
            var first = PrescriptionJson.Read(s.PrescriptionJson).OrderBy(e => e.Order).First();
            return TrainingAdaptationPrescriptionAdjuster.TryAdjustSets(s.PrescriptionJson, first.ExerciseId, 1, out var plusOne, out _) ? plusOne : s.PrescriptionJson;
        });
    }

    /// <summary>The first alternative the app would offer for the first or the last exercise; unchanged when it offers none.</summary>
    private static string Swap(BaselineProfile profile, string json, IReadOnlyCollection<TrainingExerciseCandidate> catalog, bool first)
    {
        var exercises = PrescriptionJson.Read(json).OrderBy(e => e.Order).ToList();
        var target = first ? exercises[0] : exercises[^1];
        var excluded = LimitationRules.ExcludedExerciseIds(profile.Limitations, catalog, profile.Equipment)
            .Concat(exercises.Select(e => e.ExerciseId)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var alternative = TrainingExerciseAlternativeFinder.Find(
            target.ExerciseId, target.PrimaryMuscleGroups, catalog, excluded, profile.Goal, profile.Level, profile.Equipment, 1)
            .Alternatives.FirstOrDefault();
        if (alternative is null) return json;
        var candidate = catalog.First(c => c.ExerciseId == alternative.ExerciseId);
        return TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(json, target.ExerciseId, candidate, out var updated, out _)
            ? updated
            : json;
    }
}
