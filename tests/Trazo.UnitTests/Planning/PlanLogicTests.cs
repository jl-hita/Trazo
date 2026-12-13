using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

public sealed class PlanProfileParserTests
{
    private static readonly DateOnly Today = new(2026, 11, 16);

    private static PlanProfileInput Valid() => new(
        "Hypertrophy", "Intermediate", null, null, ["Monday", "Wednesday", "Friday"], null, ["Dumbbell", "Pull_Up bar"],
        ["Bench-Press"], ["lower back"], null, null, null);

    [Fact]
    public void ParsesAValidProfileAndAppliesDefaults()
    {
        var result = PlanProfileParser.Parse(Valid(), Today);

        Assert.True(result.Succeeded);
        var profile = result.Profile!;
        Assert.Equal(TrainingGoal.Hypertrophy, profile.Goal);
        Assert.Equal(Today, profile.StartDate);
        Assert.Equal(12, profile.TotalWeeks);
        Assert.Equal(60, profile.MaxSessionMinutes);
        Assert.Equal(["dumbbell", "pull-up-bar"], profile.AvailableEquipment); // normalised
        Assert.Equal(["bench-press"], profile.ExcludedExerciseIds);
        Assert.Equal(["LowerBack"], profile.Limitations);
        Assert.True(profile.IncludeDeloadPhases);
    }

    [Theory]
    [InlineData("goal", "Bulking")]
    [InlineData("goal", "1")]
    [InlineData("experience", "Elite")]
    [InlineData("split", "BroSplit")]
    public void RejectsUnknownEnumValues(string field, string value)
    {
        var input = Valid() with
        {
            Goal = field == "goal" ? value : "Hypertrophy",
            Experience = field == "experience" ? value : "Beginner",
            Split = field == "split" ? value : null
        };

        var result = PlanProfileParser.Parse(input, Today);

        Assert.False(result.Succeeded);
        Assert.Contains(field, result.Errors.Keys);
    }

    [Fact]
    public void RejectsEveryOutOfRangeField_AndReportsAllOfThem()
    {
        var input = new PlanProfileInput(
            "x", "y", Today.AddDays(200), 3, ["Monday", "Monday", "Funday"], 20, ["bad token!", new string('a', 50)],
            Enumerable.Range(0, 60).Select(i => $"ex-{i}").ToArray(), ["Neck"], "x", true, 2);

        var errors = PlanProfileParser.Parse(input, Today).Errors;

        foreach (var key in new[] { "goal", "experience", "startDate", "totalWeeks", "trainingDays", "maxSessionMinutes",
                     "availableEquipment", "excludedExerciseIds", "limitations", "split", "deloadEveryTrainingWeeks" })
            Assert.Contains(key, errors.Keys);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void RequiresBetweenTwoAndSixTrainingDays(int count)
    {
        var days = new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" }.Take(count).ToArray();

        var result = PlanProfileParser.Parse(Valid() with { TrainingDays = days }, Today);

        Assert.Contains("trainingDays", result.Errors.Keys);
    }

    [Fact]
    public void LimitsTheStartDateWindow()
    {
        Assert.True(PlanProfileParser.Parse(Valid() with { StartDate = Today.AddDays(-7) }, Today).Succeeded);
        Assert.False(PlanProfileParser.Parse(Valid() with { StartDate = Today.AddDays(-8) }, Today).Succeeded);
        Assert.True(PlanProfileParser.Parse(Valid() with { StartDate = Today.AddDays(60) }, Today).Succeeded);
        Assert.False(PlanProfileParser.Parse(Valid() with { StartDate = Today.AddDays(61) }, Today).Succeeded);
    }
}

public sealed class LimitationRulesTests
{
    [Theory]
    [InlineData("knee", "Knee")]
    [InlineData("Lower Back", "LowerBack")]
    [InlineData("lower_back", "LowerBack")]
    [InlineData("SHOULDER", "Shoulder")]
    public void NamesAreCanonical(string input, string expected) => Assert.Equal(expected, LimitationRules.Canonical(input));

    [Fact]
    public void UnknownAreasAreRejected() => Assert.Null(LimitationRules.Canonical("elbow-ish"));

    [Fact]
    public void ExcludesByIdTokensAndLeavesTheRestAlone()
    {
        var candidates = PlanTestCatalog.Candidates();

        var knee = LimitationRules.ExcludedExerciseIds(["Knee"], candidates);
        var none = LimitationRules.ExcludedExerciseIds([], candidates);

        Assert.Contains("lunge", knee);
        Assert.Contains("bulgarian-split-squat", knee);
        Assert.DoesNotContain("goblet-squat", knee);
        Assert.Empty(none);
    }

    [Fact]
    public void EveryAreaExcludesSomethingFromARealisticCatalogButNeverEverything()
    {
        var candidates = PlanTestCatalog.Candidates();
        foreach (var area in LimitationRules.Areas)
        {
            var excluded = LimitationRules.ExcludedExerciseIds([area], candidates);
            Assert.True(excluded.Count < candidates.Count / 2, $"{area} excludes too much");
        }
    }
}

public sealed class PlanScheduleTests
{
    private static readonly DateOnly Start = new(2026, 11, 18); // a Wednesday

    [Fact]
    public void ACycleIsCutIntoBlocksOfAtMostFourWeeks_CoveringEveryWeekOnce()
    {
        var draft = TrainingMacrocycleDraftBuilder.Build(new(Start, 12, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, true, 4)).Draft!;

        var slots = PlanSchedule.Slots(draft);

        Assert.All(slots, slot => Assert.InRange(slot.Weeks, 1, PlanSchedule.MaxMesocycleWeeks));
        Assert.Equal(Enumerable.Range(1, 12), slots.SelectMany(s => Enumerable.Range(s.StartWeek, s.Weeks)));
        Assert.Equal(slots.Count, slots.Select(s => s.Sequence).Distinct().Count());
        Assert.All(slots.Where(s => s.IsDeload), slot => Assert.Equal(1, slot.Weeks));
        Assert.Contains(slots, s => s.IsDeload); // 12 weeks with a deload every 4 training weeks
    }

    [Fact]
    public void LongPhasesAreSplitAndKeepTheirPhaseNumber()
    {
        var draft = TrainingMacrocycleDraftBuilder.Build(new(Start, 10, TrainingGoal.GeneralFitness, TrainingExperience.Beginner, false, 4)).Draft!;

        var slots = PlanSchedule.Slots(draft);

        Assert.Equal([4, 4, 2], slots.Select(s => s.Weeks));
        Assert.All(slots, slot => Assert.Equal(1, slot.PhaseSequenceNumber));
    }

    [Theory]
    [InlineData(DayOfWeek.Wednesday, 1, "2026-11-18")]
    [InlineData(DayOfWeek.Friday, 1, "2026-11-20")]
    [InlineData(DayOfWeek.Monday, 1, "2026-11-23")] // before the start weekday: falls later in the same 7-day week
    [InlineData(DayOfWeek.Wednesday, 3, "2026-12-02")]
    public void DatesStayInsideTheirWeek(DayOfWeek day, int week, string expected)
    {
        var date = PlanSchedule.DateFor(Start, week, day);

        Assert.Equal(DateOnly.Parse(expected), date);
        Assert.InRange(date, PlanSchedule.WeekStart(Start, week), PlanSchedule.WeekStart(Start, week).AddDays(6));
    }

    [Theory]
    [InlineData("2026-11-10", PlanTimeline.NotStarted, 1)]
    [InlineData("2026-11-18", PlanTimeline.InProgress, 1)]
    [InlineData("2026-11-24", PlanTimeline.InProgress, 1)]
    [InlineData("2026-11-25", PlanTimeline.InProgress, 2)]
    [InlineData("2026-12-15", PlanTimeline.InProgress, 4)]
    [InlineData("2026-12-16", PlanTimeline.Finished, 4)]
    public void PositionFollowsTheCalendar(string today, PlanTimeline state, int week)
    {
        var position = PlanSchedule.Position(Start, 4, DateOnly.Parse(today));

        Assert.Equal(state == PlanTimeline.Finished ? new PlanPosition(state, 4) : new PlanPosition(state, week), position);
    }
}

public sealed class PrescriptionJsonTests
{
    [Fact]
    public void RoundTripsAGeneratedSession_AndTheAdjusterCanEditIt()
    {
        var block = MesocycleGenerator.Generate(PlanTestCatalog.Profile(), 1, new MesocycleSlot(1, 1, "accumulation", 1, 4), PlanTestCatalog.Candidates());
        var json = block.Sessions[0].PrescriptionJson;
        var exercise = PrescriptionJson.Read(json)[0];

        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySetLoad(json, exercise.ExerciseId, 62.5m, "test", out var withLoad, out _));
        Assert.Equal(62.5m, PrescriptionJson.Read(withLoad)[0].TargetLoadKg);

        Assert.True(TrainingAdaptationPrescriptionAdjuster.TryApplyDeload(withLoad, out var deloaded, out _));
        Assert.True(PrescriptionJson.IsAdaptationDeload(deloaded));
        var after = PrescriptionJson.Read(deloaded);
        Assert.All(after, e => Assert.Equal(TrainingProgressionRule.None, e.ProgressionRule)); // the adjuster writes it as a number
        Assert.True(after[0].Sets <= exercise.Sets);
        Assert.Equal(exercise.Sets, PrescriptionJson.OriginalSets(deloaded)[exercise.ExerciseId]);
    }

    [Fact]
    public void RemembersWhereASwappedExerciseCameFrom()
    {
        var block = MesocycleGenerator.Generate(PlanTestCatalog.Profile(), 1, new MesocycleSlot(1, 1, "accumulation", 1, 4), PlanTestCatalog.Candidates());
        var json = block.Sessions[0].PrescriptionJson;
        var current = PrescriptionJson.Read(json)[0];
        var replacement = PlanTestCatalog.Candidates().First(c => c.MovementPattern == TrainingMovementPattern.Accessory
            && !PrescriptionJson.Read(json).Any(e => e.ExerciseId == c.ExerciseId));

        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(json, current.ExerciseId, replacement, out var swapped, out _));

        Assert.Equal(current.ExerciseId, PrescriptionJson.SwappedFrom(swapped, replacement.ExerciseId));
        Assert.Null(PrescriptionJson.SwappedFrom(json, current.ExerciseId));
    }
}

public sealed class AdaptationPlannerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 16, 18, 0, 0, TimeSpan.Zero);

    private static SetRecord Set(decimal kg, int reps, decimal rir = 2, bool done = true, string? skipped = null, bool pain = false) =>
        new(kg, reps, rir, done, skipped, pain);

    private static ExerciseExposureRecord Exposure(int day, IReadOnlyList<SetRecord> sets, WorkoutOutcome outcome = WorkoutOutcome.Completed,
        string recovery = "Good", int planned = 3, bool eligible = true, string id = "bench-press", int? original = null) =>
        new(T0.AddDays(day), id, planned, 6, 10, 2m, TrainingProgressionRule.DoubleProgression, eligible, sets, outcome, recovery, original, Availability: StandardLoads.Everything);

    private static SessionRecord Session(int day, WorkoutOutcome outcome = WorkoutOutcome.Completed, string recovery = "Good",
        string reason = "None", bool pain = false, decimal? rpe = 7, decimal? completion = 1m) =>
        new(T0.AddDays(day), outcome, reason, recovery, pain, rpe, completion);
[Fact]    public void AnExerciseNothingWasNotedOfGetsNoAdvice()    {        var outcome = AdaptationPlanner.Evaluate(new AdaptationInput(            [Exposure(0, Sets(60, 10)), Exposure(0, [], id: "row")], [Session(0)], ["bench-press", "row"], [], T0.AddDays(1)));        Assert.Equal("bench-press", Assert.Single(outcome.Exercises).ExerciseId);    }

    private static AdaptationOutcome Run(IReadOnlyList<ExerciseExposureRecord> exposures, IReadOnlyList<SessionRecord> sessions,
        IReadOnlyList<TrainingAutoAdaptationRecord>? recent = null, string id = "bench-press") =>
        AdaptationPlanner.Evaluate(new AdaptationInput(exposures, sessions, [id], recent ?? [], T0.AddDays(exposures.Count)));

    private static IReadOnlyList<SetRecord> Sets(decimal kg, int reps, int count = 3, decimal rir = 2) =>
        Enumerable.Range(0, count).Select(_ => Set(kg, reps, rir)).ToArray();

    [Fact]
    public void RepsInsideTheRangeKeepTheLoadAndAskForOneMoreRep()
    {
        var outcome = Run([Exposure(0, Sets(60, 8))], [Session(0)]);

        var advice = Assert.Single(outcome.Exercises);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.AddRepetitions), advice.Action);
        Assert.Equal(60m, advice.NextLoadKg);
        Assert.Equal([9, 9, 9], advice.SuggestedRepetitions);
        Assert.Empty(outcome.Actions);
    }

    [Fact]
    public void TwoSessionsAtTheTopOfTheRangeRaiseTheLoadByOneStep_NeverMoreThanTheLimit()
    {
        var outcome = Run([Exposure(0, Sets(60, 10)), Exposure(3, Sets(60, 10))], [Session(0), Session(3)]);

        var advice = Assert.Single(outcome.Exercises);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), advice.Action);
        Assert.Equal(62.5m, advice.NextLoadKg);
        Assert.True(advice.NextLoadKg <= 60m * 1.05m + 0.01m);
    }

    [Fact]
    public void AGoodSessionIsNotEnoughToRaiseTheLoad()
    {
        var outcome = Run([Exposure(0, Sets(60, 8)), Exposure(3, Sets(60, 10))], [Session(0), Session(3)]);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.ConfirmTopOfRange), Assert.Single(outcome.Exercises).Action);
        Assert.Equal(60m, outcome.Exercises[0].NextLoadKg);
    }

    [Fact]
    public void RepeatedFailureAtTheSameLoadLowersIt()
    {
        var failed = new[] { Set(80, 4), Set(80, 4), Set(80, 4) };

        var outcome = Run([Exposure(0, failed), Exposure(3, failed)], [Session(0), Session(3)]);

        var advice = Assert.Single(outcome.Exercises);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.ReduceLoad), advice.Action);
        Assert.True(advice.NextLoadKg < 80m);
    }

    [Fact]
    public void PainIsNeverAutomated_ItPausesProgressionAndIsReported()
    {
        var sets = new[] { Set(60, 8), Set(60, 8, pain: true, skipped: "pain", done: false), Set(60, 8, done: false) };

        var outcome = Run([Exposure(0, sets, WorkoutOutcome.Partial)], [Session(0, WorkoutOutcome.Partial, pain: true)]);

        Assert.Empty(outcome.Actions);
        Assert.Equal(nameof(TrainingAdaptationAction.PauseAffectedExerciseAndReview), outcome.SessionAction);
        Assert.NotEmpty(outcome.Notes);
        Assert.Null(outcome.Exercises[0].NextLoadKg);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.HoldAndReview), outcome.Exercises[0].Action);
    }

    [Fact]
    public void RepeatedLowRecoveryRaisesTheReserve_ButNotTwiceWithinTheCooldown()
    {
        var exposures = new[] { Exposure(0, Sets(60, 8), recovery: "Insufficient"), Exposure(2, Sets(60, 8), recovery: "Insufficient") };
        var sessions = new[] { Session(0, recovery: "Insufficient"), Session(2, recovery: "Insufficient") };

        var first = Run(exposures, sessions);
        var second = Run(exposures, sessions, [new TrainingAutoAdaptationRecord(TrainingAutoAdaptationKind.RaiseReserve, T0.AddDays(1))]);

        Assert.Equal(TrainingAutoAdaptationKind.RaiseReserve, Assert.Single(first.Actions).Kind);
        Assert.DoesNotContain(second.Actions, a => a.Kind == TrainingAutoAdaptationKind.RaiseReserve);
        Assert.NotEmpty(second.Notes); // it says why nothing was applied
    }

    [Fact]
    public void ThreeStressedSessionsProposeADeload()
    {
        var stressed = new[] { Set(60, 8, done: true), Set(60, 6, done: false, skipped: "fatigue"), Set(60, 6, done: false, skipped: "fatigue") };
        var exposures = new[] { 0, 2, 4 }.Select(d => Exposure(d, stressed, WorkoutOutcome.Partial, "Insufficient")).ToArray();
        var sessions = new[] { 0, 2, 4 }.Select(d => Session(d, WorkoutOutcome.Partial, "Insufficient", "Fatigue", rpe: 10, completion: 0.4m)).ToArray();

        var outcome = Run(exposures, sessions);

        Assert.Contains(outcome.Actions, a => a.Kind == TrainingAutoAdaptationKind.Deload);
    }

    [Fact]
    public void RepeatedFatigueInOneExerciseRemovesOneSetThere()
    {
        // The same load gives fewer repetitions each time, with the reserve far below the target of 2.
        var exposures = new[] { (Day: 0, Reps: 10), (Day: 2, Reps: 9), (Day: 4, Reps: 8) }
            .Select(x => Exposure(x.Day, [Set(60, x.Reps, rir: 0), Set(60, x.Reps, rir: 0), Set(60, x.Reps, rir: 0)])).ToArray();

        var outcome = Run(exposures, [Session(0), Session(2), Session(4)]);

        var reduce = Assert.Single(outcome.Actions, a => a.Kind == TrainingAutoAdaptationKind.ReduceSets);
        Assert.Equal(["bench-press"], reduce.ExerciseIds);
    }

    [Fact]
    public void TheSameWorkWithALowReserveEveryTimeKeepsItsSets()
    {
        var steady = new[] { Set(60, 8, rir: 0), Set(60, 8, rir: 0), Set(60, 8, rir: 0) };
        var exposures = new[] { 0, 2, 4 }.Select(d => Exposure(d, steady)).ToArray();

        var outcome = Run(exposures, [Session(0), Session(2), Session(4)]);

        Assert.DoesNotContain(outcome.Actions, a => a.Kind == TrainingAutoAdaptationKind.ReduceSets);
    }

    [Fact]
    public void ASetAddedByTheBlockIsNotReadAsLostPerformance()
    {
        // The later sets give less on their own; the first ones match.
        var exposures = new[]
        {
            Exposure(0, [Set(60, 10, rir: 1), Set(60, 10, rir: 1)]),
            Exposure(2, [Set(60, 10, rir: 1), Set(60, 10, rir: 1), Set(60, 7, rir: 0)]),
            Exposure(4, [Set(60, 10, rir: 1), Set(60, 10, rir: 1), Set(60, 7, rir: 0)])
        };

        var outcome = Run(exposures, [Session(0), Session(2), Session(4)]);

        Assert.DoesNotContain(outcome.Actions, a => a.Kind == TrainingAutoAdaptationKind.ReduceSets);
    }

    // ---- P0: a pending pain report outranks every positive adaptation in its scope.

    private static IReadOnlyList<ExerciseExposureRecord> TopOfRangeTwice(string id = "bench-press") =>
        [Exposure(0, Sets(60, 10), id: id), Exposure(3, Sets(60, 10), id: id)];

    [Fact]
    public void WithoutPainTheSameHistoryStillRaisesTheLoad()
    {
        var outcome = Run(TopOfRangeTwice(), [Session(0), Session(3)]);

        Assert.False(outcome.PainReviewPending);
        Assert.Empty(outcome.PainExercises);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), Assert.Single(outcome.Exercises).Action);
    }

    [Fact]
    public void GeneralPainWithNoPainMarkedInAnySetStillBlocksIncreases()
    {
        // The session flag is the only pain signal: every set is clean and the performance is exactly what would progress.
        var outcome = Run(TopOfRangeTwice(), [Session(0), Session(3, pain: true)]);

        Assert.True(outcome.PainReviewPending);
        Assert.Equal(nameof(TrainingAdaptationAction.PauseAffectedExerciseAndReview), outcome.SessionAction);
        var advice = Assert.Single(outcome.Exercises);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.HoldAndReview), advice.Action);
        Assert.True(advice.NextLoadKg is null or <= 60m);
        Assert.Contains("dolor", advice.Explanation, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(outcome.Actions);
    }

    [Fact]
    public void GeneralPainBeatsExcellentPerformance()
    {
        var history = new[] { 0, 3, 6 }.Select(d => Exposure(d, Sets(60, 10, rir: 4))).ToArray();

        var outcome = Run(history, [Session(0), Session(3), Session(6, pain: true, rpe: 6)]);

        Assert.DoesNotContain(outcome.Exercises, a => a.Action is nameof(TrainingExerciseProgressionAction.IncreaseLoad)
            or nameof(TrainingExerciseProgressionAction.AddRepetitions) or nameof(TrainingExerciseProgressionAction.ConfirmTopOfRange));
        Assert.Empty(outcome.Actions);
    }

    [Fact]
    public void PainOnOneExerciseBlocksOnlyThatExercise()
    {
        var painful = new[] { Set(60, 10), Set(60, 10, pain: true), Set(60, 10) };
        ExerciseExposureRecord[] history =
        [
            Exposure(0, Sets(60, 10), id: "bench-press"), Exposure(3, painful, id: "bench-press"),
            Exposure(0, Sets(60, 10), id: "row"), Exposure(3, Sets(60, 10), id: "row")
        ];

        var outcome = AdaptationPlanner.Evaluate(new AdaptationInput(
            history, [Session(0), Session(3)], ["bench-press", "row"], [], T0.AddDays(4)));

        Assert.False(outcome.PainReviewPending);
        Assert.Equal(["bench-press"], outcome.PainExercises);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.HoldAndReview), outcome.Exercises.Single(a => a.ExerciseId == "bench-press").Action);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.IncreaseLoad), outcome.Exercises.Single(a => a.ExerciseId == "row").Action);
        Assert.True(outcome.BlocksIncreaseFor("bench-press"));
        Assert.False(outcome.BlocksIncreaseFor("row"));
    }

    [Fact]
    public void GeneralPainBlocksIncreasesForEveryExercise()
    {
        var outcome = Run(TopOfRangeTwice(), [Session(0), Session(3, pain: true)]);

        Assert.True(outcome.BlocksIncreaseFor("bench-press"));
        Assert.True(outcome.BlocksIncreaseFor("any-other-exercise"));
    }

    [Fact]
    public void APainfulSetIsNotANormalSatisfactoryExposure()
    {
        // Two sessions at the top of the range, but one set of the latest hurt: it must not count as a clean top-of-range exposure.
        var painfulSet = new[] { Set(60, 10), Set(60, 10, pain: true), Set(60, 10) };

        var outcome = Run([Exposure(0, Sets(60, 10)), Exposure(3, painfulSet)], [Session(0), Session(3)]);

        var advice = Assert.Single(outcome.Exercises);
        Assert.Equal(nameof(TrainingExerciseProgressionAction.HoldAndReview), advice.Action);
        Assert.NotEqual(62.5m, advice.NextLoadKg);
    }

    [Fact]
    public void PainBlocksTheRestorationOfAReducedSet()
    {
        var clean = Sets(60, 9, count: 2, rir: 3);
        var exposures = new[] { 0, 2, 4 }.Select(d => Exposure(d, clean, planned: 2, original: 3)).ToArray();

        var outcome = Run(exposures, [Session(0), Session(2), Session(4, pain: true)]);

        Assert.DoesNotContain(outcome.Actions, a => a.Kind == TrainingAutoAdaptationKind.RestoreSets);
        Assert.Contains(outcome.Notes, n => n.Contains("dolor", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PainOnAnotherExerciseDoesNotBlockTheRestorationOfThisOne()
    {
        var clean = Sets(60, 9, count: 2, rir: 3);
        var exposures = new List<ExerciseExposureRecord>(new[] { 0, 2, 4 }.Select(d => Exposure(d, clean, planned: 2, original: 3)))
        {
            Exposure(4, [Set(40, 10, pain: true)], id: "row")
        };

        var outcome = AdaptationPlanner.Evaluate(new AdaptationInput(
            exposures, [Session(0), Session(2), Session(4)], ["bench-press", "row"], [], T0.AddDays(6)));

        Assert.Contains(outcome.Actions, a => a.Kind == TrainingAutoAdaptationKind.RestoreSets && a.ExerciseIds.Contains("bench-press"));
    }

    [Fact]
    public void PainOnTheSameExerciseBlocksItsRestoration()
    {
        var clean = Sets(60, 9, count: 2, rir: 3);
        var painful = new[] { Set(60, 9, rir: 3, pain: true), Set(60, 9, rir: 3) };
        var exposures = new[] { Exposure(0, clean, planned: 2, original: 3), Exposure(2, clean, planned: 2, original: 3),
            Exposure(4, painful, planned: 2, original: 3) };

        var outcome = Run(exposures, [Session(0), Session(2), Session(4)]);

        Assert.DoesNotContain(outcome.Actions, a => a.Kind == TrainingAutoAdaptationKind.RestoreSets);
    }

    [Fact]
    public void AReductionIsGivenBackAfterThreeCleanSessionsAtTheReducedDose()
    {
        var clean = Sets(60, 9, count: 2, rir: 3);
        var exposures = new[] { 0, 2, 4 }.Select(d => Exposure(d, clean, planned: 2, original: 3)).ToArray();

        var outcome = Run(exposures, [Session(0), Session(2), Session(4)]);

        Assert.Contains(outcome.Actions, a => a.Kind == TrainingAutoAdaptationKind.RestoreSets);
    }

    [Fact]
    public void DeloadSessionsNeverTriggerLoadProgression()
    {
        var outcome = Run([Exposure(0, Sets(60, 10), eligible: false), Exposure(3, Sets(60, 10), eligible: false)], [Session(0), Session(3)]);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.HoldAndReview), Assert.Single(outcome.Exercises).Action);
    }

    /// <summary>
    /// Property: over random but plausible training histories the advice stays sane. A load never jumps by more than
    /// 10 % (these loads are heavy enough for the smallest step to stay under it), never goes up after a failed or painful
    /// session, and is never zero or negative.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void LoadAdviceOverRandomHistoriesIsMonotonicallyReasonable(int seed)
    {
        var random = new Random(seed);
        var history = new List<ExerciseExposureRecord>();
        var sessions = new List<SessionRecord>();
        var load = 40m + random.Next(0, 4) * 10m;
        var advised = 0;

        for (var day = 0; day < 30; day += 2)
        {
            var failed = random.NextDouble() < 0.25;
            var pain = random.NextDouble() < 0.1;
            var reps = failed ? random.Next(2, 6) : random.Next(6, 11);
            var sets = new[] { Set(load, reps, failed ? 0 : 2, pain: pain), Set(load, reps, failed ? 0 : 2), Set(load, reps, failed ? 0 : 2) };
            history.Add(Exposure(day, sets, failed ? WorkoutOutcome.Partial : WorkoutOutcome.Completed));
            sessions.Add(Session(day, failed ? WorkoutOutcome.Partial : WorkoutOutcome.Completed, pain: pain));

            var advice = AdaptationPlanner.Evaluate(new AdaptationInput(history, sessions, ["bench-press"], [], T0.AddDays(day)))
                .Exercises.Single();

            if (advice.NextLoadKg is { } next)
            {
                Assert.True(next > 0m);
                Assert.True(next <= load * 1.10m + 0.01m, $"jump from {load} to {next}");
                if (failed || pain) Assert.True(next <= load, $"load went up after a failed or painful session ({load} -> {next})");
                load = next;
            }
            if (advice.NextLoadKg is not null) advised++;
        }
        Assert.True(advised >= 10, "most sessions give a reference load");
    }
}

public sealed class DeloadPlacementTests
{
    private static readonly DateOnly Start = new(2026, 11, 16);

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void ShortPlansHaveNoDeload(int weeks) => Assert.Empty(DeloadPlacement.Weeks(weeks));

    [Theory]
    [InlineData(7, new[] { 4 })]
    [InlineData(8, new[] { 5 })]
    [InlineData(9, new[] { 5 })]
    [InlineData(10, new[] { 4, 8 })]
    [InlineData(12, new[] { 5, 9 })]
    [InlineData(16, new[] { 5, 9, 13 })]
    public void DeloadsAreSpreadSoTheTrainingRunsAreFull(int weeks, int[] expected) =>
        Assert.Equal(expected, DeloadPlacement.Weeks(weeks));

    [Fact]
    public void EveryLengthKeepsTrainingRunsOfAtMostFourAndAtLeastTwoWeeksAndNeverEndsOnADeload()
    {
        for (var weeks = 7; weeks <= 52; weeks++)
        {
            var deloads = DeloadPlacement.Weeks(weeks);
            Assert.DoesNotContain(weeks, deloads);
            var edges = new[] { 0 }.Concat(deloads).Concat([weeks + 1]).ToArray();
            for (var i = 0; i + 1 < edges.Length; i++)
                Assert.InRange(edges[i + 1] - edges[i] - 1, 2, DeloadPlacement.LongestTrainingRun);
        }
    }

    [Fact]
    public void AutomaticMacrocycleOfTwelveWeeksPlacesDeloadsInWeekFiveAndNine()
    {
        var profile = Profile(12, includeDeload: true, interval: PlanProfileParser.AutomaticDeload);

        var draft = MacrocyclePlanner.Build(profile).Draft!;
        var slots = PlanSchedule.Slots(draft);

        Assert.Equal([5, 9], slots.Where(s => s.IsDeload).Select(s => s.StartWeek));
        Assert.Equal(Enumerable.Range(1, 12), slots.SelectMany(s => Enumerable.Range(s.StartWeek, s.Weeks)));
        Assert.Equal([4, 1, 3, 1, 3], slots.Select(s => s.Weeks));
        Assert.Equal(Start, draft.Phases[0].StartDate);
        Assert.Equal(Start.AddDays(12 * 7 - 1), draft.Phases[^1].EndDate);
    }

    [Fact]
    public void AnExplicitIntervalIsLeftToTheEngine()
    {
        var draft = MacrocyclePlanner.Build(Profile(12, true, 4)).Draft!;

        Assert.Equal([5, 10], PlanSchedule.Slots(draft).Where(s => s.IsDeload).Select(s => s.StartWeek));
    }

    [Fact]
    public void WithoutDeloadsThereAreNoDeloadPhases()
    {
        var draft = MacrocyclePlanner.Build(Profile(12, false, PlanProfileParser.AutomaticDeload)).Draft!;

        Assert.DoesNotContain(draft.Phases, p => p.PhaseType == "deload");
    }

    private static PlanProfile Profile(int weeks, bool includeDeload, int interval) => new(
        TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, Start, weeks, [DayOfWeek.Monday, DayOfWeek.Thursday], 60, [], [], [],
        TrainingProgramSplit.Automatic, includeDeload, interval);
}
