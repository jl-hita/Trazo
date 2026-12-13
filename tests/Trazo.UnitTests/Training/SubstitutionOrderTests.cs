using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>The order replacements are offered in, with the real catalog (INC-013).</summary>
public sealed class SubstitutionOrderTests
{
    private static List<string> Replacements(string exerciseId, int limit = 10) =>
        TrainingExerciseAlternativeFinder.Find(exerciseId, [], RealCatalog.Candidates().ToList(), new HashSet<string>(),
            TrainingGoal.Strength, TrainingExperience.Advanced, limit: limit).Alternatives.Select(a => a.ExerciseId).ToList();

    [Theory]
    [InlineData("deadlift", "romanian-deadlift", "hip-thrust")]
    [InlineData("deadlift", "dumbbell-romanian-deadlift", "hip-thrust")]
    [InlineData("deadlift", "hex-bar-deadlift", "hip-thrust")]
    [InlineData("deadlift", "romanian-deadlift", "barbell-glute-bridge")]
    public void AHingeThatKeepsMoreOfTheWorkGoesBeforeOneThatOnlySharesTheGlutes(string current, string closer, string further)
    {
        var order = Replacements(current);

        Assert.Contains(closer, order);
        var other = order.IndexOf(further);
        Assert.True(other < 0 || order.IndexOf(closer) < other, string.Join(", ", order));
    }

    [Fact]
    public void KeepingMoreWorkDoesNotPutANicheVariationFirst() =>
        Assert.NotEqual("deficit-deadlift", Replacements("deadlift")[0]);
}
