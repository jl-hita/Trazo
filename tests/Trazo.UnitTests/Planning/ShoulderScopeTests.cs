using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// What a shoulder limitation does to each kind of exercise of the shipped catalog, written out so it does not depend by accident on
/// how an exercise is classified: it is either taken out (it declares the area, or it is a fixed-bar press with an alternative),
/// kept in a moderate range (any other press), or left as it is.
/// </summary>
public sealed class ShoulderScopeTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = RealCatalog.Candidates();
    private static readonly HashSet<string> Out = LimitationRules.ExcludedExerciseIds(["Shoulder"], Catalog).ToHashSet(StringComparer.OrdinalIgnoreCase);
    private static readonly IReadOnlySet<string> Presses = LimitationRules.PressIds(Catalog);

    [Fact]
    public void EveryPressIsEitherTakenOutOrProtected()
    {
        var presses = Catalog.Where(c => c.MovementPattern is TrainingMovementPattern.HorizontalPush or TrainingMovementPattern.VerticalPush).ToList();
        Assert.All(presses, c => Assert.True(Out.Contains(c.ExerciseId) || Presses.Contains(c.ExerciseId), c.ExerciseId));
        Assert.All(presses.Where(c => c.MovementPattern == TrainingMovementPattern.VerticalPush), c => Assert.Contains(c.ExerciseId, Out));
    }

    [Theory]
    [InlineData("ohp")]
    [InlineData("dumbbell-shoulder-press")]
    [InlineData("machine-shoulder-press")]
    [InlineData("bench-press")]
    [InlineData("parallel-bar-dips")]
    [InlineData("lateral-raise")]
    [InlineData("cable-front-raise")]
    [InlineData("overhead-tricep-extension")]
    [InlineData("db-fly")]
    public void TakenOut(string id) => Assert.Contains(id, Out);

    [Theory]
    [InlineData("db-bench-press")]
    [InlineData("chest-press-machine")]
    [InlineData("push-up")]
    public void KeptAndProtected(string id)
    {
        Assert.DoesNotContain(id, Out);
        Assert.Contains(id, Presses);
    }

    /// <summary>Accessories that move the shoulder and do not declare it: neither taken out nor given another range.</summary>
    [Theory]
    [InlineData("face-pull")]
    [InlineData("band-pull-apart")]
    [InlineData("cable-fly")]
    [InlineData("cable-reverse-fly")]
    [InlineData("pec-deck")]
    [InlineData("skull-crusher")]
    [InlineData("tricep-pushdown")]
    public void LeftAsItIs(string id)
    {
        Assert.Contains(Catalog, c => c.ExerciseId == id);
        Assert.DoesNotContain(id, Out);
        Assert.DoesNotContain(id, Presses);
    }

    [Fact]
    public void AVerticalPressThatDoesNotDeclareTheAreaIsStillProtected()
    {
        var undeclared = Catalog.First(c => c.ExerciseId == "ohp") with { ExerciseId = "new-press", LimitationAreas = [] };
        Assert.Contains("new-press", LimitationRules.PressIds([undeclared]));
    }
}
