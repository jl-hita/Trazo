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

    /// <summary>
    /// The muscles the configuration says take part in the exercise with no reliable magnitude (F12.19). They are not in <see cref="Contributions"/> (no number is invented) and they are not a stated zero.
    /// No configuration in force states any, so every provider answers an empty list today; a provider over an integrated configuration (manifest schema 2) is the one that would answer it.
    /// </summary>
    IReadOnlyList<string> ParticipatingWithoutMagnitude(string exerciseId) => [];

    /// <summary>
    /// The muscles for which the configuration declares that it is NOT KNOWN whether they take part (D-129). Like <see cref="ParticipatingWithoutMagnitude"/> they are in no number: they count nothing, are not a
    /// zero and get no default from the lists. The difference between the two is reported, never counted.
    /// </summary>
    IReadOnlyList<string> ParticipationUnknown(string exerciseId) => [];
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
/// The catalog columns as they are, returned untouched. It is NOT a configuration. It exists for the consumers that read **facts about an
/// exercise** (its pattern, its equipment, whether it is done one side at a time) and never a coefficient, a priority or a specificity;
/// see <see cref="EngineContext.CatalogFacts"/>. Nothing that selects, ranks or counts may use it.
/// </summary>
public sealed class CatalogFactsProvider : IMuscleContributionProvider, IExercisePriorityProvider
{
    public static CatalogFactsProvider Instance { get; } = new();
    public bool Covers(string exerciseId) => true;
    public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue) => catalogValue;
    public int LegacyPriority(string exerciseId, int catalogValue) => catalogValue;
    public string LiftSpecificity(string exerciseId, string catalogValue) => catalogValue;
}

/// <summary>Reads only the sealed content of a contribution set, never the catalog columns.</summary>
public sealed class SealedContributionProvider(ContributionSetContent set) : IMuscleContributionProvider
{
    public bool Covers(string exerciseId) => set.Knows(exerciseId);

    /// <summary>
    /// The numbers of the set. A muscle declared as not participating is an explicit zero here (the engine reads it as a stated zero); the other two declarations have no number and are answered by their
    /// own methods, so no consumer can read them as a value.
    /// </summary>
    public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue)
    {
        if (!set.Knows(exerciseId)) throw new UnknownExerciseInConfigurationException(exerciseId, "contributions");
        var numbers = set.Exercises.TryGetValue(exerciseId, out var values) ? values : new Dictionary<string, decimal>();
        var absent = set.Declared(exerciseId, ContributionDeclaration.NotParticipating);
        if (absent.Count == 0) return numbers;
        var merged = new Dictionary<string, decimal>(numbers, StringComparer.Ordinal);
        foreach (var muscle in absent) merged.TryAdd(muscle, 0m);
        return merged;
    }

    public IReadOnlyList<string> ParticipatingWithoutMagnitude(string exerciseId) =>
        set.Declared(exerciseId, ContributionDeclaration.ParticipatesMagnitudeNotEstimated);

    public IReadOnlyList<string> ParticipationUnknown(string exerciseId) =>
        set.Declared(exerciseId, ContributionDeclaration.ParticipationUnknown);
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
public sealed record EngineContext(IMuscleContributionProvider Contributions, IExercisePriorityProvider Priorities, ObjectiveSelection? Objective = null)
{
    /// <summary>
    /// The one mode that works without a configuration, by name: the catalog rows as they are, every active exercise covered. For consumers
    /// that only read facts about an exercise (the closure of a stored session: demanding and one-sided lifts). Its candidates carry catalog
    /// priorities and coefficients that must never be used to select, rank or count (a test pins that the facts do not depend on them).
    /// It is never the answer to a configuration that could not be read: that is an <see cref="EngineConfigurationUnavailableException"/>.
    /// </summary>
    public static EngineContext CatalogFacts { get; } = new(CatalogFactsProvider.Instance, CatalogFactsProvider.Instance);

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

    /// <summary>
    /// The exercises the configuration in force covers (the same test as <see cref="EngineContext.Covers"/>: known to its contribution set and to its priority model).
    /// <c>null</c> when it cannot be known. <see cref="ExerciseCoverage.Unrestricted"/> when no configuration has been captured yet (a new installation): nothing to be coherent with.
    /// </summary>
    Task<ExerciseCoverage?> CoverageAsync(CancellationToken ct = default);
}

/// <summary>What the configuration in force covers; see <see cref="IEngineFieldGuard.CoverageAsync"/>.</summary>
public sealed record ExerciseCoverage(bool Unrestricted, IReadOnlySet<string> Covered)
{
    public bool Covers(string exerciseId) => Unrestricted || Covered.Contains(exerciseId);
}
