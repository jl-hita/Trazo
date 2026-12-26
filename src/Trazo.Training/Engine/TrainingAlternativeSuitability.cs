namespace Trazo.Training;

/// <summary>The four presentation categories of how far an alternative keeps the purpose of the exercise it replaces. Stable codes; wording belongs to the apps.</summary>
public static class AlternativeSuitabilityCategory
{
    /// <summary>Identical on everything the catalogue compares. It is not a statement of equivalent muscle growth.</summary>
    public const string Matches = "matches";
    /// <summary>The same pattern, muscles and functions are kept; only a secondary difference exists.</summary>
    public const string Close = "close";
    /// <summary>The primary muscles and functions are kept but something relevant changes (it takes clearly less load, or the movement pattern differs).</summary>
    public const string Partial = "partial";
    /// <summary>A primary muscle or a direct function is lost, or the pair does not stand in for each other.</summary>
    public const string Different = "different";
    public static readonly IReadOnlyList<string> All = [Matches, Close, Partial, Different];
}

/// <summary>What was found for one dimension of the comparison.</summary>
public static class SuitabilityState
{
    public const string Kept = "kept";
    public const string Lost = "lost";
    /// <summary>The dimension differs without being a loss (a different movement pattern).</summary>
    public const string Differs = "differs";
    /// <summary>The alternative takes clearly less load.</summary>
    public const string Lower = "lower";
    /// <summary>Satisfied by construction: the search only offers what the user's material allows.</summary>
    public const string Available = "available";
    /// <summary>The catalogue holds no data to compare this dimension. It is reported, never guessed.</summary>
    public const string NotCompared = "notCompared";
}

public static class SuitabilityDimensions
{
    public const string PrimaryMuscles = "primaryMuscles";
    public const string DirectFunctions = "directFunctions";
    public const string MovementPattern = "movementPattern";
    public const string LoadCapacity = "loadCapacity";
    public const string Material = "material";
    public const string HypertrophyEquivalence = "hypertrophyEquivalence";
    public const string ProgressionBeyondLoad = "progressionBeyondLoad";
    public const string KnownLimitations = "knownLimitations";
}

/// <summary>One compared dimension: its code, what was found and the items concerned (the muscles or functions lost, for example).</summary>
public sealed record SuitabilityDimension(string Dimension, string State, IReadOnlyList<string> Items);

/// <summary>
/// How an alternative compares with the exercise it replaces, derived by fixed rules from what the alternatives search already returns. No score, no stored value: the same alternative always gives
/// the same result. The dimensions the catalogue cannot compare are listed as <see cref="SuitabilityState.NotCompared"/>; in particular nothing here says two exercises build muscle equally well.
/// </summary>
public sealed record AlternativeSuitability(string Category, IReadOnlyList<SuitabilityDimension> Dimensions);

public static class TrainingAlternativeSuitability
{
    /// <summary>The search's own match level when it falls back from the movement pattern to the muscles.</summary>
    private const string MusclesLevel = "muscles";

    /// <summary>Null when the search could not compare the pair (the replaced exercise is no longer in the catalogue): nothing is invented.</summary>
    public static AlternativeSuitability? Of(TrainingExerciseAlternative alternative)
    {
        ArgumentNullException.ThrowIfNull(alternative);
        if (alternative.Similarity is null) return null;
        var patternDiffers = alternative.MatchLevel == MusclesLevel;
        var lostMuscles = alternative.LostMuscles.Count > 0; var lostFunctions = alternative.LostFunctions.Count > 0;
        string category;
        if (alternative.Similarity == TrainingAlternativeSimilarity.Different || lostMuscles || lostFunctions) category = AlternativeSuitabilityCategory.Different;
        else if (patternDiffers || alternative.LessLoadable) category = AlternativeSuitabilityCategory.Partial;
        else category = alternative.Similarity == TrainingAlternativeSimilarity.Same ? AlternativeSuitabilityCategory.Matches : AlternativeSuitabilityCategory.Close;
        return new AlternativeSuitability(category,
        [
            new(SuitabilityDimensions.PrimaryMuscles, lostMuscles ? SuitabilityState.Lost : SuitabilityState.Kept, alternative.LostMuscles),
            new(SuitabilityDimensions.DirectFunctions, lostFunctions ? SuitabilityState.Lost : SuitabilityState.Kept, alternative.LostFunctions),
            new(SuitabilityDimensions.MovementPattern, patternDiffers ? SuitabilityState.Differs : SuitabilityState.Kept, []),
            new(SuitabilityDimensions.LoadCapacity, alternative.LessLoadable ? SuitabilityState.Lower : SuitabilityState.Kept, []),
            new(SuitabilityDimensions.Material, SuitabilityState.Available, alternative.RequiredEquipment),
            new(SuitabilityDimensions.HypertrophyEquivalence, SuitabilityState.NotCompared, []),
            new(SuitabilityDimensions.ProgressionBeyondLoad, SuitabilityState.NotCompared, []),
            new(SuitabilityDimensions.KnownLimitations, SuitabilityState.NotCompared, [])
        ]);
    }
}
