using System.Text.Json.Nodes;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>Which duration model a plan's sessions follow: the engine's, or the one of a routine the user wrote.</summary>
public enum SessionModel
{
    /// <summary>A generated plan: work, rest between sets, a transition per exercise, the heavy-lift ramp, techniques and supersets.</summary>
    Generated,
    /// <summary>A routine written by the user: 45 s of work per set and its rest, plus five minutes.</summary>
    Manual
}

/// <summary>A session after closing: its prescription and the minutes the person is told.</summary>
public readonly record struct ClosedSession(string Json, int Minutes);

/// <summary>
/// The single closure of a stored session. Whatever changes a pending session (generation, a swap, an added exercise, a limitation,
/// the user's adjustments, an automatic adaptation, taking a workout back, a start-up repair) ends here, so the values derived from
/// the prescription cannot disagree with it: the approach sets follow the one rule and the minutes follow the one model of the
/// plan. It changes no criterion; it applies the ones that already exist to what is really prescribed. A session that was logged is
/// never closed again (it is history): callers only close sessions that are still pending.
/// </summary>
public static class SessionClosure
{
    /// <param name="facts">What the catalog says of the exercises (<see cref="ExerciseFacts.From"/>); null when not known: no demanding lift is recognised and no exercise is counted twice.</param>
    public static ClosedSession Close(string prescriptionJson, SessionModel model, ExerciseFacts? facts = null)
    {
        // A routine the user wrote has the approach sets the user gave it (none, unless a swap added them): only a generated plan is re-ruled.
        var json = model == SessionModel.Generated ? WithApproachSets(prescriptionJson, facts) : prescriptionJson;
        return new(json, Minutes(json, model, facts));
    }

    /// <summary>The model of a plan; the user's own routine counts only when the plan was written by hand.</summary>
    public static SessionModel ModelOf(Trazo.Domain.Planning.TrainingPlan plan) =>
        plan.Origin == Trazo.Domain.Planning.TrainingPlanOrigin.Manual ? SessionModel.Manual : SessionModel.Generated;

    /// <summary>The prescription with the approach sets the single rule gives it; the same text when nothing changes.</summary>
    public static string WithApproachSets(string prescriptionJson, ExerciseFacts? facts = null)
    {
        if (JsonNode.Parse(prescriptionJson) is not JsonObject root || root["exercises"] is not JsonArray array) return prescriptionJson;
        return TrainingAdaptationPrescriptionAdjuster.RefreshApproachSets(array.OfType<JsonObject>().ToList(), facts?.Demanding)
            ? root.ToJsonString(new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))
            : prescriptionJson;
    }

    /// <summary>The minutes of the session as it is stored.</summary>
    public static int Minutes(string prescriptionJson, SessionModel model, ExerciseFacts? facts = null)
    {
        var exercises = PrescriptionJson.Read(prescriptionJson);
        var supersets = PrescriptionJson.Supersets(prescriptionJson);
        var groups = exercises.Select(e => (e.ExerciseId, Group: PrescriptionJson.SupersetGroup(prescriptionJson, e.ExerciseId)))
            .Where(x => x.Group is not null).ToDictionary(x => x.ExerciseId, x => x.Group!, StringComparer.Ordinal);
        return model == SessionModel.Manual
            ? Math.Clamp(5 + (int)Math.Ceiling(TechniqueRules.SessionSeconds(
                exercises.Select(e => (groups.GetValueOrDefault(e.ExerciseId), e.Sets, e.RestSeconds, e.Technique)).ToList(), supersets) / 60.0), 10, 240)
            : Math.Max(1, (int)Math.Ceiling(DisplayedSeconds(exercises, groups, supersets, facts?.Unilateral) / 60m));
    }

    /// <summary>
    /// The duration the person is told: the engine's model plus what it leaves out. The approach sets count by what each exercise really
    /// prescribes (the fixed allowance of the session covers two; each one beyond takes <see cref="TrainingWarmupRamp.SecondsPerExtraSet"/>
    /// seconds, which replaces the extra time the model gave the ramp of a heavy lift on its own) and an exercise done one side at a time
    /// takes its work twice. It only informs: the decisions of the engine (allocation, techniques, reorganisation of the days) keep the
    /// engine's own model (<see cref="GeneratedSeconds"/>) until the allocation is changed to use this one (phase 5). Provisional (D-P02).
    /// </summary>
    public static decimal DisplayedSeconds(
        IReadOnlyList<TrainingExercisePrescription> exercises, IReadOnlyDictionary<string, string> groups,
        IReadOnlyList<TrainingSupersetPrescription> supersets, IReadOnlySet<string>? unilateral)
    {
        var seconds = GeneratedSeconds(exercises, groups, supersets);
        seconds -= exercises.Sum(e => TrainingWarmupRamp.ExtraSeconds(e.MaxRepetitions, e.RestSeconds, e.Role));
        seconds += Math.Max(0, exercises.Sum(e => e.WarmupSets ?? 0) - TrainingWarmupRamp.AllowedSets) * TrainingWarmupRamp.SecondsPerExtraSet;
        if (unilateral is not null)
            seconds += exercises.Where(e => unilateral.Contains(e.ExerciseId))
                .Sum(e => e.Sets * (e.MinRepetitions + e.MaxRepetitions) / 2m * TrainingProgramVolumeAllocator.SecondsPerRepEstimate);
        return seconds;
    }

    /// <summary>
    /// The seconds the engine's model gives a session: the generator's estimate, what the techniques add and the rests of the rounds of
    /// a superset. The generator and the technique planner decide with this one.
    /// </summary>
    public static decimal GeneratedSeconds(
        IReadOnlyList<TrainingExercisePrescription> exercises, IReadOnlyDictionary<string, string> groups,
        IReadOnlyList<TrainingSupersetPrescription> supersets)
    {
        var seconds = TrainingProgramVolumeAllocator.EstimateDurationSeconds(
            new TrainingSessionPrescription(1, DayOfWeek.Monday, "-", 1, exercises));
        foreach (var exercise in exercises)
            seconds += TechniqueRules.ExtraSeconds(exercise.Technique, exercise.Sets);
        // In a superset the rests are those of the round, not those between the sets of each exercise.
        foreach (var superset in supersets)
        {
            var members = exercises.Where(e => groups.TryGetValue(e.ExerciseId, out var g) && g == superset.Group).ToList();
            if (members.Count == 0) continue;
            seconds -= members.Sum(e => Math.Max(0, e.Sets - 1) * e.RestSeconds);
            var rounds = Math.Min(superset.Rounds, members.Max(m => m.Sets));
            seconds += rounds * ((members.Count - 1) * superset.RestBetweenSeconds + superset.RestAfterRoundSeconds);
        }
        return seconds;
    }
}
