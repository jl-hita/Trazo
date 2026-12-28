using System.Net;
using System.Net.Http.Json;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Xunit;

namespace Trazo.UnitTests.Planning;

public sealed class SessionRealizationTests
{
    private static WorkoutSetLog Set(string exercise, int number, bool completed = true) =>
        new() { Id = Guid.NewGuid(), ExerciseId = exercise, SetNumber = number, WeightKg = 50m, Repetitions = 8, Completed = completed };

    [Fact]
    public void SetsPrescribedAgainstSetsDone_NothingInvented()
    {
        var slots = new[] { new PrescribedSlot("squat", 4), new PrescribedSlot("row", 3), new PrescribedSlot("curl", 2) };
        var sets = new[] { Set("squat", 1), Set("squat", 2), Set("squat", 3), Set("squat", 4), Set("row", 1), Set("row", 2, completed: false), Set("dip", 1) };
        var result = SessionRealization.Of(Guid.NewGuid(), "Completed", slots, sets);

        Assert.Equal(9, result.PrescribedSets);
        Assert.Equal(6m, result.CompletedSets);   // 4 squat + 1 row + 1 dip        // a skipped set is not done; planned sets are never counted as done
        Assert.Equal(4m, result.MissingSets);          // row: 2 of 3 missing; curl: 2 of 2 missing
        Assert.Equal(1m, result.ExtraSets);            // the dip was not prescribed
        Assert.Equal(PerformedStatus.AsPrescribed, result.Exercises.Single(e => e.ExerciseId == "squat").Status);
        Assert.Equal(PerformedStatus.Partial, result.Exercises.Single(e => e.ExerciseId == "row").Status);
        Assert.Equal(PerformedStatus.NotPerformed, result.Exercises.Single(e => e.ExerciseId == "curl").Status);
        Assert.Equal(PerformedStatus.NotInPrescription, result.Exercises.Single(e => e.ExerciseId == "dip").Status);
    }

    [Fact]
    public void ExtraWorkNeverOffsetsAMissingSet()
    {
        var result = SessionRealization.Of(Guid.NewGuid(), "Completed", [new PrescribedSlot("a", 3), new PrescribedSlot("b", 3)],
            [Set("a", 1), Set("a", 2), Set("a", 3), Set("a", 4), Set("a", 5)]);
        Assert.Equal(3m, result.MissingSets);
        Assert.Equal(2m, result.ExtraSets);
    }
}
