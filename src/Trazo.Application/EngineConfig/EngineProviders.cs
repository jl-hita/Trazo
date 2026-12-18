namespace Trazo.Application.EngineConfig;

/// <summary>
/// The single way to ask what an exercise contributes to each muscle group. Every calculation that used to read the coefficients from the
/// catalog row asks here, so that which configuration applies is decided in one place.
/// </summary>
public interface IMuscleContributionProvider
{
    /// <summary>Whether the configuration knows the exercise. One it does not know is unknown, never zero: the engine does not use it.</summary>
    bool Covers(string exerciseId);

    /// <param name="catalogValue">What the catalog row holds. The live passthrough returns it; sealed content ignores it.</param>
    IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue);
}

/// <summary>The single way to ask for the priority and the lift specificity of an exercise, in the form the catalog, the API and the apps know them.</summary>
public interface IExercisePriorityProvider
{
    bool Covers(string exerciseId);

    /// <param name="catalogValue">What the catalog row holds. The live passthrough returns it; a sealed model ignores it.</param>
    int LegacyPriority(string exerciseId, int catalogValue);

    /// <summary>"" when the exercise has no specificity; the name of a <c>LiftSpecificity</c> otherwise.</summary>
    string LiftSpecificity(string exerciseId, string catalogValue);
}

/// <summary>An exercise that the sealed content of the configuration in force does not contain. It is never read as zero.</summary>
public sealed class UnknownExerciseInConfigurationException(string exerciseId, string what)
    : InvalidOperationException($"The engine configuration in force has no {what} for '{exerciseId}'; it is unknown, not zero.");

/// <summary>
/// The catalog columns as they are, returned untouched. It is NOT a configuration: it is what the engine did before the configuration
/// existed, and it is used only where no sealed configuration can be read (see docs/engine-configuration.md, "Where the live columns are still read").
/// </summary>
public sealed class LiveCatalogProvider : IMuscleContributionProvider, IExercisePriorityProvider
{
    public static LiveCatalogProvider Instance { get; } = new();
    public bool Covers(string exerciseId) => true;
    public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue) => catalogValue;
    public int LegacyPriority(string exerciseId, int catalogValue) => catalogValue;
    public string LiftSpecificity(string exerciseId, string catalogValue) => catalogValue;
}

/// <summary>Reads only the sealed content of a contribution set, never the catalog columns.</summary>
public sealed class SealedContributionProvider(ContributionSetContent set) : IMuscleContributionProvider
{
    public bool Covers(string exerciseId) => set.Exercises.ContainsKey(exerciseId);

    public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue) =>
        set.Exercises.TryGetValue(exerciseId, out var values) ? values : throw new UnknownExerciseInConfigurationException(exerciseId, "contributions");
}

/// <summary>Reads only the sealed content of a priority model, never the catalog columns.</summary>
public sealed class SealedPriorityProvider(PriorityModelContent model) : IExercisePriorityProvider
{
    public bool Covers(string exerciseId) => model.LegacyPriority.ContainsKey(exerciseId);

    public int LegacyPriority(string exerciseId, int catalogValue) =>
        model.LegacyPriority.TryGetValue(exerciseId, out var priority) ? priority : throw new UnknownExerciseInConfigurationException(exerciseId, "priority");

    public string LiftSpecificity(string exerciseId, string catalogValue) =>
        model.LegacyPriority.ContainsKey(exerciseId)
            ? model.LiftSpecificity.GetValueOrDefault(exerciseId, "")
            : throw new UnknownExerciseInConfigurationException(exerciseId, "lift specificity");
}

/// <summary>What a calculation needs to apply one engine configuration: its two providers.</summary>
public sealed record EngineContext(IMuscleContributionProvider Contributions, IExercisePriorityProvider Priorities)
{
    /// <summary>The live catalog columns: only for callers that have no configuration to ask and for the fallback when none can be read.</summary>
    public static EngineContext Live { get; } = new(LiveCatalogProvider.Instance, LiveCatalogProvider.Instance);

    /// <summary>Kept for the callers written before the capture existed; the same as <see cref="Live"/>.</summary>
    public static EngineContext Legacy => Live;

    /// <summary>An exercise the configuration does not know is not a candidate.</summary>
    public bool Covers(string exerciseId) => Contributions.Covers(exerciseId) && Priorities.Covers(exerciseId);
}

/// <summary>
/// The exercises whose coefficients, priority and lift specificity belong to the configuration in force. Those three columns of the
/// catalog are a cache of the sealed content for them, and nothing (seeder, importer, administration) may change them.
/// </summary>
public interface IEngineFieldGuard
{
    /// <returns>The ids that are protected; <c>null</c> when it cannot be known (then every existing row is protected).</returns>
    Task<IReadOnlySet<string>?> ProtectedExerciseIdsAsync(CancellationToken ct = default);
}
