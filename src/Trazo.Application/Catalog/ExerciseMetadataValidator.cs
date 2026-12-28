using System.Globalization;
using System.Text.RegularExpressions;
using Trazo.Training;

namespace Trazo.Application.Catalog;

/// <summary>Everything that describes an exercise, whatever the way it enters the catalog.</summary>
public sealed record ExerciseMetadata(
    string Id, string NameEs, string NameEn, string DescriptionEs, string[] InstructionsEs, string[] TipsEs, string ForceType,
    string Mechanic, string Difficulty, string? Equipment, string BodyPart, double Met, bool IsUnilateral, bool IsBodyweight,
    string MovementPattern, string[] PrimaryMuscles, string[] SecondaryMuscles, string MinimumExperience,
    string[] SuitableGoals, string[] RequiredEquipment, int SelectionPriority,
    string[]? EffectiveSecondaryMuscles = null, string[]? Emphasis = null,
    // Null means nobody said; an empty list means the exercise is avoided for no area.
    string[]? LimitationAreas = null, bool MetadataReviewed = false,
    // The set techniques the exercise admits; empty or absent means only straight sets.
    string[]? AllowedTechniques = null,
    // How much a set counts for each listed muscle. Absent: 1 primary, 0.5 effective secondary, 0 the other secondary ones.
    IReadOnlyDictionary<string, decimal>? MuscleContributions = null,
    // Both ranges or neither.
    TrainingRepetitionRange? HypertrophyPreferredRepRange = null,
    TrainingRepetitionRange? HypertrophyAllowedRepRange = null,
    // What the weight of a set means (a name of TrainingLoadMode). Absent: External, or Bodyweight when the exercise is a bodyweight one.
    string? LoadMode = null,
    // Whether the exercise is the lift of its family ("Reference") or a variation of it ("Variation"); absent or empty: neither.
    string? LiftSpecificity = null,
    // The functions of its muscles the exercise serves and how ("Direct" or "Partial"). Absent: none.
    IReadOnlyDictionary<string, string>? MuscleFunctions = null,
    // Dumbbells that carry one set: 2 (one in each hand, the weight is that of each) or 1. Absent: not a dumbbell exercise, or not classified.
    int? DumbbellCount = null);

/// <summary>The texts of an exercise in one language.</summary>
public sealed record ExerciseText(string Name, string Description, string[] Instructions, string[] Tips);

/// <summary>
/// The metadata with canonical spelling (trimmed, vocabulary casing, no repeated list values) and what is wrong with it,
/// keyed by field name in camelCase.
/// </summary>
public sealed record ExerciseValidation(ExerciseMetadata Metadata, Dictionary<string, string[]> Errors)
{
    public bool IsValid => Errors.Count == 0;

    public string Describe() => string.Join(" ", Errors.OrderBy(e => e.Key, StringComparer.Ordinal)
        .Select(e => $"{e.Key}: {string.Join(" ", e.Value)}"));
}

/// <summary>
/// The single definition of a valid exercise. The seed, the administration console and the library import all go through it,
/// so no route can add incomplete or unknown metadata.
/// </summary>
public static partial class ExerciseMetadataValidator
{
    public const int MinimumInstructions = 3;
    public const int MaximumListItems = 30;
    public const int MaximumRepetitions = 30;

    public static ExerciseValidation Validate(ExerciseMetadata input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        void Fail(string field, string message)
        {
            if (!errors.TryGetValue(field, out var list)) errors[field] = list = [];
            list.Add(message);
        }

        string Text(string field, string? value, int max)
        {
            var v = value?.Trim() ?? "";
            if (v.Length == 0) Fail(field, "Required.");
            else if (v.Length > max) Fail(field, $"At most {max} characters.");
            return v;
        }

        string[] List(string field, string[]? values, int maxLength, int minimum, bool distinct = true)
        {
            var trimmed = (values ?? []).Select(v => v?.Trim() ?? "").Where(v => v.Length > 0);
            var list = (distinct ? trimmed.Distinct(StringComparer.OrdinalIgnoreCase) : trimmed).ToArray();
            if (list.Length < minimum) Fail(field, minimum == 1 ? "Add at least one value." : $"Add at least {minimum} values.");
            else if (list.Length > MaximumListItems) Fail(field, $"At most {MaximumListItems} values.");
            else if (list.Any(v => v.Length > maxLength)) Fail(field, "A value is too long.");
            return list;
        }

        string One(string field, string? value, IReadOnlyList<string> vocabulary)
        {
            var v = value?.Trim() ?? "";
            if (v.Length == 0) { Fail(field, "Required."); return v; }
            var known = vocabulary.FirstOrDefault(item => item.Equals(v, StringComparison.OrdinalIgnoreCase));
            if (known is null) Fail(field, $"Unknown value '{v}'. Use one of: {string.Join(", ", vocabulary)}.");
            return known ?? v;
        }

        string[] Many(string field, string[]? values, IReadOnlyList<string> vocabulary, int minimum)
        {
            var list = List(field, values, 100, minimum);
            return list.Select(value => One(field, value, vocabulary)).ToArray();
        }

        var id = input.Id?.Trim() ?? "";
        if (!IdPattern().IsMatch(id)) Fail("id", "Use 2 to 100 lowercase letters, digits, hyphens or underscores.");

        var instructions = List("instructionsEs", input.InstructionsEs, 1000, MinimumInstructions, distinct: false);
        var tips = List("tipsEs", input.TipsEs, 1000, 0, distinct: false);
        var pattern = One("movementPattern", input.MovementPattern, ExerciseCatalogVocabulary.MovementPatterns);
        var primary = Many("primaryMuscles", input.PrimaryMuscles, ExerciseCatalogVocabulary.Muscles, 1);
        var secondary = Many("secondaryMuscles", input.SecondaryMuscles, ExerciseCatalogVocabulary.Muscles, 0);
        if (secondary.Intersect(primary, StringComparer.OrdinalIgnoreCase).Any())
            Fail("secondaryMuscles", "A muscle cannot be both primary and secondary.");
        var equipment = Many("requiredEquipment", input.RequiredEquipment, ExerciseCatalogVocabulary.Equipment, 0);
        if (equipment.Length == 0 && !input.IsBodyweight)
            Fail("requiredEquipment", "List the equipment, or mark the exercise as bodyweight.");
        if (pattern == "SingleLeg" && !input.IsUnilateral)
            Fail("isUnilateral", "A single-leg exercise is unilateral.");

        var effective = Many("effectiveSecondaryMuscles", input.EffectiveSecondaryMuscles, ExerciseCatalogVocabulary.Muscles, 0);
        if (effective.Except(secondary, StringComparer.OrdinalIgnoreCase).Any())
            Fail("effectiveSecondaryMuscles", "Only secondary muscles of the exercise can count as a set.");
        var contributions = Contributions(input, pattern, primary, secondary, effective, Fail);
        // Stated coefficients decide which secondary muscles count.
        if (input.MuscleContributions is not null)
        {
            var counted = secondary.Where(m => MuscleContribution.HasAny(contributions.GetValueOrDefault(m))).ToArray();
            if (input.EffectiveSecondaryMuscles is not null && !counted.ToHashSet(StringComparer.Ordinal).SetEquals(effective))
                Fail("effectiveSecondaryMuscles", "They are the secondary muscles with a contribution above zero.");
            effective = counted;
        }
        var preferredRange = input.HypertrophyPreferredRepRange;
        var allowedRange = input.HypertrophyAllowedRepRange;
        if (preferredRange is null != allowedRange is null)
            Fail(preferredRange is null ? "hypertrophyPreferredRepRange" : "hypertrophyAllowedRepRange", "State both ranges or neither.");
        foreach (var (field, range) in new[] { ("hypertrophyPreferredRepRange", preferredRange), ("hypertrophyAllowedRepRange", allowedRange) })
            if (range is not null && (range.Min < 1 || range.Max > MaximumRepetitions || range.Min >= range.Max))
                Fail(field, $"Use a range from 1 to {MaximumRepetitions} with the minimum below the maximum.");
        if (preferredRange is not null && allowedRange is not null && !allowedRange.Contains(preferredRange))
            Fail("hypertrophyPreferredRepRange", "The preferred range lies inside the allowed one.");
        var emphasis = Many("emphasis", input.Emphasis, ExerciseCatalogVocabulary.Emphases, 0);
        if (emphasis.Contains("LateralDeltoid") && !primary.Contains("Deltoids"))
            Fail("emphasis", "A lateral deltoid exercise has the deltoids as a primary muscle.");
        var areas = Many("limitationAreas", input.LimitationAreas, ExerciseCatalogVocabulary.LimitationAreas, 0);
        if (input.MetadataReviewed && input.LimitationAreas is null)
            Fail("limitationAreas", "A reviewed exercise says which areas it is avoided for, even if none.");

        var techniques = Many("allowedTechniques", input.AllowedTechniques, ExerciseCatalogVocabulary.Techniques, 0);
        if (input.IsBodyweight && techniques.Contains("DropSet"))
            Fail("allowedTechniques", "A bodyweight exercise has no load to drop.");

        var loadMode = string.IsNullOrWhiteSpace(input.LoadMode)
            ? TrainingLoadModes.Default(input.IsBodyweight).ToString()
            : One("loadMode", input.LoadMode, ExerciseCatalogVocabulary.LoadModes);
        var movesBody = loadMode is nameof(TrainingLoadMode.Bodyweight) or nameof(TrainingLoadMode.BodyweightLoadable);
        if (movesBody && !input.IsBodyweight)
            Fail("loadMode", "Only a bodyweight exercise can have the body as its load.");
        else if (input.IsBodyweight && !movesBody && ExerciseCatalogVocabulary.LoadModes.Contains(loadMode))
            Fail("loadMode", "A bodyweight exercise is Bodyweight or BodyweightLoadable.");

        if (input.DumbbellCount is not null)
        {
            if (input.DumbbellCount is not (1 or 2)) Fail("dumbbellCount", "Use 1 (one dumbbell) or 2 (one in each hand).");
            else if (!equipment.Contains("dumbbell")) Fail("dumbbellCount", "Only an exercise that requires dumbbells has a dumbbell count.");
        }

        var specificity = string.IsNullOrWhiteSpace(input.LiftSpecificity)
            ? ""
            : One("liftSpecificity", input.LiftSpecificity, ExerciseCatalogVocabulary.LiftSpecificities);
        if (specificity.Length > 0 && !TrainingLiftPriorities.Eligible.Any(f => f.ToString() == pattern))
            Fail("liftSpecificity", "Only a squat, hinge, horizontal press or vertical press can be a priority lift.");

        var displayEquipment = input.Equipment?.Trim();
        if (string.IsNullOrEmpty(displayEquipment)) displayEquipment = null;
        else if (!DisplayEquipmentPattern().IsMatch(displayEquipment))
            Fail("equipment", "Use lowercase letters, digits, hyphens or underscores.");

        if (input.Met is < 0 or > 30 || double.IsNaN(input.Met)) Fail("met", "Use a value between 0 and 30.");
        if (input.SelectionPriority is < 0 or > 100) Fail("selectionPriority", "Use a value between 0 and 100.");

        var clean = new ExerciseMetadata(
            id,
            Text("nameEs", input.NameEs, 200),
            Text("nameEn", input.NameEn, 200),
            Text("descriptionEs", input.DescriptionEs, 5000),
            instructions, tips,
            One("forceType", input.ForceType, ExerciseCatalogVocabulary.ForceTypes),
            One("mechanic", input.Mechanic, ExerciseCatalogVocabulary.Mechanics),
            One("difficulty", input.Difficulty, ExerciseCatalogVocabulary.Difficulties),
            displayEquipment,
            One("bodyPart", input.BodyPart, ExerciseCatalogVocabulary.BodyParts),
            input.Met, input.IsUnilateral, input.IsBodyweight, pattern, primary, secondary,
            One("minimumExperience", input.MinimumExperience, ExerciseCatalogVocabulary.Experiences),
            Many("suitableGoals", input.SuitableGoals, ExerciseCatalogVocabulary.Goals, 1),
            equipment, input.SelectionPriority, effective, emphasis, input.LimitationAreas is null ? null : areas, input.MetadataReviewed, techniques,
            contributions, preferredRange, allowedRange, loadMode, LiftSpecificity: specificity,
            MuscleFunctions: Functions(input.MuscleFunctions, primary, contributions, Fail), DumbbellCount: input.DumbbellCount);

        return new ExerciseValidation(clean, errors.ToDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.Ordinal));
    }

    /// <summary>The coefficient of every listed muscle, completed with the defaults, and what is wrong with the stated ones.</summary>
    private static SortedDictionary<string, decimal> Contributions(
        ExerciseMetadata input, string pattern, string[] primary, string[] secondary, string[] effective, Action<string, string> fail)
    {
        const string field = "muscleContributions";
        var stated = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var (muscle, value) in input.MuscleContributions ?? new Dictionary<string, decimal>())
        {
            if (!primary.Contains(muscle, StringComparer.OrdinalIgnoreCase) && !secondary.Contains(muscle, StringComparer.OrdinalIgnoreCase))
                fail(field, $"'{muscle}' is not a muscle of the exercise.");
            else if (MuscleContribution.Refusal(value) is { } why)
                fail(field, $"{value.ToString(CultureInfo.InvariantCulture)}: {why}. Use a multiple of {MuscleContribution.Step.ToString(CultureInfo.InvariantCulture)} from 0 to 1.");
            else stated[muscle] = value;
        }
        // Cardio work is not counted as hypertrophy sets, so it is the only pattern whose primary muscles may count nothing. The role (the lists) and the size (the coefficient) are separate:
        // a primary muscle may count any tenth above zero and a secondary one any tenth up to a whole set; what the catalog protects is that a primary muscle takes part.
        var cardio = pattern == "Cardio";
        var result = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var muscle in primary)
        {
            var value = stated.TryGetValue(muscle, out var own) ? own : TrainingStimulus.Direct;
            if (!MuscleContribution.HasAny(value) && !cardio) fail(field, $"A primary muscle takes part, so it counts more than zero ({muscle}).");
            result[muscle] = value;
        }
        foreach (var muscle in secondary)
        {
            var value = stated.TryGetValue(muscle, out var own) ? own
                : input.MuscleContributions is null && effective.Contains(muscle) ? TrainingStimulus.Indirect : 0m;
            result[muscle] = value;
        }
        return result;
    }

    private static SortedDictionary<string, string> Functions(
        IReadOnlyDictionary<string, string>? stated, string[] primary, IReadOnlyDictionary<string, decimal> contributions,
        Action<string, string> fail)
    {
        const string field = "muscleFunctions";
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in stated ?? new Dictionary<string, string>())
        {
            var function = ExerciseCatalogVocabulary.Functions.FirstOrDefault(f => string.Equals(f, name, StringComparison.OrdinalIgnoreCase));
            var role = ExerciseCatalogVocabulary.FunctionRoles.FirstOrDefault(r => string.Equals(r, value, StringComparison.OrdinalIgnoreCase));
            if (function is null) fail(field, $"Unknown function '{name}'. Use: {string.Join(", ", ExerciseCatalogVocabulary.Functions)}.");
            else if (role is null) fail(field, $"Use {string.Join(" or ", ExerciseCatalogVocabulary.FunctionRoles)} ({function}).");
            else if (!TrainingMuscleFunctions.Fits(Enum.Parse<TrainingMuscleFunction>(function), Enum.Parse<TrainingFunctionRole>(role), primary, contributions))
                fail(field, $"'{function}' does not fit the muscles of the exercise: a direct function needs its muscle as primary, a partial one needs it to count.");
            else result[function] = role;
        }
        return result;
    }

    /// <summary>What a translation lacks to be complete; empty when it can be published.</summary>
    public static IReadOnlyList<string> ValidateText(ExerciseText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(text.Name) || text.Name.Length > 200) problems.Add("name");
        if (string.IsNullOrWhiteSpace(text.Description) || text.Description.Length > 5000) problems.Add("description");
        if (text.Instructions is not { Length: >= MinimumInstructions } || text.Instructions.Any(Invalid)) problems.Add("instructions");
        if (text.Tips is null || text.Tips.Any(Invalid)) problems.Add("tips");
        return problems;

        static bool Invalid(string value) => string.IsNullOrWhiteSpace(value) || value.Length > 1000;
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]{1,99}$")]
    private static partial Regex IdPattern();

    [GeneratedRegex("^[a-z0-9_-]{1,120}$")]
    private static partial Regex DisplayEquipmentPattern();
}
