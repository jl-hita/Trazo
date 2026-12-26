using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

public sealed class EngineFactsStoreTests
{
    private static ExplanationFact Fact(string code, params (string, string)[] v) => new(code, v.ToDictionary(x => x.Item1, x => x.Item2));

    private static EngineSelectionFacts Sample(bool truncated = false) => new(
        null, [Fact("NEED.GAP", ("kind", "Slot"), ("muscle", "Chest"))], [Fact("DECISION.CONSIDERED", ("count", "4")), Fact("ALTERNATIVE.LOST", ("exerciseId", "a"), ("decidedByKey", ""))], null, null, truncated);

    [Fact]
    public void FactsRoundTripExactlyAndAnAbsentAspectStaysAbsent()
    {
        var read = EngineFactsStore.Read(EngineFactsStore.Serialize(Sample(true)));
        Assert.Equal(EngineFactsReadState.Valid, read.State);
        Assert.True(read.Facts!.Truncated);
        Assert.Null(read.Facts.IntrinsicPriority); Assert.Null(read.Facts.Constraints); Assert.Null(read.Facts.Continuity);
        Assert.Equal("NEED.GAP", read.Facts.ProgrammaticNeed!.Single().Code);
        Assert.Equal("Chest", read.Facts.ProgrammaticNeed!.Single().Values["muscle"]);
        Assert.Equal(2, read.Facts.ChoiceAgainstOthers!.Count);
        Assert.Equal(EngineFactsStore.Serialize(Sample()), EngineFactsStore.Serialize(EngineFactsStore.Read(EngineFactsStore.Serialize(Sample())).Facts!));   // stable
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"schema\":\"engine-facts/2\",\"truncated\":false}")]
    [InlineData("{\"schema\":\"engine-facts/1\"}")]
    [InlineData("{\"schema\":\"engine-facts/1\",\"truncated\":false,\"surprise\":1}")]
    [InlineData("{\"schema\":\"engine-facts/1\",\"truncated\":false,\"programmaticNeed\":{}}")]
    [InlineData("{\"schema\":\"engine-facts/1\",\"truncated\":false,\"programmaticNeed\":[{\"code\":\"X\"}]}")]
    [InlineData("{\"schema\":\"engine-facts/1\",\"truncated\":false,\"programmaticNeed\":[{\"code\":\"X\",\"values\":{\"a\":1}}]}")]
    public void AnythingTheReaderDoesNotUnderstandIsUnreadableAndNeverGuessed(string json)
    {
        var read = EngineFactsStore.Read(json);
        Assert.Equal(EngineFactsReadState.Unreadable, read.State);
        Assert.Null(read.Facts);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NothingStoredIsAbsent(string? json) => Assert.Equal(EngineFactsReadState.Absent, EngineFactsStore.Read(json).State);

    [Fact]
    public void ARecordWithNoAspectIsNotWorthStoringAsAnExplanation()
    {
        Assert.False(EngineFactsStore.HasAnyAspect(new(null, null, null, null, null, false)));
        Assert.False(EngineFactsStore.HasAnyAspect(new(null, [], null, null, null, false)));
        Assert.True(EngineFactsStore.HasAnyAspect(Sample()));
    }

    private static (MesocycleGeneration Generation, List<PlannedSession> Saved) Block(bool record)
    {
        var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, [], split: TrainingProgramSplit.UpperLower);
        var generation = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), PlanTestCatalog.Candidates(), recorder: record ? new DecisionRecorder() : null);
        Assert.True(generation.Succeeded);
        var saved = generation.Sessions.Select((s, i) => new PlannedSession
        {
            Id = Guid.NewGuid(), PlanId = Guid.Empty, MesocycleId = Guid.Empty, WeekNumber = s.WeekNumber, Title = s.Title, PrescriptionJson = s.PrescriptionJson, SequenceIndex = i + 1
        }).ToList();
        return (generation, saved);
    }

    [Fact]
    public void RowsAreOnlyBuiltForExercisesTheRecorderSawPlacedAndStoredInTheSession()
    {
        var (generation, saved) = Block(record: true);
        var rows = TrainingPlanService.EngineFactsFor(Guid.NewGuid(), generation, saved, "block", null, DateTimeOffset.UnixEpoch);
        Assert.NotEmpty(rows);
        Assert.Single(rows.Select(r => r.GenerationId).Distinct());
        Assert.All(rows, r => Assert.Contains(PrescriptionJson.Read(saved.Single(s => s.Id == r.SessionId).PrescriptionJson), e => e.ExerciseId == r.ExerciseId));
        Assert.Equal(rows.Count, rows.Select(r => (r.SessionId, r.ExerciseId)).Distinct().Count());
        Assert.All(rows, r => Assert.Equal(EngineFactsReadState.Valid, EngineFactsStore.Read(r.FactsJson).State));
        // The reason of a position repeats in every week that holds the same exercise there (the generator repeats the first week).
        var byPlace = rows.GroupBy(r => (saved.Single(s => s.Id == r.SessionId).WeekNumber, r.ExerciseId)).Count();
        Assert.True(byPlace <= rows.Count);
    }

    [Fact]
    public void WithoutARecorderNothingIsBuilt()
    {
        var (generation, saved) = Block(record: false);
        Assert.Empty(TrainingPlanService.EngineFactsFor(Guid.NewGuid(), generation, saved, "block", null, DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void ADifferentNumberOfSessionsOrADifferentSessionMeansNothingIsClaimedForIt()
    {
        var (generation, saved) = Block(record: true);
        Assert.Empty(TrainingPlanService.EngineFactsFor(Guid.NewGuid(), generation, saved.Take(saved.Count - 1).ToList(), "block", null, DateTimeOffset.UnixEpoch));
        var renamed = saved.Select(s => s).ToList();
        renamed[0].Title = "Something else";
        var rows = TrainingPlanService.EngineFactsFor(Guid.NewGuid(), generation, renamed, "block", null, DateTimeOffset.UnixEpoch);
        Assert.DoesNotContain(rows, r => r.SessionId == renamed[0].Id);
        Assert.NotEmpty(rows);
    }

    [Fact]
    public void TwoSessionsOfAWeekWithTheSameTitleCannotBeToldApartSoNeitherIsClaimed()
    {
        var (generation, saved) = Block(record: true);
        var week = generation.Sessions.GroupBy(s => s.WeekNumber).First(g => g.Count() >= 2).Key;
        var twins = generation.Sessions.Where(s => s.WeekNumber == week).Take(2).ToList();
        var same = twins[0].Title;
        var sessions = generation.Sessions.Select(s => ReferenceEquals(s, twins[1]) ? s with { Title = same } : s).ToArray();
        var saved2 = saved.Select(s => s).ToList();
        foreach (var s in saved2.Where(s => s.WeekNumber == week && s.Title == twins[1].Title)) s.Title = same;
        var rows = TrainingPlanService.EngineFactsFor(Guid.NewGuid(), generation with { Sessions = sessions }, saved2, "block", null, DateTimeOffset.UnixEpoch);
        var claimed = saved2.Where(s => s.WeekNumber == week && s.Title == same).Select(s => s.Id).ToHashSet();
        Assert.DoesNotContain(rows, r => claimed.Contains(r.SessionId));
    }

    [Fact]
    public void AnExerciseThatIsNotTheOneTheGeneratorPlacedGetsNoRow()
    {
        var (generation, saved) = Block(record: true);
        var rows = TrainingPlanService.EngineFactsFor(Guid.NewGuid(), generation, saved, "block", null, DateTimeOffset.UnixEpoch);
        var victim = rows.First();
        var session = saved.Single(s => s.Id == victim.SessionId);
        session.PrescriptionJson = System.Text.RegularExpressions.Regex.Replace(session.PrescriptionJson, "\"" + System.Text.RegularExpressions.Regex.Escape(victim.ExerciseId) + "\"", "\"not-the-one\"", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var again = TrainingPlanService.EngineFactsFor(Guid.NewGuid(), generation, saved, "block", null, DateTimeOffset.UnixEpoch);
        Assert.DoesNotContain(again, r => r.SessionId == victim.SessionId && r.ExerciseId == victim.ExerciseId);
        Assert.DoesNotContain(again, r => r.ExerciseId == "not-the-one");
    }
}
