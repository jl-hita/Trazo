using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.UnitTests.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F5.2, delivery 1: FIDELITY of the F5.1 observation events. <see cref="SelectionObservationTests"/> proves that observing does not change the
/// plan (non-interference); it cannot tell whether the CONTENT of an event is what the generator really saw. These tests do.
///
/// None of them asks the generator's own functions (<c>Score</c>, <c>PoolDiscard</c>, the priority window) what to expect. Every expected value is
/// either a literal written here from a hand-built catalog of squat exercises, or the consequence of changing ONE input and watching the plan
/// (the plan comes from the generator, not from the event). The four contents covered are the ones a mutation audit found nothing checked:
/// the score of a pool entry (M4), the discard reason (M7), and the list of candidates a slot chose among (M8: reduced to the chosen one;
/// M9: window wider than the generator's).
/// </summary>
public sealed class SelectionObservationFidelityTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();
    private static readonly DayOfWeek[] Days = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday];
    private static readonly string[] Material = ["barbell", "squat-rack", "bench", "dumbbell", "cable", "pull-up-bar", "leg-press-machine"];
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() }, WriteIndented = false };

    /// <summary>A real squat that needs only a machine: the template the hand-built squats copy, so they behave like real ones in every other respect.</summary>
    private static readonly TrainingExerciseCandidate Template = Real.First(c =>
        c.MovementPattern == TrainingMovementPattern.Squat && c.IsReviewed && c.MinimumExperience == TrainingExperience.Beginner &&
        c.SuitableGoals.Contains(TrainingGoal.Hypertrophy) && c.RequiredEquipment.SequenceEqual(["leg-press-machine"]));

    private sealed class Recorder : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent selectionEvent) => Events.Add(selectionEvent);
    }

    /// <summary>A hand-built squat. With a machine as its only implement, hypertrophy and an intermediate level its score is its priority and nothing else.</summary>
    private static TrainingExerciseCandidate Squat(string id, int priority, params string[] equipment) =>
        Template with { ExerciseId = id, Name = id, SelectionPriority = priority, RequiredEquipment = equipment.Length == 0 ? ["leg-press-machine"] : equipment };

    /// <summary>The real catalog without any squat, plus the given hand-built ones: the squat pool is then exactly what the test wrote.</summary>
    private static IReadOnlyCollection<TrainingExerciseCandidate> CatalogWith(params TrainingExerciseCandidate[] squats) =>
        Real.Where(c => c.MovementPattern != TrainingMovementPattern.Squat).Concat(squats).ToArray();

    private static TrainingProgramGenerationRequest Request(string[]? excluded = null, string[]? material = null) =>
        new(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4, Days, 60, material ?? Material, excluded ?? [],
            SelectionSeed: 3);

    private sealed record Run(TrainingProgramGenerationResult Result, IReadOnlyList<SelectionEvent> Events, int Attempt)
    {
        public PatternPoolObserved SquatPool => Events.OfType<PatternPoolObserved>().Single(e => e.Attempt == Attempt && e.Pattern == TrainingMovementPattern.Squat);
        public SlotChosen FirstSquatChoice => Events.OfType<SlotChosen>().First(e => e.Attempt == Attempt && e.Pattern == TrainingMovementPattern.Squat);
        public PoolEntry Entry(string id) => SquatPool.Entries.Single(e => e.ExerciseId == id);

        /// <summary>The squat the returned plan puts in its first session: the generator's own output, not an event.</summary>
        public string PlannedSquat(IEnumerable<string> ids) =>
            Result.Prescription!.Sessions.First().Exercises.Select(e => e.ExerciseId).Single(id => ids.Contains(id));
    }

    private static Run Observe(IReadOnlyCollection<TrainingExerciseCandidate> catalog, TrainingProgramGenerationRequest request)
    {
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(request, catalog, recorder);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));

        // Non-interference for this very scenario: the same request without an observer gives the same plan.
        var plain = TrainingProgramGenerator.Generate(request, catalog);
        Assert.Equal(Canonical(plain), Canonical(result));

        var attempt = recorder.Events.OfType<ResultReturned>().Single().Attempt;
        return new Run(result, recorder.Events, attempt);
    }

    private static string Canonical(TrainingProgramGenerationResult result) => JsonSerializer.Serialize(new { result.Prescription, result.Errors }, Json);

    // ---------------------------------------------------------------------------------------------------------------------------------
    // M4 — the score a pool entry reports
    // ---------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void ThePoolReportsTheScoreOfEachExerciseAndItsRank_ManualLiterals()
    {
        // Oracle: hand calculation. A machine squat in a hypertrophy plan has no correction, so its score is its catalog priority.
        var run = Observe(CatalogWith(Squat("sq-a", 90), Squat("sq-b", 80), Squat("sq-c", 70), Squat("sq-d", 10)), Request());

        Assert.Equal(90, run.Entry("sq-a").Score);
        Assert.Equal(80, run.Entry("sq-b").Score);
        Assert.Equal(70, run.Entry("sq-c").Score);
        Assert.Equal(10, run.Entry("sq-d").Score);
        Assert.Equal([0, 1, 2, 3], new[] { "sq-a", "sq-b", "sq-c", "sq-d" }.Select(id => run.Entry(id).Rank!.Value));
        Assert.All(run.SquatPool.Entries, e => Assert.Null(e.DiscardedBy));
    }

    [Fact]
    public void ThePoolScoreMovesByExactlyWhatTheInputMoves_Perturbation()
    {
        // Oracle: change ONE input (the priority of one exercise, +15) and see the event answer with +15 for that one, nothing for the others,
        // and the rank it must take: between a (90) and b (80).
        var before = Observe(CatalogWith(Squat("sq-a", 90), Squat("sq-b", 80), Squat("sq-c", 70)), Request());
        var after = Observe(CatalogWith(Squat("sq-a", 90), Squat("sq-b", 80), Squat("sq-c", 85)), Request());

        Assert.Equal(before.Entry("sq-c").Score + 15, after.Entry("sq-c").Score);
        Assert.Equal(before.Entry("sq-a").Score, after.Entry("sq-a").Score);
        Assert.Equal(before.Entry("sq-b").Score, after.Entry("sq-b").Score);
        Assert.Equal(1, after.Entry("sq-c").Rank);
        Assert.Equal(2, after.Entry("sq-b").Rank);
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // M7 — the reason an exercise was discarded
    // ---------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void TheDiscardReasonIsTheOneThatIsTrue_AndRemovingThatCauseBringsTheExerciseBack()
    {
        // sq-need needs a rig the person does not have; sq-no is excluded by the person; sq-ok is usable. sq-need has the best priority, so once it
        // is usable the generator must plan it (the plan, not the event, is the oracle for "this reason was the real obstacle").
        var squats = new[] { Squat("sq-need", 99, "test-rig"), Squat("sq-no", 95), Squat("sq-ok", 60) };
        var blocked = Observe(CatalogWith(squats), Request(excluded: ["sq-no"]));

        Assert.Equal("MissingEquipment", blocked.Entry("sq-need").DiscardedBy);
        Assert.Equal("Excluded", blocked.Entry("sq-no").DiscardedBy);
        Assert.Null(blocked.Entry("sq-ok").DiscardedBy);
        Assert.Equal("sq-ok", blocked.PlannedSquat(["sq-need", "sq-no", "sq-ok"]));

        // Remove ONLY the missing-equipment cause: sq-need comes back and wins, sq-no stays out for the reason it had.
        var withRig = Observe(CatalogWith(squats), Request(excluded: ["sq-no"], material: [.. Material, "test-rig"]));
        Assert.Null(withRig.Entry("sq-need").DiscardedBy);
        Assert.Equal("Excluded", withRig.Entry("sq-no").DiscardedBy);
        Assert.Equal("sq-need", withRig.PlannedSquat(["sq-need", "sq-no", "sq-ok"]));

        // Remove ONLY the exclusion: sq-no comes back (it now outranks sq-ok), sq-need keeps its missing-equipment reason.
        var notExcluded = Observe(CatalogWith(squats), Request());
        Assert.Equal("MissingEquipment", notExcluded.Entry("sq-need").DiscardedBy);
        Assert.Null(notExcluded.Entry("sq-no").DiscardedBy);
        Assert.Equal("sq-no", notExcluded.PlannedSquat(["sq-need", "sq-no", "sq-ok"]));
    }

    [Fact]
    public void AnExerciseThatFailsTwoFiltersIsReportedWithTheFirstOfTheGeneratorsOrder()
    {
        // Missing equipment AND excluded: the generator tests the material before the exclusion, and reports one reason, never both.
        var run = Observe(CatalogWith(Squat("sq-both", 99, "test-rig"), Squat("sq-ok", 60)), Request(excluded: ["sq-both"]));
        Assert.Equal("MissingEquipment", run.Entry("sq-both").DiscardedBy);

        // Give the material: the other filter, still true, now shows.
        var withRig = Observe(CatalogWith(Squat("sq-both", 99, "test-rig"), Squat("sq-ok", 60)), Request(excluded: ["sq-both"], material: [.. Material, "test-rig"]));
        Assert.Equal("Excluded", withRig.Entry("sq-both").DiscardedBy);
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // M8 / M9 — the candidates a main slot chose among
    // ---------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Scores 90, 85, 70 (20 below the best: inside), 69 (21 below: outside) and 55 (35 below: outside).</summary>
    private static TrainingExerciseCandidate[] WindowSquats() =>
        [Squat("sq-90", 90), Squat("sq-85", 85), Squat("sq-70", 70), Squat("sq-69", 69), Squat("sq-55", 55)];

    private static readonly string[] WindowIds = ["sq-90", "sq-85", "sq-70", "sq-69", "sq-55"];

    [Fact]
    public void TheSlotReportsExactlyTheCandidatesWithinTwentyPointsOfTheBest_ManualLiterals()
    {
        // Oracle: the rule the generator documents (a candidate counts only if it is at most 20 points below the best), applied by hand to
        // scores written as literals: 90, 85 and 70 are inside; 69 (21 below) and 55 (35 below) are outside.
        var run = Observe(CatalogWith(WindowSquats()), Request());
        var chosen = run.FirstSquatChoice;

        Assert.Equal("LeastUsedThisWeekWithinWindow", chosen.Via);
        Assert.Equal(["sq-70", "sq-85", "sq-90"], chosen.Considered.OrderBy(id => id, StringComparer.Ordinal));
        Assert.Contains(chosen.ExerciseId, chosen.Considered);
        Assert.Equal(chosen.ExerciseId, run.PlannedSquat(WindowIds));
    }

    [Fact]
    public void TheCandidatesOfTheSlotAreThoseTheGeneratorCouldHaveTaken_RemovingTheChosenOneMakesTheNextOfThemWin()
    {
        // Oracle: perturbation. Take the chosen exercise away; the plan (not the event) must now use one of the candidates the first run listed.
        var first = Observe(CatalogWith(WindowSquats()), Request());
        var listed = first.FirstSquatChoice.Considered;
        Assert.True(listed.Count >= 3, "the scenario needs several candidates in the window");

        var without = WindowSquats().Where(s => s.ExerciseId != first.FirstSquatChoice.ExerciseId).ToArray();
        var second = Observe(CatalogWith(without), Request());

        Assert.Contains(second.PlannedSquat(WindowIds), listed);
        Assert.NotEqual(first.FirstSquatChoice.ExerciseId, second.PlannedSquat(WindowIds));
    }

    [Fact]
    public void TheEdgeOfTheWindowMovesWithTheScores_Perturbation()
    {
        // 69 is outside (21 below 90). Raise it by one point to 70 and it must come inside; lower the one at 70 to 69 and it must leave.
        var squats = WindowSquats();
        var raised = squats.Select(s => s.ExerciseId == "sq-69" ? s with { SelectionPriority = 70 } : s).ToArray();
        Assert.Contains("sq-69", Observe(CatalogWith(raised), Request()).FirstSquatChoice.Considered);

        var lowered = squats.Select(s => s.ExerciseId == "sq-70" ? s with { SelectionPriority = 69 } : s).ToArray();
        Assert.DoesNotContain("sq-70", Observe(CatalogWith(lowered), Request()).FirstSquatChoice.Considered);
    }
}
