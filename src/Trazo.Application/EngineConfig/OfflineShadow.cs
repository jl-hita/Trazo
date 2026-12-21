using System.Globalization;
using System.Text;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;

namespace Trazo.Application.EngineConfig;

// F5.4: the offline execution of a shadow comparison over a grid of synthetic profiles. It consumes the two snapshots of F5.3 (the configuration in
// force, A, and a published candidate, B), generates the same scenarios under each with the REAL generator, projects each trace (F5.2) onto the shadow
// vocabulary and hands both sides to the offline runner (F5.0). It is pure: no database, clock, randomness, file or network, nothing persisted, and the
// generator it calls is the one production calls, with an observer that only records. It decides no rule of its own: what A and B choose is whatever the
// configurations and the generator produce.

/// <summary>Who is to blame when a scenario could not be compared. The three never share a code: a configuration that cannot supply candidates is not an evaluation that failed.</summary>
public enum ShadowFailureClass
{
    /// <summary>The configuration cannot supply candidates (none could be mapped).</summary>
    Configuration,
    /// <summary>The generator ran and refused or could not build the block (it returned errors).</summary>
    Evaluation,
    /// <summary>Something unexpected threw while running the scenario.</summary>
    Infrastructure
}

/// <summary>One synthetic profile of the grid. <see cref="Name"/> is unique and stable; it becomes the correlation id of the runs.</summary>
public sealed record ShadowScenario(string Name, PlanProfile Profile, int Seed);

/// <summary>The grid of F5.4. Synthetic by construction: no user, no history, no real preference.</summary>
public static class ShadowGrid
{
    public const string StandardId = "standard-v1";

    private static readonly string[] FullGym = ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"];
    private static readonly string[] Dumbbells = ["dumbbell", "bench"];

    /// <summary>goal (2) × experience (3) × schedule (2) × equipment (3) × seed (2) = 72 scenarios, in a fixed order.</summary>
    public static IReadOnlyList<ShadowScenario> Standard()
    {
        var scenarios = new List<ShadowScenario>();
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            foreach (var level in new[] { TrainingExperience.Beginner, TrainingExperience.Intermediate, TrainingExperience.Advanced })
                foreach (var (days, split, daysName) in new (DayOfWeek[], TrainingProgramSplit, string)[]
                {
                    ([DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], TrainingProgramSplit.Automatic, "3d"),
                    ([DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday], TrainingProgramSplit.UpperLower, "4d")
                })
                    foreach (var (equipment, equipmentName) in new (string[], string)[] { (FullGym, "gym"), (Dumbbells, "dumbbells"), ([], "none") })
                        foreach (var seed in new[] { 1, 2 })
                        {
                            var name = $"{goal}-{level}-{daysName}-{equipmentName}-s{seed}".ToLowerInvariant();
                            var profile = new PlanProfile(goal, level, new DateOnly(2026, 11, 16), 12, days, 75, equipment, [], [], split, true, 4);
                            scenarios.Add(new ShadowScenario(name, profile, seed));
                        }
        return scenarios;
    }
}

/// <summary>What one side did with one scenario.</summary>
public sealed record ShadowSideOutcome(bool Generated, ShadowFailureClass? Failure, string? Code)
{
    public static ShadowSideOutcome Ok { get; } = new(true, null, null);
    public static ShadowSideOutcome Failed(ShadowFailureClass failure, string code) => new(false, failure, code);
}

/// <summary>
/// Descriptive numbers of one generated program (block 1, and the continuity with block 2). They describe; none is an acceptance criterion.
/// <see cref="KeptInNextBlock"/> is how many of the distinct exercises of block 2 were already in block 1 (continuity); the rest rotated.
/// </summary>
public sealed record ProgramMetrics(
    int Sessions, int Slots, int DistinctExercises, int DistinctPatterns, int MusclesWithPrimaryWork, int MaxRepeatsOfOneExercise,
    int NextBlockDistinctExercises, int KeptInNextBlock);

public sealed record ShadowScenarioResult(
    string Name, ShadowSideOutcome CurrentBlock1, ShadowSideOutcome AlternativeBlock1, ShadowSideOutcome CurrentBlock2, ShadowSideOutcome AlternativeBlock2,
    ProgramMetrics? CurrentMetrics, ProgramMetrics? AlternativeMetrics, int ExercisesOnlyInCurrent, int ExercisesOnlyInAlternative)
{
    /// <summary>Block 1 was generated and compared on both sides.</summary>
    public bool Compared => CurrentBlock1.Generated && AlternativeBlock1.Generated;
}

/// <summary>The side of a comparison as the report names it: which configuration, hash and source.</summary>
public sealed record ShadowSideIdentity(int ConfigId, int ContributionSet, int PriorityModel, int SelectionRule, string ManifestHash, string Source);

public sealed record OfflineShadowReport(
    string RunId, string GridId, string EngineVersion, ShadowSideIdentity Current, ShadowSideIdentity Alternative, bool SelfComparison,
    int CatalogItems, int CurrentCandidates, int AlternativeCandidates, int CurrentSkipped, int AlternativeSkipped,
    IReadOnlyList<ShadowScenarioResult> Scenarios, ShadowRunResult? Run, int IncompleteTraces, IReadOnlyList<string> Limitations)
{
    public const string Evidence = "offline execution over a synthetic grid with the catalog supplied; not an observation of production";

    public int ScenarioCount => Scenarios.Count;
    public int ComparedScenarios => Scenarios.Count(s => s.Compared);
    public int OneSidedScenarios => Scenarios.Count(s => s.CurrentBlock1.Generated != s.AlternativeBlock1.Generated);
    public int NotGeneratedOnEitherSide => Scenarios.Count(s => !s.CurrentBlock1.Generated && !s.AlternativeBlock1.Generated);

    /// <summary>Deterministic text: equal inputs give the same bytes. It carries no date, user or path.</summary>
    public string ToText()
    {
        var text = new StringBuilder();
        void Line(string value) => text.Append(value).Append('\n');
        string Side(ShadowSideIdentity s) => string.Create(CultureInfo.InvariantCulture,
            $"config {s.ConfigId} (contributions {s.ContributionSet}, priorities {s.PriorityModel}, rule {s.SelectionRule}) hash {s.ManifestHash[..Math.Min(16, s.ManifestHash.Length)]} source {s.Source}");
        Line($"offline-shadow run={RunId} grid={GridId} engine={EngineVersion}");
        Line($"evidence={Evidence}");
        Line($"current={Side(Current)}");
        Line($"alternative={Side(Alternative)}");
        Line($"self-comparison={SelfComparison}");
        Line($"catalog-items={CatalogItems} candidates-current={CurrentCandidates} candidates-alternative={AlternativeCandidates} skipped-current={CurrentSkipped} skipped-alternative={AlternativeSkipped}");
        Line($"scenarios={ScenarioCount} compared={ComparedScenarios} one-sided={OneSidedScenarios} generated-on-neither={NotGeneratedOnEitherSide}");
        foreach (var s in Scenarios)
        {
            string Out(ShadowSideOutcome o) => o.Generated ? "ok" : $"{o.Failure}:{o.Code}";
            Line($"scenario {s.Name} | b1 current={Out(s.CurrentBlock1)} alternative={Out(s.AlternativeBlock1)} | b2 current={Out(s.CurrentBlock2)} alternative={Out(s.AlternativeBlock2)}"
                + (s.Compared ? $" | only-current={s.ExercisesOnlyInCurrent} only-alternative={s.ExercisesOnlyInAlternative}" : ""));
        }
        Aggregate(text, "current", Scenarios.Where(s => s.Compared && s.CurrentMetrics is not null).Select(s => s.CurrentMetrics!).ToList());
        Aggregate(text, "alternative", Scenarios.Where(s => s.Compared && s.AlternativeMetrics is not null).Select(s => s.AlternativeMetrics!).ToList());
        Line($"incomplete-traces={IncompleteTraces}");
        Line($"scenarios-with-identical-exercises={Scenarios.Count(s => s.Compared && s.ExercisesOnlyInCurrent == 0 && s.ExercisesOnlyInAlternative == 0)}");
        if (Run is null) Line("comparison=none (no scenario could be compared)");
        else text.Append(Run.ToText());
        foreach (var limitation in Limitations) Line($"limitation: {limitation}");
        return text.ToString();
    }

    public string Hash() => EngineCanonical.Sha256Hex(ToText());

    private static void Aggregate(StringBuilder text, string side, IReadOnlyList<ProgramMetrics> metrics)
    {
        if (metrics.Count == 0) { text.Append(CultureInfo.InvariantCulture, $"metrics.{side}=none\n"); return; }
        string Mean(Func<ProgramMetrics, int> f) => (metrics.Sum(f) / (decimal)metrics.Count).ToString("0.00", CultureInfo.InvariantCulture);
        text.Append(CultureInfo.InvariantCulture,
            $"metrics.{side} programs={metrics.Count} mean-sessions={Mean(m => m.Sessions)} mean-slots={Mean(m => m.Slots)} mean-distinct-exercises={Mean(m => m.DistinctExercises)} "
            + $"mean-patterns={Mean(m => m.DistinctPatterns)} mean-muscles-with-primary-work={Mean(m => m.MusclesWithPrimaryWork)} max-repeats={metrics.Max(m => m.MaxRepeatsOfOneExercise)} "
            + $"next-block-distinct={metrics.Sum(m => m.NextBlockDistinctExercises)} next-block-kept={metrics.Sum(m => m.KeptInNextBlock)}\n");
    }
}

/// <summary>Records every event of one run and tells it who it is: the scenario (correlation id) and the stamp of the side.</summary>
internal sealed class RecordingObserver(string correlationId, SelectionStamp stamp) : ISelectionObserver
{
    public List<SelectionEvent> Events { get; } = [];
    public SelectionRunContext? Context { get; } = new(correlationId, stamp);
    public void Observe(SelectionEvent selectionEvent) => Events.Add(selectionEvent);
}

public static class OfflineShadowEvaluator
{
    /// <summary>
    /// The rule id a side is reported under: its ROLE and its selection rule. The role keeps the two sides apart even when the candidate is the configuration in force
    /// (a self-comparison is a valid run that must show zero differences, not an invalid one), so the runner's "same rule and configuration" guard never hides it.
    /// </summary>
    private static string RuleOf(string role, ShadowSideIdentity side) => string.Create(CultureInfo.InvariantCulture, $"{role}:rule-{side.SelectionRule}");

    private static ShadowSideIdentity Identity(EngineSnapshot s) =>
        new(s.Stamp.ConfigId, s.Stamp.ContributionSet, s.Stamp.PriorityModel, s.Stamp.SelectionRule, s.Stamp.ManifestHash, s.Stamp.Source);

    /// <summary>
    /// Runs the grid under both sides of <paramref name="pair"/>. The catalog is only read. Cancellation is honoured between scenarios and then thrown:
    /// there is no half report. A scenario that cannot be generated on a side is reported with its class and code, never dropped, and a scenario generated
    /// on one side only is not compared (it is counted as one-sided).
    /// </summary>
    public static OfflineShadowReport Run(
        ShadowSnapshotPair pair, IReadOnlyCollection<ExerciseCatalogItem> catalog, IReadOnlyList<ShadowScenario> grid, string runId, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(pair);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(grid);
        if (grid.GroupBy(s => s.Name, StringComparer.Ordinal).Any(g => g.Count() > 1)) throw new ArgumentException("The names of the scenarios must be unique.", nameof(grid));

        var current = new Side(pair.Active, Identity(pair.Active), catalog);
        var alternative = new Side(pair.Candidate, Identity(pair.Candidate), catalog);
        var currentRule = RuleOf("active", current.Identity);
        var alternativeRule = RuleOf("candidate", alternative.Identity);

        var results = new List<ShadowScenarioResult>();
        var traces = new List<(ProjectedTrace Current, ProjectedTrace Alternative)>();
        foreach (var scenario in grid.OrderBy(s => s.Name, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var a = current.Generate(scenario, ct);
            var b = alternative.Generate(scenario, ct);
            if (a.Block1.Trace is { } a1 && b.Block1.Trace is { } b1) traces.Add((a1, b1));
            if (a.Block2.Trace is { } a2 && b.Block2.Trace is { } b2) traces.Add((a2, b2));

            var onlyCurrent = 0; var onlyAlternative = 0;
            if (a.Block1.Outcome.Generated && b.Block1.Outcome.Generated)
            {
                onlyCurrent = a.Block1.Exercises.Except(b.Block1.Exercises, StringComparer.Ordinal).Count();
                onlyAlternative = b.Block1.Exercises.Except(a.Block1.Exercises, StringComparer.Ordinal).Count();
            }
            results.Add(new ShadowScenarioResult(scenario.Name, a.Block1.Outcome, b.Block1.Outcome, a.Block2.Outcome, b.Block2.Outcome,
                a.Metrics, b.Metrics, onlyCurrent, onlyAlternative));
        }

        ShadowRunResult? run = null;
        if (traces.Count > 0)
        {
            var gaps = new Dictionary<string, ShadowGap>(StringComparer.Ordinal);
            var facts = new Dictionary<string, IReadOnlyList<ShadowCandidateFact>>(StringComparer.Ordinal);
            foreach (var (a, b) in traces)
            {
                // The gaps of the comparison are those of EITHER side: a gap that only one side opened has no record on the other and is reported, not hidden.
                // The source only feeds the input hash and the unknown-data check (the recorded deciders carry their own candidates): the active side's facts win a shared gap.
                foreach (var gap in a.Gaps.Concat(b.Gaps)) gaps.TryAdd(gap.Key, gap);
                foreach (var (gap, decision) in b.Records.Concat(a.Records)) facts[gap.Key] = FactsOf(decision);
            }
            var source = new DictionarySource(facts);
            var definition = new ShadowRunDefinition(runId, gaps.Values.ToList(), source,
                Merge(traces.Select(t => t.Current), currentRule), Merge(traces.Select(t => t.Alternative), alternativeRule));
            run = ShadowRunner.Run(definition);
        }

        return new OfflineShadowReport(runId, ShadowGrid.StandardId, TrainingProgramGenerator.EngineVersion, current.Identity, alternative.Identity,
            current.Identity.ConfigId == alternative.Identity.ConfigId && current.Identity.ManifestHash == alternative.Identity.ManifestHash,
            catalog.Count, current.CandidateCount, alternative.CandidateCount, current.SkippedCount, alternative.SkippedCount, results, run,
            traces.Count(t => !t.Current.Complete) + traces.Count(t => !t.Alternative.Complete), Limitations(pair));
    }

    private static IReadOnlyList<ShadowCandidateFact> FactsOf(ShadowDecision decision) =>
        decision.Candidates.Select(c => new ShadowCandidateFact(c.ExerciseId, c.Evaluated, c.DiscardedBy)).ToArray();

    /// <summary>One decider for a side over many runs: the records of every run of the side, under one rule id and the configuration of that side.</summary>
    private static RecordedDecisions Merge(IEnumerable<ProjectedTrace> traces, string ruleId)
    {
        var list = traces.ToList();
        return new RecordedDecisions(ruleId, list[0].ConfigurationId, list[0].EngineVersion, list.SelectMany(t => t.Records));
    }

    private static IReadOnlyList<string> Limitations(ShadowSnapshotPair pair) =>
    [
        "the grid is synthetic: profiles without history, limitations, exclusions, priority lifts or muscle priorities",
        "two blocks per scenario; rotation and continuity are measured between them only",
        "the catalog is the one supplied; nothing says how many real people the compared scenarios resemble",
        pair.Candidate.Stamp.SelectionRule == 0
            ? "no selection rule other than 0 exists: the candidate can only differ in its contribution set or its priority model"
            : "the candidate declares a selection rule that this build does not apply: the selection is still the engine's",
        "metrics describe; none is an acceptance criterion, and a difference is not a regression or an improvement",
        "a difference is not evidence about production: it is the result of running both configurations offline"
    ];

    private sealed class DictionarySource(IReadOnlyDictionary<string, IReadOnlyList<ShadowCandidateFact>> facts) : IShadowCandidateSource
    {
        public IReadOnlyList<ShadowCandidateFact> GetCandidates(ShadowGap gap) =>
            facts.TryGetValue(gap.Key, out var found) ? found : throw new KeyNotFoundException("no candidates were observed for the gap");
    }

    private sealed record BlockRun(ShadowSideOutcome Outcome, ProjectedTrace? Trace, IReadOnlyList<string> Exercises, int Sessions = 0);
    private sealed record Generated(BlockRun Block1, BlockRun Block2, ProgramMetrics? Metrics);

    /// <summary>One side: its snapshot, its identity and the candidates mapped ONCE with ITS context. Nothing of the other side reaches it.</summary>
    private sealed class Side
    {
        private readonly EngineSnapshot snapshot;
        private readonly IReadOnlyList<TrainingExerciseCandidate> candidates;
        private readonly string? mappingFailure;

        public Side(EngineSnapshot snapshot, ShadowSideIdentity identity, IReadOnlyCollection<ExerciseCatalogItem> catalog)
        {
            this.snapshot = snapshot;
            Identity = identity;
            try
            {
                var mapped = ExerciseCandidateMapper.Map(catalog, snapshot.Context);
                candidates = mapped.Candidates;
                SkippedCount = mapped.Skipped.Count;
                if (candidates.Count == 0) mappingFailure = "no-candidates";
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                candidates = [];
                mappingFailure = "mapping-failed:" + exception.GetType().Name;
            }
        }

        public ShadowSideIdentity Identity { get; }
        public int CandidateCount => candidates.Count;
        public int SkippedCount { get; }

        public Generated Generate(ShadowScenario scenario, CancellationToken ct)
        {
            if (mappingFailure is not null)
            {
                var failed = new BlockRun(ShadowSideOutcome.Failed(ShadowFailureClass.Configuration, mappingFailure), null, []);
                return new Generated(failed, failed, null);
            }
            var stamp = new SelectionStamp(Identity.ConfigId, Identity.ContributionSet, Identity.PriorityModel, Identity.SelectionRule, Identity.ManifestHash, Identity.Source);
            var first = Block(scenario, new MesocycleSlot(1, 1, "accumulation", 1, 4), $"{scenario.Name}/b1", stamp, null, ct);
            if (!first.Outcome.Generated)
                return new Generated(first, new BlockRun(ShadowSideOutcome.Failed(ShadowFailureClass.Evaluation, "not-attempted-block-1-failed"), null, []), null);
            var second = Block(scenario, new MesocycleSlot(2, 2, "accumulation", 5, 4), $"{scenario.Name}/b2", stamp, first.Exercises, ct);
            return new Generated(first, second, Metrics(first, second));
        }

        private BlockRun Block(ShadowScenario scenario, MesocycleSlot slot, string correlation, SelectionStamp stamp, IReadOnlyList<string>? previous, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var observer = new RecordingObserver(correlation, stamp);
            MesocycleGeneration generation;
            try
            {
                generation = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, slot, candidates, previousBlockExerciseIds: previous, observer: observer);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception exception)
            {
                return new BlockRun(ShadowSideOutcome.Failed(ShadowFailureClass.Infrastructure, "exception:" + exception.GetType().Name), null, []);
            }
            if (!generation.Succeeded)
                return new BlockRun(ShadowSideOutcome.Failed(ShadowFailureClass.Evaluation, "generation-failed"), ProjectedTrace(observer), []);
            var exercises = generation.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).Select(e => e.ExerciseId).ToArray();
            return new BlockRun(ShadowSideOutcome.Ok, ProjectedTrace(observer), exercises, generation.Sessions.Count);
        }

        private static ProjectedTrace ProjectedTrace(RecordingObserver observer) => DecisionProjector.Project(observer.Events);

        private ProgramMetrics Metrics(BlockRun first, BlockRun second)
        {
            var byId = candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            var used = first.Exercises.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
            var next = second.Outcome.Generated ? second.Exercises.Distinct(StringComparer.Ordinal).ToList() : [];
            var firstSet = first.Exercises.ToHashSet(StringComparer.Ordinal);
            return new ProgramMetrics(
                Sessions: first.Sessions,
                Slots: first.Exercises.Count,
                DistinctExercises: first.Exercises.Distinct(StringComparer.Ordinal).Count(),
                DistinctPatterns: used.Select(c => c.MovementPattern).Distinct().Count(),
                MusclesWithPrimaryWork: used.SelectMany(c => c.PrimaryMuscleGroups).Distinct().Count(),
                MaxRepeatsOfOneExercise: first.Exercises.GroupBy(id => id, StringComparer.Ordinal).Max(g => g.Count()),
                NextBlockDistinctExercises: next.Count,
                KeptInNextBlock: next.Count(firstSet.Contains));
        }
    }
}
