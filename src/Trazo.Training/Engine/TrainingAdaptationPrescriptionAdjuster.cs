using System.Text.Json;
using System.Text.Json.Nodes;

namespace Trazo.Training;

/// <summary>
/// Applies an explicitly reviewed, exercise-ID-targeted volume reduction to future-session JSON.
/// It never changes completed history or infers targets from names or unrelated exercise metadata.
/// </summary>
public static class TrainingAdaptationPrescriptionAdjuster
{
    public static bool TryReduceSets(
        string json,
        IReadOnlySet<string> targetExerciseIds,
        out string updatedJson,
        out string legacyPrescription) =>
        TryReduceSets(json, targetExerciseIds, out updatedJson, out legacyPrescription, out _);

    public static bool TryReduceSets(
        string json,
        IReadOnlySet<string> targetExerciseIds,
        out string updatedJson,
        out string legacyPrescription,
        out IReadOnlySet<string> reducedExerciseIds,
        int minimumSets = 1)
    {
        updatedJson = json;
        legacyPrescription = string.Empty;
        var reduced = new HashSet<string>(StringComparer.Ordinal);
        reducedExerciseIds = reduced;
        if (targetExerciseIds is null || targetExerciseIds.Count == 0)
            return false;

        try
        {
            if (JsonNode.Parse(json) is not JsonObject root || root["exercises"] is not JsonArray exercises)
                return false;

            var changed = false;
            foreach (var item in exercises)
            {
                if (item is not JsonObject exercise || exercise["sets"] is not JsonValue setsNode ||
                    !setsNode.TryGetValue<int>(out var sets) || sets <= Math.Max(1, minimumSets))
                    continue;

                // The adapter proposes changes for stable exercise IDs only. Do not infer a
                // target from names or modify a different exercise with similar wording.
                var exerciseId = ReadString(exercise, "exerciseId", string.Empty);
                if (string.IsNullOrWhiteSpace(exerciseId) || !targetExerciseIds.Contains(exerciseId))
                    continue;

                // Remember the plan's original dose the first time it is reduced, so volume can later be
                // restored (one set at a time) when the fatigue signal disappears.
                exercise["adaptationOriginalSets"] ??= sets;
                exercise["sets"] = sets - 1;
                RemoveTechnique(exercise);
                reduced.Add(exerciseId);
                changed = true;
            }

            if (!changed)
                return false;

            legacyPrescription = string.Join(Environment.NewLine, exercises.OfType<JsonObject>()
                .Select(FormatExercise).Where(line => !string.IsNullOrWhiteSpace(line)));
            if (string.IsNullOrWhiteSpace(legacyPrescription))
                return false;

            updatedJson = root.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return true;
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (FormatException) { return false; }
    }

    /// <summary>
    /// Gives back one set to exercises whose volume was previously reduced by an approved adaptation
    /// (marker <c>adaptationOriginalSets</c>), never above the original dose. The marker is removed
    /// once the original dose is reached.
    /// </summary>
    public static bool TryRestoreSets(
        string json,
        IReadOnlySet<string> targetExerciseIds,
        out string updatedJson,
        out string legacyPrescription,
        out IReadOnlySet<string> restoredExerciseIds)
    {
        updatedJson = json;
        legacyPrescription = string.Empty;
        var restored = new HashSet<string>(StringComparer.Ordinal);
        restoredExerciseIds = restored;
        if (targetExerciseIds is null || targetExerciseIds.Count == 0) return false;
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root || root["exercises"] is not JsonArray exercises) return false;
            foreach (var item in exercises)
            {
                if (item is not JsonObject exercise ||
                    exercise["sets"] is not JsonValue setsNode || !setsNode.TryGetValue<int>(out var sets) ||
                    exercise["adaptationOriginalSets"] is not JsonValue originalNode ||
                    !originalNode.TryGetValue<int>(out var original) || sets >= original)
                    continue;
                var exerciseId = ReadString(exercise, "exerciseId", string.Empty);
                if (string.IsNullOrWhiteSpace(exerciseId) || !targetExerciseIds.Contains(exerciseId)) continue;
                exercise["sets"] = sets + 1;
                if (sets + 1 >= original) exercise.Remove("adaptationOriginalSets");
                restored.Add(exerciseId);
            }
            if (restored.Count == 0) return false;
            legacyPrescription = string.Join(Environment.NewLine, exercises.OfType<JsonObject>()
                .Select(FormatExercise).Where(line => !string.IsNullOrWhiteSpace(line)));
            updatedJson = root.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return !string.IsNullOrWhiteSpace(legacyPrescription);
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (FormatException) { return false; }
    }

    /// <summary>
    /// Lowers session intensity by asking for one more repetition in reserve (maximum 5) in every
    /// exercise that has a RIR target. Used when low recovery repeats but no single exercise can be
    /// blamed, so volume is left untouched. Internal product rule; the professional approves it.
    /// </summary>
    public static bool TryRaiseReserve(string json, out string updatedJson, out string legacyPrescription)
    {
        updatedJson = json;
        legacyPrescription = string.Empty;
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root || root["exercises"] is not JsonArray exercises) return false;
            var changed = false;
            foreach (var item in exercises)
            {
                if (item is not JsonObject exercise ||
                    exercise["targetRepetitionsInReserve"] is not JsonValue rirNode ||
                    !rirNode.TryGetValue<decimal>(out var rir) || rir >= 5m)
                    continue;
                exercise["targetRepetitionsInReserve"] = Math.Min(5m, rir + 1m);
                RemoveTechnique(exercise);
                changed = true;
            }
            if (!changed) return false;
            legacyPrescription = string.Join(Environment.NewLine, exercises.OfType<JsonObject>()
                .Select(FormatExercise).Where(line => !string.IsNullOrWhiteSpace(line)));
            updatedJson = root.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return !string.IsNullOrWhiteSpace(legacyPrescription);
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (FormatException) { return false; }
    }

    /// <summary>
    /// Replaces one prescribed exercise by another in ONE session's JSON (patient exercise swap).
    /// Sets, repetition range, RIR, rest and progression rule are kept. Load and warm-up guidance
    /// belong to the old exercise, so they are removed; the origin is kept in
    /// <c>swappedFromExerciseId</c> so the professional can see and revert the change.
    /// Fails (returns false) if the exercise is missing, the replacement is already in the session
    /// or the JSON is not a valid structured prescription.
    /// </summary>
    public static bool TrySwapExercise(
        string json,
        string currentExerciseId,
        TrainingExerciseCandidate replacement,
        out string updatedJson,
        out string legacyPrescription,
        bool fitRepetitions = false,
        // The families the plan declares as priorities: their lead is only kept by the lift itself or a variation of it.
        IReadOnlyCollection<string>? priorityFamilies = null)
    {
        updatedJson = json;
        legacyPrescription = string.Empty;
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root || root["exercises"] is not JsonArray exercises) return false;
            var items = exercises.OfType<JsonObject>().ToArray();
            if (items.Any(item => string.Equals(ReadString(item, "exerciseId", string.Empty), replacement.ExerciseId, StringComparison.OrdinalIgnoreCase)))
                return false;
            var target = items.FirstOrDefault(item =>
                string.Equals(ReadString(item, "exerciseId", string.Empty), currentExerciseId, StringComparison.OrdinalIgnoreCase));
            if (target is null) return false;

            var originalName = ReadString(target, "exerciseNameSnapshot", "Ejercicio");
            target["swappedFromExerciseId"] ??= ReadString(target, "exerciseId", string.Empty);
            target["exerciseId"] = replacement.ExerciseId;
            target["catalogVersion"] = replacement.CatalogVersion;
            target["exerciseNameSnapshot"] = replacement.Name;
            target["primaryMuscleGroups"] = new JsonArray(replacement.PrimaryMuscleGroups.Select(m => (JsonNode?)JsonValue.Create(m.ToString())).ToArray());
            target["secondaryMuscleGroups"] = new JsonArray(replacement.SecondaryMuscleGroups.Select(m => (JsonNode?)JsonValue.Create(m.ToString())).ToArray());
            target["effectiveSecondaryMuscleGroups"] = new JsonArray((replacement.EffectiveSecondaryMuscleGroups ?? [])
                .Select(m => (JsonNode?)JsonValue.Create(m.ToString())).ToArray());
            target.Remove("muscleContributions");
            // The replacement has its own relations: nothing of the original exercise's state stays on the slot.
            target.Remove("participatingWithoutMagnitude");
            if (replacement.ParticipatingWithoutMagnitude is { Count: > 0 } withoutMagnitude)
                target["participatingWithoutMagnitude"] = new JsonArray(withoutMagnitude.Select(m => (JsonNode?)JsonValue.Create(m.ToString())).ToArray());
            target.Remove("participationUnknown");
            if (replacement.ParticipationUnknown is { Count: > 0 } unknownParticipation)
                target["participationUnknown"] = new JsonArray(unknownParticipation.Select(m => (JsonNode?)JsonValue.Create(m.ToString())).ToArray());
            if (replacement.MuscleContributions is { } contributions)
                target["muscleContributions"] = new JsonObject(contributions.Select(pair =>
                    KeyValuePair.Create<string, JsonNode?>(pair.Key.ToString(), JsonValue.Create(pair.Value))));
            foreach (var stale in new[] { "targetLoadKg", "loadBasis", "warmupSets", "warmupNote", "adaptationOriginalSets" })
                target.Remove(stale);
            // A range the replacement does not admit (twelve to twenty on a deadlift) gives way to the one it prefers.
            if (fitRepetitions && replacement.HypertrophyAllowedRepRange is { } allowed &&
                replacement.HypertrophyPreferredRepRange is { } preferred &&
                (ReadInt(target, "minRepetitions", allowed.Min) < allowed.Min || ReadInt(target, "maxRepetitions", allowed.Max) > allowed.Max))
            {
                target["minRepetitions"] = preferred.Min;
                target["maxRepetitions"] = preferred.Max;
            }
            if (target["technique"] is JsonObject technique &&
                !(replacement.AllowedTechniques ?? []).Any(t => string.Equals(t.ToString(), technique["type"]?.ToString(), StringComparison.OrdinalIgnoreCase)))
                RemoveTechnique(target);
            var declared = priorityFamilies?.Contains(replacement.MovementPattern.ToString(), StringComparer.OrdinalIgnoreCase) == true;
            var leadNote = SettleLeadRole(target, replacement, declared);
            // The approach sets depend on the muscles of the exercise: the replacement gets its own (what the generator would give it).
            RefreshWarmups(items);
            var rationale = $"Intercambio solicitado por el paciente: {originalName} → {replacement.Name} (mismo patrón o mismos músculos principales).{leadNote}";
            target["selectionRationale"] = rationale.Length <= 500 ? rationale : rationale[..500];

            legacyPrescription = string.Join(Environment.NewLine, exercises.OfType<JsonObject>()
                .Select(FormatExercise).Where(line => !string.IsNullOrWhiteSpace(line)));
            updatedJson = root.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return !string.IsNullOrWhiteSpace(legacyPrescription);
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (FormatException) { return false; }
    }

    /// <summary>
    /// The lift a session is built around is a role of the slot, not a property of the exercise: a replacement keeps it only if it can
    /// take that work (<see cref="StrengthAptitudes"/>). One that cannot (a goblet squat for a barbell squat) does not inherit the heavy dose
    /// either: it becomes ordinary work of its goal, with the repetitions and rest that work has. Returns the sentence that says so.
    /// </summary>
    private static string SettleLeadRole(JsonObject target, TrainingExerciseCandidate replacement, bool declaredFamily)
    {
        if (ReadString(target, "role", string.Empty) != nameof(ExerciseRole.PrimaryLift)) return string.Empty;
        // A session keeps its lead with any exercise that takes heavy loads, unless the family is one the person declared: then only that
        // lift or a variation of it is what they asked to get stronger at.
        if (StrengthAptitudes.IsHigh(replacement) && (!declaredFamily || replacement.LiftSpecificity is not null)) return string.Empty;
        var strengthLead = ReadInt(target, "maxRepetitions", 12) <= 6;
        target["role"] = strengthLead ? nameof(ExerciseRole.StrengthDevelopment) : nameof(ExerciseRole.MuscleDevelopment);
        if (ReadInt(target, "maxRepetitions", 12) <= 8)
        {
            var (min, max) = strengthLead ? (5, 8)
                : replacement.HypertrophyPreferredRepRange is { } preferred ? (preferred.Min, preferred.Max) : (8, 12);
            target["minRepetitions"] = min;
            target["maxRepetitions"] = max;
        }
        var rest = ReadInt(target, "restSeconds", 0);
        if (strengthLead ? rest > 180 : rest > 120) target["restSeconds"] = strengthLead ? 180 : 120;
        return " El sustituto no permite trabajar ese levantamiento con cargas altas: deja de ser el levantamiento principal de la sesión y se trabaja como el resto de su objetivo.";
    }

    /// <summary>
    /// Gives the approach sets of a session by the same rule as the generator (<c>AddWarmupGuidance</c>): in order, an exercise whose
    /// primary muscles are not warm yet gets them (2 sets the first time, 1 after), unless it only works the core. Run after an exercise
    /// is swapped so the replacement keeps its warm-up and the following exercises stay consistent.
    /// </summary>
    private static void RefreshWarmups(IReadOnlyCollection<JsonObject> exercises) => RefreshApproachSets(exercises, null);

    /// <summary>
    /// Writes the approach sets the single rule (<see cref="TrainingApproachSets"/>) gives to the exercises of a stored session, in
    /// their order, and clears the ones it gives none. Returns true when something was written or removed.
    /// </summary>
    public static bool RefreshApproachSets(IReadOnlyCollection<JsonObject> exercises, IReadOnlySet<string>? demanding)
    {
        var ordered = exercises.OrderBy(e => ReadInt(e, "order", 0)).ToArray();
        var approach = TrainingApproachSets.For(ordered.Select(item => new ApproachSetInput(
            item["primaryMuscleGroups"] is JsonArray array
                ? array.Select(node => node?.ToString() ?? string.Empty).Where(name => name.Length > 0).ToArray()
                : [],
            ReadInt(item, "maxRepetitions", int.MaxValue), ReadInt(item, "restSeconds", 0),
            item["exerciseId"] is JsonValue id && id.TryGetValue<string>(out var exerciseId) && (demanding?.Contains(exerciseId) ?? false),
            Enum.TryParse<ExerciseRole>(ReadString(item, "role", string.Empty), out var role) ? role : null)).ToArray());
        var changed = false;
        for (var index = 0; index < ordered.Length; index++)
        {
            var item = ordered[index];
            var sets = approach[index];
            var storedSets = item["warmupSets"] is JsonValue s && s.TryGetValue<int>(out var n) ? (int?)n : null;
            var storedNote = item["warmupNote"] is JsonValue t && t.TryGetValue<string>(out var text) ? text : null;
            if (storedSets == sets?.Sets && storedNote == sets?.Note) continue;
            changed = true;
            item.Remove("warmupSets");
            item.Remove("warmupNote");
            if (sets is null) continue;
            item["warmupSets"] = sets.Sets;
            item["warmupNote"] = sets.Note;
        }
        return changed;
    }

    /// <summary>
    /// Turns one session into a conservative deload (same rule as the explicit deload of the generator):
    /// about half the sets (rounded up, minimum 1), +2 RIR (maximum 5) and no load progression.
    /// Marked with <c>adaptationDeload</c> so it is never applied twice. Used by the autonomous
    /// reactive deload; the user is told in the session instructions.
    /// </summary>
    public static bool TryApplyDeload(string json, out string updatedJson, out string legacyPrescription)
    {
        updatedJson = json;
        legacyPrescription = string.Empty;
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root || root["exercises"] is not JsonArray exercises) return false;
            if (root["adaptationDeload"] is JsonValue marker && marker.TryGetValue<bool>(out var already) && already) return false;
            var changed = false;
            foreach (var item in exercises.OfType<JsonObject>())
            {
                if (item["sets"] is not JsonValue setsNode || !setsNode.TryGetValue<int>(out var sets)) continue;
                item["adaptationOriginalSets"] ??= sets;
                item["sets"] = Math.Max(1, (int)Math.Ceiling(sets * 0.5m));
                if (item["targetRepetitionsInReserve"] is JsonValue rirNode && rirNode.TryGetValue<decimal>(out var rir))
                    item["targetRepetitionsInReserve"] = Math.Min(5m, rir + 2m);
                item["progressionRule"] = (int)TrainingProgressionRule.None;
                RemoveTechnique(item);
                changed = true;
            }
            if (!changed) return false;
            root["adaptationDeload"] = true;
            legacyPrescription = string.Join(Environment.NewLine, exercises.OfType<JsonObject>()
                .Select(FormatExercise).Where(line => !string.IsNullOrWhiteSpace(line)));
            updatedJson = root.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return !string.IsNullOrWhiteSpace(legacyPrescription);
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (FormatException) { return false; }
    }

    /// <summary>Adds or removes sets of one exercise (bounds 1..5). A reduction remembers the original dose.</summary>
    public static bool TryAdjustSets(string json, string exerciseId, int delta, out string updatedJson, out string legacyPrescription)
    {
        updatedJson = json;
        legacyPrescription = string.Empty;
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root || root["exercises"] is not JsonArray exercises) return false;
            var target = exercises.OfType<JsonObject>().FirstOrDefault(item =>
                string.Equals(ReadString(item, "exerciseId", string.Empty), exerciseId, StringComparison.OrdinalIgnoreCase));
            if (target is null || target["sets"] is not JsonValue setsNode || !setsNode.TryGetValue<int>(out var sets)) return false;
            var next = sets + delta;
            if (next < 1 || next > 5) return false;
            if (delta < 0)
            {
                target["adaptationOriginalSets"] ??= sets;
                RemoveTechnique(target);
            }
            target["sets"] = next;
            legacyPrescription = string.Join(Environment.NewLine, exercises.OfType<JsonObject>()
                .Select(FormatExercise).Where(line => !string.IsNullOrWhiteSpace(line)));
            updatedJson = root.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return !string.IsNullOrWhiteSpace(legacyPrescription);
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (FormatException) { return false; }
    }

    /// <summary>Writes a working load (and why) into one exercise of a future session.</summary>
    public static bool TrySetLoad(
        string json, string exerciseId, decimal loadKg, string basis, out string updatedJson, out string legacyPrescription)
    {
        updatedJson = json;
        legacyPrescription = string.Empty;
        if (loadKg <= 0 || loadKg > 1000) return false;
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root || root["exercises"] is not JsonArray exercises) return false;
            var target = exercises.OfType<JsonObject>().FirstOrDefault(item =>
                string.Equals(ReadString(item, "exerciseId", string.Empty), exerciseId, StringComparison.OrdinalIgnoreCase));
            if (target is null) return false;
            if (target["targetLoadKg"] is JsonValue current && current.TryGetValue<decimal>(out var existing) && existing == loadKg)
                return false;
            target["targetLoadKg"] = loadKg;
            target["loadBasis"] = basis.Length <= 300 ? basis : basis[..300];
            legacyPrescription = string.Join(Environment.NewLine, exercises.OfType<JsonObject>()
                .Select(FormatExercise).Where(line => !string.IsNullOrWhiteSpace(line)));
            updatedJson = root.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return !string.IsNullOrWhiteSpace(legacyPrescription);
        }
        catch (JsonException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (FormatException) { return false; }
    }

    /// <summary>
    /// Whatever makes a session lighter also takes the technique away: it is work close to failure. Giving sets back later does
    /// not bring it back. Superset letters and rounds stay: they order the work, they do not harden it.
    /// </summary>
    private static void RemoveTechnique(JsonObject exercise) => exercise.Remove("technique");

    private static string FormatExercise(JsonObject exercise)
    {
        var order = ReadInt(exercise, "order", 0);
        var name = ReadString(exercise, "exerciseNameSnapshot", "Ejercicio");
        var sets = ReadInt(exercise, "sets", 1);
        var min = ReadInt(exercise, "minRepetitions", 1);
        var max = ReadInt(exercise, "maxRepetitions", min);
        var rir = exercise["targetRepetitionsInReserve"] is JsonValue rirNode && rirNode.TryGetValue<decimal>(out var rirValue)
            ? rirValue.ToString() : "—";
        var rest = ReadInt(exercise, "restSeconds", 0);
        var progression = ReadProgression(exercise["progressionRule"]);
        var load = exercise["targetLoadKg"] is JsonValue loadNode && loadNode.TryGetValue<decimal>(out var loadKg) ? $" carga {loadKg} kg;" : string.Empty;
        var warmup = exercise["warmupSets"] is JsonValue warmNode && warmNode.TryGetValue<int>(out var warmSets) ? $" aproximación {warmSets} serie(s) muy fácil(es);" : string.Empty;
        var id = ReadString(exercise, "exerciseId", string.Empty);
        var version = ReadString(exercise, "catalogVersion", string.Empty);
        return $"{order}. {name} — {sets} × {min}-{max} reps; RIR {rir}; descanso {rest}s;{load}{warmup} progresión {progression}. [ID: {id}; catálogo: {version}]";
    }

    private static int ReadInt(JsonObject node, string key, int fallback) =>
        node[key] is JsonValue value && value.TryGetValue<int>(out var result) ? result : fallback;
    private static string ReadString(JsonObject node, string key, string fallback) =>
        node[key] is JsonValue value && value.TryGetValue<string>(out var result) ? result : fallback;
    private static string ReadProgression(JsonNode? value)
    {
        if (value is JsonValue jsonValue && jsonValue.TryGetValue<int>(out var numeric) &&
            Enum.IsDefined(typeof(TrainingProgressionRule), numeric))
            return ((TrainingProgressionRule)numeric).ToString();
        return value?.ToString() ?? "—";
    }
}
