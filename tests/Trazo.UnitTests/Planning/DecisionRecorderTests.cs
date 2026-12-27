using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>F13.2: the recorder reads the real selection trace of the real generator, changes nothing, and says "not recorded" for what the trace does not carry.</summary>
public sealed class DecisionRecorderTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = RealCatalog.Candidates();
    private static readonly DayOfWeek[] Week = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday, DayOfWeek.Saturday];
    private static readonly string[] Full = ["barbell", "squat-rack", "bench", "dumbbell", "cable", "pull-up-bar", "leg-press-machine"];
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    private static TrainingProgramGenerationRequest Request(int seed = 3) =>
        new(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4, Week.Take(3).ToArray(), 60, Full, [], SelectionSeed: seed);

    private static (TrainingProgramGenerationResult Result, DecisionRecorder Recorder) Record(int seed = 3)
    {
        var recorder = new DecisionRecorder();
        return (TrainingProgramGenerator.Generate(Request(seed), Catalog, recorder), recorder);
    }

    [Fact]
    public void RecordingDoesNotChangeThePlan()
    {
        var (recorded, _) = Record();
        var plain = TrainingProgramGenerator.Generate(Request(), Catalog);
        Assert.Equal(JsonSerializer.Serialize(new { plain.Prescription, plain.Errors }, Json), JsonSerializer.Serialize(new { recorded.Prescription, recorded.Errors }, Json));
    }

    [Fact]
    public void EveryExerciseThePlanPlacedThroughAGapHasFactsFromTheTraceAndNoneIsMadeUp()
    {
        var (result, recorder) = Record();
        Assert.True(result.Succeeded);
        var placed = recorder.Placed();
        Assert.NotEmpty(placed);
        var planText = JsonSerializer.Serialize(result.Prescription, Json);
        foreach (var (id, session) in placed)
        {
            Assert.Contains($"\"{id}\"", planText);                                            // what the recorder says was placed is in the returned plan
            var facts = recorder.FactsFor(id, session);
            Assert.NotNull(facts);
            Assert.NotNull(facts!.ProgrammaticNeed); Assert.Contains(facts.ProgrammaticNeed!, f => f.Code == "NEED.GAP");
            Assert.NotNull(facts.ChoiceAgainstOthers); Assert.Contains(facts.ChoiceAgainstOthers!, f => f.Code == "DECISION.CONSIDERED");
        }
    }

    [Fact]
    public void AnExerciseTheReturnedPlanDidNotPlaceHasNoFacts()
    {
        var (_, recorder) = Record();
        Assert.Null(recorder.FactsFor("no-such-exercise"));
        var placed = recorder.Placed().First();
        Assert.Null(recorder.FactsFor(placed.ExerciseId, 999));
    }

    [Fact]
    public void ThePoolPositionIsReportedAsAPositionNeverAsThePriorityValue()
    {
        var (_, recorder) = Record();
        var facts = recorder.Placed().Select(p => recorder.FactsFor(p.ExerciseId, p.Session)!).Where(f => f.IntrinsicPriority is not null).ToList();
        Assert.NotEmpty(facts);
        foreach (var fact in facts.SelectMany(f => f.IntrinsicPriority!))
        {
            Assert.Equal("PRIORITY.POOL_POSITION", fact.Code);
            Assert.DoesNotContain("score", fact.Values.Keys, StringComparer.OrdinalIgnoreCase);
            Assert.True(int.Parse(fact.Values["position"]) >= 1);
        }
    }

    [Fact]
    public void TheFactsAreReproducibleAndAFullRunIsNotTruncated()
    {
        var (_, a) = Record(); var (_, b) = Record();
        Assert.False(a.Truncated);
        Assert.Equal(JsonSerializer.Serialize(a.Placed().Select(p => a.FactsFor(p.ExerciseId, p.Session))), JsonSerializer.Serialize(b.Placed().Select(p => b.FactsFor(p.ExerciseId, p.Session))));
    }

    [Fact]
    public void ARecorderThatSawNothingIsTruncatedAndPlacedNothing()
    {
        var empty = new DecisionRecorder();
        Assert.True(empty.Truncated); Assert.Empty(empty.Placed()); Assert.Null(empty.FactsFor("x"));
    }

    [Fact]
    public void TheRecordedFactsFeedTheExplanationAndAUserSwapRemovesThemFromTheReplacement()
    {
        var (_, recorder) = Record();
        var (id, session) = recorder.Placed().First();
        var facts = recorder.FactsFor(id, session);
        var sessionId = Guid.NewGuid();
        var engineSlot = DecisionHistory.Of(sessionId, id, null, []);
        var shown = DecisionExplanations.ForSlot(engineSlot, null, facts, null);
        Assert.Equal(ExplanationBasis.Demonstrated, shown.Sections.Single(s => s.Aspect == ExplanationAspects.ProgrammaticNeed).Basis);
        Assert.Equal(ExplanationBasis.NotRecorded, shown.Sections.Single(s => s.Aspect == ExplanationAspects.VolumeChange).Basis);

        var other = Catalog.First(c => c.ExerciseId != id && c.PrimaryMuscleGroups.SequenceEqual(Catalog.Single(x => x.ExerciseId == id).PrimaryMuscleGroups)).ExerciseId;
        var swap = DecisionAuthorship.ForUserSwap(id, other, "session", DateTimeOffset.UnixEpoch, Guid.NewGuid(), 1, [DecisionHistory.Resolve(sessionId, id, null, [])], null);
        var row = new StoredDecision(Guid.NewGuid(), DateTimeOffset.UnixEpoch, DecisionAuthorship.Attach(PrescriptionChangeTrace.Serialize([]), swap));
        var swapped = DecisionExplanations.ForSlot(DecisionHistory.Of(sessionId, other, id, [row]), swap, facts, null);
        Assert.False(swapped.EngineReasonApplies);
        Assert.All(ExplanationAspects.EngineReasons, a => Assert.Equal(ExplanationBasis.NotApplicable, swapped.Sections.Single(s => s.Aspect == a).Basis));
    }
}
