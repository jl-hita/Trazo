using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.UnitTests.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F5.2, delivery 4: FIDELITY of the main-slot events (gap, candidates, orderings, discards, decisive criterion, choice) and of the codes of INC-125.
/// Oracles never call the generator's own functions: expected values are literals written from hand-built squat pools, one-input counterfactuals
/// (the plan, not the event, says what really happened) or invariants between events and the returned plan.
/// </summary>
public sealed class SelectionDecisionFidelityTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();
    private static readonly DayOfWeek[] Days = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday];
    private static readonly string[] Material = ["barbell", "squat-rack", "bench", "dumbbell", "cable", "pull-up-bar", "leg-press-machine"];
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    private static readonly TrainingExerciseCandidate Template = Real.First(c =>
        c.MovementPattern == TrainingMovementPattern.Squat && c.IsReviewed && c.MinimumExperience == TrainingExperience.Beginner &&
        c.SuitableGoals.Contains(TrainingGoal.Hypertrophy) && c.RequiredEquipment.SequenceEqual(["leg-press-machine"]));

    private sealed class Recorder : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent e) => Events.Add(e);
    }

    private static TrainingExerciseCandidate Squat(string id, int priority, params string[] equipment) =>
        Template with { ExerciseId = id, Name = id, SelectionPriority = priority, RequiredEquipment = equipment.Length == 0 ? ["leg-press-machine"] : equipment };

    private static IReadOnlyCollection<TrainingExerciseCandidate> CatalogWith(params TrainingExerciseCandidate[] squats) =>
        Real.Where(c => c.MovementPattern != TrainingMovementPattern.Squat).Concat(squats).ToArray();

    private static TrainingProgramGenerationRequest Request(int seed = 3, int? rotation = null, string[]? previous = null, string[]? excluded = null,
        TrainingExperience level = TrainingExperience.Intermediate) =>
        new(TrainingGoal.Hypertrophy, level, new DateOnly(2026, 11, 16), 4, Days, 60, Material, excluded ?? [],
            RotationIndex: rotation, PreviousBlockExerciseIds: previous, SelectionSeed: seed);

    private sealed record Observed(TrainingProgramGenerationResult Result, IReadOnlyList<SelectionEvent> Events)
    {
        public int Attempt => Events.OfType<ResultReturned>().Single().Attempt;
        public GapOpened Opened(int session, int place) => Events.OfType<GapOpened>().Single(e => e.Attempt == Attempt && e.GapId == $"a{Attempt}/u0/s{session}/main{place}");
        public GapResolved Resolved(int session, int place) => Events.OfType<GapResolved>().Single(e => e.Attempt == Attempt && e.GapId == $"a{Attempt}/u0/s{session}/main{place}");
        public IEnumerable<T> Of<T>(string gapId) where T : SelectionEvent => Events.OfType<T>().Where(e => e.Attempt == Attempt && GapOf(e) == gapId);
        public string PlannedSquat(int session, IEnumerable<string> ids) =>
            Result.Prescription!.Sessions.Where(s => s.WeekNumber == 1).ElementAt(session).Exercises.Select(e => e.ExerciseId).Single(ids.Contains);
    }

    private static string? GapOf(SelectionEvent e) => e switch
    {
        GapOpened x => x.GapId, GapResolved x => x.GapId, OrderingApplied x => x.GapId, RotationApplied x => x.GapId, WindowApplied x => x.GapId,
        WeeklyUseObserved x => x.GapId, CandidatesEvaluated x => x.GapId, _ => null
    };

    private static Observed Observe(IReadOnlyCollection<TrainingExerciseCandidate> catalog, TrainingProgramGenerationRequest request)
    {
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(request, catalog, recorder);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        var plain = TrainingProgramGenerator.Generate(request, catalog);
        Assert.Equal(Canonical(plain), Canonical(result));
        return new Observed(result, recorder.Events);
    }

    private static string Canonical(TrainingProgramGenerationResult r) => JsonSerializer.Serialize(new { r.Prescription, r.Errors }, Json);

    private static readonly string[] Ids = ["sq-a", "sq-b", "sq-c", "sq-d"];
    private static IReadOnlyCollection<TrainingExerciseCandidate> Four() => CatalogWith(Squat("sq-a", 90), Squat("sq-b", 80), Squat("sq-c", 70), Squat("sq-d", 10));

    // ------------------------------------------------------------------------------------------------------------------ gaps

    [Fact]
    public void AGapOpensWhereTheSlotStartsWithItsRealPatternSizeAndOrigin_ManualLiterals()
    {
        var run = Observe(Four(), Request());
        var gap = run.Opened(0, 0);

        Assert.Equal(GapKind.Main, gap.Kind);
        Assert.Equal(TrainingMovementPattern.Squat.ToString(), gap.Pattern);
        Assert.Equal(4, gap.PoolSize);          // exactly the four squats the test wrote
        Assert.Equal("Compatible", gap.Origin); // a hypertrophy plan without lift priorities
        Assert.False(gap.Leads);
        Assert.Equal(0, gap.Session);
        Assert.Equal(0, gap.Place);
        Assert.Null(gap.Muscle);
    }

    [Fact]
    public void EveryGapOpensOnceAndEndsOnce_InOrder_AndMatchesTheF51SlotEvents()
    {
        var run = Observe(Four(), Request());
        var a = run.Attempt;
        var opened = run.Events.OfType<GapOpened>().Where(e => e.Attempt == a && e.Kind == GapKind.Main).ToArray();
        var resolved = run.Events.OfType<GapResolved>().Where(e => e.Attempt == a && e.GapId.Contains("/main")).ToArray();

        Assert.NotEmpty(opened);
        Assert.Equal(opened.Select(o => o.GapId), resolved.Select(r => r.GapId));
        Assert.Equal(opened.Length, opened.Select(o => o.GapId).Distinct().Count());
        foreach (var o in opened)
            Assert.True(o.Seq < resolved.Single(r => r.GapId == o.GapId).Seq);
        // Every slot the F5.1 events report as chosen/skipped is exactly one gap, and the chosen ones carry the same exercise.
        var f51 = run.Events.OfType<SlotChosen>().Where(e => e.Attempt == a).Select(e => e.ExerciseId).ToArray();
        Assert.Equal(f51, resolved.Where(r => r.Outcome is GapOutcome.Chosen or GapOutcome.Substituted).Select(r => r.SelectedId!).ToArray());
        Assert.Equal(run.Events.OfType<SlotSkipped>().Count(e => e.Attempt == a), resolved.Count(r => r.Outcome == GapOutcome.Skipped));
    }

    // ------------------------------------------------------------------------------------------------------------------ orderings

    [Fact]
    public void ThePoolOrderingListsTheValuesTheListWasSortedBy_ManualLiterals()
    {
        var run = Observe(Four(), Request());
        var ordering = run.Of<OrderingApplied>(run.Opened(0, 0).GapId).Single();

        Assert.Equal("ORD.POOL", ordering.OrderingId);
        Assert.Equal(Ids, ordering.Rows.Select(r => r.ExerciseId));
        Assert.Equal(["90", "80", "70", "10"], ordering.Rows.Select(r => r.Values[0]));   // hand score: machine squat, no correction
        Assert.Equal(Ids, ordering.Rows.Select(r => r.Values[2]));
        Assert.Null(ordering.Rows[0].SeparatedBy);
        Assert.All(ordering.Rows.Skip(1), r => Assert.Equal(0, r.SeparatedBy));           // all scores differ: the first key separates every pair
    }

    [Fact]
    public void WhenTwoScoresTieTheTieBreakSeparatesThemAndItFollowsTheSeed()
    {
        var catalog = CatalogWith(Squat("sq-a", 90), Squat("sq-b", 90), Squat("sq-c", 90));
        var withSeed = Observe(catalog, Request(seed: 3));
        var rows = withSeed.Of<OrderingApplied>(withSeed.Opened(0, 0).GapId).Single().Rows;

        Assert.All(rows.Skip(1), r => Assert.Equal(1, r.SeparatedBy));
        var tieBreaks = rows.Select(r => uint.Parse(r.Values[1])).ToArray();
        Assert.Equal(tieBreaks.Order(), tieBreaks);                                        // ascending, as the key says
        // The seed is not exposed, only its effect; another seed gives other values for the same exercises.
        var other = Observe(catalog, Request(seed: 4));
        var otherRows = other.Of<OrderingApplied>(other.Opened(0, 0).GapId).Single().Rows;
        Assert.NotEqual(rows.Select(r => r.Values[1]).Order(), otherRows.Select(r => r.Values[1]).Order());
    }

    [Fact]
    public void ARotationIndexMovesTheFirstOfTheListAndTheEventSaysByHowMuch_Counterfactual()
    {
        var plain = Observe(Four(), Request());
        var rotated = Observe(Four(), Request(rotation: 1));
        var gap = rotated.Opened(0, 0).GapId;
        var applied = rotated.Of<RotationApplied>(gap).Single();

        Assert.Equal(RotationMode.IndexRotation, applied.Mode);
        Assert.Equal(1, applied.Offset);
        Assert.Equal(["sq-a", "sq-b", "sq-c"], applied.Group);            // three places in the pool, best of each family first, then the next best
        Assert.Equal(["Machine", "Machine", "Machine"], applied.FamilyOf);
        Assert.Equal("sq-a", plain.PlannedSquat(0, Ids));
        Assert.Equal("sq-b", rotated.PlannedSquat(0, Ids));               // the plan moved by one, as the event says
        Assert.Equal("sq-b", rotated.Resolved(0, 0).SelectedId);
        Assert.Equal("M-12", rotated.Resolved(0, 0).DecisiveRuleId);
        Assert.Equal("Rotation", rotated.Resolved(0, 0).DecisiveCriterion);
        Assert.Equal(0, Observe(Four(), Request(rotation: 0)).Of<RotationApplied>(plain.Opened(0, 0).GapId).Single().Offset);
    }

    [Fact]
    public void ThePreviousBlockKeepsItsExerciseAndTheEventNamesContinuity_Counterfactual()
    {
        var run = Observe(Four(), Request(previous: ["sq-c"]));
        var gap = run.Opened(0, 0).GapId;
        var applied = run.Of<RotationApplied>(gap).Single();

        Assert.Equal(RotationMode.Continuity, applied.Mode);
        Assert.Null(applied.Offset);
        Assert.Equal(["sq-c"], applied.PreviousUsed);
        Assert.Equal("sq-c", run.PlannedSquat(0, Ids));
        Assert.Equal("Continuity", run.Resolved(0, 0).DecisiveCriterion);
        Assert.Equal("M-12", run.Resolved(0, 0).DecisiveRuleId);
    }

    // ------------------------------------------------------------------------------------------------------------------ choice, discards, decisive criterion

    [Fact]
    public void TheBestScoreWinsAndTheDecisiveCriterionIsThePriority_ManualLiterals()
    {
        var run = Observe(Four(), Request());
        var end = run.Resolved(0, 0);

        Assert.Equal(GapOutcome.Chosen, end.Outcome);
        Assert.Equal("sq-a", end.SelectedId);
        Assert.Equal("sq-a", run.PlannedSquat(0, Ids));
        Assert.Equal("LeastUsedThisWeekWithinWindow", end.Via);
        Assert.Equal(ObservationState.Observed, end.DecisiveState);
        Assert.Equal("P-07", end.DecisiveRuleId);
        Assert.Equal("IntrinsicPriority", end.DecisiveCriterion);
        Assert.Equal(Ids, end.Considered);
        Assert.Equal(["sq-b", "sq-c", "sq-d"], end.Losers.Select(l => l.ExerciseId));
    }

    [Fact]
    public void AnExerciseOutsideThePriorityWindowLosesByTheWindowAndOneInsideItDoesNot_Counterfactual()
    {
        // sq-d (10) is 80 points below sq-a (90); sq-c (70) is exactly 20 below: inside (the window is inclusive).
        var run = Observe(Four(), Request());
        var gap = run.Opened(0, 0).GapId;
        var window = run.Of<WindowApplied>(gap).Single();

        Assert.Equal("M-13", window.RuleId);
        Assert.Equal(90, window.Reference);
        Assert.Equal(20, window.Window);
        Assert.Equal(["sq-a", "sq-b", "sq-c"], window.Members);
        Assert.Equal(["sq-d"], window.Outside);
        var loserD = run.Resolved(0, 0).Losers.Single(l => l.ExerciseId == "sq-d");
        Assert.Equal((SelectionDisposition.LostByOrdering, "T-01"), (loserD.Disposition, loserD.RuleId));
        var loserC = run.Resolved(0, 0).Losers.Single(l => l.ExerciseId == "sq-c");
        Assert.Equal("P-07", loserC.RuleId);
        // Counterfactual: lift sq-d to 75 and it enters the window (and, being used least, nothing else changes for the first session).
        var wider = Observe(CatalogWith(Squat("sq-a", 90), Squat("sq-b", 80), Squat("sq-c", 70), Squat("sq-d", 75)), Request());
        Assert.Contains("sq-d", wider.Of<WindowApplied>(wider.Opened(0, 0).GapId).Single().Members);
    }

    [Fact]
    public void TheSecondSessionLosesTheExerciseAlreadyUsedThisWeek_AndTheWeeklyUseSaysSo()
    {
        var run = Observe(Four(), Request());
        var first = run.Resolved(0, 0);
        var gap = run.Opened(1, 0).GapId;
        var uses = run.Of<WeeklyUseObserved>(gap).Single().Uses.ToDictionary(u => u.ExerciseId, u => u.Uses);
        var end = run.Resolved(1, 0);

        Assert.Equal(1, uses["sq-a"]);
        Assert.Equal(0, uses["sq-b"]);
        Assert.Equal("sq-b", run.PlannedSquat(1, Ids));                        // the plan agrees: the least used within the window
        Assert.Equal("sq-b", end.SelectedId);
        Assert.Equal(("M-13", "WeeklyVariety"), (end.DecisiveRuleId, end.DecisiveCriterion));
        var loser = end.Losers.Single(l => l.ExerciseId == "sq-a");
        Assert.Equal((SelectionDisposition.LostByWeeklyUse, "M-13"), (loser.Disposition, loser.RuleId));
        Assert.Equal("sq-a", first.SelectedId);
    }

    [Fact]
    public void AGapWithOnlyOneCandidateHasNoDecisiveCriterionToInvent()
    {
        var run = Observe(CatalogWith(Squat("sq-a", 90)), Request());
        var end = run.Resolved(0, 0);

        Assert.Equal("sq-a", end.SelectedId);
        Assert.Equal(ObservationState.NotApplicable, end.DecisiveState);
        Assert.Null(end.DecisiveCriterion);
        Assert.Empty(end.Losers);
    }

    [Fact]
    public void ASlotWithNoCandidateAtAllEndsFailedWithItsReason_NoChoiceIsInvented()
    {
        var catalog = Real.Where(c => c.MovementPattern != TrainingMovementPattern.Squat).ToArray();
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(Request(), catalog, recorder);

        Assert.False(result.Succeeded);
        var failed = recorder.Events.OfType<GapResolved>().Where(e => e.Outcome == GapOutcome.Failed).ToArray();
        Assert.NotEmpty(failed);
        Assert.All(failed, f => { Assert.Null(f.SelectedId); Assert.Equal("NoCandidateFailure", f.DetailCode); Assert.Empty(f.Losers); });
    }

    [Fact]
    public void ADiscardedExerciseNeverAppearsAmongTheGapsCandidates_RemovingTheCauseBringsItBack()
    {
        var squats = new[] { Squat("sq-a", 90), Squat("sq-b", 80, "test-rig") };
        var blocked = Observe(CatalogWith(squats), Request());
        Assert.Equal(["sq-a"], blocked.Resolved(0, 0).Considered);
        Assert.Equal(1, blocked.Opened(0, 0).PoolSize);
        var free = Observe(CatalogWith(squats), Request() with { AvailableEquipment = [.. Material, "test-rig"] });
        Assert.Equal(["sq-a", "sq-b"], free.Resolved(0, 0).Considered);
    }

    // ------------------------------------------------------------------------------------------------------------------ reductions

    [Fact]
    public void AReductionNamesWhoItTookOutOfTheSlot_StrengthLeadKeepsOnlyHighAptitudeLifts()
    {
        var request = new TrainingProgramGenerationRequest(TrainingGoal.Strength, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4, Days, 75,
            Material, [], SelectionSeed: 3);
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(request, Real, recorder);
        Assert.True(result.Succeeded);
        var steps = recorder.Events.OfType<CandidatesEvaluated>().ToArray();

        Assert.Contains(steps, s => s.StageId == "M-08");
        foreach (var s in steps)
        {
            Assert.NotEmpty(s.Removed);
            Assert.All(s.Removed, r => Assert.True(SelectionRuleCatalog.Allows(r.RuleId, r.Disposition)));
            Assert.Empty(s.Survivors.Intersect(s.Removed.Select(r => r.ExerciseId)));
        }
    }

    [Fact]
    public void EachReductionIsLabelledWithTheRuleThatTookTheCandidatesOut()
    {
        // Oracle: the plan's own structure. M-06 removes what an earlier slot of the same session already holds; M-02 acts only in a core slot.
        var seen = new HashSet<string>();
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            foreach (var split in Enum.GetValues<TrainingProgramSplit>())
            foreach (var days in new[] { 2, 3, 4, 5, 6 })
            foreach (var material in new[] { Material, ["dumbbell"], ["dumbbell", "bench"], ["cable"], ["barbell", "bench", "squat-rack"], ["resistance-band"] })
            {
                var request = new TrainingProgramGenerationRequest(goal, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4,
                    new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday }[..days], 90, material, [],
                    Split: split, SelectionSeed: 1);
                var recorder = new Recorder();
                if (!TrainingProgramGenerator.Generate(request, Real, recorder).Succeeded) continue;
                var events = recorder.Events;
                foreach (var step in events.OfType<CandidatesEvaluated>())
                {
                    seen.Add(step.StageId);
                    var gap = events.OfType<GapOpened>().Single(g => g.Attempt == step.Attempt && g.GapId == step.GapId);
                    if (step.StageId == "M-06")
                    {
                        var held = events.OfType<GapResolved>().Where(r => r.Attempt == step.Attempt && r.SelectedId is not null &&
                            events.OfType<GapOpened>().Single(o => o.Attempt == r.Attempt && o.GapId == r.GapId) is { } o && o.Session == gap.Session && o.Place < gap.Place)
                            .Select(r => r.SelectedId!).ToHashSet();
                        Assert.All(step.Removed, r => Assert.Contains(r.ExerciseId, held));
                    }
                    if (step.StageId == "M-02") Assert.Equal(TrainingMovementPattern.Core.ToString(), gap.Pattern);
                    if (step.StageId == "M-08") Assert.True(gap.Leads);
                }
            }
        Assert.True(seen.Contains("M-08") , string.Join(",", seen));
        Assert.Contains("M-06", seen);
    }

    // ------------------------------------------------------------------------------------------------------------------ INC-125

    [Fact]
    public void TheRequestGateReportsAStableCodePerErrorWithoutChangingTheText()
    {
        var bad = Request() with { TrainingDays = [DayOfWeek.Monday], DurationWeeks = 80 };
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(bad, Real, recorder);
        var rejected = recorder.Events.OfType<RunRejected>().Single();

        Assert.Equal(RunRejectionGate.Request, rejected.Gate);
        // One training day is also an unsupported length for the automatic split: three real errors, three codes, in the order the validator found them.
        Assert.Equal(["duration-out-of-range", "days-out-of-range", "split-unsupported"], rejected.Codes.Select(c => c.Code));
        Assert.Equal(result.Errors.Count, rejected.ErrorCount);
        Assert.Equal(rejected.ErrorCount, rejected.Codes.Count);
        Assert.Equal("La duración debe estar entre 1 y 52 semanas.", result.Errors[0]);
        Assert.Equal("Selecciona entre 2 y 6 días de entrenamiento por semana.", result.Errors[1]);
        Assert.Equal(TrainingProgramGenerator.Generate(bad, Real).Errors, result.Errors);
    }

    [Fact]
    public void TheCodeDoesNotDependOnTheWordingOfTheMessage_ThePerSplitTextsShareOneCode()
    {
        foreach (var (split, days) in new[] { (TrainingProgramSplit.FullBody, 6), (TrainingProgramSplit.UpperLower, 3), (TrainingProgramSplit.PushPullLegs, 4), (TrainingProgramSplit.Hybrid, 3) })
        {
            var recorder = new Recorder();
            var request = Request() with { Split = split, TrainingDays = Enumerable.Range(0, days).Select(i => (DayOfWeek)i).ToArray() };
            var result = TrainingProgramGenerator.Generate(request, Real, recorder);
            var code = Assert.Single(recorder.Events.OfType<RunRejected>().Single().Codes);
            Assert.False(result.Succeeded);
            Assert.Equal(("split-unsupported", split.ToString()), (code.Code, code.Subject));
        }
    }

    [Fact]
    public void TheCatalogGateReportsTheCodeAndTheExerciseItIsAbout()
    {
        var duplicate = Real.Concat([Real.First()]).ToArray();
        var recorder = new Recorder();
        TrainingProgramGenerator.Generate(Request(), duplicate, recorder);
        var rejected = recorder.Events.OfType<RunRejected>().Single();
        Assert.Equal(RunRejectionGate.Catalog, rejected.Gate);
        Assert.Equal([new RejectionCode("exercise-id-duplicate", Real.First().ExerciseId)], rejected.Codes);

        var empty = new Recorder();
        TrainingProgramGenerator.Generate(Request(), [], empty);
        Assert.Equal([new RejectionCode("catalog-empty", null)], empty.Events.OfType<RunRejected>().Single().Codes);

        var generic = new Recorder();
        TrainingProgramGenerator.Generate(Request(), Real.Select(c => c == Real.First() ? c with { RequiredEquipment = ["machine"] } : c).ToArray(), generic);
        Assert.Equal([new RejectionCode("equipment-generic-machine", Real.First().ExerciseId)], generic.Events.OfType<RunRejected>().Single().Codes);
    }

    [Fact]
    public void ThePoolDiscardCarriesItsFinerCauseWhenTheGeneratorKnowsIt_AndNullWhenItDoesNot()
    {
        var catalog = CatalogWith(
            Squat("sq-ok", 90), Squat("sq-need", 99, "test-rig"), Squat("sq-adv", 98) with { MinimumExperience = TrainingExperience.Advanced },
            Squat("sq-no", 97), Squat("sq-draft", 96) with { IsReviewed = false },
            Squat("sq-goal", 95) with { SuitableGoals = [TrainingGoal.Strength] });
        var run = Observe(catalog, Request(excluded: ["sq-no"]));
        var pool = run.Events.OfType<PatternPoolObserved>().First(e => e.Attempt == run.Attempt && e.Pattern == TrainingMovementPattern.Squat);
        PoolEntry Entry(string id) => pool.Entries.Single(e => e.ExerciseId == id);

        Assert.Equal(("MissingEquipment", "test-rig"), (Entry("sq-need").DiscardedBy, Entry("sq-need").DetailCode));
        Assert.Equal(("ExperienceTooHigh", "Advanced"), (Entry("sq-adv").DiscardedBy, Entry("sq-adv").DetailCode));
        Assert.Equal(("Excluded", null), (Entry("sq-no").DiscardedBy, Entry("sq-no").DetailCode));
        Assert.Equal(("NotReviewed", null), (Entry("sq-draft").DiscardedBy, Entry("sq-draft").DetailCode));
        Assert.Equal("GoalMismatch", Entry("sq-goal").DiscardedBy);
        Assert.Null(Entry("sq-goal").DetailCode);
        Assert.Null(Entry("sq-ok").DiscardedBy);
        Assert.Null(Entry("sq-ok").DetailCode);
    }

    // ------------------------------------------------------------------------------------------------------------------ invariants over many real runs

    public static IEnumerable<object[]> Grid() =>
        from goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength }
        from level in new[] { TrainingExperience.Beginner, TrainingExperience.Intermediate }
        from seed in new[] { 1, 7 }
        from rotation in new int?[] { null, 2 }
        select new object[] { goal, level, seed, rotation };

    [Theory]
    [MemberData(nameof(Grid))]
    public void TheDecisionEventsOfARealRunAgreeWithEachOtherAndWithThePlan(TrainingGoal goal, TrainingExperience level, int seed, int? rotation)
    {
        var request = new TrainingProgramGenerationRequest(goal, level, new DateOnly(2026, 11, 16), 4, Days, 60, Material, [], RotationIndex: rotation, SelectionSeed: seed);
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(request, Real, recorder);
        Assert.True(result.Succeeded);
        var events = recorder.Events;
        Assert.Equal(Enumerable.Range(1, events.Count), events.Select(e => e.Seq));
        var planned = result.Prescription!.Sessions.SelectMany(s => s.Exercises).Select(e => e.ExerciseId).ToHashSet();
        var catalogIds = Real.Select(c => c.ExerciseId).ToHashSet();

        foreach (var attempt in events.OfType<BuildStarted>().Select(b => b.Attempt))
        {
            var opened = events.OfType<GapOpened>().Where(e => e.Attempt == attempt).ToArray();
            var resolved = events.OfType<GapResolved>().Where(e => e.Attempt == attempt).ToArray();
            Assert.Equal(opened.Select(o => o.GapId), resolved.Select(r => r.GapId));
            foreach (var end in resolved)
            {
                var inGap = events.Where(e => e.Attempt == attempt && GapOf(e) == end.GapId).ToArray();
                Assert.Equal(inGap.Select(e => e.Seq).Order(), inGap.Select(e => e.Seq));    // the gap's events come in the order they happened
                Assert.All(end.Considered, id => Assert.Contains(id, catalogIds));
                Assert.All(end.Losers, l => Assert.True(SelectionRuleCatalog.Allows(l.RuleId, l.Disposition), $"{l.RuleId}/{l.Disposition}"));
                if (end.Outcome is GapOutcome.Chosen or GapOutcome.Substituted)
                {
                    Assert.Contains(end.SelectedId!, end.Considered);
                    Assert.Equal(end.Considered.Order(), end.Losers.Select(l => l.ExerciseId).Append(end.SelectedId!).Order());
                    if (attempt == events.OfType<ResultReturned>().Single().Attempt) Assert.Contains(end.SelectedId!, planned);
                    if (end.DecisiveState == ObservationState.Observed)
                        Assert.Contains(end.DecisiveCriterion, SelectionDecisiveCriteria.Names);
                }
                else Assert.Null(end.SelectedId);
                var steps = inGap.OfType<CandidatesEvaluated>().ToArray();
                var open = opened.Single(o => o.GapId == end.GapId);
                var previous = open.PoolSize;
                foreach (var step in steps)
                {
                    Assert.Equal(previous, step.Survivors.Count + step.Removed.Count);       // conservation: nobody appears or vanishes
                    previous = step.Survivors.Count;
                }
                foreach (var window in inGap.OfType<WindowApplied>())
                {
                    Assert.Equal(window.Members.Count + window.Outside.Count, end.Considered.Count);
                    Assert.Contains(end.SelectedId!, window.Members);
                }
                foreach (var ordering in inGap.OfType<OrderingApplied>())
                    Assert.All(ordering.Rows.Skip(1), r => Assert.True(r.SeparatedBy >= 0 && r.SeparatedBy <= (ordering.OrderingId == "ORD.POOL" ? 2 : 14)));
            }
            foreach (var c in events.OfType<AttemptsCompared>().Where(e => e.Attempt == attempt))
                Assert.Equal(c.KeptQuadricepsSets - c.PreferredQuadricepsSets >= c.Threshold, c.Kept);
        }
    }

    [Theory]
    [MemberData(nameof(Grid))]
    public void ObservingTheDecisionsDoesNotChangeThePlanTheErrorsOrTheCandidatesTheCallerOwns(TrainingGoal goal, TrainingExperience level, int seed, int? rotation)
    {
        var request = new TrainingProgramGenerationRequest(goal, level, new DateOnly(2026, 11, 16), 4, Days, 60, Material, ["push-up"], RotationIndex: rotation, SelectionSeed: seed);
        var catalog = Real.ToArray();
        var before = JsonSerializer.Serialize(catalog, Json);
        var requestBefore = JsonSerializer.Serialize(request, Json);
        var observed = TrainingProgramGenerator.Generate(request, catalog, new Recorder());
        var plain = TrainingProgramGenerator.Generate(request, catalog);

        Assert.Equal(Canonical(plain), Canonical(observed));
        Assert.Equal(before, JsonSerializer.Serialize(catalog, Json));
        Assert.Equal(requestBefore, JsonSerializer.Serialize(request, Json));
    }

    [Fact]
    public void ConcurrentRunsAndARunInsideAnObserverKeepTheirOwnGapsAndSequence()
    {
        var results = new Recorder[8];
        Parallel.For(0, results.Length, i =>
        {
            results[i] = new Recorder();
            TrainingProgramGenerator.Generate(Request(seed: i), Real, results[i]);
        });
        foreach (var r in results)
        {
            Assert.Equal(Enumerable.Range(1, r.Events.Count), r.Events.Select(e => e.Seq));
            Assert.Equal(r.Events.OfType<GapOpened>().Select(e => e.GapId), r.Events.OfType<GapResolved>().Select(e => e.GapId));
        }

        var outer = new Reentrant();
        TrainingProgramGenerator.Generate(Request(seed: 5), Real, outer);
        Assert.Equal(Enumerable.Range(1, outer.Events.Count), outer.Events.Select(e => e.Seq));
        Assert.Equal(outer.Inner.Events.Select(e => e.GetType()), outer.Events.Select(e => e.GetType()));
    }

    private sealed class Reentrant : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public Recorder Inner { get; } = new();
        private bool _busy;
        public void Observe(SelectionEvent e)
        {
            Events.Add(e);
            if (e is GapOpened && !_busy)
            {
                _busy = true;
                TrainingProgramGenerator.Generate(Request(seed: 5), Real, Inner);
            }
        }
    }
}
