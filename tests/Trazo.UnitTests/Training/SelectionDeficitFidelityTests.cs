using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.UnitTests.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F5.2, delivery 6: FIDELITY of the shortfall events. Oracles: literals read from real runs of the real catalog and checked against facts of the catalog and of the returned plan,
/// hand-built pools (clones of one real calf raise) where the test writes the only differences, one-input counterfactuals, and invariants between the events and the F5.1 events of the same run.
/// WeeklyCeiling and SessionDose rejections are not reached by any real request nor by a clone (a contribution is capped at 1 per set and the ceilings are not): documented, not faked.
/// </summary>
public sealed class SelectionDeficitFidelityTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };
    private static readonly string[] Full = ["barbell", "squat-rack", "bench", "dumbbell", "cable", "pull-up-bar", "leg-press-machine"];
    private static readonly string[] Home = ["dumbbell", "bench"];
    private static readonly DayOfWeek[] Week = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday];

    private sealed class Recorder : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent e) => Events.Add(e);
    }

    private sealed class Thrower : ISelectionObserver
    {
        public void Observe(SelectionEvent e)
        {
            if (e is ShortfallsDetected or GapOpened { Kind: GapKind.Shortfall } or PlacementAttempted or ShortfallEffect) throw new InvalidOperationException("observer fault");
        }
    }

    private sealed class Reentrant(Action inside) : ISelectionObserver
    {
        private bool _done;
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent e)
        {
            Events.Add(e);
            if (_done || e is not ShortfallEffect) return;
            _done = true;
            inside();
        }
    }

    private static TrainingProgramGenerationRequest Request(int days, int minutes, TrainingExperience level, string[] material, int seed = 3) =>
        new(TrainingGoal.Hypertrophy, level, new DateOnly(2026, 11, 16), 4, Week.Take(days).ToArray(), minutes, material, [], SelectionSeed: seed);

    private sealed record Run(TrainingProgramGenerationResult Result, IReadOnlyList<SelectionEvent> Events)
    {
        public int Attempt => Events.OfType<ResultReturned>().Single().Attempt;
        public string[] ShortGaps => Events.OfType<GapOpened>().Where(g => g.Attempt == Attempt && g.Kind == GapKind.Shortfall).Select(g => g.GapId).ToArray();
        public GapOpened Opened(string gap) => Events.OfType<GapOpened>().Single(e => e.Attempt == Attempt && e.GapId == gap);
        public ShortfallsDetected Detected(string gap) => Events.OfType<ShortfallsDetected>().Single(e => e.Attempt == Attempt && e.GapId == gap);
        public IEnumerable<CandidatesEvaluated> Steps(string gap) => Events.OfType<CandidatesEvaluated>().Where(e => e.Attempt == Attempt && e.GapId == gap);
        public OrderingApplied? Ordering(string gap) => Events.OfType<OrderingApplied>().SingleOrDefault(e => e.Attempt == Attempt && e.GapId == gap);
        public PlacementAttempted[] Placements(string gap) => Events.OfType<PlacementAttempted>().Where(e => e.Attempt == Attempt && e.GapId == gap).ToArray();
        public GapResolved Resolved(string gap) => Events.OfType<GapResolved>().Single(e => e.Attempt == Attempt && e.GapId == gap);
        public ShortfallEffect Effect(string gap) => Events.OfType<ShortfallEffect>().Single(e => e.Attempt == Attempt && e.GapId == gap);
        public IEnumerable<string> PlanSession(int index) => Result.Prescription!.Sessions.Where(s => s.WeekNumber == 1).ElementAt(index).Exercises.Select(e => e.ExerciseId);
    }

    private static Run Observe(IReadOnlyCollection<TrainingExerciseCandidate> catalog, TrainingProgramGenerationRequest request)
    {
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(request, catalog, recorder);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(Canonical(TrainingProgramGenerator.Generate(request, catalog)), Canonical(result));
        return new Run(result, recorder.Events);
    }

    private static string Canonical(TrainingProgramGenerationResult r) => JsonSerializer.Serialize(new { r.Prescription, r.Errors }, Json);

    /// <summary>Advanced, four 45-minute days, dumbbells and a bench: the calves are 4 sets under and three calf raises can be tried.</summary>
    private static Run Calves(IReadOnlyCollection<TrainingExerciseCandidate>? catalog = null, int seed = 3) =>
        Observe(catalog ?? Real, Request(4, 45, TrainingExperience.Advanced, Home, seed));

    private static IEnumerable<Run> Grid()
    {
        foreach (var material in new[] { Full, Home })
            foreach (var days in new[] { 2, 3, 4, 5 })
                foreach (var minutes in new[] { 45, 60, 90 })
                    foreach (var level in new[] { TrainingExperience.Beginner, TrainingExperience.Intermediate, TrainingExperience.Advanced })
                    {
                        var recorder = new Recorder();
                        var result = TrainingProgramGenerator.Generate(Request(days, minutes, level, material), Real, recorder);
                        if (result.Succeeded) yield return new Run(result, recorder.Events);
                    }
    }

    // ------------------------------------------------------------------------------------------------------------------ detection

    [Fact]
    public void TheShortfallIsDetectedWithItsMagnitudeAndTheMusclesWaiting_ManualLiterals()
    {
        var run = Calves();
        var detected = run.Detected("a1/short:Calves#0");
        Assert.Equal(2m, detected.Threshold);   // ShortfallThatJustifiesAnotherExercise
        Assert.Equal(
            [("Calves", 8m, 4m, 0m, 4m, false), ("Triceps", 16m, 4m, 9.5m, 2.5m, false)],
            detected.Lacking.Select(l => (l.Muscle, l.Target, l.Tolerance, l.Volume, l.Shortfall, l.Prioritized)));
        // Shortfall = target - tolerance - volume, by hand: 8 - 4 - 0 = 4 and 16 - 4 - 9.5 = 2.5.
        Assert.Equal(["a1/short:Calves#0", "a1/short:Triceps#1"], run.ShortGaps);
    }

    [Fact]
    public void TheGapOfTheShortfallNamesItsMuscleSizeAndPool_CatalogFactOracle()
    {
        var run = Calves();
        var gap = run.Opened("a1/short:Calves#0");
        Assert.Equal((GapKind.Shortfall, "Calves", 4m, "ShortfallPool", 3, "LargestShortfall", 0), (gap.Kind, gap.Muscle, gap.ShortfallSets, gap.Origin, gap.PoolSize, gap.Reason, gap.Place));
        // The pool is the accessories that train the calves as a primary muscle with the material the profile has: facts of the catalog.
        var expected = Real.Where(c => c.MovementPattern == TrainingMovementPattern.Accessory && c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Calves)
            && c.RequiredEquipment.All(t => Home.Contains(t))).Select(c => c.ExerciseId).Order().ToArray();
        Assert.Equal(["bodyweight-calf-raise", "dumbbell-single-leg-calf-raise", "seated-dumbbell-calf-raise"], expected);
        Assert.Equal(expected, run.Resolved("a1/short:Calves#0").Considered.Order());
        Assert.Empty(run.Steps("a1/short:Calves#0"));   // nothing is taken out of a calf pool
    }

    [Fact]
    public void WhenNothingIsShortOfItsRangeNothingIsEmitted()
    {
        var run = Observe(Real, Request(3, 60, TrainingExperience.Intermediate, Full));
        Assert.Empty(run.Events.OfType<ShortfallsDetected>());
        Assert.Empty(run.Events.OfType<ShortfallEffect>());
        Assert.Empty(run.Events.OfType<PlacementAttempted>());
        Assert.DoesNotContain(run.Events.OfType<GapOpened>(), g => g.Kind == GapKind.Shortfall);
    }

    [Fact]
    public void AGoalThatNeverLooksForAShortfallEmitsNothing()
    {
        var request = new TrainingProgramGenerationRequest(TrainingGoal.Strength, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4, Week.Take(3).ToArray(), 60, Full, [], SelectionSeed: 3);
        var run = Observe(Real, request);
        Assert.Empty(run.Events.OfType<ShortfallsDetected>());
        Assert.Empty(run.Events.OfType<ShortfallRanked>());
    }

    // ------------------------------------------------------------------------------------------------------------------ ordering

    [Fact]
    public void TheCandidatesAreOrderedWithTheSevenKeysTheGeneratorSortsBy_ManualLiterals()
    {
        var run = Calves();
        var ordering = run.Ordering("a1/short:Calves#0")!;
        Assert.Equal("ORD.SHORT", ordering.OrderingId);
        Assert.Equal(["seated-dumbbell-calf-raise", "dumbbell-single-leg-calf-raise", "bodyweight-calf-raise"], ordering.Rows.Select(r => r.ExerciseId));
        // Keys: DeltoidPart, AlreadyInWeek, SelectionPriority, LoadTier, UncommonEquipment, TieBreak, ExerciseId.
        Assert.Equal(["0", "false", "64", "2", "false", "3538379180", "seated-dumbbell-calf-raise"], ordering.Rows[0].Values);
        Assert.Equal(["0", "false", "62", "2", "false", "335095400", "dumbbell-single-leg-calf-raise"], ordering.Rows[1].Values);
        Assert.Equal(["0", "false", "42", "0", "false", "2752176410", "bodyweight-calf-raise"], ordering.Rows[2].Values);
        Assert.Equal(new int?[] { null, 2, 2 }, ordering.Rows.Select(r => r.SeparatedBy));
        // The priorities and the tie-break values are facts of the catalog and of the seed, not of the trace.
        foreach (var row in ordering.Rows)
        {
            Assert.Equal(Real.Single(c => c.ExerciseId == row.ExerciseId).SelectionPriority.ToString(), row.Values[2]);
            Assert.Equal(TrainingExerciseSelection.TieBreak(3, row.ExerciseId).ToString(), row.Values[5]);
        }
    }

    [Fact]
    public void ACandidateTiedOnEveryKeyButTheSeedIsSeparatedByTheSeedAndTheSeedItselfIsNotExposed()
    {
        var template = Real.Single(c => c.ExerciseId == "seated-dumbbell-calf-raise");
        var calves = Real.Where(c => !(c.MovementPattern == TrainingMovementPattern.Accessory && c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Calves)))
            .Concat(new[] { "calf-a", "calf-b", "calf-c" }.Select(id => template with { ExerciseId = id, Name = id })).ToArray();
        var run = Calves(calves);
        var gap = "a1/short:Calves#0";
        var ordering = run.Ordering(gap)!;
        Assert.Equal(3, ordering.Rows.Count);
        Assert.All(ordering.Rows, r => Assert.Equal(ordering.Rows[0].Values.Take(5), r.Values.Take(5)));
        Assert.Equal(new int?[] { null, 5, 5 }, ordering.Rows.Select(r => r.SeparatedBy));
        var tieBreaks = ordering.Rows.Select(r => uint.Parse(r.Values[5])).ToArray();
        Assert.Equal(tieBreaks.Order(), tieBreaks);
        Assert.Equal(ordering.Rows.Select(r => TrainingExerciseSelection.TieBreak(3, r.ExerciseId).ToString()), ordering.Rows.Select(r => r.Values[5]));
        var end = run.Resolved(gap);
        Assert.Equal((ObservationState.Observed, "T-02", "TieBreak"), (end.DecisiveState, end.DecisiveRuleId, end.DecisiveCriterion));
        Assert.All(end.Losers, l => Assert.Equal((SelectionDisposition.LostByTieBreak, "T-02", 5), (l.Disposition, l.RuleId, l.DecidedByKey)));
        // The seed (3) is a request input: it appears in no value of the trace but through the tie-break it produces.
        Assert.DoesNotContain(ordering.Rows.SelectMany(r => r.Values), v => v == "3");
        // Counterfactual: another seed orders the same three by that seed's tie-break.
        var other = Calves(calves, seed: 1).Ordering(gap)!;
        Assert.Equal(new[] { "calf-a", "calf-b", "calf-c" }.OrderBy(id => TrainingExerciseSelection.TieBreak(1, id)), other.Rows.Select(r => r.ExerciseId));
    }

    // ------------------------------------------------------------------------------------------------------------------ placement

    [Fact]
    public void EachCandidateIsTriedInEachSessionAndTheFirstThatFitsIsPlacedInTheShortestOne_ManualLiterals()
    {
        var run = Calves();
        var placements = run.Placements("a1/short:Calves#0");
        // The first candidate fits two sessions (1 and 3); the other two sessions are not allowed to train calves. The other candidates are never tried.
        Assert.Equal(
            [("seated-dumbbell-calf-raise", 0, false, "Scope", (int?)null, (int?)null), ("seated-dumbbell-calf-raise", 1, true, null, 2155, 3),
             ("seated-dumbbell-calf-raise", 2, false, "Scope", null, null), ("seated-dumbbell-calf-raise", 3, true, null, 2115, 3)],
            placements.Select(p => (p.ExerciseId, p.Session, p.Fits, p.Cause, p.Seconds, p.Sets)));
        var effect = run.Effect("a1/short:Calves#0");
        Assert.Equal(3, effect.Session);   // 2115 < 2155
    }

    [Fact]
    public void ACandidateIsRejectedForTheFirstReasonItFailsAndEveryCandidateIsTriedWhenNoneFits_ManualLiterals()
    {
        // Two 45-minute days: nothing the biceps could get fits the time. Each candidate is rejected in both sessions for the time.
        var run = Observe(Real, Request(2, 45, TrainingExperience.Intermediate, Full));
        var gap = "a1/short:Biceps#0";
        var open = run.Opened(gap);
        var end = run.Resolved(gap);
        Assert.Equal(("Biceps", 5.5m, 5, GapOutcome.NoneAvailable, "NoCandidatePlaced"), (open.Muscle, open.ShortfallSets, open.PoolSize, end.Outcome, end.DetailCode));
        var placements = run.Placements(gap);
        Assert.Equal(10, placements.Length);
        Assert.All(placements, p => Assert.Equal((false, "Time", (int?)null, (int?)null), (p.Fits, p.Cause, p.Seconds, p.Sets)));
        Assert.Equal(run.Ordering(gap)!.Rows.Select(r => r.ExerciseId).SelectMany(id => new[] { id, id }), placements.Select(p => p.ExerciseId));
        Assert.Equal([0, 1, 0, 1, 0, 1, 0, 1, 0, 1], placements.Select(p => p.Session));
    }

    [Fact]
    public void ASessionThatAlreadyHasTheExerciseOrAnotherForTheMuscleRejectsItForThatReason_PlanFacts()
    {
        var run = Observe(Real, Request(2, 45, TrainingExperience.Intermediate, Full));
        var chest = run.Placements("a1/short:Chest#3");
        Assert.Equal(
            [("cable-fly", 0, "Time"), ("cable-fly", 1, "PrimaryMuscleCovered"), ("db-fly", 0, "Time"), ("db-fly", 1, "Duplicate")],
            chest.Select(p => (p.ExerciseId, p.Session, p.Cause!)));
        // The plan agrees: session 1 has the dumbbell fly (a duplicate) and some other accessory that trains the chest (the muscle is covered).
        Assert.Contains("db-fly", run.PlanSession(1));
        Assert.Contains(run.PlanSession(1), id => id != "cable-fly" && Real.Single(c => c.ExerciseId == id).MovementPattern == TrainingMovementPattern.Accessory
            && Real.Single(c => c.ExerciseId == id).PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Chest));
    }

    [Fact]
    public void EveryPlacementOfTheRealCatalogGridNamesACauseOfTheClosedSetAndTheGridReachesFiveOfThem()
    {
        var causes = new HashSet<string>();
        foreach (var run in Grid())
            foreach (var p in run.Events.OfType<PlacementAttempted>())
            {
                if (p.Fits) { Assert.Null(p.Cause); Assert.NotNull(p.Sets); Assert.NotNull(p.Seconds); continue; }
                Assert.Contains(p.Cause, new[] { "MaxExercises", "Scope", "Duplicate", "PrimaryMuscleCovered", "WeeklyCeiling", "SessionDose", "Time" });
                Assert.Null(p.Seconds);
                Assert.Null(p.Sets);
                causes.Add(p.Cause!);
            }
        // WeeklyCeiling and SessionDose are not reachable with the real catalog (see the class summary).
        Assert.Equal(["Duplicate", "MaxExercises", "PrimaryMuscleCovered", "Scope", "Time"], causes.Order());
    }

    // ------------------------------------------------------------------------------------------------------------------ resolution

    [Fact]
    public void AChosenCandidateEndsTheShortfallWithItsDecisiveCriterionAndLosers_ManualLiterals()
    {
        var run = Calves();
        var end = run.Resolved("a1/short:Calves#0");
        Assert.Equal((GapOutcome.Chosen, "seated-dumbbell-calf-raise", "AddedToSession", (string?)null), (end.Outcome, end.SelectedId, end.Via, end.DetailCode));
        Assert.Equal((ObservationState.Observed, "H-02", "IntrinsicPriority"), (end.DecisiveState, end.DecisiveRuleId, end.DecisiveCriterion));
        Assert.Equal(["seated-dumbbell-calf-raise", "dumbbell-single-leg-calf-raise", "bodyweight-calf-raise"], end.Considered);
        Assert.Equal([("dumbbell-single-leg-calf-raise", SelectionDisposition.LostByOrdering, "H-02", (int?)2), ("bodyweight-calf-raise", SelectionDisposition.LostByOrdering, "H-02", 2)],
            end.Losers.Select(l => (l.ExerciseId, l.Disposition, l.RuleId, l.DecidedByKey)));
    }

    [Fact]
    public void SelectingIsNotResolving_TheShortfallAfterTheExerciseIsRecomputedAndMayPersist_ManualLiterals()
    {
        var run = Calves();
        var calves = run.Effect("a1/short:Calves#0");
        Assert.Equal((4m, 1m, false, false, (int?)3, (int?)3), (calves.ShortfallBefore, calves.ShortfallAfter, calves.Persists, calves.Exhausted, calves.Session, calves.Sets));
        // Three sets at a direct contribution of 1 take the calves from 0 to 3 weekly sets: 8 - 4 - 3 = 1, under the 2 that justify another exercise.
        Assert.Equal(calves.ShortfallBefore - 3m, calves.ShortfallAfter);
        // The triceps ends without any exercise: the shortfall is the same and the step gives up on it.
        var triceps = run.Effect("a1/short:Triceps#1");
        Assert.Equal((2.5m, 2.5m, true, true, (int?)null, (int?)null), (triceps.ShortfallBefore, triceps.ShortfallAfter, triceps.Persists, triceps.Exhausted, triceps.Session, triceps.Sets));
        var lost = run.Resolved("a1/short:Triceps#1");
        Assert.Equal((GapOutcome.NoneAvailable, (string?)null, (string?)null, "NoCandidatePlaced", ObservationState.NotApplicable), (lost.Outcome, lost.SelectedId, lost.Via, lost.DetailCode, lost.DecisiveState));
        Assert.Equal([("seated-dumbbell-overhead-tricep-extension", SelectionDisposition.DidNotFit, "H-03", (int?)null), ("overhead-tricep-extension", SelectionDisposition.DidNotFit, "H-03", (int?)null)], lost.Losers.Select(l => (l.ExerciseId, l.Disposition, l.RuleId, l.DecidedByKey)));
    }

    [Fact]
    public void TheExerciseAddedIsInTheReturnedPlanAndTheGapThatCouldNotPlaceAnythingLeftNoExercise()
    {
        var run = Calves();
        var finished = run.Events.OfType<BuildFinished>().Single(e => e.Attempt == run.Attempt);
        Assert.Contains("seated-dumbbell-calf-raise", finished.ExerciseIds);
        Assert.Contains("seated-dumbbell-calf-raise", run.PlanSession(3));
        // The triceps gap placed nothing: every try was rejected, so the shortfall step added no triceps exercise.
        Assert.NotEmpty(run.Placements("a1/short:Triceps#1"));
        Assert.DoesNotContain(run.Placements("a1/short:Triceps#1"), p => p.Fits);
    }

    [Fact]
    public void AMuscleWithNoCandidateAtAllEndsWithNoCandidateAndNothingIsRankedOrTried_ManualLiterals()
    {
        // Beginner, four 45-minute days, full material: the upper back gets a face pull; the hamstrings have no accessory at all.
        var run = Observe(Real, Request(4, 45, TrainingExperience.Beginner, Full));
        Assert.Equal(["a1/short:UpperBack#0", "a1/short:Hamstrings#1"], run.ShortGaps);
        Assert.Equal(["UpperBack", "Hamstrings"], run.Detected("a1/short:UpperBack#0").Lacking.Select(l => l.Muscle));
        Assert.Equal(["Hamstrings"], run.Detected("a1/short:Hamstrings#1").Lacking.Select(l => l.Muscle));   // the upper back is no longer short
        var face = run.Resolved("a1/short:UpperBack#0");
        Assert.Equal(("face-pull", "H-02", "IntrinsicPriority"), (face.SelectedId, face.DecisiveRuleId, face.DecisiveCriterion));
        var effect = run.Effect("a1/short:UpperBack#0");
        Assert.Equal((2m, 0m, false, (int?)0, (int?)2), (effect.ShortfallBefore, effect.ShortfallAfter, effect.Persists, effect.Session, effect.Sets));
        Assert.Contains("face-pull", run.PlanSession(0));
        var gap = "a1/short:Hamstrings#1";
        Assert.Equal(0, run.Opened(gap).PoolSize);
        Assert.Null(run.Ordering(gap));
        Assert.Empty(run.Placements(gap));
        Assert.Equal((GapOutcome.NoneAvailable, "NoCandidate"), (run.Resolved(gap).Outcome, run.Resolved(gap).DetailCode));
        Assert.Empty(run.Resolved(gap).Considered);
        Assert.Equal((true, true), (run.Effect(gap).Persists, run.Effect(gap).Exhausted));
        // Catalog fact: the accessories that train the hamstrings as a primary muscle ask for more than a beginner has.
        Assert.All(Real.Where(c => c.MovementPattern == TrainingMovementPattern.Accessory && c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings)
            && c.RequiredEquipment.All(t => Full.Contains(t))), c => Assert.True(c.MinimumExperience > TrainingExperience.Beginner || !c.IsReviewed));
    }

    [Fact]
    public void AnExcludedExerciseLeavesThePoolAndTheChoiceFollowsIt_Counterfactual()
    {
        var request = Request(4, 45, TrainingExperience.Advanced, Home);
        Assert.Equal("seated-dumbbell-calf-raise", Observe(Real, request).Resolved("a1/short:Calves#0").SelectedId);
        var without = Observe(Real, request with { ExcludedExerciseIds = ["seated-dumbbell-calf-raise"] });
        var end = without.Resolved("a1/short:Calves#0");
        Assert.Equal("dumbbell-single-leg-calf-raise", end.SelectedId);
        Assert.DoesNotContain("seated-dumbbell-calf-raise", end.Considered);
        Assert.Equal(2, without.Opened("a1/short:Calves#0").PoolSize);
        Assert.Contains("dumbbell-single-leg-calf-raise", without.Events.OfType<BuildFinished>().Single(e => e.Attempt == without.Attempt).ExerciseIds);
    }

    // ------------------------------------------------------------------------------------------------------------------ the shoulder

    [Fact]
    public void ADeltoidShortfallTakesTheFrontRaisesOutForTheFunctionAndSortsTheLateralPartFirst_ManualLiterals()
    {
        // Advanced, four 45-minute days, all the material: after the upper back, the calves, the biceps and the chest, the shoulders are 2 sets under.
        var run = Observe(Real, Request(4, 45, TrainingExperience.Advanced, Full));
        var gap = "a1/short:Deltoids#4";
        Assert.Equal(("Deltoids", 2m, 8), (run.Opened(gap).Muscle, run.Opened(gap).ShortfallSets, run.Opened(gap).PoolSize));
        var step = run.Steps(gap).Single();
        Assert.Equal("H-02", step.StageId);
        Assert.Equal(["cable-front-raise", "dumbbell-front-raise"], step.Removed.Select(r => r.ExerciseId).Order());
        Assert.All(step.Removed, r => Assert.Equal((SelectionDisposition.NotConsideredForFunction, "H-02", (string?)null), (r.Disposition, r.RuleId, r.DetailCode)));
        Assert.Equal(["cable-lateral-raise", "cable-reverse-fly", "dumbbell-reverse-fly", "face-pull", "lateral-raise", "seated-dumbbell-lateral-raise"], step.Survivors.Order());
        Assert.Equal(8, step.Survivors.Count + step.Removed.Count);
        // Catalog fact: a front raise is what the presses already train; every other pool member is a lateral or a rear raise.
        Assert.All(step.Removed, r => Assert.Contains("front-raise", r.ExerciseId));
        Assert.DoesNotContain(step.Survivors, id => id.Contains("front-raise"));
        // DeltoidPart: 0 for the side of the shoulder, 1 for the rear; the key outranks the others, and "already in the week" separates the dumbbell lateral raise.
        var rows = run.Ordering(gap)!.Rows;
        Assert.Equal(["seated-dumbbell-lateral-raise", "cable-lateral-raise", "lateral-raise", "dumbbell-reverse-fly", "cable-reverse-fly", "face-pull"], rows.Select(r => r.ExerciseId));
        Assert.Equal(["0", "0", "0", "1", "1", "1"], rows.Select(r => r.Values[0]));
        Assert.Equal(["false", "false", "true", "false", "false", "false"], rows.Select(r => r.Values[1]));
        Assert.Equal(new int?[] { null, 5, 1, 0, 5, 5 }, rows.Select(r => r.SeparatedBy));
    }

    // ------------------------------------------------------------------------------------------------------------------ invariants


    [Fact]
    public void TheEventsOfEveryShortfallAgreeWithEachOtherAndWithTheF51EventsOfTheSameRun()
    {
        var gaps = 0; var chosen = 0; var persisted = 0; var none = 0;
        foreach (var run in Grid())
        {
            Assert.Equal(Enumerable.Range(1, run.Events.Count), run.Events.Select(e => e.Seq));
            Assert.True(run.Events.Count < SelectionLimits.MaxEventsPerRun / 4, "the shortfall events must leave room under the limit");
            var ranked = run.Events.OfType<ShortfallRanked>().Where(e => e.Attempt == run.Attempt).ToArray();
            var all = run.ShortGaps;
            Assert.Equal(all.Length, ranked.Length);
            var finished = run.Events.OfType<BuildFinished>().Single(e => e.Attempt == run.Attempt);
            for (var i = 0; i < all.Length; i++)
            {
                gaps++;
                var gap = all[i];
                var detected = run.Detected(gap);
                var open = run.Opened(gap);
                var end = run.Resolved(gap);
                var effect = run.Effect(gap);
                Assert.Equal($"a{run.Attempt}/short:{open.Muscle}#{i}", gap);
                // Detection: the first muscle listed is the one acted on, the list is in the order the step takes them and every entry reaches the threshold.
                Assert.Equal(detected.Lacking[0].Muscle, open.Muscle);
                Assert.Equal(detected.Lacking[0].Shortfall, open.ShortfallSets);
                Assert.All(detected.Lacking, l => { Assert.True(l.Shortfall >= detected.Threshold); Assert.Equal(l.Target - l.Tolerance - l.Volume, l.Shortfall); });
                Assert.Equal(detected.Lacking.Select(l => l.Muscle), detected.Lacking.OrderByDescending(l => l.Prioritized).ThenByDescending(l => l.Shortfall).ThenBy(l => Enum.Parse<TrainingMuscleGroup>(l.Muscle)).Select(l => l.Muscle));
                // The events of a gap come in the order the step does things.
                var seqs = new List<int> { detected.Seq, open.Seq };
                seqs.AddRange(run.Steps(gap).Select(e => e.Seq));
                if (run.Ordering(gap) is { } ord) seqs.Add(ord.Seq);
                seqs.AddRange(run.Placements(gap).Select(e => e.Seq));
                seqs.AddRange([ranked[i].Seq, end.Seq, effect.Seq]);
                Assert.Equal(seqs.Order(), seqs);
                Assert.Equal(detected.Seq + 1, open.Seq);
                // The candidates: the ordering lists the survivors, which are the ones F5.1 ranks and the ones this event considers.
                var survivors = run.Ordering(gap)?.Rows.Select(r => r.ExerciseId).ToArray() ?? [];
                Assert.Equal(survivors, end.Considered);
                Assert.Equal(end.Considered, ranked[i].Candidates);
                Assert.Equal(open.PoolSize, survivors.Length + run.Steps(gap).Sum(s => s.Removed.Count));
                Assert.Equal(ranked[i].ChosenExerciseId, end.SelectedId);
                Assert.Equal(ranked[i].ChosenSession, effect.Session);
                // Placement: each candidate is tried in every session in order, until one candidate fits.
                var placements = run.Placements(gap);
                foreach (var group in placements.GroupBy(p => p.ExerciseId)) Assert.Equal(Enumerable.Range(0, group.Count()), group.Select(p => p.Session));
                Assert.Equal(survivors.Where(id => placements.Any(p => p.ExerciseId == id)), placements.Select(p => p.ExerciseId).Distinct());
                var sessionCount = placements.Select(p => p.Session).DefaultIfEmpty(-1).Max() + 1;
                if (end.Outcome == GapOutcome.Chosen)
                {
                    chosen++;
                    var fits = placements.Where(p => p.Fits).ToArray();
                    Assert.All(fits, p => Assert.Equal(end.SelectedId, p.ExerciseId));
                    Assert.Equal(survivors.First(id => placements.Any(p => p.ExerciseId == id && p.Fits)), end.SelectedId);
                    Assert.Equal(fits.MinBy(p => p.Seconds)!.Session, effect.Session);
                    Assert.Equal(fits.First(p => p.Session == effect.Session).Sets, effect.Sets);
                    Assert.False(effect.Exhausted);
                    Assert.Equal("AddedToSession", end.Via);
                    Assert.Equal(survivors.Length - 1, end.Losers.Count);
                    foreach (var loser in end.Losers)
                    {
                        var ahead = Array.IndexOf(survivors, loser.ExerciseId) < Array.IndexOf(survivors, end.SelectedId);
                        Assert.Equal(ahead, loser.Disposition == SelectionDisposition.DidNotFit);
                        // A candidate ahead was tried in every session and fitted in none.
                        if (!ahead) continue;
                        var tried = placements.Where(p => p.ExerciseId == loser.ExerciseId).ToArray();
                        Assert.Equal(sessionCount, tried.Length);
                        Assert.DoesNotContain(tried, p => p.Fits);
                    }
                    Assert.Equal(end.Losers.Any(l => l.Disposition == SelectionDisposition.DidNotFit) ? "FirstThatCanBePlaced" : null, end.DetailCode);
                    Assert.Contains(end.SelectedId!, finished.ExerciseIds);
                }
                else
                {
                    none++;
                    Assert.True(effect.Exhausted && effect.Persists);
                    Assert.Null(end.SelectedId);
                    Assert.Null(effect.Session);
                    Assert.DoesNotContain(placements, p => p.Fits);
                    Assert.Equal(survivors.Length == 0 ? "NoCandidate" : "NoCandidatePlaced", end.DetailCode);
                    Assert.All(end.Losers, l => Assert.Equal((SelectionDisposition.DidNotFit, "H-03"), (l.Disposition, l.RuleId)));
                    Assert.Equal(effect.ShortfallBefore, effect.ShortfallAfter);
                }
                Assert.Equal(open.ShortfallSets, effect.ShortfallBefore);
                Assert.Equal(effect.ShortfallAfter >= detected.Threshold, effect.Persists);
                if (effect.Persists) persisted++;
                // If the same muscle is short again the next time the step looks, its shortfall is the one recomputed here.
                if (!effect.Exhausted && i + 1 < all.Length && run.Opened(all[i + 1]).Muscle == open.Muscle)
                    Assert.Equal(effect.ShortfallAfter, run.Opened(all[i + 1]).ShortfallSets);
                // Ordering rows: sorted by the keys in their directions, SeparatedBy recomputable from the values.
                if (run.Ordering(gap) is not { } rows) continue;
                for (var r = 1; r < rows.Rows.Count; r++)
                {
                    var a = rows.Rows[r - 1].Values; var b = rows.Rows[r].Values;
                    var key = Enumerable.Range(0, 7).First(k => a[k] != b[k]);
                    Assert.Equal(key, rows.Rows[r].SeparatedBy);
                    var inOrder = key switch
                    {
                        2 or 3 => decimal.Parse(a[key]) > decimal.Parse(b[key]),
                        1 or 4 => a[key] == "false",
                        5 => uint.Parse(a[key]) < uint.Parse(b[key]),
                        0 => int.Parse(a[key]) < int.Parse(b[key]),
                        _ => string.CompareOrdinal(a[key], b[key]) < 0
                    };
                    Assert.True(inOrder, $"{gap}: row {r} is not after the previous one on key {key}");
                }
            }
        }
        Assert.True(gaps > 20 && chosen > 0 && none > 0 && persisted > 0, $"the grid must reach every outcome ({gaps}/{chosen}/{none}/{persisted})");
    }

    // ------------------------------------------------------------------------------------------------------------------ non interference

    [Fact]
    public void ObservingTheShortfallsChangesNeitherThePlanNorTheInputsAndAThrowingObserverChangesNothing()
    {
        foreach (var request in new[] { Request(4, 45, TrainingExperience.Advanced, Home), Request(2, 45, TrainingExperience.Intermediate, Full), Request(4, 45, TrainingExperience.Beginner, Full) })
        {
            var catalog = Real.ToArray();
            var before = JsonSerializer.Serialize(catalog, Json);
            var requestBefore = JsonSerializer.Serialize(request, Json);
            var plain = Canonical(TrainingProgramGenerator.Generate(request, catalog));
            Assert.Equal(plain, Canonical(TrainingProgramGenerator.Generate(request, catalog, new Recorder())));
            Assert.Equal(plain, Canonical(TrainingProgramGenerator.Generate(request, catalog, new Thrower())));
            Assert.Equal(before, JsonSerializer.Serialize(catalog, Json));
            Assert.Equal(requestBefore, JsonSerializer.Serialize(request, Json));
        }
    }

    [Fact]
    public void ConcurrentRunsKeepTheirOwnShortfallsAndEachTraceEqualsTheOneOfASoloRun()
    {
        var recorders = new Recorder[6];
        var requests = Enumerable.Range(0, 6).Select(i => Request(4, 45, TrainingExperience.Advanced, Home, seed: i + 1)).ToArray();
        Parallel.For(0, recorders.Length, i =>
        {
            recorders[i] = new Recorder();
            TrainingProgramGenerator.Generate(requests[i], Real, recorders[i]);
        });
        for (var i = 0; i < recorders.Length; i++)
        {
            var events = recorders[i].Events;
            Assert.Equal(Enumerable.Range(1, events.Count), events.Select(e => e.Seq));
            var alone = new Recorder();
            TrainingProgramGenerator.Generate(requests[i], Real, alone);
            Assert.Equal(JsonSerializer.Serialize(alone.Events.Cast<object>(), Json), JsonSerializer.Serialize(events.Cast<object>(), Json));
            Assert.Equal(events.OfType<GapOpened>().Where(g => g.Kind == GapKind.Shortfall).Select(g => g.GapId), events.OfType<ShortfallEffect>().Select(e => e.GapId));
        }
    }

    [Fact]
    public void ARunStartedFromInsideAnObserverDoesNotContaminateTheOuterShortfallTrace()
    {
        var request = Request(4, 45, TrainingExperience.Advanced, Home);
        var alone = new Recorder();
        TrainingProgramGenerator.Generate(request, Real, alone);
        var inner = new Recorder();
        var nested = new Reentrant(() => TrainingProgramGenerator.Generate(Request(2, 45, TrainingExperience.Intermediate, Full), Real, inner));
        TrainingProgramGenerator.Generate(request, Real, nested);
        Assert.NotEmpty(inner.Events.OfType<ShortfallEffect>());
        Assert.Equal(JsonSerializer.Serialize(alone.Events.Cast<object>(), Json), JsonSerializer.Serialize(nested.Events.Cast<object>(), Json));
    }

    // ------------------------------------------------------------------------------------------------------------------ the trace itself

    [Fact]
    public void AShortfallTraceMarksAsDidNotFitTheCandidatesAheadOfTheChosenOneAndSeparatesTheRestByTheirKey()
    {
        // No real catalog fails an earlier candidate and places a later one: the path is exercised on the trace itself.
        var recorder = new Recorder();
        var run = SelectionRun.Start(recorder)!;
        var trace = new ShortfallTrace(new SelectionWatch(run, 1), 0, "Calves");
        trace.Ordered([("a", ["0", "false", "70", "2", "false", "9", "a"]), ("b", ["0", "false", "70", "2", "false", "10", "b"]), ("c", ["0", "false", "50", "2", "false", "11", "c"]),
            ("d", ["0", "false", "50", "0", "false", "12", "d"])]);
        trace.Resolve(["a", "b", "c", "d"], "b");
        var end = recorder.Events.OfType<GapResolved>().Single();
        Assert.Equal(("b", "FirstThatCanBePlaced", ObservationState.Observed, "H-02", "IntrinsicPriority"), (end.SelectedId, end.DetailCode, end.DecisiveState, end.DecisiveRuleId, end.DecisiveCriterion));
        Assert.Equal([("a", SelectionDisposition.DidNotFit, "H-03", (int?)null), ("c", SelectionDisposition.LostByOrdering, "H-02", (int?)2), ("d", SelectionDisposition.LostByOrdering, "H-02", 2)],
            end.Losers.Select(l => (l.ExerciseId, l.Disposition, l.RuleId, l.DecidedByKey)));
        // The chosen one tied with the next on everything but the seed: the seed decides.
        var tie = new Recorder();
        var tieRun = SelectionRun.Start(tie)!;
        var tieTrace = new ShortfallTrace(new SelectionWatch(tieRun, 1), 1, "Calves");
        tieTrace.Ordered([("x", ["0", "false", "70", "2", "false", "9", "x"]), ("y", ["0", "false", "70", "2", "false", "10", "y"])]);
        tieTrace.Resolve(["x", "y"], "x");
        var tied = tie.Events.OfType<GapResolved>().Single();
        Assert.Equal((ObservationState.Observed, "T-02", "TieBreak"), (tied.DecisiveState, tied.DecisiveRuleId, tied.DecisiveCriterion));
        Assert.Equal((SelectionDisposition.LostByTieBreak, "T-02", (int?)5), (tied.Losers.Single().Disposition, tied.Losers.Single().RuleId, tied.Losers.Single().DecidedByKey));
        run.Finish(true, 1);
        tieRun.Finish(true, 1);
    }
}
