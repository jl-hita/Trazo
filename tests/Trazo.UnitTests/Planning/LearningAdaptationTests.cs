using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// What the adaptation reads as evidence (engine 0.42.0): a session left out for the agenda says nothing about stress or progress,
/// stress from before a long break does not decide for the person who comes back, and a deload is not lightened twice.
/// </summary>
public sealed class LearningAdaptationTests
{
    private static readonly DateTimeOffset Today = new(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);

    private static SessionRecord Done(int daysAgo, string recovery = "Good", decimal? rpe = 7, decimal? ratio = 1m) =>
        new(Today.AddDays(-daysAgo), WorkoutOutcome.Completed, "None", recovery, false, rpe, ratio);

    private static SessionRecord Omitted(int daysAgo, string reason) =>
        new(Today.AddDays(-daysAgo), WorkoutOutcome.NotCompleted, reason, "Unknown", false, null, 0m);

    private static AdaptationOutcome Read(params SessionRecord[] history) =>
        AdaptationPlanner.Evaluate(new AdaptationInput([], history, [], [], Today));

    // ---------------------------------------------------------------- the agenda is not stress

    [Theory]
    [InlineData("Time")]
    [InlineData("Equipment")]
    [InlineData("Motivation")]
    [InlineData("Other")]
    [InlineData("None")]
    public void SessionsLeftOutForTheAgendaNeverBuildADeloadWithOneBadSession(string reason)
    {
        // Two omissions and a session with insufficient recovery used to be "three stressed sessions with two kinds of signal".
        var outcome = Read(Omitted(6, reason), Omitted(4, reason), Done(1, recovery: "Insufficient"));
        Assert.NotEqual(nameof(TrainingAdaptationAction.ProposeDeload), outcome.SessionAction);
        Assert.DoesNotContain(outcome.Actions, a => a.Kind == TrainingAutoAdaptationKind.Deload);
    }

    [Theory]
    [InlineData("Fatigue")]
    [InlineData("Illness")]
    public void SessionsLeftOutForAPhysicalReasonStillCount(string reason)
    {
        var outcome = Read(Omitted(6, reason), Omitted(4, reason), Done(1, recovery: "Insufficient"));
        Assert.Equal(nameof(TrainingAdaptationAction.ProposeDeload), outcome.SessionAction);
    }

    [Fact]
    public void AnOmittedSessionIsNeitherDoneNorAnAbsenceOfStress()
    {
        // Real stress is still read through an omission between the sessions.
        var outcome = Read(Done(9, recovery: "Insufficient"), Omitted(7, "Time"), Done(5, recovery: "Insufficient"), Omitted(3, "Motivation"), Done(1));
        Assert.Equal(nameof(TrainingAdaptationAction.ReviewAndReduceTrainingStress), outcome.SessionAction);
    }

    [Fact]
    public void ASessionCutShortForTimeIsNotASignOfStress()
    {
        var shortOnTime = new SessionRecord(Today, WorkoutOutcome.Partial, "Time", "Good", false, 7, 0.5m);
        Assert.Equal(nameof(TrainingAdaptationAction.ReorganizeFutureSessions), Read(shortOnTime).SessionAction);
        // Without a reason the shortfall is still read as before.
        var unexplained = new SessionRecord(Today, WorkoutOutcome.Partial, "None", "Good", false, 7, 0.5m);
        Assert.Equal(nameof(TrainingAdaptationAction.HoldProgressionAndReview), Read(unexplained).SessionAction);
    }

    // ---------------------------------------------------------------- old stress does not decide today

    [Fact]
    public void StressFromBeforeALongBreakDoesNotDecideTheFirstSessionBack()
    {
        var before = new[] { Done(80, recovery: "Insufficient", rpe: 9.5m), Done(78, recovery: "Insufficient", rpe: 9.5m) };
        var outcome = Read([.. before, Done(0)]);
        Assert.Equal(nameof(TrainingAdaptationAction.NoChange), outcome.SessionAction);
    }

    [Fact]
    public void StressWithinTheSameSpellStillDecides()
    {
        var outcome = Read(Done(5, recovery: "Insufficient"), Done(3, recovery: "Insufficient"), Done(0));
        Assert.Equal(nameof(TrainingAdaptationAction.ReviewAndReduceTrainingStress), outcome.SessionAction);
    }

    [Fact]
    public void PainStillBlocksAfterABreakWhenItIsOpen()
    {
        // The rule about pain is unchanged: an open report prevails however long ago it was made.
        var outcome = AdaptationPlanner.Evaluate(new AdaptationInput([], [Done(0)], [], [], Today, OpenSessionPain: true));
        Assert.Equal(nameof(TrainingAdaptationAction.PauseAffectedExerciseAndReview), outcome.SessionAction);
    }

    [Fact]
    public void ThePausesReadFromTheWorkoutsOfAManualPlanFollowTheSameEvidence()
    {
        var pauses = AdaptationPlanner.ReadPauses([Omitted(6, "Time"), Omitted(4, "Time"), Done(1, recovery: "Insufficient")]);
        Assert.DoesNotContain(pauses, p => p.Kind == TrainingAutoAdaptationKind.Deload);
    }

    // ---------------------------------------------------------------- an omission does not interrupt the progression

    private static ExerciseExposureRecord Exposure(int daysAgo, bool omitted = false, int repetitions = 10) =>
        new(Today.AddDays(-daysAgo), "bench", 3, 8, 10, 2m, TrainingProgressionRule.DoubleProgression, true,
            omitted ? [] : Enumerable.Range(0, 3).Select(_ => new SetRecord(50m, repetitions, 2m, true, null, false)).ToArray(),
            omitted ? WorkoutOutcome.NotCompleted : WorkoutOutcome.Completed, "Good", Availability: StandardLoads.Everything);

    [Fact]
    public void AnOmittedSessionBetweenTwoTopOfRangeSessionsDoesNotDelayTheIncrease()
    {
        var withOmission = AdaptationPlanner.Advise([Exposure(9), Exposure(6, omitted: true), Exposure(2)], holdActive: false, painPending: false);
        var without = AdaptationPlanner.Advise([Exposure(9), Exposure(2)], holdActive: false, painPending: false);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), without.Action);
        Assert.Equal(without.Action, withOmission.Action);
        Assert.Equal(without.NextLoadKg, withOmission.NextLoadKg);
    }

    [Fact]
    public void AnOmittedLatestSessionLeavesTheAdviceOfTheLastRealOne()
    {
        var advice = AdaptationPlanner.Advise([Exposure(9), Exposure(6), Exposure(2, omitted: true)], holdActive: false, painPending: false);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice.Action);
    }

    [Fact]
    public void OnlyOmissionsStillReadWithoutFailing()
    {
        var advice = AdaptationPlanner.Advise([Exposure(6, omitted: true), Exposure(2, omitted: true)], holdActive: false, painPending: false);
        Assert.NotEqual(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice.Action);
    }

    [Fact]
    public void ExposuresFromBeforeABreakDoNotConfirmTheTopOfTheRange()
    {
        var advice = AdaptationPlanner.Advise([Exposure(90), Exposure(2)], holdActive: false, painPending: false);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.ConfirmTopOfRange), advice.Action);
    }

    // ---------------------------------------------------------------- a deload is not lightened twice

    [Fact]
    public void AnExtraRepetitionInReserveSkipsTheDeloadSessions()
    {
        var sessions = Enumerable.Range(1, 6).Select(i => new PlannedSession { Id = Guid.NewGuid(), SequenceIndex = i, Title = "s", PrescriptionJson = "[]" }).ToList();
        var light = sessions.Skip(1).Take(2).Select(s => s.Id).ToHashSet();
        var window = TrainingPlanService.ReserveWindow(sessions, s => light.Contains(s.Id), 3);
        Assert.Equal(3, window.Count);
        Assert.DoesNotContain(window, s => light.Contains(s.Id));
        Assert.Equal([1, 4, 5], window.Select(s => s.SequenceIndex));
    }
}
