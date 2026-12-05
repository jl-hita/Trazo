using System.Text.Json.Nodes;
using Trazo.Application.Catalog;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// Turns a body area with a limitation or injury into exercises to avoid. Which areas an exercise is avoided for is reviewed
/// catalog data (<c>limitationAreas</c>), so an exercise added later is covered by declaring them, never by its name.
/// They narrow the choice, they never prescribe: the plan states it is not medical advice, and the user can exclude
/// more exercises by id. An exercise nobody has reviewed has no trustworthy declaration, so any limitation avoids it.
/// An area never makes a plan impossible on its own: when the exclusions leave overhead pressing or single-leg work
/// without any exercise the engine keeps or substitutes the sibling pattern (horizontal press, hinge) and says so in
/// the plan's warnings. Squat, hinge, horizontal press and row are never dropped: a profile left without one of them
/// still fails with the engine's explanation.
/// </summary>
public static class LimitationRules
{
    public static IReadOnlyList<string> Areas { get; } = ExerciseCatalogVocabulary.LimitationAreas;

    /// <summary>The canonical name of an area ("lower back" or "lowerback" give "LowerBack"), or null.</summary>
    public static string? Canonical(string? value)
    {
        var key = (value ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty).Replace("_", string.Empty);
        return Areas.FirstOrDefault(area => area.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    private const string Shoulder = "Shoulder";
    /// <summary>Presses whose bar fixes the grip and the path of the arms.</summary>
    private static readonly string[] FixedBars = ["barbell", "smith-machine"];

    /// <summary>
    /// With a shoulder limitation nobody knows which movement bothers, so the horizontal presses that fix the grip give way to those
    /// that let the arms find their path (dumbbells, machines, cables), when the equipment offers one. Read from the movement pattern
    /// and the equipment, so it also holds for a catalog this repository has never seen. A precaution, not a diagnosis.
    /// </summary>
    private static string[] FixedBarPresses(
        IEnumerable<TrainingExerciseCandidate> catalog, IReadOnlyCollection<string>? availableEquipment,
        IReadOnlyCollection<string>? excludedByUser, HashSet<string> areas)
    {
        static string Token(string value) => value.Trim().ToLowerInvariant().Replace('_', '-').Replace(' ', '-');
        var available = (availableEquipment ?? []).Select(Token).ToHashSet(StringComparer.Ordinal);
        var excluded = (excludedByUser ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var presses = catalog.Where(c => c.MovementPattern == TrainingMovementPattern.HorizontalPush).ToArray();
        bool Fixed(TrainingExerciseCandidate c) => c.RequiredEquipment.Select(Token).Any(FixedBars.Contains);
        var alternative = presses.Any(c => !Fixed(c) && c.IsReviewed && !excluded.Contains(c.ExerciseId)
            && !(c.LimitationAreas?.Any(areas.Contains) ?? false)
            && (available.Count == 0 || c.RequiredEquipment.All(e => available.Contains(Token(e)))));
        return alternative ? presses.Where(Fixed).Select(c => c.ExerciseId).ToArray() : [];
    }

    /// <summary>
    /// With a shoulder limitation no press is prescribed heavier than this range, nor closer to failure than
    /// <see cref="ShoulderPressMinimumReserve"/>, whatever the goal or the week of the block.
    /// </summary>
    public const int ShoulderPressMinimumRepetitions = 6;
    public const int ShoulderPressMaximumRepetitions = 10;
    public const decimal ShoulderPressMinimumReserve = 2m;

    public static IReadOnlyList<TrainingExercisePrescription> ProtectPresses(
        IReadOnlyList<TrainingExercisePrescription> exercises, IEnumerable<string> limitations, IReadOnlySet<string> pressIds) =>
        !ProtectsPresses(limitations) ? exercises : exercises.Select(e => !pressIds.Contains(e.ExerciseId) ? e : Protect(e)).ToArray();

    /// <summary>The range and the reserve are checked apart: a range that is already moderate still needs its reserve.</summary>
    private static TrainingExercisePrescription Protect(TrainingExercisePrescription e)
    {
        var heavy = e.MinRepetitions < ShoulderPressMinimumRepetitions;
        var close = e.TargetRepetitionsInReserve is not { } reserve || reserve < ShoulderPressMinimumReserve;
        // A technique has its own reserve for the segments it adds: it stays, at the protected reserve.
        var closeTechnique = e.Technique is { TargetRir: var own } && own < ShoulderPressMinimumReserve;
        if (!heavy && !close && !closeTechnique) return e;
        if (close) e = e with { TargetRepetitionsInReserve = ShoulderPressMinimumReserve };
        if (closeTechnique) e = e with { Technique = e.Technique! with { TargetRir = ShoulderPressMinimumReserve } };
        return !heavy ? e : e with
        {
            MinRepetitions = ShoulderPressMinimumRepetitions,
            MaxRepetitions = Math.Max(ShoulderPressMaximumRepetitions, e.MaxRepetitions),
            // The load was estimated for the heavier range: it is found again.
            TargetLoadKg = null, LoadBasis = null
        };
    }

    /// <summary>Whether the limitations ask for the presses to be protected.</summary>
    public static bool ProtectsPresses(IEnumerable<string> limitations) => limitations.Select(Canonical).Contains(Shoulder);

    /// <summary>
    /// The presses the shoulder protection applies to: horizontal and vertical. An area a catalog exercise declares takes it out
    /// of the plan (in the shipped catalog, every vertical press, the dips and the lateral and front raises declare the
    /// shoulder); the presses that stay are kept in a moderate range whatever their direction. Other exercises that move the
    /// shoulder are governed only by what they declare.
    /// </summary>
    public static IReadOnlySet<string> PressIds(IEnumerable<TrainingExerciseCandidate> catalog) =>
        catalog.Where(c => c.MovementPattern is TrainingMovementPattern.HorizontalPush or TrainingMovementPattern.VerticalPush)
            .Select(c => c.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// <see cref="ProtectPresses"/> on a session already stored: the same rule a new block is generated with, applied to what is
    /// pending, swapped in, added or edited. It writes only the fields the rule changes, and a value the user had fixed on one of
    /// them gives way, as safety comes before the user's choices.
    /// </summary>
    public static string ProtectStored(string json, IEnumerable<string> limitations, IReadOnlySet<string> pressIds)
    {
        var stored = PrescriptionJson.Read(json);
        var changed = ProtectPresses(stored, limitations, pressIds).Select((e, i) => (Now: e, Was: stored[i]))
            .Where(x => !ReferenceEquals(x.Now, x.Was)).ToDictionary(x => x.Now.ExerciseId, StringComparer.OrdinalIgnoreCase);
        if (changed.Count == 0) return json;
        var root = JsonNode.Parse(json)!.AsObject();
        foreach (var item in root["exercises"]!.AsArray().OfType<JsonObject>())
        {
            if (!changed.TryGetValue((string)item["exerciseId"]!, out var x)) continue;
            var (e, was) = x;
            var written = new HashSet<string>();
            void Write(string field, JsonNode? value)
            {
                item[field] = value;
                written.Add(field);
            }
            if (e.MinRepetitions != was.MinRepetitions || e.MaxRepetitions != was.MaxRepetitions)
            {
                Write("minRepetitions", e.MinRepetitions);
                Write("maxRepetitions", e.MaxRepetitions);
                item.Remove("targetLoadKg");
                item.Remove("loadBasis");
            }
            if (e.TargetRepetitionsInReserve != was.TargetRepetitionsInReserve)
                Write("targetRepetitionsInReserve", e.TargetRepetitionsInReserve);
            // Only the reserve of the technique is written: the rest of it, and the user's mark on it, stay.
            if (e.Technique?.TargetRir != was.Technique?.TargetRir && item["technique"] is JsonObject technique)
                technique["targetRir"] = e.Technique!.TargetRir;
            if (item[UserAdjustments.FixedMark] is not JsonArray marks) continue;
            var kept = marks.Select(m => (string)m!).Where(m => !written.Contains(m)).ToArray();
            item.Remove(UserAdjustments.FixedMark);
            if (kept.Length > 0) item[UserAdjustments.FixedMark] = new JsonArray(kept.Select(m => (JsonNode?)JsonValue.Create(m)).ToArray());
        }
        return root.ToJsonString();
    }

    /// <summary>
    /// A stored session without one exercise that a limitation rules out and nothing compatible can replace. Safety comes first:
    /// unlike a user's own removal, this one may leave the session empty.
    /// </summary>
    public static AdjustedPrescription Withdraw(string json, string exerciseId, IReadOnlyCollection<TrainingExerciseCandidate> catalog)
    {
        if (PrescriptionJson.Read(json).Count > 1)
            return UserAdjustments.Apply(json, new SessionAdjustment([exerciseId], []), catalog, new HashSet<string>());
        var root = JsonNode.Parse(json)!.AsObject();
        root["exercises"] = new JsonArray();
        root.Remove("supersets");
        return new(root.ToJsonString(), 0);
    }

    /// <summary>Ids of the catalog exercises to avoid for the given limitations.</summary>
    public static IReadOnlyList<string> ExcludedExerciseIds(
        IEnumerable<string> limitations, IEnumerable<TrainingExerciseCandidate> catalog,
        IReadOnlyCollection<string>? availableEquipment = null, IReadOnlyCollection<string>? excludedByUser = null)
    {
        var areas = limitations.Select(Canonical).OfType<string>().ToHashSet(StringComparer.Ordinal);
        if (areas.Count == 0) return [];
        catalog = catalog.ToArray();
        var fixedPresses = areas.Contains(Shoulder) ? FixedBarPresses(catalog, availableEquipment, excludedByUser, areas) : [];
        return catalog
            .Where(candidate => !(candidate.IsReviewed || candidate.IsOwnedByCurrentProfessional) ||
                (candidate.LimitationAreas?.Any(areas.Contains) ?? false))
            .Select(candidate => candidate.ExerciseId)
            .Concat(fixedPresses)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
    }
}
