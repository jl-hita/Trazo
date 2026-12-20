using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.UnitTests.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F5.2, delivery 7: FIDELITY of the alternative finder's events. Oracles: literals read from real runs of the real catalog and checked against facts of the catalog itself,
/// one-input counterfactuals, invariants between the F5.2 events and the F5.1 <see cref="AlternativesRanked"/> of the same call and the result the finder returned, and a direct
/// test of the trace for the keys no real request separates on. The finder only proposes: nothing is added to a plan by it, so "incorporation" is not an event of this delivery.
/// </summary>
public sealed class SelectionAlternativesFidelityTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };
    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    private sealed class Recorder : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent e) => Events.Add(e);
    }

    private sealed class Thrower : ISelectionObserver
    {
        public void Observe(SelectionEvent e)
        {
            if (e is not AlternativesRanked) throw new InvalidOperationException("observer fault");
        }
    }

    private sealed class Reentrant(Action inside) : ISelectionObserver
    {
        private bool _done;
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent e)
        {
            Events.Add(e);
            if (_done || e is not AlternativesCut) return;
            _done = true;
            inside();
        }
    }

    private sealed record Call(TrainingAlternativeResult Result, IReadOnlyList<SelectionEvent> Events, string Gap)
    {
        public AlternativesRequested Requested => Events.OfType<AlternativesRequested>().Single();
        public GapOpened Opened => Events.OfType<GapOpened>().Single();
        public CandidatesEvaluated? Step(string stage) => Events.OfType<CandidatesEvaluated>().SingleOrDefault(e => e.StageId == stage);
        public OrderingApplied? Ordering => Events.OfType<OrderingApplied>().SingleOrDefault();
        public AlternativesCut? Cut => Events.OfType<AlternativesCut>().SingleOrDefault();
        public AlternativesRanked? Ranked => Events.OfType<AlternativesRanked>().SingleOrDefault();
        public GapResolved Resolved => Events.OfType<GapResolved>().Single();
    }

    private static Call Find(IReadOnlyCollection<TrainingExerciseCandidate> catalog, string id, IReadOnlyList<TrainingMuscleGroup> muscles, TrainingGoal? goal,
        TrainingExperience? level, string[]? equipment, int limit = 5, IReadOnlySet<string>? excluded = null)
    {
        var recorder = new Recorder();
        var result = TrainingExerciseAlternativeFinder.Find(id, muscles, catalog.ToList(), excluded ?? None, goal, level, equipment, limit, recorder);
        var plain = TrainingExerciseAlternativeFinder.Find(id, muscles, catalog.ToList(), excluded ?? None, goal, level, equipment, limit);
        Assert.Equal(JsonSerializer.Serialize(plain, Json), JsonSerializer.Serialize(result, Json));
        return new Call(result, recorder.Events, "alt:" + id);
    }

    private static Call Bench() => Find(Real, "bench-press", [], TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, []);

    // ------------------------------------------------------------------------------------------------------------------ the decision and its set

    [Fact]
    public void TheRequestAndTheGapSayWhatWasAskedAndWhichSetItDrawsFrom_ManualLiterals()
    {
        var call = Bench();
        Assert.Equal(("alt:bench-press", "Hypertrophy", "Intermediate", 0, 5), (call.Requested.GapId, call.Requested.Goal, call.Requested.Experience, call.Requested.Excluded, call.Requested.Limit));
        Assert.Empty(call.Requested.Equipment);
        Assert.Equal(["Chest"], call.Requested.PrimaryMuscles);   // the primary muscles of the exercise, as the caller said none
        var gap = call.Opened;
        Assert.Equal((GapKind.Alternatives, "alt:bench-press", "HorizontalPush", "AlternativesPool", (string?)null, false), (gap.Kind, gap.GapId, gap.Pattern, gap.Origin, gap.Reason, gap.Leads));
        // The pool is the catalog less the exercise being replaced: a fact of the catalog.
        Assert.Equal(Real.Count - 1, gap.PoolSize);
        Assert.Equal(150, gap.PoolSize);
        Assert.Equal(new[] { 1, 2, 3 }, call.Events.Take(3).Select(e => e.Seq));
        Assert.All(call.Events, e => Assert.Equal(0, e.Attempt));
    }

    [Fact]
    public void TheEligibleSetIsTheCatalogLessEachExerciseThatFailsAConditionAndEachDiscardNamesIt_CatalogFactOracle()
    {
        var call = Bench();
        var step = call.Step("X-01")!;
        Assert.Equal(("ExperienceTooHigh", "Advanced", 18), (step.Removed.First().DetailCode, step.Removed.First().Qualifier, step.Removed.Count(r => r.DetailCode == "ExperienceTooHigh")));
        Assert.Equal(5, step.Removed.Count(r => r.DetailCode == "GoalMismatch"));
        Assert.Equal((127, 23), (step.Survivors.Count, step.Removed.Count));
        Assert.Equal(call.Opened.PoolSize, step.Survivors.Count + step.Removed.Count);
        Assert.All(step.Removed, r => Assert.Equal((SelectionDisposition.ExcludedByHardFilter, "X-01"), (r.Disposition, r.RuleId)));
        var byId = Real.ToDictionary(c => c.ExerciseId);
        foreach (var removed in step.Removed)
        {
            var c = byId[removed.ExerciseId];
            if (removed.DetailCode == "ExperienceTooHigh") Assert.Equal((true, c.MinimumExperience.ToString()), (c.MinimumExperience > TrainingExperience.Intermediate, removed.Qualifier));
            else Assert.True(removed.DetailCode == "GoalMismatch" && !c.SuitableGoals.Contains(TrainingGoal.Hypertrophy));
        }
        Assert.DoesNotContain("bench-press", step.Survivors);   // the current exercise is not its own replacement
        Assert.DoesNotContain(step.Removed, r => r.ExerciseId == "bench-press");
    }

    [Fact]
    public void EquipmentTheProfileLacksIsNamedByTheFirstMissingToken_CatalogFactOracle()
    {
        var call = Find(Real, "lateral-raise", [], TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, ["dumbbell"], 3);
        var step = call.Step("X-01")!;
        Assert.Equal(["dumbbell"], call.Requested.Equipment);
        var byId = Real.ToDictionary(c => c.ExerciseId);
        var missing = step.Removed.Where(r => r.DetailCode == "MissingEquipment").ToArray();
        Assert.NotEmpty(missing);
        foreach (var r in missing)
        {
            Assert.NotNull(r.Qualifier);
            Assert.Contains(r.Qualifier, byId[r.ExerciseId].RequiredEquipment.Select(TrainingProgramGenerator.NormalizeEquipmentToken));
            Assert.NotEqual("dumbbell", r.Qualifier);
        }
        Assert.Contains(missing, r => r.Qualifier == "barbell");
        // With more than one token missing the qualifier is the first of the exercise's own list the profile lacks (a barbell squat asks for the barbell before the rack).
        var several = missing.Where(r => byId[r.ExerciseId].RequiredEquipment.Select(TrainingProgramGenerator.NormalizeEquipmentToken).Count(t => t != "dumbbell") > 1).ToArray();
        Assert.NotEmpty(several);
        Assert.All(several, r => Assert.Equal(byId[r.ExerciseId].RequiredEquipment.Select(TrainingProgramGenerator.NormalizeEquipmentToken).First(t => t != "dumbbell"), r.Qualifier));
        Assert.All(step.Survivors, id => Assert.All(byId[id].RequiredEquipment, t => Assert.Equal("dumbbell", TrainingProgramGenerator.NormalizeEquipmentToken(t))));
    }

    [Fact]
    public void AnExcludedExerciseIsDiscardedAsExcludedAndTheCountSaysHowManyWereExcluded_Counterfactual()
    {
        var plain = Find(Real, "squat", [], TrainingGoal.Strength, TrainingExperience.Advanced, ["barbell", "squat-rack"]);
        var victim = plain.Ranked!.Eligible.Intersect(plain.Cut!.ReturnedIds).First();
        var without = Find(Real, "squat", [], TrainingGoal.Strength, TrainingExperience.Advanced, ["barbell", "squat-rack"], 5, new HashSet<string> { victim });
        Assert.Equal(1, without.Requested.Excluded);
        Assert.Contains(without.Step("X-01")!.Removed, r => (r.ExerciseId, r.DetailCode) == (victim, "Excluded"));
        Assert.DoesNotContain(victim, without.Ranked!.Eligible);
        Assert.DoesNotContain(victim, without.Cut!.ReturnedIds);
        Assert.DoesNotContain(plain.Step("X-01")?.Removed ?? [], r => r.DetailCode == "Excluded");
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(25, 10)]
    [InlineData(2, 2)]
    public void TheLimitTheFinderAppliedIsTheOneReportedAndBoundsWhatIsReturned(int asked, int applied)
    {
        var call = Find(Real, "bench-press", [], TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, [], asked);
        Assert.Equal((applied, applied), (call.Requested.Limit, call.Cut!.Limit));
        Assert.Equal(applied, call.Cut.ReturnedIds.Count);
        Assert.Equal(applied, call.Result.Alternatives.Count);
        // Eleven were ranked: the ones past the limit lost to the cut.
        Assert.Equal(Math.Max(0, 11 - applied), call.Resolved.Losers.Count(l => l.RuleId == "X-04"));
    }

    // ------------------------------------------------------------------------------------------------------------------ the match level

    [Fact]
    public void TheMatchLevelKeepsTheEligibleExercisesOfTheSamePatternThatShareAPrimaryMuscle_CatalogFactOracle()
    {
        var call = Bench();
        var step = call.Step("X-02")!;
        var byId = Real.ToDictionary(c => c.ExerciseId);
        Assert.Equal((11, 116), (step.Survivors.Count, step.Removed.Count));
        Assert.All(step.Removed, r => Assert.Equal((SelectionDisposition.CannotCoverGap, "X-02", (string?)null), (r.Disposition, r.RuleId, r.DetailCode)));
        Assert.Equal(call.Step("X-01")!.Survivors.Count, step.Survivors.Count + step.Removed.Count);
        Assert.All(step.Survivors, id => Assert.True(byId[id].MovementPattern == TrainingMovementPattern.HorizontalPush && byId[id].PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Chest)));
        // And no eligible exercise that is a horizontal push with chest as primary was left out.
        Assert.All(step.Removed, r => Assert.False(byId[r.ExerciseId].MovementPattern == TrainingMovementPattern.HorizontalPush && byId[r.ExerciseId].PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Chest)));
        Assert.Equal("pattern", call.Cut!.MatchLevel);
        Assert.All(call.Cut.Details!, d => Assert.Equal("pattern", d.MatchLevel));
    }

    [Fact]
    public void WithNoSamePatternTheMusclesLevelIsUsedAndAnUnknownExerciseHasNoSimilarity_ManualLiterals()
    {
        var call = Find(Real, "ghost", [TrainingMuscleGroup.Calves], TrainingGoal.Hypertrophy, TrainingExperience.Beginner, ["barbell"]);
        Assert.Equal(("CurrentExerciseNotInCatalog", (string?)null), (call.Opened.Reason, call.Opened.Pattern));
        Assert.Equal(151, call.Opened.PoolSize);   // the catalog: the exercise to replace is not in it
        Assert.Equal(["Calves"], call.Requested.PrimaryMuscles);
        Assert.Equal("muscles", call.Cut!.MatchLevel);
        Assert.Equal(["bodyweight-calf-raise"], call.Cut.ReturnedIds);
        var detail = call.Cut.Details!.Single();
        Assert.Equal(("muscles", (string?)null, false), (detail.MatchLevel, detail.Similarity, detail.LessLoadable));
        // One candidate: nothing separates it from anything.
        Assert.Equal((GapOutcome.Chosen, "bodyweight-calf-raise", ObservationState.NotApplicable, (string?)null), (call.Resolved.Outcome, call.Resolved.SelectedId, call.Resolved.DecisiveState, call.Resolved.DecisiveCriterion));
        Assert.Empty(call.Resolved.Losers);
        Assert.Equal(new int?[] { null }, call.Ordering!.Rows.Select(r => r.SeparatedBy));
    }

    // ------------------------------------------------------------------------------------------------------------------ comparison

    [Fact]
    public void TheCandidatesAreOrderedWithTheEightKeysTheFinderSortsBy_ManualLiterals()
    {
        var call = Bench();
        var rows = call.Ordering!.Rows;
        Assert.Equal("ORD.ALT", call.Ordering.OrderingId);
        Assert.Equal(11, rows.Count);
        // Keys: Overlap, ThrustForHinge, UsualPriority, LostFunctions, LessLoadable, Kept, SelectionPriority, ExerciseId.
        Assert.Equal(["1", "false", "true", "0", "false", "1", "96", "db-bench-press"], rows[0].Values);
        Assert.Equal(["db-bench-press", "incline-bench-press", "smith-machine-bench-press", "smith-machine-incline-bench-press", "chest-press-machine"], rows.Take(5).Select(r => r.ExerciseId));
        Assert.Equal(new int?[] { null, 7, 7, 7, 6 }, rows.Take(5).Select(r => r.SeparatedBy));
        Assert.Equal(["1", "false", "true", "0", "false", "1", "85", "chest-press-machine"], rows[4].Values);
        // The priorities are facts of the catalog.
        foreach (var row in rows) Assert.Equal(Real.Single(c => c.ExerciseId == row.ExerciseId).SelectionPriority.ToString(), row.Values[6]);
        // The same candidates F5.1 ranks, in the same order.
        Assert.Equal(call.Ranked!.Ranked, rows.Select(r => r.ExerciseId));
        Assert.Equal(call.Step("X-02")!.Survivors.Order(), rows.Select(r => r.ExerciseId).Order());
    }

    [Fact]
    public void ALostFunctionIsVisibleInTheValuesAndInTheReturnedDetails_ManualLiterals()
    {
        var call = Find(Real, "lateral-raise", [], TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, ["dumbbell"], 3);
        var rows = call.Ordering!.Rows;
        Assert.Equal(["dumbbell-reverse-fly", "dumbbell-front-raise"], rows.Select(r => r.ExerciseId));
        Assert.Equal(["1", "false", "true", "1", "false", "1", "72", "dumbbell-reverse-fly"], rows[0].Values);
        Assert.Equal(["1", "false", "true", "1", "false", "1", "60", "dumbbell-front-raise"], rows[1].Values);
        Assert.Equal(6, rows[1].SeparatedBy);
        Assert.All(call.Cut!.Details!, d => Assert.Equal(("different", "LateralDeltoid"), (d.Similarity, string.Join(",", d.LostFunctions))));
        // The limit was 3 and only two exist: both are returned and the limit the finder applied is reported.
        Assert.Equal((3, 2), (call.Cut.Limit, call.Cut.ReturnedIds.Count));
    }

    [Fact]
    public void TheDecisiveKeyAndTheLosersAreTheOnesTheChainSaysAndTheLimitCutsTheRest_ManualLiterals()
    {
        var call = Bench();
        var end = call.Resolved;
        Assert.Equal((GapOutcome.Chosen, "db-bench-press", "FirstReturned", (string?)null), (end.Outcome, end.SelectedId, end.Via, end.DetailCode));
        // The first four tie on everything but the id: the id decides (key 7).
        Assert.Equal((ObservationState.Observed, "X-03", "TieBreak"), (end.DecisiveState, end.DecisiveRuleId, end.DecisiveCriterion));
        Assert.Equal(call.Ordering!.Rows.Select(r => r.ExerciseId), end.Considered);
        Assert.Equal(
            [("incline-bench-press", "X-03", (int?)7), ("smith-machine-bench-press", "X-03", 7), ("smith-machine-incline-bench-press", "X-03", 7), ("chest-press-machine", "X-03", 6)],
            end.Losers.Take(4).Select(l => (l.ExerciseId, l.RuleId, l.DecidedByKey)));
        // Past the limit (5) a candidate lost to the cut, not to a key.
        Assert.All(end.Losers.Skip(4), l => Assert.Equal(("X-04", SelectionDisposition.LostByOrdering, (int?)null), (l.RuleId, l.Disposition, l.DecidedByKey)));
        Assert.Equal(6, end.Losers.Skip(4).Count());
        Assert.Equal(call.Result.Alternatives.Select(a => a.ExerciseId), call.Cut!.ReturnedIds);
        Assert.Equal(["db-bench-press", "incline-bench-press", "smith-machine-bench-press"], call.Cut.PoolIds);   // the rotation pool: three within the priority window
    }

    [Fact]
    public void ThePriorityDecidesWhenTheTopTwoDifferOnIt_ManualLiterals()
    {
        var call = Find(Real, "lateral-raise", [], TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, ["dumbbell"], 3);
        Assert.Equal(("dumbbell-reverse-fly", ObservationState.Observed, "X-03", "IntrinsicPriority"),
            (call.Resolved.SelectedId, call.Resolved.DecisiveState, call.Resolved.DecisiveRuleId, call.Resolved.DecisiveCriterion));
        Assert.Equal([("dumbbell-front-raise", "X-03", (int?)6)], call.Resolved.Losers.Select(l => (l.ExerciseId, l.RuleId, l.DecidedByKey)));
    }

    [Fact]
    public void TheDetailsOfWhatIsReturnedAreTheOnesTheResultCarries_ManualLiterals()
    {
        var call = Bench();
        var first = call.Cut!.Details![0];
        Assert.Equal(("db-bench-press", "pattern", "similar", true, true), (first.ExerciseId, first.MatchLevel, first.Similarity, first.LessLoadable, first.InRotationPool));
        Assert.Equal(("same", false), (call.Cut.Details[1].Similarity, call.Cut.Details[1].LessLoadable));
        Assert.Equal(call.Result.Alternatives.Select(a => (a.ExerciseId, a.MatchLevel, a.Similarity, a.LessLoadable, a.InRotationPool)),
            call.Cut.Details.Select(d => (d.ExerciseId, d.MatchLevel, d.Similarity, d.LessLoadable, d.InRotationPool)));
        Assert.Equal(call.Result.Alternatives.Select(a => string.Join(",", a.LostFunctions)), call.Cut.Details.Select(d => string.Join(",", d.LostFunctions)));
    }

    // ------------------------------------------------------------------------------------------------------------------ no alternative

    [Fact]
    public void WhenTheMatchLevelLeavesNobodyTheRequestEndsWithNoMatchAndNothingIsRankedOrCut_ManualLiterals()
    {
        var call = Find(Real, "leg-curl", [], TrainingGoal.Hypertrophy, TrainingExperience.Beginner, ["bench"]);
        Assert.Empty(call.Result.Alternatives);
        Assert.NotNull(call.Result.Message);
        var x02 = call.Step("X-02")!;
        Assert.Equal((0, 11), (x02.Survivors.Count, x02.Removed.Count));
        Assert.Equal((GapOutcome.NoneAvailable, (string?)null, (string?)null, "NoMatch", ObservationState.NotApplicable),
            (call.Resolved.Outcome, call.Resolved.SelectedId, call.Resolved.Via, call.Resolved.DetailCode, call.Resolved.DecisiveState));
        Assert.Empty(call.Resolved.Considered);
        Assert.Null(call.Ordering);
        Assert.Null(call.Cut);
        Assert.Null(call.Ranked);   // F5.1 emitted nothing here either
    }

    [Fact]
    public void WithNoMusclesAtAllTheRequestEndsBeforeFilteringAnything_ManualLiterals()
    {
        var call = Find(Real, "ghost", [], null, null, null);
        Assert.Equal(("CurrentExerciseNotInCatalog", 151), (call.Opened.Reason, call.Opened.PoolSize));
        Assert.Equal((null, null, 5), (call.Requested.Goal, call.Requested.Experience, call.Requested.Limit));
        Assert.Empty(call.Events.OfType<CandidatesEvaluated>());
        Assert.Equal("NoPrimaryMuscles", call.Resolved.DetailCode);
        Assert.Equal(GapOutcome.NoneAvailable, call.Resolved.Outcome);
        Assert.Equal(3, call.Events.Count);
    }

    // ------------------------------------------------------------------------------------------------------------------ invariants

    [Fact]
    public void EveryRequestOfAGridAgreesWithTheResultItReturnedAndWithTheF51Event()
    {
        var contexts = new (TrainingGoal? Goal, TrainingExperience? Level, string[]? Equipment, int Limit)[]
        {
            (TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, [], 5),
            (TrainingGoal.Strength, TrainingExperience.Beginner, ["barbell", "squat-rack", "bench"], 3),
            (null, null, null, 10)
        };
        var requests = 0; var chosen = 0; var none = 0; var cut = 0;
        foreach (var current in Real)
            foreach (var (goal, level, equipment, limit) in contexts)
            {
                requests++;
                var call = Find(Real, current.ExerciseId, [], goal, level, equipment, limit);
                Assert.Equal(Enumerable.Range(1, call.Events.Count), call.Events.Select(e => e.Seq));
                Assert.Equal(call.Gap, call.Opened.GapId);
                Assert.Equal(Real.Count - 1, call.Opened.PoolSize);
                Assert.True(call.Requested.Limit == limit);
                if (call.Resolved.Outcome == GapOutcome.NoneAvailable)
                {
                    none++;
                    Assert.Empty(call.Result.Alternatives);
                    Assert.Null(call.Cut);
                    Assert.Contains(call.Resolved.DetailCode, new[] { "NoPrimaryMuscles", "NoMatch" });
                    continue;
                }
                chosen++;
                var x01 = call.Step("X-01");
                var x02 = call.Step("X-02");
                var ranked = call.Ordering!.Rows.Select(r => r.ExerciseId).ToArray();
                // Conservation between the steps.
                var eligible = call.Opened.PoolSize - (x01?.Removed.Count ?? 0);
                Assert.Equal(eligible, call.Ranked!.Eligible.Count);
                if (x01 is not null) Assert.Equal(call.Ranked.Eligible.Order(), x01.Survivors.Order());
                Assert.Equal(eligible - (x02?.Removed.Count ?? 0), ranked.Length);
                Assert.Equal(call.Ranked.Ranked, ranked);
                Assert.Equal(ranked.Order(), x02 is null ? call.Ranked.Eligible.Order() : x02.Survivors.Order());
                // What the finder returned is what the cut reports, in order, and the first of it is the one put forward.
                var applied = Math.Clamp(limit, 1, 10);
                Assert.Equal(ranked.Take(applied), call.Cut!.ReturnedIds);
                Assert.Equal(call.Result.Alternatives.Select(a => a.ExerciseId), call.Cut.ReturnedIds);
                Assert.Equal(applied, call.Cut.Limit);
                Assert.Equal(call.Ranked.InRotationPool.Order(), call.Cut.PoolIds.Order());
                Assert.Equal(ranked[0], call.Resolved.SelectedId);
                Assert.Equal(ranked, call.Resolved.Considered);
                Assert.Equal(ranked.Length - 1, call.Resolved.Losers.Count);
                for (var i = 1; i < ranked.Length; i++)
                {
                    var loser = call.Resolved.Losers[i - 1];
                    Assert.Equal(ranked[i], loser.ExerciseId);
                    Assert.Equal(i >= applied ? "X-04" : "X-03", loser.RuleId);
                    if (i >= applied) cut++;
                }
                Assert.Equal(ranked.Length > 1 ? ObservationState.Observed : ObservationState.NotApplicable, call.Resolved.DecisiveState);
                // The values are in order on every key and SeparatedBy is recomputable.
                var rows = call.Ordering.Rows;
                for (var r = 1; r < rows.Count; r++)
                {
                    var a = rows[r - 1].Values; var b = rows[r].Values;
                    var key = Enumerable.Range(0, 8).First(k => a[k] != b[k]);
                    Assert.Equal(key, rows[r].SeparatedBy);
                    var inOrder = key switch
                    {
                        0 or 5 => decimal.Parse(a[key], System.Globalization.CultureInfo.InvariantCulture) > decimal.Parse(b[key], System.Globalization.CultureInfo.InvariantCulture),
                        1 or 4 => a[key] == "false",
                        2 => a[key] == "true",
                        3 => int.Parse(a[key]) < int.Parse(b[key]),
                        6 => int.Parse(a[key]) > int.Parse(b[key]),
                        _ => string.CompareOrdinal(a[key], b[key]) < 0
                    };
                    Assert.True(inOrder, $"{current.ExerciseId}: row {r} is not after the previous one on key {key}");
                }
            }
        Assert.True(requests > 400 && chosen > 100 && none > 20 && cut > 50, $"the grid must reach every outcome ({requests}/{chosen}/{none}/{cut})");
    }

    [Fact]
    public void TheKeysMapToTheCriterionTheyAre_DirectTraceTest()
    {
        string[][] Rows(int key) => [["1", "false", "true", "0", "false", "1", "70", "a"], Differ(key)];
        static string[] Differ(int key)
        {
            var values = new[] { "1", "false", "true", "0", "false", "1", "70", "b" };
            // Make the second row differ from the first exactly on this key (worse on that key).
            if (key < 7) values[key] = key switch { 0 => "0.5", 1 => "true", 2 => "false", 3 => "1", 4 => "true", 5 => "0.5", _ => "60" };
            return values;
        }
        var expected = new[] { "MuscleCoverage", "MuscleCoverage", "IntrinsicPriority", "MuscleCoverage", "Equipment", "MuscleCoverage", "IntrinsicPriority", "TieBreak" };
        for (var key = 0; key < 8; key++)
        {
            var recorder = new Recorder();
            var run = SelectionRun.Start(recorder)!;
            var trace = new AlternativesTrace(new SelectionWatch(run, 0), "x");
            var rows = Rows(key);
            if (key == 7) rows[1][7] = "b";
            trace.Ordered([("a", rows[0]), ("b", rows[1])]);
            trace.Resolve(["a", "b"], 5);
            var end = recorder.Events.OfType<GapResolved>().Single();
            Assert.Equal((expected[key], "X-03"), (end.DecisiveCriterion, end.DecisiveRuleId));
            Assert.Equal(key, end.Losers.Single().DecidedByKey);
        }
    }

    // ------------------------------------------------------------------------------------------------------------------ non interference

    [Fact]
    public void ObservingARequestChangesNeitherItsResultNorItsInputsAndAThrowingObserverChangesNothing()
    {
        var catalog = Real.ToList();
        var excluded = new HashSet<string> { "front-squat" };
        var before = JsonSerializer.Serialize(catalog, Json);
        var plain = JsonSerializer.Serialize(TrainingExerciseAlternativeFinder.Find("squat", [], catalog, excluded, TrainingGoal.Strength, TrainingExperience.Advanced, ["barbell", "squat-rack"]), Json);
        Assert.Equal(plain, JsonSerializer.Serialize(TrainingExerciseAlternativeFinder.Find("squat", [], catalog, excluded, TrainingGoal.Strength, TrainingExperience.Advanced, ["barbell", "squat-rack"], observer: new Recorder()), Json));
        Assert.Equal(plain, JsonSerializer.Serialize(TrainingExerciseAlternativeFinder.Find("squat", [], catalog, excluded, TrainingGoal.Strength, TrainingExperience.Advanced, ["barbell", "squat-rack"], observer: new Thrower()), Json));
        Assert.Equal(before, JsonSerializer.Serialize(catalog, Json));
        Assert.Equal(["front-squat"], excluded);
    }

    [Fact]
    public void ConcurrentRequestsKeepTheirOwnTraceAndEachEqualsTheTraceOfASoloRun()
    {
        var ids = new[] { "bench-press", "squat", "lateral-raise", "leg-curl", "deadlift", "pull-up" };
        var recorders = new Recorder[ids.Length];
        Parallel.For(0, ids.Length, i =>
        {
            recorders[i] = new Recorder();
            TrainingExerciseAlternativeFinder.Find(ids[i], [], Real.ToList(), None, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, [], 5, recorders[i]);
        });
        for (var i = 0; i < ids.Length; i++)
        {
            var alone = new Recorder();
            TrainingExerciseAlternativeFinder.Find(ids[i], [], Real.ToList(), None, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, [], 5, alone);
            Assert.Equal(Enumerable.Range(1, recorders[i].Events.Count), recorders[i].Events.Select(e => e.Seq));
            Assert.Equal(JsonSerializer.Serialize(alone.Events.Cast<object>(), Json), JsonSerializer.Serialize(recorders[i].Events.Cast<object>(), Json));
            Assert.All(recorders[i].Events.OfType<GapOpened>(), g => Assert.Equal("alt:" + ids[i], g.GapId));
        }
    }

    [Fact]
    public void ARequestMadeFromInsideAnObserverDoesNotContaminateTheOuterTrace()
    {
        var alone = new Recorder();
        TrainingExerciseAlternativeFinder.Find("bench-press", [], Real.ToList(), None, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, [], 5, alone);
        var inner = new Recorder();
        var nested = new Reentrant(() => TrainingExerciseAlternativeFinder.Find("squat", [], Real.ToList(), None, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, [], 5, inner));
        TrainingExerciseAlternativeFinder.Find("bench-press", [], Real.ToList(), None, TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, [], 5, nested);
        Assert.NotEmpty(inner.Events.OfType<AlternativesCut>());
        Assert.Equal(JsonSerializer.Serialize(alone.Events.Cast<object>(), Json), JsonSerializer.Serialize(nested.Events.Cast<object>(), Json));
        Assert.All(inner.Events.OfType<GapOpened>(), g => Assert.Equal("alt:squat", g.GapId));
    }
}
