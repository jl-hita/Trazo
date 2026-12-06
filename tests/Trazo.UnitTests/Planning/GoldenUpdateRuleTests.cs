using Xunit;

namespace Trazo.UnitTests.Planning;

public sealed class GoldenUpdateRuleTests
{
    private static Dictionary<string, string> D(params (string Name, string Hash)[] cases) => cases.ToDictionary(c => c.Name, c => c.Hash);

    private static readonly Dictionary<string, string> Recorded = D(("a", "1"), ("b", "2"));

    [Fact]
    public void ChangedPlansUnderTheSameVersionAreRefused() =>
        Assert.Contains("raise EngineVersion", GoldenUpdateRule.Refusal("0.31.0", Recorded, D(("a", "1"), ("b", "9")), "0.31.0"));

    [Fact]
    public void AddedOrRemovedCasesCountAsChanges()
    {
        Assert.NotNull(GoldenUpdateRule.Refusal("0.31.0", Recorded, D(("a", "1")), "0.31.0"));
        Assert.NotNull(GoldenUpdateRule.Refusal("0.31.0", Recorded, D(("a", "1"), ("b", "2"), ("c", "3")), "0.31.0"));
    }

    [Fact]
    public void ChangedPlansWithANewVersionAreAllowed() =>
        Assert.Null(GoldenUpdateRule.Refusal("0.31.0", Recorded, D(("a", "1"), ("b", "9")), "0.32.0"));

    [Fact]
    public void NothingChangedNeedsNoNewVersion() =>
        Assert.Null(GoldenUpdateRule.Refusal("0.31.0", Recorded, D(("a", "1"), ("b", "2")), "0.31.0"));

    [Fact]
    public void ARecordWithoutVersionOrWithNoCasesIsTheFirstOne() =>
        Assert.Null(GoldenUpdateRule.Refusal(null, D(), D(("a", "1")), "0.31.0"));
}
