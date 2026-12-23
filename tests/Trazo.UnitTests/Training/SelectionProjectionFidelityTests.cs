using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.Application.EngineConfig;
using Trazo.UnitTests.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F5.2, delivery 8: weekly variety (M-13) as its own decisive criterion, and the projection of a trace onto the shadow comparison. Oracles: literals read from hand-built squat
/// pools (the plan says which squat each session really got), counterfactuals that change one input, hand-built event lists with explicit expected gaps, and invariants
/// between the projection and the events it reads. The projector is never asked to agree with itself.
/// </summary>
public sealed class SelectionProjectionFidelityTests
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

    private static TrainingExerciseCandidate Squat(string id, int priority) => Template with { ExerciseId = id, Name = id, SelectionPriority = priority };

    private static IReadOnlyCollection<TrainingExerciseCandidate> Pool(params TrainingExerciseCandidate[] squats) =>
        Real.Where(c => c.MovementPattern != TrainingMovementPattern.Squat).Concat(squats).ToArray();

    private static IReadOnlyCollection<TrainingExerciseCandidate> Four() => Pool(Squat("sq-a", 90), Squat("sq-b", 80), Squat("sq-c", 70), Squat("sq-d", 10));

    private static TrainingProgramGenerationRequest Request(int seed = 3, int? rotation = null) =>
        new(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 4, Days, 60, Material, [],
            RotationIndex: rotation, PreviousBlockExerciseIds: null, SelectionSeed: seed);

    private static (TrainingProgramGenerationResult Result, IReadOnlyList<SelectionEvent> Events) Run(IReadOnlyCollection<TrainingExerciseCandidate> catalog, TrainingProgramGenerationRequest request)
    {
        var recorder = new Recorder();
        var result = TrainingProgramGenerator.Generate(request, catalog, recorder);
        return (result, recorder.Events);
    }

    private static string SquatOf(TrainingProgramGenerationResult result, int session) =>
        result.Prescription!.Sessions.Where(s => s.WeekNumber == 1).ElementAt(session).Exercises.Select(e => e.ExerciseId).Single(id => id.StartsWith("sq-", StringComparison.Ordinal));

    private static (ShadowGap Gap, ShadowDecision Decision) MainSquat(ProjectedTrace trace, int session) =>
        trace.Records.Single(r => r.Gap.Pattern == "main:Squat" && r.Gap.Session == session);

    // ---------------------------------------------------------------------------------------------------- weekly variety as the decisive criterion

    [Fact]
    public void WhenTheWeeklyCounterMovesTheChoiceTheDecisiveCriterionIsWeeklyVariety_AndThePlanAgrees()
    {
        var (result, events) = Run(Four(), Request());
        // The plan says what really happened: session 0 takes the best of the window, session 1 the one not yet used this week.
        Assert.Equal(("sq-a", "sq-b"), (SquatOf(result, 0), SquatOf(result, 1)));
        var trace = DecisionProjector.Project(events);
        var first = MainSquat(trace, 0).Decision;
        var second = MainSquat(trace, 1).Decision;
        Assert.Equal(("sq-a", DecisiveCriterion.IntrinsicPriority, "P-07"), (first.SelectedExerciseId, first.Decisive, first.RuleId));
        Assert.Equal(("sq-b", DecisiveCriterion.WeeklyVariety, "M-13"), (second.SelectedExerciseId, second.Decisive, second.RuleId));
        var end = events.OfType<GapResolved>().Single(e => e.GapId.EndsWith("/s1/main0", StringComparison.Ordinal) && e.Attempt == events.OfType<ResultReturned>().Single().Attempt);
        Assert.Equal(("M-13", "WeeklyVariety"), (end.DecisiveRuleId, end.DecisiveCriterion));
    }

    [Fact]
    public void WithOnlyOnePlaceInTheWindowNothingIsDecidedByVariety_Counterfactual()
    {
        // Same pool, but the second best is out of the window (more than 20 points below): there is nothing to vary between.
        var (result, events) = Run(Pool(Squat("sq-a", 90), Squat("sq-b", 60), Squat("sq-c", 50), Squat("sq-d", 10)), Request());
        Assert.Equal(("sq-a", "sq-a"), (SquatOf(result, 0), SquatOf(result, 1)));
        var trace = DecisionProjector.Project(events);
        var second = MainSquat(trace, 1).Decision;
        Assert.NotEqual(DecisiveCriterion.WeeklyVariety, second.Decisive);
        Assert.Equal((DecisiveCriterion.IntrinsicPriority, "T-01"), (second.Decisive, second.RuleId));
    }

    [Fact]
    public void TheNewCriterionIsTheLastOfBothEnumsAndNoEarlierValueMoved()
    {
        Assert.Equal(10, (int)DecisiveCriterion.WeeklyVariety);
        Assert.Equal(9, (int)DecisiveCriterion.UnevaluatedData);
        Assert.Equal(14, (int)DifferenceKind.WeeklyVariety);
        Assert.Equal(13, (int)DifferenceKind.NotComparable);
        Assert.Equal(Enum.GetNames<DecisiveCriterion>().Order(StringComparer.Ordinal), SelectionDecisiveCriteria.Names.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ADecisionByWeeklyVarietyIsClassifiedAsSuch_EndToEnd()
    {
        var (_, events) = Run(Four(), Request());
        var trace = DecisionProjector.Project(events);
        var gaps = trace.Gaps.Where(g => g.Pattern == "main:Squat").ToArray();
        var recorded = trace.AsDecider("rule-recorded");
        // The other side always takes the best candidate and declares that the first of the order decided.
        var alternative = new FirstOfOrder("rule-first", "cfg:other");
        var run = ShadowRunner.Run(new ShadowRunDefinition("e2e", gaps, new FromRecords(trace), alternative, recorded));
        // Both sides agree in session 0 and differ in session 1, where the recorded side went by weekly variety.
        Assert.Equal(DifferenceKind.NoDifference, run.Comparison.Differences.Single(d => d.Gap.Session == 0).Kind);
        var difference = run.Comparison.Differences.Single(d => d.Gap.Session == 1);
        Assert.Equal((1, "sq-a", "sq-b", DecisiveCriterion.WeeklyVariety), (difference.Gap.Session, difference.Current, difference.Alternative, difference.Criterion));
        Assert.Equal(DifferenceKind.WeeklyVariety, difference.Kind);
        Assert.Equal(DifferenceSeverity.Relevant, difference.Severity);
        Assert.Equal(run.Comparison.Differences.Count(d => d.Kind == DifferenceKind.WeeklyVariety), run.Comparison.Summary.ByKind[DifferenceKind.WeeklyVariety]);
    }

    private sealed class FromRecords(ProjectedTrace trace) : IShadowCandidateSource
    {
        public IReadOnlyList<ShadowCandidateFact> GetCandidates(ShadowGap gap) =>
            trace.Records.Where(r => r.Gap.Key == gap.Key).SelectMany(r => r.Decision.Candidates).Select(c => new ShadowCandidateFact(c.ExerciseId, c.Evaluated, c.DiscardedBy)).ToArray();
    }

    private sealed class FirstOfOrder(string ruleId, string configurationId) : IShadowDecider
    {
        public string RuleId => ruleId;
        public string ConfigurationId => configurationId;
        public string EngineVersion => TrainingProgramGenerator.EngineVersion;
        public ShadowDecision Decide(ShadowGap gap, IReadOnlyList<ShadowCandidateFact> candidates)
        {
            var eligible = candidates.Where(c => c.DiscardedBy is null).Select(c => c.ExerciseId).Order(StringComparer.Ordinal).ToArray();
            return new ShadowDecision(eligible[0], DecisiveCriterion.TieBreak, ShadowCandidates.FromFacts(candidates, eligible), configurationId, null, TrainingProgramGenerator.EngineVersion, ruleId);
        }
    }

    // ---------------------------------------------------------------------------------------------------- the projection, literal

    [Fact]
    public void AGapOfTheRealRunIsProjectedWithItsSelectionDiscardsAndOrder_ManualLiterals()
    {
        var (_, events) = Run(Four(), Request());
        var trace = DecisionProjector.Project(events);
        var (gap, decision) = MainSquat(trace, 0);
        Assert.Equal(("main:Squat", 0, 1, "Hypertrophy", "Intermediate", 3), (gap.Pattern, gap.Place, gap.Week, gap.Goal, gap.Level, gap.Seed));
        Assert.Equal("barbell+bench+cable+dumbbell+leg-press-machine+pull-up-bar+squat-rack", gap.Equipment);
        // sq-d is outside the 20-point window: dropped by the window, not by a stage with a reason of its own.
        Assert.Equal(("sq-d", (int?)null, DecisionProjector.WindowDiscard), (decision.Candidates[0].ExerciseId, decision.Candidates[0].Position, decision.Candidates[0].DiscardedBy));
        Assert.Equal(["sq-a", "sq-b", "sq-c"], decision.Eligible);
        Assert.Equal(new int?[] { 0, 1, 2 }, decision.Candidates.Skip(1).Select(c => c.Position));
        Assert.All(decision.Candidates, c => Assert.True(c.Evaluated));
        Assert.Equal("cfg:none", decision.ConfigurationId);   // no stamp was declared by this caller: nothing is invented
        Assert.Equal(TrainingProgramGenerator.EngineVersion, trace.EngineVersion);
        Assert.True(trace.Complete);
    }

    [Fact]
    public void ThePoolsDiscardsKeepTheDispositionAndTheStageOfTheTrace_ManualLiterals()
    {
        var (_, events) = Run(Four(), Request());
        var trace = DecisionProjector.Project(events);
        // An accessory gap: the first discards are the hard filter of the accessory pool (A-F03), as the trace says.
        var accessory = trace.Records.First(r => r.Gap.Pattern == "acc:Regular").Decision;
        Assert.Contains(accessory.Candidates, c => c is { ExerciseId: "leg-curl", DiscardedBy: "ExcludedByHardFilter:A-F03" });
        var traced = events.OfType<CandidatesEvaluated>().First(e => e.StageId == "A-F03").Removed.Select(r => r.ExerciseId);
        Assert.Contains("leg-curl", traced);
    }

    [Fact]
    public void EveryGapOfEveryRunIsProjectedOnceWithAKeyNoOtherGapShares()
    {
        foreach (var seed in new[] { 1, 3, 7 })
            foreach (var rotation in new int?[] { null, 2 })
            {
                var (_, events) = Run(Four(), Request(seed, rotation));
                var trace = DecisionProjector.Project(events);
                var returned = events.OfType<ResultReturned>().Single().Attempt;
                var opened = events.OfType<GapOpened>().Count(g => g.Attempt == returned && events.OfType<GapResolved>().All(r => r.GapId != g.GapId || r.Outcome != GapOutcome.NotApplicable));
                Assert.Equal(opened, trace.Gaps.Count);
                Assert.Equal(trace.Gaps.Count, trace.Gaps.Select(g => g.Key).Distinct(StringComparer.Ordinal).Count());
                Assert.Equal(trace.Records.Count, trace.Records.Select(r => r.Gap.Key).Distinct(StringComparer.Ordinal).Count());
                Assert.All(trace.Records, r => Assert.Contains(r.Gap, trace.Gaps));
            }
    }

// ---------------------------------------------------------------------------------------------------- synthetic traces: what is not applicable, not recorded, unknown

    private static GapOpened Opened(string id, GapKind kind, int session = 0, string? pattern = "Squat", string? slotKind = null, string? muscle = null) =>
        new(1, id, kind, session, "", 0, pattern, slotKind, muscle, null, "Test", 3, false, null);

    private static GapResolved Resolved(string id, GapOutcome outcome, string? selected, ObservationState state = ObservationState.Observed, string? criterion = "TieBreak", params string[] considered) =>
        new(1, id, outcome, selected, "Test", state, state == ObservationState.Observed ? "T-02" : null, state == ObservationState.Observed ? criterion : null, considered, [], null);

    private static RunDeclared Header(SelectionStamp? stamp = null) =>
        new("selection-trace/2", "run-x", "0.42.0", "Hypertrophy", "Beginner", 9, "FullBody", [], null, "barbell+bench", ["v1"], "f", stamp, false);

    private static IReadOnlyList<SelectionEvent> Wrap(bool truncated, params SelectionEvent[] body) =>
        new SelectionEvent[] { Header(new SelectionStamp(7, 1, 2, 3, "0123456789abcdef0123", "test")) }.Concat(body).Append(new RunSummary(body.Length + 2, truncated, 0, 0, true, 1)).ToArray();

    [Fact]
    public void AGapThatDidNotApplyIsNotAGap_AndAGapThatAppliedButWasNeverResolvedHasNoRecord()
    {
        var events = Wrap(false,
            Opened("g1", GapKind.Main), Resolved("g1", GapOutcome.Chosen, "a", considered: ["a", "b"]),
            Opened("g2", GapKind.Accessory, slotKind: "Regular"), Resolved("g2", GapOutcome.NotApplicable, null, ObservationState.NotApplicable),
            Opened("g3", GapKind.Accessory, slotKind: "Arms"));
        var trace = DecisionProjector.Project(events);
        Assert.Equal(["main:Squat", "acc:Arms"], trace.Gaps.Select(g => g.Pattern));
        Assert.Equal(["main:Squat"], trace.Records.Select(r => r.Gap.Pattern));
        // The unresolved gap is left without a decision, so the comparison will report it as a technical error and not as a choice.
        var run = ShadowRunner.Run(new ShadowRunDefinition("x", trace.Gaps, new FromRecords(trace), new FirstOfOrder("r1", "c1"), trace.AsDecider("r2")));
        Assert.Contains(run.Comparison.Differences, d => d.Gap.Pattern == "acc:Arms" && d.Kind == DifferenceKind.TechnicalError);
    }

    [Fact]
    public void TheConfigurationAndEngineAreThoseOfTheStampTheTraceDeclared_AndATruncatedTraceIsMarkedIncomplete()
    {
        var events = Wrap(true, Opened("g1", GapKind.Main), Resolved("g1", GapOutcome.Chosen, "a", considered: ["a"]));
        var trace = DecisionProjector.Project(events);
        Assert.Equal(("cfg:7:0123456789abcdef", "0.42.0", false), (trace.ConfigurationId, trace.EngineVersion, trace.Complete));
        Assert.Equal(("run-x", "Hypertrophy", "Beginner", 9, "barbell+bench"), (trace.Gaps[0].CaseName, trace.Gaps[0].Goal, trace.Gaps[0].Level, trace.Gaps[0].Seed, trace.Gaps[0].Equipment));
        var recorded = trace.AsDecider("r").Decide(trace.Gaps[0], []);
        Assert.Equal(("cfg:7:0123456789abcdef", "0.42.0", "r"), (recorded.ConfigurationId, recorded.EngineVersion, recorded.RuleId));
    }

    [Fact]
    public void ACriterionTheTraceDidNotObserveIsNeverTurnedIntoOne()
    {
        var events = Wrap(false,
            Opened("g1", GapKind.Main), Resolved("g1", GapOutcome.Chosen, "a", ObservationState.NotRecorded, null, "a", "b"),
            Opened("g2", GapKind.Main, session: 1), Resolved("g2", GapOutcome.Chosen, "a", ObservationState.NotApplicable, null, "a"),
            Opened("g3", GapKind.Main, session: 2), Resolved("g3", GapOutcome.Chosen, "a", ObservationState.Observed, "NotACriterion", "a", "b"));
        var trace = DecisionProjector.Project(events);
        Assert.All(trace.Records, r => Assert.Equal(DecisiveCriterion.Undeclared, r.Decision.Decisive));
        Assert.All(trace.Records, r => Assert.Null(r.Decision.Error));
    }

    [Fact]
    public void AFailedGapCarriesItsFailureAndASubstitutedOneItsSelection()
    {
        var failed = new GapResolved(1, "g1", GapOutcome.Failed, null, null, ObservationState.NotApplicable, null, null, [], [], "NoCandidate");
        var swapped = new GapResolved(1, "g2", GapOutcome.Substituted, "b", "Test", ObservationState.Observed, "T-02", "TieBreak", ["a", "b"], [], "a");
        var trace = DecisionProjector.Project(Wrap(false, Opened("g1", GapKind.Main), failed, Opened("g2", GapKind.Main, session: 1), swapped));
        Assert.Equal(("gap-failed:NoCandidate", (string?)null), (trace.Records[0].Decision.Error, trace.Records[0].Decision.SelectedExerciseId));
        Assert.Equal(("b", (string?)null), (trace.Records[1].Decision.SelectedExerciseId, trace.Records[1].Decision.Error));
    }

    [Fact]
    public void AStageThatRemovedACandidateWinsOverTheWindow_AndEveryDiscardIsListedOnce()
    {
        var removed = new CandidatesEvaluated(1, "g1", "P-03", ["a", "b"], [new RemovedCandidate("z", SelectionDisposition.ExcludedByHardFilter, "P-03", "NotReviewed")]);
        var window = new WindowApplied(1, "g1", "T-01", 90, 20, ["a", "b"], ["z", "y"]);
        var trace = DecisionProjector.Project(Wrap(false, Opened("g1", GapKind.Main), removed, window, Resolved("g1", GapOutcome.Chosen, "a", considered: ["a", "b"])));
        var candidates = trace.Records.Single().Decision.Candidates;
        Assert.Equal(
            [("z", (int?)null, "ExcludedByHardFilter:P-03"), ("y", null, DecisionProjector.WindowDiscard), ("a", 0, null), ("b", 1, null)],
            candidates.Select(c => (c.ExerciseId, c.Position, c.DiscardedBy)));
    }

    [Fact]
    public void AnAlternativesRequestIsProjectedByItsFirstReturnedAlternativeAndTheRestOfTheRankingStaysInTheTrace()
    {
        var recorder = new Recorder();
        var result = TrainingExerciseAlternativeFinder.Find("bench-press", [], Real.ToList(), new HashSet<string>(), TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, [], 5, recorder);
        var trace = DecisionProjector.Project(recorder.Events);
        var (gap, decision) = Assert.Single(trace.Records);
        Assert.Equal(("alt:bench-press", 0, ""), (gap.Pattern, gap.Place, gap.Goal));   // a request has no header: nothing about the person is invented
        Assert.Equal(result.Alternatives[0].ExerciseId, decision.SelectedExerciseId);
        Assert.Equal(DecisiveCriterion.TieBreak, decision.Decisive);
        Assert.Equal(11, decision.Eligible.Count);   // the whole ranking is the list of eligible candidates; the cut is not a discard
        Assert.Equal(23 + 117, decision.Candidates.Count(c => c.DiscardedBy is not null));   // 23 by eligibility (X-01) and 117 by the match level (X-02)
        Assert.Contains(decision.Candidates, c => c.DiscardedBy == "ExcludedByHardFilter:X-01");
        Assert.Contains(decision.Candidates, c => c.DiscardedBy == "CannotCoverGap:X-02");
        Assert.Equal("cfg:none", decision.ConfigurationId);
    }

    [Fact]
    public void ProjectingChangesNothingAndTwoProjectionsOfTheSameEventsAreTheSame_AlsoConcurrently()
    {
        var (_, events) = Run(Four(), Request());
        var before = JsonSerializer.Serialize(events.Cast<object>(), Json);
        var reference = JsonSerializer.Serialize(DecisionProjector.Project(events), Json);
        var results = new string[8];
        Parallel.For(0, results.Length, i => results[i] = JsonSerializer.Serialize(DecisionProjector.Project(events), Json));
        Assert.All(results, r => Assert.Equal(reference, r));
        Assert.Equal(before, JsonSerializer.Serialize(events.Cast<object>(), Json));
    }

    [Fact]
    public void AnEmptyTraceProjectsToNothing_AndNullIsRejected()
    {
        var trace = DecisionProjector.Project([]);
        Assert.Empty(trace.Gaps);
        Assert.Empty(trace.Records);
        Assert.Throws<ArgumentNullException>(() => DecisionProjector.Project(null!));
    }

    [Fact]
    public void ACriterionNamedByAnEventThatSaysItIsNotRecordedIsStillUndeclared()
    {
        var odd = new GapResolved(1, "g1", GapOutcome.Chosen, "a", "Test", ObservationState.NotRecorded, "T-02", "Rotation", ["a"], [], null);
        var trace = DecisionProjector.Project(Wrap(false, Opened("g1", GapKind.Main), odd));
        Assert.Equal(DecisiveCriterion.Undeclared, trace.Records.Single().Decision.Decisive);
    }

    [Fact]
    public void SeveralGapsOfTheSameSlotInOneSessionGetDistinctPlaces_AndOtherSessionsStartOver()
    {
        var events = Wrap(false,
            Opened("g1", GapKind.Accessory, slotKind: "Regular"), Resolved("g1", GapOutcome.Chosen, "a", considered: ["a"]),
            Opened("g2", GapKind.Accessory, slotKind: "Regular"), Resolved("g2", GapOutcome.Chosen, "b", considered: ["b"]),
            Opened("g3", GapKind.Accessory, slotKind: "Regular"), Resolved("g3", GapOutcome.Chosen, "c", considered: ["c"]),
            Opened("g4", GapKind.Accessory, session: 1, slotKind: "Regular"), Resolved("g4", GapOutcome.Chosen, "d", considered: ["d"]));
        var gaps = DecisionProjector.Project(events).Gaps;
        Assert.Equal([(0, 0), (0, 1), (0, 2), (1, 0)], gaps.Select(g => (g.Session, g.Place)));
        Assert.Equal(4, gaps.Select(g => g.Key).Distinct().Count());
    }

    [Fact]
    public void OnlyTheReturnedAttemptOfATraceIsProjected_Synthetic()
    {
        var abandoned = new GapOpened(2, "g9", GapKind.Main, 0, "", 0, "Squat", null, null, null, "Test", 3, false, null);
        var abandonedEnd = new GapResolved(2, "g9", GapOutcome.Chosen, "z", "Test", ObservationState.Observed, "T-02", "TieBreak", ["z"], [], null);
        var trace = DecisionProjector.Project(Wrap(false, Opened("g1", GapKind.Main), Resolved("g1", GapOutcome.Chosen, "a", considered: ["a"]), abandoned, abandonedEnd));
        Assert.Equal(["a"], trace.Records.Select(r => r.Decision.SelectedExerciseId));
        Assert.Single(trace.Gaps);
    }

    [Fact]
    public void AnExerciseConsideredTwiceIsOneCandidateWithItsFirstPosition()
    {
        var trace = DecisionProjector.Project(Wrap(false, Opened("g1", GapKind.Main), Resolved("g1", GapOutcome.Chosen, "a", considered: ["a", "a", "b"])));
        Assert.Equal([("a", (int?)0), ("b", 1)], trace.Records.Single().Decision.Candidates.Select(c => (c.ExerciseId, c.Position)));
    }
}
