using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>The rules of what somebody answers when asked for the next weight they have (decision D-P14).</summary>
public sealed class LoadAnswersTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 8, 0, 0, TimeSpan.Zero);

    private static LoadAnswerRequest Said(decimal? next, decimal from = 60m, string direction = "heavier", string? exercise = "bench-press") =>
        new(exercise, from, direction, next);

    [Theory]
    [InlineData("heavier", 62.5)]
    [InlineData("heavier", 90)] // the furthest taken: half as much again
    [InlineData("lighter", 57.5)]
    [InlineData("lighter", 40)]
    public void AnAnswerThatGoesTheWayAskedIsKept(string direction, double next)
    {
        var answer = Assert.Single(LoadAnswers.Parse([Said((decimal)next, direction: direction)]));

        Assert.Equal((60m, direction == "heavier", (decimal?)(decimal)next), (answer.FromKg, answer.Heavier, answer.NextKg));
    }

    [Theory]
    [InlineData("heavier", 57.5)] // lighter than asked from
    [InlineData("heavier", 60)] // the same weight
    [InlineData("heavier", 132)] // 60 kg written in pounds
    [InlineData("heavier", 62.555)]
    [InlineData("lighter", 62.5)]
    [InlineData("lighter", 60)]
    [InlineData("lighter", 27)] // kilos of a pound value, or a typing mistake
    [InlineData("lighter", 0)]
    [InlineData("sideways", 62.5)]
    public void AnAnswerThatDoesNotIsLeftOut(string direction, double next) =>
        Assert.Empty(LoadAnswers.Parse([Said((decimal)next, direction: direction)]));

    [Fact]
    public void NotKnowingIsAnAnswerToo_AndWhatIsMissingIsNone()
    {
        Assert.Null(Assert.Single(LoadAnswers.Parse([Said(null)])).NextKg);
        Assert.Empty(LoadAnswers.Parse(null));
        Assert.Empty(LoadAnswers.Parse([null, Said(62.5m, exercise: null), new LoadAnswerRequest("bench-press", null, "heavier", 62.5m)]));
    }

    [Fact]
    public void SmallWeightsMayJumpFar() =>
        Assert.Single(LoadAnswers.Parse([Said(10m, from: 5m)]));

    [Fact]
    public void TheQuestionSaysWhatCanBeUsedAtOnceAndWhatIsAnAnswer()
    {
        Assert.Equal(new LoadQuestionView(60m, "heavier", 63m, 90m), LoadAnswers.Question(60m, heavier: true));
        Assert.Equal(new LoadQuestionView(60m, "lighter", null, 40m), LoadAnswers.Question(60m, heavier: false));
        Assert.Equal(new LoadQuestionView(8m, "heavier", 8.4m, 18m), LoadAnswers.Question(8m, heavier: true));
        Assert.Equal(new LoadQuestionView(8m, "lighter", null, 0m), LoadAnswers.Question(8m, heavier: false));
    }

    [Fact]
    public void TheyAreKeptAsTheyWereSaid()
    {
        var answers = LoadAnswers.Parse([Said(62.5m), Said(null, direction: "lighter")]);

        Assert.Equal(answers, LoadAnswers.Read(LoadAnswers.Serialize(answers)));
        Assert.Null(LoadAnswers.Serialize([]));
        Assert.Empty(LoadAnswers.Read(null));
        Assert.Empty(LoadAnswers.Read("not json"));
    }

    private static DatedLoadAnswer Given(int daysAgo, decimal? next, decimal from = 60m, bool heavier = true, string exercise = "bench-press") =>
        new(new LoadAnswer(exercise, from, heavier, next), Now.AddDays(-daysAgo), Now.AddDays(-daysAgo));

    private static WorkedLoad Did(int daysAgo, decimal kg, string exercise = "bench-press") => new(exercise, Now.AddDays(-daysAgo), kg);

    [Fact]
    public void AnAnswerCountsWhileTheWorkStaysBetweenItsTwoWeights()
    {
        var current = LoadAnswers.Current([Given(20, 62.5m)], [Did(20, 60m), Did(10, 62.5m), Did(3, 60m)], Now);

        Assert.Single(current);
    }

    [Theory]
    [InlineData(65)]
    [InlineData(50)]
    [InlineData(132)]
    public void AnotherWeightSinceMakesItAnotherSituation(int kg) =>
        Assert.Empty(LoadAnswers.Current([Given(20, 62.5m)], [Did(20, 60m), Did(10, kg), Did(3, 60m)], Now));

    private const string Volume = "6-10";
    private const string Heavy = "3-5";

    private static IReadOnlyList<DatedLoadAnswer> CurrentOf(decimal? next, decimal kg, string? did, bool heavier = true) =>
        LoadAnswers.Current(
            [Given(20, next, heavier: heavier) with { Context = Volume }],
            [Did(20, 60m) with { Context = Volume }, Did(10, kg) with { Context = did }], Now);

    /// <summary>The heavy day of an exercise that comes twice a week says nothing about the other one (INC-090).</summary>
    [Theory]
    [InlineData(62.5, 80, Heavy, true)]
    [InlineData(62.5, 40, LoadAnswers.Deload, true)]
    [InlineData(null, 80, Heavy, true)] // "I do not know" is not asked again because of another day
    [InlineData(57.5, 80, Heavy, false)]
    public void AnotherRangeOrADeloadKeepsTheAnswer(double? next, int kg, string did, bool heavier) =>
        Assert.Single(CurrentOf((decimal?)next, kg, did, heavier));

    [Theory]
    [InlineData(65, 62.5, Heavy, true)]
    [InlineData(65, 62.5, LoadAnswers.Deload, true)]
    [InlineData(55, 57.5, Heavy, false)]
    public void AWeightBetweenTheTwoWasNotTheNextOne_WhereverItWasLifted(double next, double kg, string did, bool heavier) =>
        Assert.Empty(CurrentOf((decimal)next, (decimal)kg, did, heavier));

    [Theory]
    [InlineData(Volume)]
    [InlineData(null)] // what was asked for is not known: taken as the same work
    public void AnotherWeightInTheSameWorkStillEndsIt(string? did) => Assert.Empty(CurrentOf(62.5m, 80m, did));

    [Fact]
    public void WhatWasDoneBeforeItOrOnAnotherExerciseSaysNothing() =>
        Assert.Single(LoadAnswers.Current([Given(20, 62.5m)], [Did(30, 80m), Did(3, 80m, "squat")], Now));

    [Fact]
    public void ItExpiresWithALongBreak()
    {
        Assert.Single(LoadAnswers.Current([Given(StaleHistory.Days, 62.5m)], [], Now));
        Assert.Empty(LoadAnswers.Current([Given(StaleHistory.Days + 1, 62.5m)], [], Now));
    }

    [Fact]
    public void TheLatestOfEachExerciseWeightAndDirectionWins()
    {
        var current = LoadAnswers.Current(
            [Given(9, 62.5m), Given(2, 61m), Given(9, 57.5m, heavier: false), Given(9, 62m, exercise: "squat"), Given(9, 72.5m, from: 70m)], [], Now);

        Assert.Equal(new decimal?[] { 57.5m, 61m, 62m, 72.5m }, current.Select(a => a.Answer.NextKg).Order());
    }

    [Fact]
    public void AnswersSayOnlyWhatWasAsked()
    {
        var loads = LoadAvailability.Answered([new NextLoadAnswer(60m, true, 62.5m), new NextLoadAnswer(80m, false, 75m),
            new NextLoadAnswer(40m, true, 30m)]); // does not go up: left out

        Assert.Equal(62.5m, loads.NextAbove(60m));
        Assert.Null(loads.NextBelow(60m));
        Assert.Null(loads.NextBelow(62.5m)); // never read the other way round
        Assert.Null(loads.NextAbove(62.5m)); // nor carried on to another load
        Assert.Equal(75m, loads.NextBelow(80m));
        Assert.False(loads.Covers(40m));
        Assert.Null(loads.AtOrBelow(100m));
        Assert.Null(loads.Smallest);
    }

    private static ExerciseExposureRecord Session(int day, decimal kg, LoadAvailability loads, int reps, TrainingLoadMode mode) => new(
        Now.AddDays(day - 30), "lift", 3, 8, 12, 2m, TrainingProgressionRule.DoubleProgression, true,
        Enumerable.Range(0, 3).Select(_ => new SetRecord(kg, reps, 2m, true, null, false)).ToArray(), WorkoutOutcome.Completed, "Good",
        LoadMode: mode, Availability: loads);

    private static ExerciseAdvice Advise(decimal kg, NextLoadAnswer answer, int reps = 12, TrainingLoadMode mode = TrainingLoadMode.External)
    {
        var loads = LoadAvailability.Answered([answer]);
        return AdaptationPlanner.Advise(
            [Session(0, kg, loads, reps, mode), Session(3, kg, loads, reps, mode)], holdActive: false, painPending: false);
    }

    [Fact]
    public void TheProgressionUsesTheAnsweredWeightOnlyWhenItsOwnRuleAsksForIt()
    {
        var earned = Advise(60m, new NextLoadAnswer(60m, true, 62.5m));
        Assert.Equal((62.5m, (string?)null), (earned.NextLoadKg, earned.LoadGuidance));

        var notEarned = Advise(60m, new NextLoadAnswer(60m, true, 62.5m), reps: 9);
        Assert.Equal(60m, notEarned.NextLoadKg);

        var tooBig = Advise(60m, new NextLoadAnswer(60m, true, 70m));
        Assert.Equal(nameof(TrainingExerciseProgressionAction.AddRepetitions), tooBig.Action);
        Assert.Equal(60m, tooBig.NextLoadKg);

        var lower = Advise(60m, new NextLoadAnswer(60m, false, 55m), reps: 6);
        Assert.Equal((55m, (string?)null), (lower.NextLoadKg, lower.LoadGuidance));

        var lessHelp = Advise(30m, new NextLoadAnswer(30m, false, 25m), mode: TrainingLoadMode.Assisted);
        Assert.Equal((25m, (string?)null), (lessHelp.NextLoadKg, lessHelp.LoadGuidance));

        var elsewhere = Advise(60m, new NextLoadAnswer(50m, true, 52.5m));
        Assert.Equal(TrainingLoadGuidance.NextAvailable, elsewhere.LoadGuidance);
    }

    /// <summary>
    /// The one exception to "a jump above 5 % is earned with repetitions" (INC-092): when a single session shows the load is far
    /// below the person's (top of the range with two or more repetitions to spare beyond the target), an answered weight up to 10 %
    /// above is proposed at once. Never a weight other than the answered one.
    /// </summary>
    [Theory]
    [InlineData(65, 4, 65)] // 8.3 %: within the calibration ceiling
    [InlineData(70, 4, 60)] // 16.7 %: past it, however easy
    [InlineData(65, 2, 65)] // 8.3 % without the margin: two sessions, as the repetitions at the top already support it
    [InlineData(70, 2, 60)] // 16.7 % without the margin: more repetitions first
    public void AVeryEasySessionMayUseAnAnsweredWeightUpToTenPercent(int next, int rir, int expected)
    {
        var loads = LoadAvailability.Answered([new NextLoadAnswer(60m, true, next)]);
        var session = Session(0, 60m, loads, 12, TrainingLoadMode.External);
        var easy = session with { Sets = session.Sets.Select(s => s with { Rir = rir }).ToArray() };
        var history = rir >= 4 ? [easy] : new[] { easy, easy with { At = easy.At.AddDays(3) } };

        var advice = AdaptationPlanner.Advise(history, holdActive: false, painPending: false);

        Assert.Equal(expected, advice.NextLoadKg);
    }

    /// <summary>With assistance the number is the help: only the answered level is ever named, and only going down (INC-091).</summary>
    [Fact]
    public void WithAssistanceOnlyTheAnsweredLevelIsNamed()
    {
        var withoutAnswer = Advise(30m, new NextLoadAnswer(40m, false, 35m), mode: TrainingLoadMode.Assisted);
        Assert.Equal((TrainingLoadGuidance.NextAvailable, (decimal?)30m), (withoutAnswer.LoadGuidance, withoutAnswer.NextLoadKg));

        // However far the answered level is: there is no ceiling on the step (INC-091, open).
        var answered = Advise(30m, new NextLoadAnswer(30m, false, 20m), mode: TrainingLoadMode.Assisted);
        Assert.Equal((20m, (string?)null), (answered.NextLoadKg, answered.LoadGuidance));
    }

    /// <summary>
    /// Knowing only the next heavier weight says nothing about the lighter one: a load that was too heavy gets the direction, and
    /// neither the number nor the text names a weight worked out from the other step.
    /// </summary>
    [Theory]
    [InlineData(62.5, TrainingLoadMode.External)]
    [InlineData(70, TrainingLoadMode.External)]
    [InlineData(70, TrainingLoadMode.BodyweightLoadable)]
    public void AHeavierAnswerNeverNamesALighterWeight(double next, TrainingLoadMode mode)
    {
        var advice = Advise(60m, new NextLoadAnswer(60m, true, (decimal)next), reps: 6, mode);

        Assert.Equal(nameof(TrainingExerciseProgressionAction.ReduceLoad), advice.Action);
        Assert.Equal(TrainingLoadGuidance.LowerAvailable, advice.LoadGuidance);
        Assert.Null(advice.NextLoadKg);
        Assert.Contains("el peso disponible inmediatamente inferior", advice.Explanation);
        Assert.DoesNotContain("reduce a unos", advice.Explanation);
    }
}
