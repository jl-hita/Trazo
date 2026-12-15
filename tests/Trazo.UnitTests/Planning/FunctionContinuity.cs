namespace Trazo.UnitTests.Planning;

/// <summary>What happened to the direct work of a muscle function between two blocks.</summary>
public enum DirectWork
{
    /// <summary>Neither block has work classified Direct: nothing to lose, and none is made up.</summary>
    NoneInEither,
    /// <summary>The first block has none and the second has some.</summary>
    Appears,
    Kept,
    /// <summary>The work classified Direct disappears. It says nothing by itself about the contribution that remains.</summary>
    Lost
}

/// <summary>How the sets classified Partial changed. It is a change in the recorded contribution, not a measure of stimulus.</summary>
public enum PartialWork { NoneInEither, Unchanged, More, Fewer }

/// <summary>
/// Compares the recorded contribution of two blocks to one muscle function, keeping apart what the model keeps apart. Direct and partial
/// sets are never added to each other and a partial set is never read as direct. Whether what remains is enough is NOT decided here: the
/// catalog states no sufficiency criterion, so <see cref="Sufficiency"/> is a constant, not a result.
/// </summary>
public sealed record FunctionChange(DirectWork Direct, PartialWork Partial, bool RegisteredContributionLost)
{
    public const string Sufficiency = "not determined";

    public static FunctionChange Between(int directBefore, int partialBefore, int directAfter, int partialAfter) => new(
        Direct: directBefore > 0 ? (directAfter > 0 ? DirectWork.Kept : DirectWork.Lost) : (directAfter > 0 ? DirectWork.Appears : DirectWork.NoneInEither),
        Partial: partialBefore == 0 && partialAfter == 0 ? PartialWork.NoneInEither
            : partialAfter == partialBefore ? PartialWork.Unchanged
            : partialAfter > partialBefore ? PartialWork.More : PartialWork.Fewer,
        // Only when something was recorded before and nothing, direct or partial, is recorded after.
        RegisteredContributionLost: directBefore + partialBefore > 0 && directAfter + partialAfter == 0);
}
