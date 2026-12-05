using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Xunit;

namespace Trazo.UnitTests.Planning;

public sealed class IncreaseGuardTests
{
    private static WorkoutLog Log(string exercise, bool pain = false, string? discomfort = null) => new()
    {
        ExerciseFeedbackJson = discomfort is null ? null : $$"""[{"exerciseId":"{{exercise}}","discomfort":"{{discomfort}}"}]""",
        Sets = [new WorkoutSetLog { ExerciseId = exercise, SetNumber = 1, PainReported = pain }]
    };

    [Fact]
    public void ASignalHoldsAnExerciseOnlyWhileItIsAmongItsLatestExposures()
    {
        var clean = Log("bench");
        Assert.Contains("bench", IncreaseGuard.HeldExercises([clean, clean, Log("bench", discomfort: "strong")]));
        Assert.Contains("bench", IncreaseGuard.HeldExercises([Log("squat"), clean, clean, Log("bench", pain: true)]));
        Assert.Empty(IncreaseGuard.HeldExercises([clean, clean, clean, Log("bench", pain: true)]));
        Assert.Empty(IncreaseGuard.HeldExercises([Log("bench", discomfort: "mild")]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""[{"exerciseId":"bench","discomfort":3},1]""")]
    public void UnreadableFeedbackIsNotAStrongDiscomfort(string? json) => Assert.Empty(IncreaseGuard.StrongDiscomfort(json));
}
