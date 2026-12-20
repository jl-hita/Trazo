using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.UnitTests.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F5.2, delivery 5: FIDELITY of the accessory-slot events. Oracles: literals from hand-built accessory pools (clones of one real chest isolation, so the only differences
/// are the ones the test writes), one-input counterfactuals checked against the returned plan, facts of the catalog itself (never the generator's own predicates),
/// and invariants between the events and the F5.1 events of the same run.
/// </summary>
public sealed class SelectionAccessoryFidelityTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();
    private static readonly DayOfWeek[] Days = [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday];
    private static readonly string[] Material = ["barbell", "squat-rack", "bench", "dumbbell", "cable", "pull-up-bar", "leg-press-machine"];
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };
    private static readonly TrainingExerciseCandidate Template = Real.Single(c => c.ExerciseId == "cable-fly");

    private sealed class Recorder : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent e) => Events.Add(e);
    }

    private static TrainingExerciseCandidate Chest(string id, int priority) => Template with { ExerciseId = id, Name = id, SelectionPriority = priority };

    /// <summary>The real catalog without any accessory, plus the given ones: the accessory pool is then exactly what the test wrote.</summary>
    private static IReadOnlyCollection<TrainingExerciseCandidate> CatalogWith(params TrainingExerciseCandidate[] accessories) =>
        Real.Where(c => c.MovementPattern != TrainingMovementPattern.Accessory).Concat(accessories).ToArray();

    private static TrainingProgramGenerationRequest Request(string[]? excluded = null, string[]? material = null, TrainingExperience level = TrainingExperience.Intermediate,
        int minutes = 60, string[]? previous = null, int seed = 3, TrainingGoal goal = TrainingGoal.Hypertrophy) =>
        new(goal, level, new DateOnly(2026, 11, 16), 4, Days, minutes, material ?? Material, excluded ?? [], PreviousBlockExerciseIds: previous, SelectionSeed: seed);

    private sealed record Observed(TrainingProgramGenerationResult Result, IReadOnlyList<SelectionEvent> Events)
    {
        public int Attempt => Events.OfType<ResultReturned>().Single().Attempt;
        public GapOpened Opened(int session, int place) => Events.OfType<GapOpened>().Single(e => e.Attempt == Attempt && e.GapId == $"a{Attempt}/u0/s{session}/acc{place}");
        public GapResolved Resolved(int session, int place) => Events.OfType<GapResolved>().Single(e => e.Attempt == Attempt && e.GapId == $"a{Attempt}/u0/s{session}/acc{place}");
        public IEnumerable<T> Of<T>(GapOpened gap) where T : SelectionEvent => Events.OfType<T>().Where(e => e.Attempt == Attempt && GapOf(e) == gap.GapId);
        public IEnumerable<CandidatesEvaluated> Steps(int session, int place) => Of<CandidatesEvaluated>(Opened(session, place));
        public IEnumerable<string> Planned(int session) => Result.Prescription!.Sessions.Where(s => s.WeekNumber == 1).ElementAt(session).Exercises.Select(e => e.ExerciseId);
    }

    private static string? GapOf(SelectionEvent e) => e switch
    {
        GapOpened x => x.GapId, GapResolved x => x.GapId, OrderingApplied x => x.GapId, CandidatesEvaluated x => x.GapId, Reordered x => x.GapId, _ => null
    };

    private static Observed Observe(IReadOnlyCollection<TrainingExerciseCandidate> catalog, TrainingProgramGenerationRequest request)
    {
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(request, catalog, recorder);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(Canonical(TrainingProgramGenerator.Generate(request, catalog)), Canonical(result));
        return new Observed(result, recorder.Events);
    }

    private static string Canonical(TrainingProgramGenerationResult r) => JsonSerializer.Serialize(new { r.Prescription, r.Errors }, Json);

    private static IReadOnlyCollection<TrainingExerciseCandidate> Three() => CatalogWith(Chest("acc-a", 90), Chest("acc-b", 80), Chest("acc-c", 40));

    // ------------------------------------------------------------------------------------------------------------------ opportunities

    [Fact]
    public void EachAccessorySlotOpensOneGapWithItsKindReasonAndPoolSize_ManualLiterals()
    {
        var run = Observe(Three(), Request());
        // A 60-minute full-body hypertrophy session has two regular slots, then the arms slot, then the lateral and the rear ones (what the F5.1 events also say).
        var kinds = run.Events.OfType<AccessoryRanked>().Where(e => e.Attempt == run.Attempt && e.Session == 0).Select(e => e.SlotKind).ToArray();
        Assert.Equal(["Regular", "Regular", "Arms", "Lateral", "Rear"], kinds);
        Assert.Equal(kinds, Enumerable.Range(0, 5).Select(i => run.Opened(0, i).SlotKind!));
        Assert.Equal(["SlotsByDuration", "SlotsByDuration", "ArmSlot", "LateralSlot", "RearSlot"], Enumerable.Range(0, 5).Select(i => run.Opened(0, i).Reason!));
        var gap = run.Opened(0, 0);
        Assert.Equal(GapKind.Accessory, gap.Kind);
        Assert.Equal("AccessoryPool", gap.Origin);
        Assert.Equal(3, gap.PoolSize);                  // the three accessories the test wrote
        Assert.Null(gap.Pattern);
        Assert.Equal(0, gap.Session);
        Assert.Equal(0, gap.Place);
    }

    [Fact]
    public void ThePoolOfARealCatalogIsItsAccessoriesAndNothingElse_CatalogFactOracle()
    {
        var run = Observe(Real, Request());
        Assert.Equal(Real.Count(c => c.MovementPattern == TrainingMovementPattern.Accessory), run.Opened(0, 0).PoolSize);
    }

    [Fact]
    public void EveryOpenedGapEndsOnce_AndTheSelectedExerciseIsTheOneTheF51EventReports()
    {
        var run = Observe(Real, Request());
        var a = run.Attempt;
        var opened = run.Events.OfType<GapOpened>().Where(e => e.Attempt == a && e.Kind == GapKind.Accessory).ToArray();
        var resolved = run.Events.OfType<GapResolved>().Where(e => e.Attempt == a && e.GapId.Contains("/acc")).ToArray();
        Assert.Equal(opened.Select(o => o.GapId), resolved.Select(r => r.GapId));
        Assert.All(opened, o => Assert.True(o.Seq < resolved.Single(r => r.GapId == o.GapId).Seq));
        // The F5.1 events of the same slots: one AccessoryChosen per evaluated slot, in the same order, naming the same exercise.
        var chosen = run.Events.OfType<AccessoryChosen>().Where(e => e.Attempt == a).Select(e => e.ExerciseId).ToArray();
        Assert.Equal(chosen, resolved.Where(r => r.DetailCode != "RegularSlotsExhausted").Select(r => r.SelectedId).ToArray());
    }

    [Fact]
    public void ARegularSlotAfterAnEmptyOneIsOpenedAndSkippedWithoutEvaluating_NoEventIsInvented()
    {
        // With one accessory in the world, the second regular slot finds nothing (the chest is covered) and the regular slots are exhausted: the third regular slot
        // of a longer session is opened and skipped, with no pool, no stage and no ordering.
        var run = Observe(Three(), Request(minutes: 90));
        var skipped = run.Events.OfType<GapResolved>().Where(e => e.Attempt == run.Attempt && e.DetailCode == "RegularSlotsExhausted").ToArray();
        Assert.NotEmpty(skipped);
        foreach (var end in skipped)
        {
            Assert.Equal(GapOutcome.Skipped, end.Outcome);
            Assert.Null(end.SelectedId);
            var gap = run.Events.OfType<GapOpened>().Single(e => e.Attempt == run.Attempt && e.GapId == end.GapId);
            Assert.Equal(0, gap.PoolSize);
            Assert.Empty(run.Events.Where(e => e.Attempt == run.Attempt && GapOf(e) == end.GapId && e is CandidatesEvaluated or OrderingApplied));
        }
    }

    // ------------------------------------------------------------------------------------------------------------------ candidates and discards

    [Fact]
    public void AnAccessoryAlreadyInTheSessionIsRemovedFromTheNextSlot_AndTheMuscleCoveredIsTheNextCause_ManualLiterals()
    {
        var run = Observe(Three(), Request());
        Assert.Equal("acc-a", run.Resolved(0, 0).SelectedId);
        var steps = run.Steps(0, 1).ToArray();
        // Step A-F08 takes the accessory the session already has; the other two (same primary muscle, already trained by that accessory) leave at A-F11.
        Assert.Equal(["A-F08", "A-F11"], steps.Select(s => s.StageId));
        Assert.Equal(["acc-a"], steps[0].Removed.Select(r => r.ExerciseId));
        Assert.Equal((SelectionDisposition.ExcludedByHardFilter, "A-F08"), (steps[0].Removed[0].Disposition, steps[0].Removed[0].RuleId));
        Assert.Equal(["acc-b", "acc-c"], steps[0].Survivors);
        Assert.Equal(["acc-b", "acc-c"], steps[1].Removed.Select(r => r.ExerciseId));
        Assert.All(steps[1].Removed, r => Assert.Equal(SelectionDisposition.CannotCoverGap, r.Disposition));
        Assert.Empty(steps[1].Survivors);
        var end = run.Resolved(0, 1);
        Assert.Equal(GapOutcome.NoneAvailable, end.Outcome);
        Assert.Equal("NoCandidate", end.DetailCode);
        Assert.Null(end.SelectedId);
        Assert.Empty(end.Considered);
        Assert.Empty(run.Of<OrderingApplied>(run.Opened(0, 1)));   // nothing left to order: no ordering is reported
        Assert.Equal(["acc-a"], run.Planned(0).Where(id => id.StartsWith("acc-")));
    }

    [Fact]
    public void TheCauseOfAnAdmissionDiscardIsThePoolFamilyWithItsQualifier_CatalogFactOracle()
    {
        var run = Observe(Real, Request(excluded: ["dumbbell-curl"], material: ["dumbbell", "bench"], level: TrainingExperience.Beginner));
        var removed = run.Steps(0, 0).Where(s => s.StageId == "A-F03").SelectMany(s => s.Removed).ToArray();
        var level = TrainingExperience.Beginner;
        Assert.NotEmpty(removed);
        foreach (var r in removed)
        {
            var exercise = Real.Single(c => c.ExerciseId == r.ExerciseId);
            Assert.Equal(SelectionDisposition.ExcludedByHardFilter, r.Disposition);
            switch (r.DetailCode)
            {
                case "NotReviewed": Assert.False(exercise.IsReviewed || exercise.IsOwnedByCurrentProfessional); Assert.Null(r.Qualifier); break;
                case "GoalMismatch": Assert.Null(r.Qualifier); break;
                case "ExperienceTooHigh": Assert.True(exercise.MinimumExperience > level); Assert.Equal(exercise.MinimumExperience.ToString(), r.Qualifier); break;
                case "MissingEquipment":
                    Assert.Contains(r.Qualifier, exercise.RequiredEquipment); Assert.DoesNotContain(r.Qualifier!, new[] { "dumbbell", "bench" }); break;
                case "Excluded": Assert.Equal("dumbbell-curl", r.ExerciseId); Assert.Null(r.Qualifier); break;
                default: Assert.Fail($"unexpected cause {r.DetailCode}"); break;
            }
        }
        Assert.Contains(removed, r => r.DetailCode == "MissingEquipment");
        Assert.Contains(removed, r => r is { DetailCode: "Excluded", ExerciseId: "dumbbell-curl" });
    }

    [Fact]
    public void RemovingTheCauseBringsTheCandidateBack_Counterfactual()
    {
        var blocked = Observe(Three(), Request(excluded: ["acc-a"]));
        var removed = blocked.Steps(0, 0).Single(s => s.StageId == "A-F03").Removed.Single();
        Assert.Equal(("acc-a", "Excluded"), (removed.ExerciseId, removed.DetailCode));
        Assert.Equal(3, blocked.Opened(0, 0).PoolSize);                   // the pool is what the catalog offers; the exclusion acts after it
        Assert.Equal("acc-b", blocked.Resolved(0, 0).SelectedId);
        Assert.Contains("acc-b", blocked.Planned(0));
        Assert.DoesNotContain("acc-a", blocked.Planned(0));
        var free = Observe(Three(), Request());
        Assert.Empty(free.Steps(0, 0));
        Assert.Equal("acc-a", free.Resolved(0, 0).SelectedId);
    }

    // ------------------------------------------------------------------------------------------------------------------ orderings and decisive criterion

    [Fact]
    public void TheChainOrdersByPriorityWhenEverythingElseIsEqual_AndNamesTheKeyThatSeparated_ManualLiterals()
    {
        var run = Observe(Three(), Request());
        var ordering = run.Of<OrderingApplied>(run.Opened(0, 0)).Single();

        Assert.Equal("ORD.ACC", ordering.OrderingId);
        Assert.Equal(["acc-a", "acc-b", "acc-c"], ordering.Rows.Select(r => r.ExerciseId));
        Assert.All(ordering.Rows, r => Assert.Equal(15, r.Values.Count));
        Assert.Equal(["90", "80", "40"], ordering.Rows.Select(r => r.Values[9]));   // key 10: the curated priority (nothing was used by a previous block)
        Assert.Equal(["acc-a", "acc-b", "acc-c"], ordering.Rows.Select(r => r.Values[14]));
        Assert.Equal([null, 9, 9], ordering.Rows.Select(r => r.SeparatedBy));
        // The key values agree with SelectionOrderings (the ids of the keys are the ones the catalog defines).
        Assert.Equal(15, SelectionOrderings.KeysOf("ORD.ACC")!.Count);
        var end = run.Resolved(0, 0);
        Assert.Equal(("A-O05", "IntrinsicPriority"), (end.DecisiveRuleId, end.DecisiveCriterion));
        Assert.Equal(GapOutcome.Chosen, end.Outcome);
        Assert.Equal("AddedToSession", end.Via);
        Assert.Equal(["acc-b", "acc-c"], end.Losers.Select(l => l.ExerciseId));
        Assert.All(end.Losers, l => Assert.Equal((SelectionDisposition.LostByOrdering, "A-O05", (int?)9), (l.Disposition, l.RuleId, l.DecidedByKey)));
    }

    [Fact]
    public void WhatThePreviousBlockUsedGivesWayAndTheDecisionIsARenewal_Counterfactual()
    {
        // acc-a (90) was used by the previous block: it is lowered by 21 for the ordering (90 -> 69), so acc-b (80) goes first.
        var run = Observe(Three(), Request(previous: ["acc-a"]));
        var ordering = run.Of<OrderingApplied>(run.Opened(0, 0)).Single();
        Assert.Equal(["acc-b", "acc-a", "acc-c"], ordering.Rows.Select(r => r.ExerciseId));
        Assert.Equal(["80", "69", "40"], ordering.Rows.Select(r => r.Values[9]));
        Assert.Equal("acc-b", run.Resolved(0, 0).SelectedId);
        Assert.Contains("acc-b", run.Planned(0));
        var end = run.Resolved(0, 0);
        Assert.Equal(("A-O05", "Rotation"), (end.DecisiveRuleId, end.DecisiveCriterion));   // the previous block's exercise is involved: a renewal
        // Without the previous block the plan chooses acc-a.
        Assert.Equal("acc-a", Observe(Three(), Request()).Resolved(0, 0).SelectedId);
    }

    [Fact]
    public void TwoEquivalentAccessoriesAreSeparatedByTheSeedTieBreakAndTheSeedIsNotExposed()
    {
        var catalog = CatalogWith(Chest("acc-a", 90), Chest("acc-b", 90));
        var run = Observe(catalog, Request(seed: 3));
        var rows = run.Of<OrderingApplied>(run.Opened(0, 0)).Single().Rows;
        Assert.Equal(13, rows[1].SeparatedBy);                                    // the tie-break key, index 13
        Assert.True(uint.Parse(rows[0].Values[13]) < uint.Parse(rows[1].Values[13]));
        var end = run.Resolved(0, 0);
        Assert.Equal(rows[0].ExerciseId, end.SelectedId);
        Assert.Equal(("T-02", "TieBreak"), (end.DecisiveRuleId, end.DecisiveCriterion));
        Assert.Equal((SelectionDisposition.LostByTieBreak, "T-02"), (end.Losers.Single().Disposition, end.Losers.Single().RuleId));
        // Another seed may choose the other exercise; the plan follows the event either way.
        var other = Observe(catalog, Request(seed: 11));
        Assert.Equal(other.Of<OrderingApplied>(other.Opened(0, 0)).Single().Rows[0].ExerciseId, other.Resolved(0, 0).SelectedId);
        Assert.Contains(other.Resolved(0, 0).SelectedId!, other.Planned(0));
        Assert.DoesNotContain(rows.SelectMany(r => r.Values), v => v == "3");   // the seed itself is nowhere in the rows
    }

    [Fact]
    public void AReorderedCandidateIsReportedWithItsRuleAndWinsBecauseOfIt_RealCatalog()
    {
        // In a real run a lateral raise jumps a leg curl (A-R02): the event says who moved, from where, and the chosen exercise is that one.
        var run = Observe(Real, Request());
        var moved = run.Events.OfType<Reordered>().Where(e => e.Attempt == run.Attempt).ToArray();
        Assert.NotEmpty(moved);
        foreach (var m in moved)
        {
            Assert.Equal(0, m.To);                                                  // A-R02 / A-R03 move one exercise to the front
            Assert.True(m.From > 0);
            var end = run.Events.OfType<GapResolved>().Single(e => e.Attempt == run.Attempt && e.GapId == m.GapId);
            Assert.Equal(m.RuleId, end.DecisiveRuleId);
            Assert.Equal("MuscleCoverage", end.DecisiveCriterion);
            Assert.Equal(m.ExerciseId, end.Considered[0]);
        }
        // The first accessory slot of the first session: the week lacks its lateral raise while the hamstrings' first call (a curl) leads the chain, so the raise jumps
        // the curl (rule A-R02, "lateral raise before a second hamstring curl"). Counterfactual: without that raise in the pool nothing is reordered and the curl is chosen.
        var jump = Assert.Single(moved, m => m.GapId == run.Opened(0, 0).GapId);
        Assert.Equal(("A-R02", "lateral-raise"), (jump.RuleId, jump.ExerciseId));
        Assert.Equal("lateral-raise", run.Resolved(0, 0).SelectedId);
        var without = Observe(Real.Where(c => c.ExerciseId != "lateral-raise").ToArray(), Request());
        Assert.DoesNotContain(without.Events.OfType<Reordered>(), m => m.GapId == without.Opened(0, 0).GapId && m.RuleId == "A-R02" && m.ExerciseId == "lateral-raise");
    }

    [Fact]
    public void ASlotThatTriedCandidatesBeforeTheChosenOneRecordsThemAsNotFitting_DirectOnTheTrace()
    {
        // The generator never lets the real catalog reach this path with a chosen exercise behind one that did not fit, so the trace is driven directly:
        // first x did not fit, y was chosen, z is behind it.
        var recorder = new Recorder();
        var run = SelectionRun.Start(recorder)!;
        var trace = new AccessoryTrace(new SelectionWatch(run, 1), 0, "Cuerpo completo A", 0);
        string[] keys = ["false", "false", "false", "false", "false", "0", "false", "false", "5", "50", "2", "false", "false", "1"];
        trace.Open("Regular", 3, "SlotsByDuration");
        trace.Ordered([("x", [.. keys, "x"]), ("y", [.. keys.Select((k, i) => i == 8 ? "4" : k), "y"]), ("z", [.. keys.Select((k, i) => i == 8 ? "3" : k), "z"])]);
        trace.Resolve(["x", "y", "z"], "y", _ => false);

        var end = recorder.Events.OfType<GapResolved>().Single();
        Assert.Equal("y", end.SelectedId);
        Assert.Equal("FirstThatFitsTheSessionTime", end.DetailCode);
        Assert.Equal((SelectionDisposition.DidNotFit, "A-C01", (int?)null), (end.Losers.Single(l => l.ExerciseId == "x").Disposition, end.Losers.Single(l => l.ExerciseId == "x").RuleId, end.Losers.Single(l => l.ExerciseId == "x").DecidedByKey));
        var z = end.Losers.Single(l => l.ExerciseId == "z");
        Assert.Equal((SelectionDisposition.LostByOrdering, "A-O04", (int?)8), (z.Disposition, z.RuleId, z.DecidedByKey));   // key 9 (index 8) is the deficit score
        Assert.Equal(("A-O04", "MuscleCoverage"), (end.DecisiveRuleId, end.DecisiveCriterion));                            // the key that separated y from z
    }

    // ------------------------------------------------------------------------------------------------------------------ selection and incorporation

    [Fact]
    public void ASelectedAccessoryIsInTheDraftSessionAtSelectionAndInThePlanBecauseTheBuildKeptIt()
    {
        var run = Observe(Real, Request());
        var finished = run.Events.OfType<BuildFinished>().Single(e => e.Attempt == run.Attempt);
        var selected = run.Events.OfType<GapResolved>().Where(e => e.Attempt == run.Attempt && e.GapId.Contains("/acc") && e.SelectedId is not null).ToArray();
        Assert.NotEmpty(selected);
        Assert.All(selected, e => Assert.Equal("AddedToSession", e.Via));
        // The distinction: selection is an event of the slot; being in the plan is the build's final list (BuildFinished) and the returned prescription.
        var planned = run.Result.Prescription!.Sessions.SelectMany(s => s.Exercises).Select(e => e.ExerciseId).ToHashSet();
        Assert.Equal(planned.OrderBy(x => x), finished.ExerciseIds.Distinct().OrderBy(x => x));
        Assert.All(selected, e => Assert.Contains(e.SelectedId!, planned));
    }

    [Fact]
    public void WhenNoCandidateFitsTheSessionTimeTheSlotEndsWithoutAChoiceAndEveryoneDidNotFit()
    {
        // The shortest dense strength session: the compound lifts already fill it.
        var run = Observe(Real, Request(minutes: 35, goal: TrainingGoal.Strength) with { Density = new TrainingDensityRequest(true) });
        var ends = run.Events.OfType<GapResolved>().Where(e => e.Attempt == run.Attempt && e.GapId.Contains("/acc") && e.DetailCode == "NoCandidateFitsTheSessionTime").ToArray();
        Assert.NotEmpty(ends);
        foreach (var end in ends)
        {
            Assert.Equal(GapOutcome.NoneAvailable, end.Outcome);
            Assert.Null(end.SelectedId);
            Assert.Null(end.Via);                                    // nothing was added to the session
            Assert.NotEmpty(end.Losers);
            Assert.All(end.Losers, l => Assert.Equal((SelectionDisposition.DidNotFit, "A-C01"), (l.Disposition, l.RuleId)));
            Assert.Equal(end.Considered.Order(), end.Losers.Select(l => l.ExerciseId).Order());
        }
        Assert.DoesNotContain(run.Planned(0), id => ends.Select(e => e.GapId).Any() && Real.Any(c => c.ExerciseId == id && c.MovementPattern == TrainingMovementPattern.Accessory && ends.SelectMany(x => x.Considered).Contains(id)));
    }

    // ------------------------------------------------------------------------------------------------------------------ invariants over real runs

    public static IEnumerable<object[]> Grid() =>
        from goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength }
        from level in new[] { TrainingExperience.Beginner, TrainingExperience.Intermediate }
        from minutes in new[] { 40, 60, 90 }
        from previous in new[] { false, true }
        select new object[] { goal, level, minutes, previous };

    [Theory]
    [MemberData(nameof(Grid))]
    public void TheAccessoryEventsOfARealRunAgreeWithEachOtherAndWithThePlan(TrainingGoal goal, TrainingExperience level, int minutes, bool previous)
    {
        var first = TrainingProgramGenerator.Generate(Request(goal: goal, level: level, minutes: minutes), Real);
        Assert.True(first.Succeeded);
        var prev = previous ? first.Prescription!.Sessions.SelectMany(s => s.Exercises).Select(e => e.ExerciseId).Distinct().ToArray() : null;
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(Request(goal: goal, level: level, minutes: minutes, previous: prev), Real, recorder);
        Assert.True(result.Succeeded);
        var events = recorder.Events;
        Assert.Equal(Enumerable.Range(1, events.Count), events.Select(e => e.Seq));
        var returned = events.OfType<ResultReturned>().Single().Attempt;
        var planned = result.Prescription!.Sessions.SelectMany(s => s.Exercises).Select(e => e.ExerciseId).ToHashSet();
        var catalogIds = Real.Select(c => c.ExerciseId).ToHashSet();

        foreach (var open in events.OfType<GapOpened>().Where(e => e.Kind == GapKind.Accessory))
        {
            var inGap = events.Where(e => e.Attempt == open.Attempt && GapOf(e) == open.GapId).ToArray();
            var end = Assert.Single(inGap.OfType<GapResolved>());
            Assert.Equal(inGap.Select(e => e.Seq).Order(), inGap.Select(e => e.Seq));
            Assert.Equal(open.Seq, inGap[0].Seq);
            Assert.Equal(end.Seq, inGap[^1].Seq);
            Assert.All(end.Considered, id => Assert.Contains(id, catalogIds));
            Assert.All(end.Losers, l => Assert.True(SelectionRuleCatalog.Allows(l.RuleId, l.Disposition), $"{l.RuleId}/{l.Disposition}"));
            var previousSurvivors = open.PoolSize;
            foreach (var step in inGap.OfType<CandidatesEvaluated>())
            {
                Assert.Equal(previousSurvivors, step.Survivors.Count + step.Removed.Count);
                previousSurvivors = step.Survivors.Count;
                Assert.All(step.Removed, r => Assert.True(SelectionRuleCatalog.Allows(r.RuleId, r.Disposition), $"{r.RuleId}/{r.Disposition}"));
                Assert.All(step.Removed, r => Assert.Equal(step.StageId, r.RuleId));
                Assert.Empty(step.Survivors.Intersect(step.Removed.Select(r => r.ExerciseId)));
            }
            foreach (var ordering in inGap.OfType<OrderingApplied>())
            {
                Assert.Equal(previousSurvivors, ordering.Rows.Count);                       // the chain orders exactly the survivors
                Assert.Equal(inGap.OfType<CandidatesEvaluated>().LastOrDefault()?.Survivors.Order() ?? ordering.Rows.Select(r => r.ExerciseId).Order(), ordering.Rows.Select(r => r.ExerciseId).Order());
                Assert.All(ordering.Rows.Skip(1), r => Assert.InRange(r.SeparatedBy ?? -2, 0, 14));
                // SeparatedBy is recomputable from the values.
                for (var i = 1; i < ordering.Rows.Count; i++)
                {
                    var a = ordering.Rows[i - 1].Values; var b = ordering.Rows[i].Values;
                    Assert.Equal(Enumerable.Range(0, 15).First(k => a[k] != b[k]), ordering.Rows[i].SeparatedBy);
                }
            }
            if (end.Outcome == GapOutcome.Chosen)
            {
                Assert.Contains(end.SelectedId!, end.Considered);
                Assert.Equal(end.Considered.Order(), end.Losers.Select(l => l.ExerciseId).Append(end.SelectedId!).Order());
                Assert.Contains(end.DecisiveCriterion ?? "Undeclared", SelectionDecisiveCriteria.Names);
                if (open.Attempt == returned) Assert.Contains(end.SelectedId!, planned);
            }
            else Assert.Null(end.SelectedId);
        }
    }

    [Theory]
    [MemberData(nameof(Grid))]
    public void ObservingTheAccessoriesChangesNeitherThePlanNorTheInputs(TrainingGoal goal, TrainingExperience level, int minutes, bool previous)
    {
        var request = Request(goal: goal, level: level, minutes: minutes, previous: previous ? ["cable-curl", "lateral-raise"] : null, excluded: ["face-pull"]);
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
    public void AnObserverThatThrowsOnAnAccessoryEventChangesNothingAndConcurrentRunsKeepTheirOwnGaps()
    {
        var request = Request();
        var plain = Canonical(TrainingProgramGenerator.Generate(request, Real));
        Assert.Equal(plain, Canonical(TrainingProgramGenerator.Generate(request, Real, new Thrower())));
        var recorders = new Recorder[6];
        Parallel.For(0, recorders.Length, i =>
        {
            recorders[i] = new Recorder();
            TrainingProgramGenerator.Generate(Request(seed: i), Real, recorders[i]);
        });
        foreach (var r in recorders)
        {
            Assert.Equal(Enumerable.Range(1, r.Events.Count), r.Events.Select(e => e.Seq));
            var acc = r.Events.OfType<GapOpened>().Where(e => e.Kind == GapKind.Accessory).Select(e => e.GapId);
            Assert.Equal(acc, r.Events.OfType<GapResolved>().Where(e => e.GapId.Contains("/acc")).Select(e => e.GapId));
        }
    }

    private sealed class Thrower : ISelectionObserver
    {
        public void Observe(SelectionEvent e)
        {
            if (e is GapOpened { Kind: GapKind.Accessory } or OrderingApplied { OrderingId: "ORD.ACC" } or GapResolved) throw new InvalidOperationException("observer fault");
        }
    }
}
