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
