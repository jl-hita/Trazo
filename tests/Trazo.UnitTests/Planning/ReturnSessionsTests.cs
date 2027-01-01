using Trazo.Application.Planning;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>Which workouts were a way back after a break, and when what was lifted in them stops counting (docs/return-after-break.md).</summary>
public sealed class ReturnSessionsTests
{
    private static readonly DateTimeOffset Start = new(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);

    private static (Guid Id, DateTimeOffset At)[] Workouts(params int[] days) => days.Select(d => (Guid.NewGuid(), Start.AddDays(d))).ToArray();

    [Theory]
    [InlineData(20, 0)]
    [InlineData(21, 1)]
    [InlineData(42, 2)]
    public void AsManyWorkoutsAreAWayBackAsWereMadeLighter(int gap, int expected)
    {
        var workouts = Workouts(0, 3, 3 + gap, 5 + gap, 8 + gap);
        var returns = ReturnSessions.Of(workouts);
        Assert.Equal(workouts.Skip(2).Take(expected).Select(w => w.Id), workouts.Where(w => returns.Contains(w.Id)).Select(w => w.Id));
    }

    [Fact]
    public void TheFirstWorkoutEverIsNotAWayBack_AndTheOrderGivenDoesNotMatter()
    {
        var workouts = Workouts(0, 30, 33);
        Assert.Equal([workouts[1].Id], ReturnSessions.Of(workouts.Reverse()));
    }

    [Fact]
    public void AWayBackCountsOnlyUntilANormalWorkoutReplacesIt()
    {
        bool IsReturn(string x) => x.StartsWith('r');
        Assert.Equal(["a", "r1", "r2"], ReturnSessions.Settled(["a", "r1", "r2"], IsReturn));
        Assert.Equal(["a", "b"], ReturnSessions.Settled(["a", "r1", "r2", "b"], IsReturn));
        Assert.Equal(["a", "b", "r3"], ReturnSessions.Settled(["a", "r1", "b", "r3"], IsReturn));
    }
}
