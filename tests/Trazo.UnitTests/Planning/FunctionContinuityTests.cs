using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// How two blocks are compared for a muscle function (INC-112): losing the work classified Direct is not losing every contribution the
/// model records, a Partial set is never read as Direct, and sufficiency is never decided.
/// </summary>
public sealed class FunctionContinuityTests
{
    [Fact]
    public void A_the_direct_work_disappears_and_the_partial_work_stays()
    {
        // The eight cases of INC-112: face pull 2 -> 0, rows 6 -> 6.
        var change = FunctionChange.Between(directBefore: 2, partialBefore: 6, directAfter: 0, partialAfter: 6);
        Assert.Equal(DirectWork.Lost, change.Direct);
        Assert.Equal(PartialWork.Unchanged, change.Partial);
        Assert.False(change.RegisteredContributionLost);
    }

    [Theory]
    [InlineData(2, 6)]
    [InlineData(0, 6)]
    [InlineData(2, 0)]
    public void B_when_nothing_direct_or_partial_remains_the_recorded_contribution_is_lost(int directBefore, int partialBefore)
    {
        var change = FunctionChange.Between(directBefore, partialBefore, directAfter: 0, partialAfter: 0);
        Assert.True(change.RegisteredContributionLost);
        Assert.Equal(directBefore > 0 ? DirectWork.Lost : DirectWork.NoneInEither, change.Direct);
    }

    [Fact]
    public void C_keeping_the_direct_work_loses_nothing()
    {
        var change = FunctionChange.Between(2, 6, 2, 4);
        Assert.Equal(DirectWork.Kept, change.Direct);
        Assert.False(change.RegisteredContributionLost);
        Assert.Equal(DirectWork.Kept, FunctionChange.Between(3, 0, 2, 0).Direct);
    }

    [Fact]
    public void D_with_only_partial_work_in_both_blocks_no_direct_work_is_invented_or_missed()
    {
        var change = FunctionChange.Between(0, 6, 0, 6);
        Assert.Equal(DirectWork.NoneInEither, change.Direct);
        Assert.Equal(PartialWork.Unchanged, change.Partial);
        Assert.False(change.RegisteredContributionLost);
        // Partial sets never turn into direct ones, whatever their number.
        Assert.Equal(DirectWork.NoneInEither, FunctionChange.Between(0, 2, 0, 20).Direct);
    }

    [Theory]
    [InlineData(6, 8, PartialWork.More)]
    [InlineData(8, 6, PartialWork.Fewer)]
    [InlineData(6, 6, PartialWork.Unchanged)]
    public void E_a_change_in_the_partial_work_is_reported_as_it_is_not_as_a_loss_of_stimulus(int before, int after, PartialWork expected)
    {
        var change = FunctionChange.Between(0, before, 0, after);
        Assert.Equal(expected, change.Partial);
        // A change in recorded sets is not a physiological loss, and while something remains no recorded contribution is lost.
        Assert.False(change.RegisteredContributionLost);
    }

    [Fact]
    public void A_recorded_contribution_that_disappears_is_still_detected_on_any_function()
    {
        // The criterion does not hide real losses: it is function-agnostic and fires whenever everything recorded goes.
        Assert.True(FunctionChange.Between(0, 4, 0, 0).RegisteredContributionLost);
        Assert.True(FunctionChange.Between(5, 0, 0, 0).RegisteredContributionLost);
        Assert.False(FunctionChange.Between(0, 0, 0, 0).RegisteredContributionLost);
        Assert.False(FunctionChange.Between(0, 0, 3, 0).RegisteredContributionLost);
        Assert.Equal(DirectWork.Appears, FunctionChange.Between(0, 0, 3, 0).Direct);
    }

    [Fact]
    public void Sufficiency_is_never_decided() => Assert.Equal("not determined", FunctionChange.Sufficiency);

    private static FunctionCell Cell(TrainingMuscleFunction f, int d0, int p0, int d1, int p1, string key = "x") => new(key, f, d0, p0, d1, p1);
    private const TrainingMuscleFunction Rear = TrainingMuscleFunction.PosteriorDeltoid;

    [Fact]
    public void F_a_direct_loss_with_the_partial_work_identical_in_the_rear_shoulder_is_admitted()
    {
        var cell = Cell(Rear, 2, 6, 0, 6);
        Assert.True(FunctionContinuityRule.IsAdmittedDirectLoss(cell));
        Assert.Empty(FunctionContinuityRule.Violations([cell]));
    }

    [Theory]
    [InlineData(2, 6, 0, 4)] // the partial work drops as well
    [InlineData(2, 6, 0, 8)] // the partial work changes: not "unchanged", so not covered either
    public void G_a_direct_loss_with_a_change_in_the_partial_work_is_not_covered_by_the_exception(int d0, int p0, int d1, int p1)
    {
        var cell = Cell(Rear, d0, p0, d1, p1);
        Assert.False(FunctionContinuityRule.IsAdmittedDirectLoss(cell));
        Assert.Single(FunctionContinuityRule.Violations([cell]));
    }

    [Theory]
    [InlineData(TrainingMuscleFunction.LateralDeltoid)]
    [InlineData(TrainingMuscleFunction.AnteriorDeltoid)]
    [InlineData(TrainingMuscleFunction.HipAbduction)]
    [InlineData(TrainingMuscleFunction.KneeFlexion)]
    public void H_a_direct_loss_in_another_function_is_not_covered_even_with_the_partial_work_unchanged(TrainingMuscleFunction function)
    {
        var cell = Cell(function, 2, 6, 0, 6);
        Assert.False(FunctionContinuityRule.IsAdmittedDirectLoss(cell));
        Assert.Single(FunctionContinuityRule.Violations([cell]));
    }

    [Fact]
    public void I_losing_every_direct_and_partial_contribution_is_still_a_violation_in_any_function()
    {
        Assert.Single(FunctionContinuityRule.Violations([Cell(Rear, 2, 0, 0, 0)]));
        Assert.Single(FunctionContinuityRule.Violations([Cell(TrainingMuscleFunction.LateralDeltoid, 0, 4, 0, 0)]));
        // It is reported once, as a lost contribution, not also as an unadmitted direct loss.
        Assert.Single(FunctionContinuityRule.Violations([Cell(Rear, 2, 6, 0, 0)]));
    }

    [Fact]
    public void J_the_ceiling_of_eight_is_a_maximum_not_a_number_of_cases_to_reach()
    {
        Assert.Equal(8, FunctionContinuityRule.MaxDirectLosses);
        Assert.Empty(FunctionContinuityRule.Violations([]));
        Assert.Empty(FunctionContinuityRule.Violations(Enumerable.Range(0, 3).Select(i => Cell(Rear, 2, 6, 0, 6, $"p{i}")).ToList()));
        Assert.Empty(FunctionContinuityRule.Violations(Enumerable.Range(0, 8).Select(i => Cell(Rear, 2, 6, 0, 6, $"p{i}")).ToList()));
        var nine = Enumerable.Range(0, 9).Select(i => Cell(Rear, 2, 6, 0, 6, $"p{i}")).ToList();
        Assert.All(nine, c => Assert.True(FunctionContinuityRule.IsAdmittedDirectLoss(c)));
        Assert.Single(FunctionContinuityRule.Violations(nine));
    }
}
