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
}
