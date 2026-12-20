using Trazo.Application.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>The one reading of EngineConfig:RequireExpectedHashes: true and false, nothing else, never a silent false.</summary>
public sealed class ExpectedHashesPolicyTests
{
    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    [InlineData("True")]
    [InlineData("tRuE")]
    public void TrueInAnyCaseRequiresTheHashes(string value) => Assert.Equal(RequireHashesSetting.Required, ExpectedHashesPolicy.Parse(value));

    [Theory]
    [InlineData("false")]
    [InlineData("FALSE")]
    [InlineData("False")]
    public void FalseInAnyCaseDoesNotRequireThem(string value) => Assert.Equal(RequireHashesSetting.NotRequired, ExpectedHashesPolicy.Parse(value));

    [Fact]
    public void AMissingSettingIsTheExplicitPolicyOfNotRequired() => Assert.Equal(RequireHashesSetting.NotRequired, ExpectedHashesPolicy.Parse(null));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    [InlineData(" true")]
    [InlineData("true ")]
    [InlineData("true\r")]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("yes")]
    [InlineData("no")]
    [InlineData("on")]
    [InlineData("off")]
    [InlineData("y")]
    [InlineData("t")]
    [InlineData("enabled")]
    [InlineData("tru")]
    [InlineData("truee")]
    [InlineData("null")]
    public void AnythingElseIsInvalidAndNeverReadAsFalse(string value) => Assert.Equal(RequireHashesSetting.Invalid, ExpectedHashesPolicy.Parse(value));

    [Fact]
    public void TheMessageNamesTheSettingAndTheAcceptedValuesAndDoesNotEchoAValue()
    {
        Assert.Contains("EngineConfig__RequireExpectedHashes", ExpectedHashesPolicy.InvalidMessage);
        Assert.Contains("'true' or 'false'", ExpectedHashesPolicy.InvalidMessage);
    }
}
