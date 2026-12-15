using Trazo.Training;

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

/// <summary>One muscle function in the first and in the second block, as the coverage of the generator records it.</summary>
public sealed record FunctionCell(string Key, TrainingMuscleFunction Function, int DirectBefore, int PartialBefore, int DirectAfter, int PartialAfter)
{
    public FunctionChange Change => FunctionChange.Between(DirectBefore, PartialBefore, DirectAfter, PartialAfter);
}

/// <summary>
/// What is accepted when two blocks are compared. The only direct work allowed to disappear is the one reviewed in INC-112: the rear of the
/// shoulder, with the partial work exactly as it was. A direct loss that also lowers the partial work, or that happens in any other function,
/// is not covered by it; a loss of every recorded contribution is never accepted. The ceiling is a maximum, not a number of cases to reach.
/// </summary>
public static class FunctionContinuityRule
{
    public const int MaxDirectLosses = 8;

    public static bool IsAdmittedDirectLoss(FunctionCell cell) =>
        cell.Change.Direct == DirectWork.Lost
        && cell.Function == TrainingMuscleFunction.PosteriorDeltoid
        && cell.Change.Partial == PartialWork.Unchanged;

    /// <summary>The reasons the comparison does not hold; empty when it does.</summary>
    public static IReadOnlyList<string> Violations(IReadOnlyCollection<FunctionCell> cells)
    {
        var violations = new List<string>();
        foreach (var cell in cells.Where(c => c.Change.RegisteredContributionLost))
            violations.Add($"{cell.Key} {cell.Function}: every recorded contribution lost ({cell.DirectBefore}/{cell.PartialBefore} -> {cell.DirectAfter}/{cell.PartialAfter})");
        foreach (var cell in cells.Where(c => c.Change.Direct == DirectWork.Lost && !c.Change.RegisteredContributionLost && !IsAdmittedDirectLoss(c)))
            violations.Add($"{cell.Key} {cell.Function}: direct work lost outside the reviewed exception (direct {cell.DirectBefore} -> {cell.DirectAfter}, partial {cell.PartialBefore} -> {cell.PartialAfter}, {cell.Change.Partial})");
        var directLosses = cells.Count(c => c.Change.Direct == DirectWork.Lost);
        if (directLosses > MaxDirectLosses) violations.Add($"direct work lost in {directLosses} cells, above the ceiling of {MaxDirectLosses}");
        return violations;
    }
}
