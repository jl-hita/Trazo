using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.UnitTests.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F5.1: observing the generator must not change what it produces (parity), must be reproducible (determinism), must not reach back into
/// the generation (no side effects) and must report the kinds of decision the generator really takes (coverage). Real catalog, no mocks.
/// </summary>
public sealed class SelectionObservationTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = RealCatalog.Candidates();
    private static readonly DayOfWeek[] Week = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Tuesday, DayOfWeek.Thursday];
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() }, WriteIndented = false };

    private sealed class Recorder : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent selectionEvent) => Events.Add(selectionEvent);
    }

    private static TrainingProgramGenerationRequest Request(
        TrainingGoal goal, TrainingExperience level, int days, int minutes, string[] equipment, int seed,
        string[]? excluded = null, string[]? previous = null, TrainingMovementPattern[]? lifts = null, TrainingMuscleVolumeTarget[]? targets = null,
        TrainingDensityRequest? density = null, int? rotation = null) =>
        new(goal, level, new DateOnly(2026, 11, 16), 4, Week.Take(days).ToArray(), minutes, equipment, excluded ?? [], targets,
            RotationIndex: rotation, PreviousBlockExerciseIds: previous, SelectionSeed: seed, PriorityLifts: lifts, Density: density);

    /// <summary>A representative grid: goals, levels, material (none given, a home gym, bands only), days and seeds, plus the special cases.</summary>
    public static IEnumerable<object[]> Cases()
    {
        string[][] material = [[], ["dumbbell", "bench"], ["resistance-band"], ["barbell", "squat-rack", "bench", "pull-up-bar"]];
        var n = 0;
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength, TrainingGoal.GeneralFitness })
            foreach (var level in new[] { TrainingExperience.Beginner, TrainingExperience.Advanced })
                foreach (var equipment in material)
                    foreach (var seed in new[] { 3, 42 })
                        yield return [$"grid-{++n}", Request(goal, level, n % 2 == 0 ? 3 : 4, 60, equipment, seed)];

        string[] full = ["barbell", "squat-rack", "bench", "dumbbell", "cable", "pull-up-bar", "leg-press-machine"];
        yield return ["declared-lifts", Request(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, 75, full, 7,
            lifts: [TrainingMovementPattern.Hinge, TrainingMovementPattern.Squat])];
        yield return ["declared-lift-strength", Request(TrainingGoal.Strength, TrainingExperience.Intermediate, 3, 60, full, 11,
            lifts: [TrainingMovementPattern.HorizontalPush])];
        yield return ["next-block-rotation", Request(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, 75, full, 5,
            previous: ["squat", "bench-press", "barbell-row", "romanian-deadlift"], rotation: 2)];
        yield return ["excluded-exercises", Request(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, 60, full, 9,
            excluded: ["squat", "bench-press", "deadlift", "lat-pulldown"])];
        yield return ["emphasis-glutes-shoulders", Request(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, 90, full, 13,
            targets: [new(TrainingMuscleGroup.Glutes, 1, 18), new(TrainingMuscleGroup.Deltoids, 1, 16)])];
        yield return ["dense-supersets", Request(TrainingGoal.Hypertrophy, TrainingExperience.Advanced, 3, 45, full, 21,
            density: new TrainingDensityRequest(Supersets: true))];
        yield return ["short-sessions", Request(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 2, 35, ["dumbbell", "bench"], 2)];
        yield return ["no-pulling-material", Request(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, 60, ["step"], 4)];
        // Six days is not a valid automatic distribution (2 to 4): this case documents that the generator reports it as a validation error, with and without an observer.
        yield return ["six-days-rejected-by-validation", Request(TrainingGoal.Hypertrophy, TrainingExperience.Advanced, 6, 60, full, 17)];
        // No squat can be chosen: the generator fails, and says which slot had no candidate.
        yield return ["no-valid-candidate", Request(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, 60, full, 1,
            excluded: Catalog.Where(c => c.MovementPattern == TrainingMovementPattern.Squat).Select(c => c.ExerciseId).ToArray())];
    }

    private static string Canonical(TrainingProgramGenerationResult result) => JsonSerializer.Serialize(new { result.Prescription, result.Errors }, Json);

    private static string Canonical(IEnumerable<SelectionEvent> events) =>
        JsonSerializer.Serialize(events.Select(e => new { Type = e.GetType().Name, Event = (object)e }), Json);

    private static (TrainingProgramGenerationResult Result, Recorder Recorder) Observed(TrainingProgramGenerationRequest request)
    {
        var recorder = new Recorder();
        return (TrainingProgramGenerator.Generate(request, Catalog, recorder), recorder);
    }

    // ---- A. Parity -------------------------------------------------------------------------------------------------------------

    [Theory, MemberData(nameof(Cases))]
    public void TheResultIsIdenticalWithAndWithoutObservation(string name, TrainingProgramGenerationRequest request)
    {
        var plain = TrainingProgramGenerator.Generate(request, Catalog);
        var (observed, _) = Observed(request);

        Assert.Equal(plain.Succeeded, observed.Succeeded);
        Assert.True(Canonical(plain) == Canonical(observed), $"{name}: the plan changed when it was observed");
    }

    [Fact]
    public void TheGridIsRepresentative()
    {
        var results = Cases().Select(c => TrainingProgramGenerator.Generate((TrainingProgramGenerationRequest)c[1], Catalog)).ToArray();
        Assert.True(results.Count(r => r.Succeeded) >= 40);
        Assert.Contains(results, r => !r.Succeeded);
        Assert.True(results.Where(r => r.Succeeded).Select(r => Canonical(r)).Distinct().Count() >= 40, "the cases must differ from one another");
    }

    // ---- B. Determinism --------------------------------------------------------------------------------------------------------

    [Theory, MemberData(nameof(Cases))]
    public void TheSameInputGivesTheSameObservationsInTheSameOrder(string name, TrainingProgramGenerationRequest request)
    {
        var first = Observed(request);
        var second = Observed(request);

        Assert.NotEmpty(first.Recorder.Events);
        Assert.True(Canonical(first.Recorder.Events) == Canonical(second.Recorder.Events), $"{name}: the observations differ between runs");
        Assert.Equal(Canonical(first.Result), Canonical(second.Result));
    }

    // ---- C. No side effects ----------------------------------------------------------------------------------------------------

    [Theory, MemberData(nameof(Cases))]
    public void ObservingDoesNotChangeTheRequestNorTheCatalog(string name, TrainingProgramGenerationRequest request)
    {
        var before = (Request: JsonSerializer.Serialize(request, Json), Catalog: JsonSerializer.Serialize(Catalog, Json));
        Observed(request);
        Assert.True(before.Request == JsonSerializer.Serialize(request, Json), $"{name}: the request changed");
        Assert.True(before.Catalog == JsonSerializer.Serialize(Catalog, Json), $"{name}: the catalog changed");
    }

    private sealed class Throwing : ISelectionObserver
    {
        public void Observe(SelectionEvent selectionEvent) => throw new InvalidOperationException("an observer that fails");
    }

    /// <summary>Does everything an observer could do to disturb the generator with what it is given: empties the lists it receives.</summary>
    private sealed class Vandal : ISelectionObserver
    {
        public int Seen;
        public void Observe(SelectionEvent selectionEvent)
        {
            Seen++;
            foreach (var property in selectionEvent.GetType().GetProperties())
                if (property.GetValue(selectionEvent) is string[] ids) Array.Clear(ids);
                else if (property.GetValue(selectionEvent) is IList<string> list && !list.IsReadOnly) list.Clear();
        }
    }

    [Theory, MemberData(nameof(Cases))]
    public void AnObserverThatFailsOrTamperesWithItsEventsChangesNothing(string name, TrainingProgramGenerationRequest request)
    {
        var plain = Canonical(TrainingProgramGenerator.Generate(request, Catalog));
        Assert.True(plain == Canonical(TrainingProgramGenerator.Generate(request, Catalog, new Throwing())), $"{name}: a failing observer changed the plan");
        var vandal = new Vandal();
        Assert.True(plain == Canonical(TrainingProgramGenerator.Generate(request, Catalog, vandal)), $"{name}: a tampering observer changed the plan");
        Assert.True(vandal.Seen > 0);
    }

    [Fact]
    public void ObservationDoesNotMoveTheSeedOrTheOrderOfTheCatalog()
    {
        var request = Request(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, 75, [], 42);
        var ids = Catalog.Select(c => c.ExerciseId).ToArray();
        var first = TrainingProgramGenerator.Generate(request, Catalog);
        Observed(request);
        var again = TrainingProgramGenerator.Generate(request, Catalog);

        Assert.Equal(Canonical(first), Canonical(again));
        Assert.Equal(ids, Catalog.Select(c => c.ExerciseId).ToArray());
        Assert.Equal(42, request.SelectionSeed);
    }

    // ---- D. What is observed ---------------------------------------------------------------------------------------------------

    private static (TrainingProgramGenerationResult Result, Recorder Recorder)[] AllObserved() =>
        Cases().Select(c => Observed((TrainingProgramGenerationRequest)c[1])).ToArray();

    [Fact]
    public void TheObservationNamesTheBuildThatProducedTheReturnedPlanAndItsExercises()
    {
        foreach (var (result, recorder) in AllObserved())
        {
            var returned = recorder.Events.OfType<ResultReturned>().Single();
            var finished = recorder.Events.OfType<BuildFinished>().Single(e => e.Attempt == returned.Attempt);
            Assert.Equal(result.Succeeded, finished.Succeeded);
            Assert.Equal(
                result.Prescription?.Sessions.SelectMany(s => s.Exercises).Select(e => e.ExerciseId).ToArray() ?? [],
                finished.ExerciseIds);
            Assert.Equal(recorder.Events.OfType<BuildStarted>().Select(e => e.Attempt), recorder.Events.OfType<BuildFinished>().Select(e => e.Attempt));
        }
    }

    [Fact]
    public void EveryExerciseOfTheCatalogOfAPatternIsAccountedForWithItsReasonOrItsRank()
    {
        foreach (var (_, recorder) in AllObserved())
            foreach (var pool in recorder.Events.OfType<PatternPoolObserved>())
            {
                Assert.Equal(
                    Catalog.Where(c => c.MovementPattern == pool.Pattern).Select(c => c.ExerciseId).Order().ToArray(),
                    pool.Entries.Select(e => e.ExerciseId).Order().ToArray());
                Assert.All(pool.Entries, e => Assert.Equal(e.DiscardedBy is null, e.Rank is not null));
                var ranks = pool.Entries.Where(e => e.Rank is not null).Select(e => e.Rank!.Value).Order().ToArray();
                Assert.Equal(Enumerable.Range(0, ranks.Length), ranks);
            }
    }

    [Fact]
    public void TheTieBreakThatDecidedEqualScoresIsVisibleAndIsTheGeneratorsOwn()
    {
        var withTies = 0;
        foreach (var (_, recorder) in AllObserved())
            foreach (var pool in recorder.Events.OfType<PatternPoolObserved>())
            {
                var ranked = pool.Entries.Where(e => e.Rank is not null).OrderBy(e => e.Rank).ToArray();
                for (var i = 1; i < ranked.Length; i++)
                {
                    Assert.True(ranked[i - 1].Score >= ranked[i].Score, "a pool is ordered by score, best first");
                    if (ranked[i - 1].Score != ranked[i].Score) continue;
                    withTies++;
                    Assert.True(ranked[i - 1].TieBreak <= ranked[i].TieBreak, "equal scores are resolved by the seed's tie-break");
                }
            }
        Assert.True(withTies > 0, "the grid must contain equal scores, or the tie-break is not being checked");
    }

    [Fact]
    public void TheDiscardsAndTheDecisionsOfTheCurrentRulesAreReported()
    {
        var events = AllObserved().SelectMany(o => o.Recorder.Events).ToArray();

        var reasons = events.OfType<PatternPoolObserved>().SelectMany(p => p.Entries).Select(e => e.DiscardedBy).Where(r => r is not null).Distinct().ToArray();
        Assert.Contains("MissingEquipment", reasons);   // restrictions of material
        Assert.Contains("ExperienceTooHigh", reasons);  // not eligible for the level
        Assert.Contains("Excluded", reasons);           // excluded by the person
        Assert.Contains("GoalMismatch", reasons);       // not marked for the goal
        Assert.Contains(events.OfType<PatternPoolObserved>(), p => p.GoalFallback);

        var steps = events.OfType<SlotNarrowed>().Select(e => e.Step).Distinct().ToArray();
        Assert.Contains("Initial", steps);
        Assert.Contains("NotYetInSession", steps);
        Assert.Contains("OrderedOrRotated", steps);
        Assert.Contains("HighLoadAptitudeOnly", steps);
        Assert.Contains("MostSpecificToDeclaredLift", steps);

        var via = events.OfType<SlotChosen>().Select(e => e.Via).Distinct().ToArray();
        Assert.Contains("LeadsSession", via);
        Assert.Contains("LeastUsedThisWeekWithinWindow", via);

        Assert.Contains(events.OfType<SlotSkipped>(), e => e.Reason == "NoCandidateFailure");
        Assert.Contains(events.OfType<AccessoryRanked>(), e => e.Candidates.Count > 1);
        Assert.Contains(events.OfType<AccessoryChosen>(), e => e.ExerciseId is not null);
        Assert.Contains(events.OfType<ShortfallRanked>(), e => e.ChosenExerciseId is not null);
        Assert.Contains(events.OfType<PatternNarrowed>(), e => e.Dropped.Count > 0);
        Assert.Contains(events.OfType<BuildStarted>(), e => e.Attempt > 1);   // a second build when the generator weighs the hinge again
    }

    [Fact]
    public void ASlotThatChoseAnExerciseChoseOneOfTheCandidatesItHad()
    {
        foreach (var (_, recorder) in AllObserved())
            foreach (var chosen in recorder.Events.OfType<SlotChosen>())
                Assert.Contains(chosen.ExerciseId, chosen.Considered);
    }

    // ---- The alternative finder (a substitution) --------------------------------------------------------------------------------

    [Theory]
    [InlineData("bench-press")]
    [InlineData("squat")]
    [InlineData("lateral-raise")]
    [InlineData("leg-curl")]
    public void ASubstitutionIsTheSameObservedOrNotAndSaysHowItWasRanked(string exerciseId)
    {
        var excluded = new HashSet<string>();
        var plain = TrainingExerciseAlternativeFinder.Find(exerciseId, [], Catalog.ToList(), excluded, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, []);
        var recorder = new Recorder();
        var observed = TrainingExerciseAlternativeFinder.Find(exerciseId, [], Catalog.ToList(), excluded, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, [], observer: recorder);

        Assert.Equal(JsonSerializer.Serialize(plain, Json), JsonSerializer.Serialize(observed, Json));
        var ranked = Assert.Single(recorder.Events.OfType<AlternativesRanked>());
        Assert.Equal(exerciseId, ranked.CurrentExerciseId);
        Assert.Equal(plain.Alternatives.Select(a => a.ExerciseId), ranked.Ranked.Take(plain.Alternatives.Count));
        Assert.DoesNotContain(exerciseId, ranked.Eligible);
    }
}
