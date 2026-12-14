using Trazo.Application.Catalog;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>What each piece of equipment does is declared once, for the whole vocabulary of the catalog.</summary>
public sealed class TrainingImplementsTests
{
    [Fact]
    public void EveryPieceOfEquipmentHasADeclaredRole() =>
        Assert.All(ExerciseCatalogVocabulary.Equipment, token => Assert.True(TrainingImplements.RoleOf(token) is not null, token));

    [Theory]
    [InlineData("pec-deck", TrainingImplementRole.Machine)]
    [InlineData("chest-fly-machine", TrainingImplementRole.Machine)]
    [InlineData("preacher-curl-bench", TrainingImplementRole.Support)]
    [InlineData("captains-chair", TrainingImplementRole.Support)]
    [InlineData("t-bar-row-handle", TrainingImplementRole.Attachment)]
    public void TheRoleSaysWhatResistsAndWhatOnlyHolds(string token, TrainingImplementRole role) =>
        Assert.Equal(role, TrainingImplements.RoleOf(token));
}
