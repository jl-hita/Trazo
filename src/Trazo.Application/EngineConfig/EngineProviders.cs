namespace Trazo.Application.EngineConfig;

/// <summary>
/// The single way to ask what an exercise contributes to each muscle group. Every calculation that used to read the coefficients from the
/// catalog row asks here, so that which configuration applies is decided in one place.
/// </summary>
public interface IMuscleContributionProvider
{
    /// <param name="catalogValue">What the catalog row holds. The legacy configuration returns it as it is (parity with engine 0.42.0);
    /// a sealed set ignores it.</param>
    IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue);
}

/// <summary>The single way to ask for the priority of an exercise, in the form the catalog, the API and the apps know it.</summary>
public interface IExercisePriorityProvider
{
    /// <param name="catalogValue">What the catalog row holds. The legacy configuration returns it; a sealed model ignores it.</param>
    int LegacyPriority(string exerciseId, int catalogValue);
}

/// <summary>An exercise that the sealed content of the configuration in force does not contain. It is never read as zero.</summary>
public sealed class UnknownExerciseInConfigurationException(string exerciseId, string what)
    : InvalidOperationException($"The engine configuration in force has no {what} for '{exerciseId}'; it is unknown, not zero.");

/// <summary>The legacy configuration: the catalog columns the seeder writes, returned untouched. The reference is the sealed legacy content, checked by <see cref="EngineLegacyParity"/>.</summary>
public sealed class LegacyContributionProvider : IMuscleContributionProvider, IExercisePriorityProvider
{
    public static LegacyContributionProvider Instance { get; } = new();
    public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue) => catalogValue;
    public int LegacyPriority(string exerciseId, int catalogValue) => catalogValue;
}

/// <summary>A configuration other than the legacy one: it reads only its sealed content, never the catalog columns.</summary>
public sealed class SealedContributionProvider(ContributionSetContent set) : IMuscleContributionProvider
{
    public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue) =>
        set.Exercises.TryGetValue(exerciseId, out var values) ? values : throw new UnknownExerciseInConfigurationException(exerciseId, "contributions");
}

/// <summary>A priority model other than the legacy one.</summary>
public sealed class SealedPriorityProvider(PriorityModelContent model) : IExercisePriorityProvider
{
    public int LegacyPriority(string exerciseId, int catalogValue) =>
        model.LegacyPriority.TryGetValue(exerciseId, out var priority) ? priority : throw new UnknownExerciseInConfigurationException(exerciseId, "priority");
}

/// <summary>What a calculation needs to apply one engine configuration: its two providers.</summary>
public sealed record EngineContext(IMuscleContributionProvider Contributions, IExercisePriorityProvider Priorities)
{
    /// <summary>The configuration of engine 0.42.0, which is also what every caller gets when it does not say.</summary>
    public static EngineContext Legacy { get; } = new(LegacyContributionProvider.Instance, LegacyContributionProvider.Instance);
}
