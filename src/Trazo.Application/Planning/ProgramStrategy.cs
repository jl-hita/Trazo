using System.Text.Json;

namespace Trazo.Application.Planning;

/// <summary>
/// The generation rules a prebuilt program adds to its profile, as they were when the plan was started. The plan keeps this
/// copy for its whole life and every later block is generated with it (docs/programs.md), so changing or removing a recipe
/// never changes a plan already started. What the plan already stores in its own columns (goal, split, days, time,
/// priorities) is not repeated here: part of it may change during the life of the plan.
/// </summary>
/// <remarks>
/// A new rule is a new property whose default means "no rule", so the copies already stored keep behaving as before. Bump the
/// version of a recipe when its rules change.
/// </remarks>
public sealed record ProgramStrategy(
    string ProgramId, int Version, int MinimumSessionMinutes = PlanProfileParser.MinimumSessionMinutes,
    // Dense sessions: supersets decided before the sets are given out (see TrainingSupersetPairing). Not written when off, so a
    // strategy without the rule reads exactly as it was stored before the rule existed.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Density = false,
    // Advanced density keeps its original preference for pairable compound lifts. Null preserves that rule for old stored strategies.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    bool? PreferPairableExercises = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool UsesPairableExercisePreference => PreferPairableExercises ??
        string.Equals(ProgramId, "advanced-density-3", StringComparison.OrdinalIgnoreCase);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>
    /// Null only for a plan without a program. A stored strategy that cannot be read is an error: generating without it would
    /// silently turn the plan into a different one.
    /// </summary>
    public static ProgramStrategy? FromJson(string? json) =>
        json is null ? null
        : JsonSerializer.Deserialize<ProgramStrategy>(json, Json) is { ProgramId.Length: > 0, Version: > 0 } strategy ? strategy
        : throw new InvalidOperationException("The stored generation strategy of the plan is not valid.");
}
