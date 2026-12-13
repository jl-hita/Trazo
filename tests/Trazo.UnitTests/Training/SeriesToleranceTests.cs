using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// How many of the prescribed sets have to be done, at the working load, for a session to count towards progressing (INC-086):
/// one may be missing, but one set alone is never enough when two or more were prescribed.
/// </summary>
public sealed class SeriesToleranceTests
{
    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(2, 1, false)]
    [InlineData(2, 2, true)]
    [InlineData(3, 1, false)]
    [InlineData(3, 2, true)]
    [InlineData(3, 3, true)]
    [InlineData(4, 2, false)]
    [InlineData(4, 3, true)]
    [InlineData(4, 4, true)]
    [InlineData(5, 3, false)]
    [InlineData(5, 4, true)]
    [InlineData(5, 5, true)]
    public void HowManySetsEarnProgress(int planned, int done, bool progresses)
    {
        var session = Session(0, planned, done);

        var advice = Advise(session, session with { At = session.At.AddDays(3) });

        if (progresses) AssertIncrease(advice);
        else AssertNothingHarder(advice);
    }

    /// <summary>A very easy session raises the load at once (calibration): it takes the same number of sets.</summary>
    [Theory]
    [InlineData(2, 1, false)]
    [InlineData(2, 2, true)]
    [InlineData(3, 2, true)]
    public void ACalibrationTakesTheSameSets(int planned, int done, bool progresses)
    {
        var advice = Advise(Session(0, planned, done, rir: 4m));

        if (progresses) AssertIncrease(advice);
        else AssertNothingHarder(advice);
    }

    /// <summary>Under the top of the range the next step would be more repetitions: not from one set of two either.</summary>
    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    public void TooFewSetsDoNotAskForMoreRepetitions(int planned, int done)
    {
        var session = Session(0, planned, done, reps: 9);

        AssertNothingHarder(Advise(session, session with { At = session.At.AddDays(3) }));
    }

    [Fact]
    public void EnoughSetsUnderTheTopOfTheRangeAskForOneMoreRepetition()
    {
        var advice = Advise(Session(0, 2, 2, reps: 9));

        Assert.Equal(nameof(TrainingExerciseProgressionAction.AddRepetitions), advice.Action);
        Assert.Equal([10, 10], advice.SuggestedRepetitions);
        Assert.Equal(60m, advice.NextLoadKg);
    }

    /// <summary>Only an outside reason excuses the missing set: three prescribed, two done.</summary>
    [Theory]
    [InlineData("time", true)]
    [InlineData("equipment", true)]
    [InlineData("motivation", true)]
    [InlineData("load_too_heavy", false)]
    [InlineData("fatigue", false)]
    [InlineData("illness", false)]
    [InlineData("pain", false)]
    [InlineData("other", false)]
    [InlineData(null, false)]
    public void WhyASetWasLeftOut(string? reason, bool progresses)
    {
        var session = Session(0, 3, 2, reason: reason);

        var advice = Advise(session, session with { At = session.At.AddDays(3) });

        if (progresses) AssertIncrease(advice);
        else AssertNothingHarder(advice);
    }

    [Fact]
    public void ASetNotWrittenAtAllIsNotExcused()
    {
        var session = Session(0, 3, 2);
        session = session with { Sets = session.Sets.Take(2).ToArray() };

        AssertNothingHarder(Advise(session, session with { At = session.At.AddDays(3) }));
    }

    [Fact]
    public void TwoSetsWithTwoDifferentLoadsAreNotTwoSetsOfEither()
    {
        var session = Session(0, 2, 2);
        session = session with { Sets = [session.Sets[0], session.Sets[1] with { WeightKg = 55m }] };

        AssertNothingHarder(Advise(session, session with { At = session.At.AddDays(3) }));
    }

    /// <summary>The short session in between starts the confirmation again.</summary>
    [Fact]
    public void AShortSessionIsNotOneOfTheTwoConfirmations()
    {
        var advice = Advise(Session(0, 2, 2), Session(3, 2, 1), Session(6, 2, 2));

        Assert.Equal(nameof(TrainingExerciseProgressionAction.ConfirmTopOfRange), advice.Action);
        Assert.Equal(60m, advice.NextLoadKg);
    }

    [Theory]
    [InlineData(2.0, true)]
    [InlineData(3.0, true)]
    [InlineData(1.0, false)]
    [InlineData(0.0, false)]
    public void TheTopOfTheRangeNeedsTheReserveAskedFor(double rir, bool progresses)
    {
        var session = Session(0, 2, 2, rir: (decimal)rir);

        var advice = Advise(session, session with { At = session.At.AddDays(3) });

        if (progresses) AssertIncrease(advice);
        else AssertNothingHarder(advice);
    }

    [Theory]
    [InlineData("pain")]
    [InlineData("pause")]
    [InlineData("recovery")]
    public void PainAPauseOrPoorRecoveryStopAFullSession(string what)
    {
        var first = Session(0, 3, 3);
        var last = first with { At = first.At.AddDays(3) };
        if (what == "pain") last = last with { Sets = last.Sets.Select(s => s with { Pain = true }).ToArray() };
        if (what == "recovery") last = last with { Recovery = "Insufficient" };

        AssertNothingHarder(AdaptationPlanner.Advise([first, last], holdActive: what == "pause", painPending: false));
    }

    /// <summary>One very easy session calibrates at once, and still never past a protection (INC-092).</summary>
    [Theory]
    [InlineData("pain")]
    [InlineData("pause")]
    [InlineData("recovery")]
    [InlineData("deload")]
    [InlineData("discomfort")]
    public void NoProtectionIsSkippedByACalibration(string what)
    {
        var session = Session(0, 3, 3, rir: 4m);
        AssertIncrease(Advise(session));
        if (what == "pain") session = session with { Sets = session.Sets.Select(s => s with { Pain = true }).ToArray() };
        if (what == "recovery") session = session with { Recovery = "Insufficient" };
        if (what == "deload") session = session with { ProgressionEligible = false };
        if (what == "discomfort") session = session with { StrongDiscomfort = true };

        AssertNothingHarder(AdaptationPlanner.Advise([session], holdActive: what == "pause", painPending: false));
    }

    private static ExerciseAdvice Advise(params ExerciseExposureRecord[] history) =>
        AdaptationPlanner.Advise(history, holdActive: false, painPending: false);

    private static void AssertIncrease(ExerciseAdvice advice)
    {
        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice.Action);
        Assert.True(advice.NextLoadKg > 60m);
    }

    /// <summary>Neither more load nor more repetitions, under any name.</summary>
    private static void AssertNothingHarder(ExerciseAdvice advice)
    {
        // Held, unreadable, or taken down (a set not written at all counts as not done, twice in a row).
        Assert.Contains(advice.Action, new[]
        {
            nameof(TrainingExerciseProgressionAction.HoldAndReview), nameof(TrainingExerciseProgressionAction.InvalidData),
            nameof(TrainingExerciseProgressionAction.ReduceLoad)
        });
        // Only a reduction comes with repetitions, and they are the bottom of the range.
        if (advice.Action == nameof(TrainingExerciseProgressionAction.ReduceLoad))
            Assert.All(advice.SuggestedRepetitions!, r => Assert.Equal(8, r));
        else
            Assert.Null(advice.SuggestedRepetitions);
        Assert.True(advice.NextLoadKg is null or <= 60m);
    }

    /// <summary>A session of 8-12 repetitions at 60 kg with <paramref name="done"/> of its sets done and the rest left out.</summary>
    private static ExerciseExposureRecord Session(int day, int planned, int done, int reps = 12, decimal rir = 2m, string? reason = "time") => new(
        new DateTimeOffset(2026, 10, 1, 10, 0, 0, TimeSpan.Zero).AddDays(day), "lift", planned, 8, 12, 2m, TrainingProgressionRule.DoubleProgression,
        true, Enumerable.Range(0, planned).Select(i => i < done
            ? new SetRecord(60m, reps, rir, true, null, false)
            : new SetRecord(null, null, null, false, reason, false)).ToArray(), WorkoutOutcome.Completed, "Good", Availability: Trazo.UnitTests.Planning.StandardLoads.Everything);
}
