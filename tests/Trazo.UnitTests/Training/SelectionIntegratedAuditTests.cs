using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.Application.EngineConfig;
using Trazo.UnitTests.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F5.2, integrated audit: guarantees that cross the deliveries and that no single delivery's tests state. They run the REAL generator over a grid of requests and compare the F5.1 events
/// (the ones consumers already read) with the F5.2 events (gaps, orderings, resolutions) of the same run, and the whole trace with the plan that was returned. Expected values are never
/// computed with the generator's own functions: the oracle is always another event or the plan.
/// </summary>
public sealed class SelectionIntegratedAuditTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();
    private static readonly string[] Material = ["barbell", "squat-rack", "bench", "dumbbell", "cable", "pull-up-bar", "leg-press-machine", "kettlebell", "resistance-band"];
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    private sealed class Recorder : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent e) => Events.Add(e);
    }

    private sealed class Thrower : ISelectionObserver
    {
        public void Observe(SelectionEvent e) => throw new InvalidOperationException("observer fault");
    }

    private static IEnumerable<TrainingProgramGenerationRequest> Grid()
    {
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            foreach (var level in new[] { TrainingExperience.Beginner, TrainingExperience.Intermediate, TrainingExperience.Advanced })
                foreach (var days in new[] { new[] { DayOfWeek.Monday, DayOfWeek.Thursday }, new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }, new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday } })
                    foreach (var seed in new[] { 1, 5 })
                        yield return new(goal, level, new DateOnly(2026, 11, 16), 4, days, 60, Material, [], RotationIndex: seed == 5 ? 2 : null, PreviousBlockExerciseIds: null, SelectionSeed: seed);
    }

    private sealed record Observed(TrainingProgramGenerationRequest Request, TrainingProgramGenerationResult Result, IReadOnlyList<SelectionEvent> Events)
    {
        public int Attempt => Events.OfType<ResultReturned>().Single().Attempt;
        public IEnumerable<T> Mine<T>() where T : SelectionEvent => Events.OfType<T>().Where(e => e.Attempt == Attempt);
    }

    private static IEnumerable<Observed> Runs()
    {
        foreach (var request in Grid())
        {
            var recorder = new Recorder();
            var result = TrainingProgramGenerator.Generate(request, Real, recorder);
            if (result.Succeeded) yield return new Observed(request, result, recorder.Events);
        }
    }

    // ---------------------------------------------------------------------------------------------------- F5.1 and F5.2 say the same thing

    [Fact]
    public void TheF51SlotChoiceIsTheF52ResolutionOfTheSameMainGap_InTheSameOrder()
    {
        var runs = 0; var leads = 0;
        foreach (var run in Runs())
        {
            runs++;
            var chosen = run.Mine<SlotChosen>().ToArray();
            var gaps = run.Mine<GapOpened>().Where(g => g.Kind == GapKind.Main).ToArray();
            var ends = run.Mine<GapResolved>().Where(g => gaps.Any(o => o.GapId == g.GapId)).ToDictionary(g => g.GapId);
            Assert.Equal(chosen.Length, gaps.Length);
            for (var i = 0; i < gaps.Length; i++)
            {
                var end = ends[gaps[i].GapId];
                Assert.Equal((chosen[i].Session, chosen[i].Pattern.ToString()), (gaps[i].Session, gaps[i].Pattern));
                Assert.Equal(chosen[i].ExerciseId, end.SelectedId);
                // F5.1 lists the window's members when the slot used a window; F5.2 lists every compatible candidate and says who stayed outside the window.
                var window = run.Mine<WindowApplied>().SingleOrDefault(w => w.GapId == gaps[i].GapId);
                Assert.Equal(window is null ? end.Considered : window.Members, chosen[i].Considered);
                if (window is not null) Assert.Equal(end.Considered.OrderBy(x => x, StringComparer.Ordinal), window.Members.Concat(window.Outside).OrderBy(x => x, StringComparer.Ordinal));
                Assert.Equal(chosen[i].LeadsSession, gaps[i].Leads);
                if (chosen[i].Via == "LeadsSession") leads++;
            }
        }
        Assert.True(runs > 20, "the grid must produce successful runs");
        Assert.True(leads > 0, "at least one request of the grid has a slot that leads the session");
    }

    [Fact]
    public void TheF51AccessoryChoiceIsTheF52ResolutionOfTheSameAccessoryGap()
    {
        var accessories = 0;
        foreach (var run in Runs())
        {
            var chosen = run.Mine<AccessoryChosen>().ToArray();
            var ranked = run.Mine<AccessoryRanked>().ToArray();
            var ends = run.Mine<GapResolved>().ToDictionary(g => g.GapId);
            // A slot skipped because the regular slots of the session are exhausted never reached F5.1, which only speaks of slots that looked for a candidate.
            var gaps = run.Mine<GapOpened>().Where(g => g.Kind == GapKind.Accessory && ends[g.GapId].Outcome != GapOutcome.Skipped).ToArray();
            Assert.Equal(chosen.Length, gaps.Length);
            Assert.Equal(ranked.Length, gaps.Length);
            for (var i = 0; i < gaps.Length; i++)
            {
                accessories++;
                var end = ends[gaps[i].GapId];
                Assert.Equal((chosen[i].Session, chosen[i].SlotKind), (gaps[i].Session, gaps[i].SlotKind));
                Assert.Equal(chosen[i].ExerciseId, end.SelectedId);
                // The F5.1 ranking lists the same candidates the F5.2 ordering ranked, in the same order.
                var ordering = run.Mine<OrderingApplied>().Where(o => o.GapId == gaps[i].GapId && o.OrderingId == SelectionOrderingIds.Accessories).ToArray();
                // F5.1 shows the list after the reorderings; F5.2 the chain before them, and each move as its own event.
                if (ordering.Length == 1)
                {
                    Assert.Equal(ranked[i].Candidates.Select(c => c.ExerciseId).Order(StringComparer.Ordinal), ordering[0].Rows.Select(r => r.ExerciseId).Order(StringComparer.Ordinal));
                    if (!run.Mine<Reordered>().Any(r => r.GapId == gaps[i].GapId))
                        Assert.Equal(ranked[i].Candidates.Select(c => c.ExerciseId), ordering[0].Rows.Select(r => r.ExerciseId));
                }
                Assert.Equal(ranked[i].Candidates.Count, chosen[i].RankedCount);
            }
        }
        Assert.True(accessories > 100);
    }

    [Fact]
    public void TheF51ShortfallRankingIsTheF52OrderingAndItsChoiceIsTheResolution()
    {
        var shortfalls = 0;
        foreach (var run in Runs())
        {
            var ranked = run.Mine<ShortfallRanked>().ToArray();
            var gaps = run.Mine<GapOpened>().Where(g => g.Kind == GapKind.Shortfall).ToArray();
            var ends = run.Mine<GapResolved>().ToDictionary(g => g.GapId);
            Assert.Equal(ranked.Length, gaps.Length);
            for (var i = 0; i < gaps.Length; i++)
            {
                shortfalls++;
                var end = ends[gaps[i].GapId];
                Assert.Equal(ranked[i].Muscle, gaps[i].Muscle);
                Assert.Equal(ranked[i].ChosenExerciseId, end.SelectedId);
                var ordering = run.Mine<OrderingApplied>().Where(o => o.GapId == gaps[i].GapId).ToArray();
                if (ordering.Length == 1) Assert.Equal(ranked[i].Candidates, ordering[0].Rows.Select(r => r.ExerciseId));
            }
        }
        Assert.True(shortfalls > 0, "the grid must reach the shortfall step");
    }

    // ---------------------------------------------------------------------------------------------------- nobody who was offered disappears

    [Fact]
    public void EveryCandidateOfAMainSlotIsTheChoiceALoserOrWasRemovedByAStage_ForDeclaredLiftsToo()
    {
        string[] material = Material;
        var declaredSeen = 0;
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            foreach (var lift in new TrainingMovementPattern?[] { null, TrainingMovementPattern.Hinge, TrainingMovementPattern.Squat, TrainingMovementPattern.HorizontalPush })
                foreach (var days in new[] { new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }, new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday } })
                {
                    var request = new TrainingProgramGenerationRequest(goal, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4, days, 60, material, [],
                        PriorityLifts: lift is null ? null : [lift.Value], SelectionSeed: 3);
                    var recorder = new Recorder();
                    var result = TrainingProgramGenerator.Generate(request, Real, recorder);
                    if (!result.Succeeded) continue;
                    var run = new Observed(request, result, recorder.Events);
                    foreach (var chosen in run.Mine<SlotChosen>())
                    {
                        var gap = run.Mine<GapOpened>().Single(g => g.Kind == GapKind.Main && g.Session == chosen.Session && g.Pattern == chosen.Pattern.ToString() && run.Mine<GapResolved>().Any(e => e.GapId == g.GapId && e.SelectedId == chosen.ExerciseId));
                        var end = run.Mine<GapResolved>().Single(e => e.GapId == gap.GapId);
                        var removedByStage = run.Mine<CandidatesEvaluated>().Where(e => e.GapId == gap.GapId).SelectMany(e => e.Removed.Select(r => r.ExerciseId));
                        var accounted = new HashSet<string>(end.Considered.Concat(end.Losers.Select(l => l.ExerciseId)).Concat(removedByStage), StringComparer.Ordinal);
                        // Everything F5.1 says the slot weighed is accounted for by F5.2: a candidate does not vanish from the trace.
                        Assert.All(chosen.Considered, id => Assert.Contains(id, accounted));
                        if (chosen.Via == "DeclaredLiftSecondExposure")
                        {
                            declaredSeen++;
                            // Those the second exposure left out are named, each with the reduction that built its pool.
                            var left = chosen.Considered.Where(id => id != chosen.ExerciseId).ToArray();
                            Assert.NotEmpty(left);
                            Assert.All(left, id => Assert.Contains(end.Losers, l => l.ExerciseId == id && l.Disposition == SelectionDisposition.ExcludedByReduction && l.RuleId == "M-09"));
                        }
                    }
                }
        Assert.True(declaredSeen > 0, "the grid must reach a declared lift taken for a second exposure");
    }

    [Fact]
    public void ADeclaredLiftTakenForASecondExposureNamesWhoItLeftOut_ManualLiterals()
    {
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday };
        TrainingProgramGenerationRequest Strength(TrainingMovementPattern[]? lifts) =>
            new(TrainingGoal.Strength, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4, days, 60, Material, [], PriorityLifts: lifts, SelectionSeed: 3);
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(Strength([TrainingMovementPattern.Hinge]), Real, recorder);
        var attempt = recorder.Events.OfType<ResultReturned>().Single().Attempt;
        var end = recorder.Events.OfType<GapResolved>().Single(e => e.Attempt == attempt && e.GapId == $"a{attempt}/u0/s2/main3");
        Assert.Equal(("deadlift", "DeclaredLiftSecondExposure", "M-09", "LiftSpecificity"), (end.SelectedId, end.Via, end.DecisiveRuleId, end.DecisiveCriterion));
        Assert.Equal(["deadlift"], end.Considered);
        // F5.1 says the same choice with the whole list the slot held, as it always did.
        var f51 = recorder.Events.OfType<SlotChosen>().Single(e => e.Attempt == attempt && e.Session == 2 && e.Pattern == TrainingMovementPattern.Hinge);
        Assert.Equal(("DeclaredLiftSecondExposure", "deadlift"), (f51.Via, f51.ExerciseId));
        Assert.Equal(["deadlift", "romanian-deadlift", "dumbbell-romanian-deadlift"], f51.Considered);
        Assert.Equal(
            [("romanian-deadlift", SelectionDisposition.ExcludedByReduction, "M-09"), ("dumbbell-romanian-deadlift", SelectionDisposition.ExcludedByReduction, "M-09")],
            end.Losers.Select(l => (l.ExerciseId, l.Disposition, l.RuleId)));
        // The plan agrees: that session trains the deadlift.
        Assert.Contains("deadlift", result.Prescription!.Sessions.Where(s => s.WeekNumber == 1).ElementAt(2).Exercises.Select(e => e.ExerciseId));
        // Without the declared lift the same slot is a leading one and nobody is excluded by that reduction.
        var plain = new Recorder();
        TrainingProgramGenerator.Generate(Strength(null), Real, plain);
        var plainEnd = plain.Events.OfType<GapResolved>().Single(e => e.GapId == $"a{plain.Events.OfType<ResultReturned>().Single().Attempt}/u0/s2/main0");
        Assert.Equal(("LeadsSession", (string?)null), (plainEnd.Via, plainEnd.DecisiveRuleId));   // only the lift itself is left to lead
        Assert.DoesNotContain(plainEnd.Losers, l => l.RuleId == "M-09");
    }

    // ---------------------------------------------------------------------------------------------------- the trace against the plan

    [Fact]
    public void EveryExerciseTheTraceSaysWasChosenInAMainOrAccessorySlotIsInThePlanOfThatSession()
    {
        var checkedChoices = 0;
        foreach (var run in Runs())
        {
            var sessions = run.Result.Prescription!.Sessions.Where(s => s.WeekNumber == 1).ToArray();
            foreach (var gap in run.Mine<GapOpened>().Where(g => g.Kind is GapKind.Main or GapKind.Accessory))
            {
                var end = run.Mine<GapResolved>().Single(e => e.GapId == gap.GapId);
                if (end.SelectedId is null) continue;
                checkedChoices++;
                Assert.Contains(end.SelectedId, sessions[gap.Session].Exercises.Select(e => e.ExerciseId));
            }
        }
        Assert.True(checkedChoices > 200);
    }

    // ---------------------------------------------------------------------------------------------------- the whole trace is well formed

    [Fact]
    public void EveryTraceIsNumberedAndEveryGapOpensOnceAndEndsAtMostOnce()
    {
        foreach (var run in Runs())
        {
            Assert.Equal(Enumerable.Range(1, run.Events.Count), run.Events.Select(e => e.Seq));
            Assert.IsType<RunDeclared>(run.Events[0]);
            Assert.IsType<RunSummary>(run.Events[^1]);
            Assert.Equal(run.Events.Count, ((RunSummary)run.Events[^1]).EventsEmitted);
            var opened = run.Events.OfType<GapOpened>().Select(g => g.GapId).ToArray();
            Assert.Equal(opened.Length, opened.Distinct(StringComparer.Ordinal).Count());
            var ended = run.Events.OfType<GapResolved>().Select(g => g.GapId).ToArray();
            Assert.Equal(ended.Length, ended.Distinct(StringComparer.Ordinal).Count());
            Assert.All(ended, id => Assert.Contains(id, opened));
            // Whatever a stage or ordering says about a gap says it after the gap opened and before it ended.
            foreach (var id in opened)
            {
                var related = run.Events.Where(e => GapIdOf(e) == id).ToArray();
                Assert.IsType<GapOpened>(related[0]);
                var end = related.OfType<GapResolved>().SingleOrDefault();
                if (end is not null) Assert.Same(end, related[^1]);
            }
            foreach (var evaluated in run.Events.OfType<CandidatesEvaluated>())
                Assert.Contains(evaluated.StageId, SelectionRuleCatalog.All.Select(r => r.Id));
        }
    }

    private static string? GapIdOf(SelectionEvent e) => e switch
    {
        GapOpened x => x.GapId, GapResolved x => x.GapId, OrderingApplied x => x.GapId, RotationApplied x => x.GapId, WindowApplied x => x.GapId,
        WeeklyUseObserved x => x.GapId, CandidatesEvaluated x => x.GapId, Reordered x => x.GapId, _ => null
    };

    [Fact]
    public void EveryDiscardAndLoserUsesARuleOfTheCatalogWithADispositionThatRuleAllows()
    {
        foreach (var run in Runs())
        {
            foreach (var removed in run.Events.OfType<CandidatesEvaluated>().SelectMany(e => e.Removed))
            {
                var rule = SelectionRuleCatalog.All.Single(r => r.Id == removed.RuleId);
                Assert.Contains(removed.Disposition, rule.Dispositions);
            }
            foreach (var loser in run.Events.OfType<GapResolved>().SelectMany(e => e.Losers))
            {
                var rule = SelectionRuleCatalog.All.Single(r => r.Id == loser.RuleId);
                Assert.Contains(loser.Disposition, rule.Dispositions);
            }
        }
    }

    [Fact]
    public void TheProjectionOfEveryRealTraceAgreesWithTheEventsItReads()
    {
        foreach (var run in Runs())
        {
            var trace = DecisionProjector.Project(run.Events);
            Assert.True(trace.Complete);
            var gaps = run.Mine<GapOpened>().ToArray();
            Assert.Equal(gaps.Length, trace.Gaps.Count);
            Assert.Equal(trace.Gaps.Count, trace.Gaps.Select(g => g.Key).Distinct(StringComparer.Ordinal).Count());
            var ends = run.Mine<GapResolved>().ToDictionary(g => g.GapId);
            Assert.Equal(ends.Count, trace.Records.Count);
            // Same order: a gap and its record come from the same pair of events.
            var recordIndex = 0;
            for (var i = 0; i < gaps.Length; i++)
            {
                if (!ends.TryGetValue(gaps[i].GapId, out var end)) continue;
                var (gap, decision) = trace.Records[recordIndex++];
                Assert.Equal(trace.Gaps[i], gap);
                Assert.Equal(end.SelectedId, decision.SelectedExerciseId);
                var outside = run.Mine<WindowApplied>().Where(w => w.GapId == gaps[i].GapId).SelectMany(w => w.Outside).ToHashSet(StringComparer.Ordinal);
                Assert.Equal(end.Considered.Where(id => !outside.Contains(id)), decision.Eligible);
                if (end.SelectedId is not null) Assert.Contains(end.SelectedId, decision.Eligible);
            }
        }
    }

    // ---------------------------------------------------------------------------------------------------- the observer changes nothing

    [Fact]
    public void WithAnObserverWithAThrowingOneOrWithNoneTheResultIsTheSame_ForTheWholeGrid()
    {
        foreach (var request in Grid())
        {
            var plain = JsonSerializer.Serialize(TrainingProgramGenerator.Generate(request, Real), Json);
            Assert.Equal(plain, JsonSerializer.Serialize(TrainingProgramGenerator.Generate(request, Real, new Recorder()), Json));
            Assert.Equal(plain, JsonSerializer.Serialize(TrainingProgramGenerator.Generate(request, Real, new Thrower()), Json));
        }
    }

    [Fact]
    public void ConcurrentRunsOfDifferentRequestsKeepTheirOwnTraceAndEachEqualsItsSoloRun()
    {
        var requests = Grid().Take(12).ToArray();
        var concurrent = new Recorder[requests.Length];
        Parallel.For(0, requests.Length, i =>
        {
            concurrent[i] = new Recorder();
            TrainingProgramGenerator.Generate(requests[i], Real, concurrent[i]);
        });
        for (var i = 0; i < requests.Length; i++)
        {
            var solo = new Recorder();
            TrainingProgramGenerator.Generate(requests[i], Real, solo);
            Assert.Equal(JsonSerializer.Serialize(solo.Events.Cast<object>(), Json), JsonSerializer.Serialize(concurrent[i].Events.Cast<object>(), Json));
        }
    }
}
