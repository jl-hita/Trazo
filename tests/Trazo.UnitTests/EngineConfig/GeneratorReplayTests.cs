using System.Security.Cryptography;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F5.8: the hierarchical rule of F5.7 replayed on the holes of the real generator, in shadow. These tests pin what the evaluation relies on: the generator is not
/// touched, both sides decide over the same inputs, the replay is deterministic, goals are kept apart, unknown stays unknown, and nothing in production can reach the candidate.
/// </summary>
public sealed class GeneratorReplayTests
{
    private static readonly PriorityCandidateSet Set = PriorityCandidateFixture.Set;
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = Trazo.UnitTests.Planning.RealCatalog.Candidates();
    private static readonly IReadOnlyList<GeneratorReplayEvaluation.Scenario> Scenarios = GeneratorReplayEvaluation.Scenarios();
    private static readonly Lazy<IReadOnlyList<GeneratorReplayEvaluation.ScenarioOutcome>> All = new(() => Scenarios.Select(s => GeneratorReplayEvaluation.Run(s, Set, Catalog)).ToArray());

    private static GeneratorReplayEvaluation.Scenario Named(string name) => Scenarios.First(s => s.Name == name);

    private static IEnumerable<(GeneratorReplayEvaluation.Scenario Scenario, GeneratorReplayEvaluation.BlockOutcome Block, ReplayGap Gap)> Holes(Func<GeneratorReplayEvaluation.Scenario, bool>? scenario = null) =>
        All.Value.Where(o => scenario?.Invoke(o.Scenario) ?? true).SelectMany(o => o.Blocks.Where(b => b.Replay is not null).SelectMany(b => b.Replay!.Gaps.Select(g => (o.Scenario, b, g))));

    private static ReplayInputs Inputs(string goal) => new(goal, "Intermediate", "gym", 1, "t", new HashSet<string>(), null, new HashSet<string>());

    // ---- the real generator, untouched

    [Fact]
    public void TheGeneratorProducesTheSamePlanWithAndWithoutTheObserverAndTheReplay()
    {
        var scenario = Named("hypertrophy-intermediate-4d-gym-s1");
        var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
        var bare = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, slot, Catalog);
        var recorder = new GeneratorReplayEvaluation.Recorder("x");
        var observed = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, slot, Catalog, observer: recorder);
        Assert.Equal(bare.Sessions.Select(s => s.PrescriptionJson), observed.Sessions.Select(s => s.PrescriptionJson));
        var before = Catalog.Select(c => (c.ExerciseId, c.SelectionPriority)).ToArray();
        GeneratorReplay.Replay(recorder.Events, Inputs("Hypertrophy"), Set, Catalog);
        Assert.Equal(before, Catalog.Select(c => (c.ExerciseId, c.SelectionPriority)).ToArray());
        var after = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, slot, Catalog);
        Assert.Equal(bare.Sessions.Select(s => s.PrescriptionJson), after.Sessions.Select(s => s.PrescriptionJson));
    }

    [Fact]
    public void EveryScenarioGeneratesAllFourBlocksAndEveryTraceIsCompleteAndResolved()
    {
        Assert.All(All.Value, o => Assert.Equal(GeneratorReplayEvaluation.Blocks, o.Blocks.Count(b => b.Generated)));
        Assert.All(All.Value.SelectMany(o => o.Blocks), b => { Assert.True(b.Replay!.TraceComplete); Assert.Equal(0, b.Replay.UnresolvedGaps); });
        Assert.True(Holes().Count(h => h.Gap.Compared) > 5000);
    }

    // ---- same inputs on both sides

    [Fact]
    public void BothSidesDecideOverTheSameEligibleCandidatesAndTheSameFacts()
    {
        foreach (var (_, _, gap) in Holes().Where(h => h.Gap.Compared))
        {
            var eligible = gap.Eligible.Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(eligible, gap.Facts.Select(f => f.ExerciseId).Order(StringComparer.Ordinal));
            Assert.Equal(eligible, gap.LegacyOrder.Order(StringComparer.Ordinal));
            Assert.Equal(eligible, gap.CandidateOrder.Order(StringComparer.Ordinal));
            Assert.Contains(gap.Legacy!, gap.Eligible);
            Assert.Contains(gap.Candidate!, gap.Eligible);
            Assert.Subset(gap.Eligible.ToHashSet(StringComparer.Ordinal), gap.EquivalenceSet.ToHashSet(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void TheComparatorAcceptsEveryRunAndLeavesNothingUnexplainedOrBroken()
    {
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        {
            var holes = Holes(s => s.Profile.Goal == goal).ToArray();
            var run = GeneratorReplay.Compare("t-" + goal, holes.Select(h => h.Gap));
            Assert.True(run.Valid);
            Assert.Equal(0, run.Comparison.Summary.Unexplained);
            Assert.Equal(0, run.Comparison.Summary.ByKind.GetValueOrDefault(DifferenceKind.TechnicalError));
            Assert.Equal(holes.Count(h => h.Gap.Compared), run.Comparison.Summary.Gaps);
            Assert.Equal(holes.Count(h => h.Gap.Differs), run.Comparison.Summary.Changed);
        }
    }

    [Fact]
    public void ARunComparedWithItselfHasNoDifference()
    {
        var gaps = Holes(s => s.Name == "hypertrophy-intermediate-4d-gym-s1").Where(h => h.Gap.Compared)
            .Select(h => h.Gap with { Candidate = h.Gap.Legacy, CandidateOrder = h.Gap.LegacyOrder, CandidateCriterion = h.Gap.LegacyCriterion }).ToArray();
        Assert.NotEmpty(gaps);
        Assert.Equal(0, GeneratorReplay.Compare("self", gaps).Comparison.Summary.Changed);
    }

    // ---- determinism and reproducibility

    [Fact]
    public void TheReportIsByteIdenticalOnASecondIndependentRun()
    {
        var subset = Scenarios.Where(s => s.Family != "standard" || s.Name.EndsWith("s1", StringComparison.Ordinal)).Take(30).ToArray();
        string Report() => GeneratorReplayEvaluation.Report(subset.Select(s => GeneratorReplayEvaluation.Run(s, Set, Catalog)).ToArray(), Set, PriorityCandidateFixture.Catalog);
        var first = Report();
        Assert.Equal(first, Report());
        Assert.Equal(Hash(first), Hash(Report()));
    }

    [Fact]
    public void TheSeedDoesNotChangeTheBestTierSetOfAHoleThatBothSeedsSeeAlike()
    {
        static string Key(GeneratorReplayEvaluation.BlockOutcome b, ReplayGap g) => $"{b.Number}|{g.Gap.Session}|{g.Kind}|{g.Axis}|{string.Join(",", g.Eligible)}";
        var a = Holes(s => s.Name == "hypertrophy-intermediate-4d-gym-s3").Where(h => h.Gap.Compared).ToArray();
        var b = Holes(s => s.Name == "hypertrophy-intermediate-4d-gym-s4").Where(h => h.Gap.Compared).GroupBy(h => Key(h.Block, h.Gap)).ToDictionary(g => g.Key, g => g.First().Gap.EquivalenceSet.Order(StringComparer.Ordinal).ToArray());
        Assert.NotEmpty(a);
        var matched = 0;
        foreach (var h in a)
            if (b.TryGetValue(Key(h.Block, h.Gap), out var other)) { matched++; Assert.Equal(h.Gap.EquivalenceSet.Order(StringComparer.Ordinal).ToArray(), other); }
        Assert.True(matched > 0);
    }

    // ---- goals kept apart, unknown kept unknown

    [Fact]
    public void HypertrophyUsesMuscleGroupsAndStrengthUsesLiftsAndNothingIsEverBoth()
    {
        Assert.All(Holes(s => s.Profile.Goal == TrainingGoal.Hypertrophy).Where(h => h.Gap.Compared), h => Assert.StartsWith("group:", h.Gap.Axis));
        var strength = Holes(s => s.Profile.Goal == TrainingGoal.Strength).Where(h => h.Gap.Compared).ToArray();
        Assert.All(strength, h => { Assert.StartsWith("lift:", h.Gap.Axis); Assert.Equal(ReplayKind.Main, h.Gap.Kind); });
    }

    [Fact]
    public void AHoleTheRuleCannotRankIsNotComparableWithItsReasonAndNeverFilledWithTheLegacyChoice()
    {
        var notComparable = Holes().Where(h => !h.Gap.Compared).ToArray();
        Assert.All(notComparable, h => { Assert.False(string.IsNullOrEmpty(h.Gap.Reason)); Assert.Null(h.Gap.Candidate); Assert.False(h.Gap.Differs); });
        Assert.Contains(notComparable, h => h.Gap.Reason.StartsWith("pattern-without-lift-cells", StringComparison.Ordinal));
        Assert.Contains(notComparable, h => h.Gap.Reason.StartsWith("strength-axis-needs-a-main-lift-slot", StringComparison.Ordinal));
    }

    [Fact]
    public void AGoalWithoutACandidateIsNotComparable()
    {
        var scenario = Named("hypertrophy-intermediate-4d-gym-s1");
        var recorder = new GeneratorReplayEvaluation.Recorder("g");
        MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog, observer: recorder);
        var replay = GeneratorReplay.Replay(recorder.Events, Inputs("GeneralFitness"), Set, Catalog);
        Assert.NotEmpty(replay.Gaps);
        Assert.All(replay.Gaps, g => { Assert.False(g.Compared); Assert.StartsWith("goal-without-candidate", g.Reason); });
    }

    [Fact]
    public void AnUnratedExerciseOnlyWinsWhenNothingRatedIsInTheBestTierAndTheDecisionSaysSo()
    {
        var holes = Holes().Where(h => h.Gap.Compared).ToArray();
        foreach (var (_, _, gap) in holes)
        {
            var rated = gap.Facts.Where(f => f.Evaluated).Select(f => f.ExerciseId).ToHashSet(StringComparer.Ordinal);
            if (!gap.Provisional) Assert.Contains(gap.Candidate!, rated);
        }
        // a provisional decision is declared as unevaluated data, never presented as an intrinsic priority
        Assert.All(holes.Where(h => h.Gap.Provisional && h.Gap.EquivalenceSet.Count == 1), h => Assert.Equal(DecisiveCriterion.UnevaluatedData, h.Gap.CandidateCriterion));
    }

    [Fact]
    public void TheEmptyOrBrokenTraceYieldsNoComparedHoleAndNoException()
    {
        Assert.Empty(GeneratorReplay.Replay([], Inputs("Hypertrophy"), Set, Catalog).Gaps);
        var scenario = Named("hypertrophy-intermediate-4d-gym-s1");
        var recorder = new GeneratorReplayEvaluation.Recorder("t");
        MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog, observer: recorder);
        var replay = GeneratorReplay.Replay(recorder.Events.Where(e => e is not GapResolved).ToArray(), Inputs("Hypertrophy"), Set, Catalog);
        Assert.NotEmpty(replay.Gaps);
        Assert.All(replay.Gaps, g => Assert.False(g.Compared));
        Assert.Equal(replay.Gaps.Count, replay.UnresolvedGaps);
    }

    // ---- continuity, renewal, history, tolerance

    [Fact]
    public void WithoutAPreviousBlockContinuityDecidesNothingAndWithOneItCan()
    {
        Assert.DoesNotContain(Holes(s => s.Family == "standard").Where(h => h.Block.Number == 1), h => h.Gap.CandidateCriterion == DecisiveCriterion.Continuity);
        Assert.Contains(Holes(s => s.Family == "standard").Where(h => h.Block.Number > 1), h => h.Gap.CandidateCriterion == DecisiveCriterion.Continuity);
    }

    [Fact]
    public void PrincipalSlotsPreferWhatWasUsedAndAccessoriesPreferWhatWasNot()
    {
        HashSet<string> Previous(GeneratorReplayEvaluation.Scenario s, int block) => All.Value.First(o => o.Scenario.Name == s.Name).Blocks[block - 2].Exercises.ToHashSet(StringComparer.Ordinal);
        var principal = Holes(s => s.Family == "standard").Where(h => h.Gap.Compared && h.Block.Number > 1 && h.Gap.Kind == ReplayKind.Main && h.Gap.CandidateCriterion == DecisiveCriterion.Continuity).ToArray();
        var accessory = Holes(s => s.Family == "standard").Where(h => h.Gap.Compared && h.Block.Number > 1 && h.Gap.Kind == ReplayKind.Accessory && h.Gap.CandidateCriterion == DecisiveCriterion.Rotation).ToArray();
        Assert.NotEmpty(principal);
        Assert.NotEmpty(accessory);
        Assert.All(principal, h => Assert.Contains(h.Gap.Candidate!, Previous(h.Scenario, h.Block.Number)));
        Assert.All(accessory, h => Assert.DoesNotContain(h.Gap.Candidate!, Previous(h.Scenario, h.Block.Number)));
    }

    [Fact]
    public void ARepetitionIsForcedByTheTierOnlyWhenTheBestTierHasOneMember()
    {
        var single = Holes(s => s.Family == "standard").Where(h => h.Gap.Compared && h.Block.Number > 1 && h.Gap.Kind == ReplayKind.Accessory && h.Gap.EquivalenceSet.Count == 1 && h.Gap.Eligible.Count >= 3).ToArray();
        Assert.NotEmpty(single);
        // With a set of one there is no alternative inside the tier: the renewal preference cannot act, whatever it prefers.
        Assert.All(single, h => Assert.Equal(h.Gap.EquivalenceSet[0], h.Gap.Candidate));
    }

    [Fact]
    public void ToleranceOnlyDiscouragesAndNeverExcludesAndDoesNotMoveADeclaredTargetLift()
    {
        var tolerant = Holes(s => s.Family == "tolerance").Where(h => h.Gap.Compared).ToArray();
        Assert.Contains(tolerant, h => h.Gap.CandidateCriterion == DecisiveCriterion.Tolerance);
        Assert.All(tolerant, h => Assert.Contains(h.Gap.Candidate!, h.Gap.Eligible));
        Assert.All(tolerant.Where(h => h.Gap.ToleranceMovedTier), h => Assert.DoesNotContain(h.Gap.Candidate!, h.Scenario.Discouraged));
        var lifts = Holes(s => s.Family == "declared-lifts-tolerance").Where(h => h.Gap.Compared && h.Gap.Axis!.StartsWith("lift:", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(lifts);
        Assert.All(lifts, h => Assert.False(h.Gap.ToleranceMovedTier));
    }

    [Fact]
    public void WithoutAPoorlyToleratedSetToleranceNeverDecides()
    {
        Assert.DoesNotContain(Holes(s => s.Discouraged.Count == 0), h => h.Gap.CandidateCriterion == DecisiveCriterion.Tolerance);
    }

    [Fact]
    public void ExcludedExercisesNeverAppearOnEitherSide()
    {
        string[] excluded = ["bench-press", "barbell-row", "leg-press"];
        var holes = Holes(s => s.Family == "excluded-exercises").Where(h => h.Gap.Compared).ToArray();
        Assert.NotEmpty(holes);
        Assert.All(holes, h => { Assert.DoesNotContain(h.Gap.Legacy!, excluded); Assert.DoesNotContain(h.Gap.Candidate!, excluded); Assert.False(excluded.Any(h.Gap.Eligible.Contains)); });
    }

    [Fact]
    public void MaterialOnlyChangesWhatIsEligibleForBothSidesAlike()
    {
        foreach (var (scenario, _, gap) in Holes(s => s.Profile.AvailableEquipment.Count > 0).Where(h => h.Gap.Compared))
        {
            var allowed = scenario.Profile.AvailableEquipment.Select(e => e.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
            foreach (var id in new[] { gap.Legacy!, gap.Candidate! })
                Assert.All(Catalog.First(c => c.ExerciseId == id).RequiredEquipment.Select(e => e.ToLowerInvariant()), e => Assert.Contains(e, allowed));
        }
    }

    [Fact]
    public void AnEmptyEquipmentListIsNoFilterAndAnUnknownTokenMeansBodyweightOnly()
    {
        var unrestricted = Holes(s => s.Profile.AvailableEquipment.Count == 0).Where(h => h.Gap.Compared).SelectMany(h => new[] { h.Gap.Legacy!, h.Gap.Candidate! });
        Assert.Contains(unrestricted, id => Catalog.First(c => c.ExerciseId == id).RequiredEquipment.Count > 0);
        var bodyweight = Holes(s => s.Family == "bodyweight-only").Where(h => h.Gap.Compared).ToArray();
        Assert.NotEmpty(bodyweight);
        Assert.All(bodyweight, h => { Assert.Empty(Catalog.First(c => c.ExerciseId == h.Gap.Legacy).RequiredEquipment); Assert.Empty(Catalog.First(c => c.ExerciseId == h.Gap.Candidate).RequiredEquipment); });
    }

    // ---- redundancy

    private static StimulusDescriptor D(string id, string pattern, string mechanic, Dictionary<string, decimal> contributions, Dictionary<string, string>? functions = null, params string[] emphasis) =>
        new(id, pattern, mechanic, contributions, functions ?? [], emphasis);

    [Fact]
    public void RedundancyDistinguishesTheRelationsAndNeverClaimsWhatItCannotRead()
    {
        var press = D("a", "HorizontalPush", "Compound", new() { ["Chest"] = 1m, ["Triceps"] = 0.5m }, new() { ["Chest"] = "Direct" });
        var closeVariant = D("b", "HorizontalPush", "Compound", new() { ["Chest"] = 1m, ["Triceps"] = 0.5m }, new() { ["Chest"] = "Direct" });
        var fly = D("c", "HorizontalPush", "Isolation", new() { ["Chest"] = 1m }, new() { ["Chest"] = "Stretch" });
        var curl = D("d", "VerticalPull", "Isolation", new() { ["Biceps"] = 1m }, new() { ["Biceps"] = "Direct" });
        var ungraded = D("e", "VerticalPull", "Isolation", []);
        var partial = D("f", "HorizontalPush", "Compound", new() { ["Chest"] = 1m, ["Triceps"] = 1m, ["Deltoids"] = 0.5m }, new() { ["Chest"] = "Direct" });
        Assert.Equal(StimulusRelation.SameExercise, StimulusRedundancy.Judge(press, press).Relation);
        Assert.Equal(StimulusRelation.VeryCloseVariant, StimulusRedundancy.Judge(press, closeVariant).Relation);
        Assert.Equal(StimulusRelation.Complementary, StimulusRedundancy.Judge(press, fly).Relation);
        Assert.Equal(StimulusRelation.Distinct, StimulusRedundancy.Judge(press, curl).Relation);
        Assert.Equal(StimulusRelation.NotEvaluable, StimulusRedundancy.Judge(press, ungraded).Relation);
        Assert.Equal(StimulusRelation.PartialOverlap, StimulusRedundancy.Judge(press, partial).Relation);
        foreach (var other in new[] { fly, curl, partial })
            Assert.All(StimulusRedundancy.UnreadableDimensions, d => Assert.Contains(d, StimulusRedundancy.Judge(press, other).NotEvaluated));
    }

    [Fact]
    public void WithoutStatedFunctionsTwoLookalikesAreNotCalledVeryCloseVariants()
    {
        var a = D("a", "Squat", "Compound", new() { ["Quadriceps"] = 1m, ["Glutes"] = 0.5m });
        var b = D("b", "Squat", "Compound", new() { ["Quadriceps"] = 1m, ["Glutes"] = 0.5m });
        var judgement = StimulusRedundancy.Judge(a, b);
        Assert.NotEqual(StimulusRelation.VeryCloseVariant, judgement.Relation);
        Assert.Contains("muscle-functions-not-stated", judgement.NotEvaluated);
    }

    [Fact]
    public void RedundancyIsSymmetricOverTheRealCatalog()
    {
        var items = PriorityCandidateFixture.Catalog.Where(i => i.IsActive).Take(40).Select(StimulusDescriptor.Of).ToArray();
        foreach (var a in items)
            foreach (var b in items)
            {
                var ab = StimulusRedundancy.Judge(a, b);
                var ba = StimulusRedundancy.Judge(b, a);
                Assert.Equal(ab.Relation, ba.Relation);
                Assert.Equal(ab.Overlap, ba.Overlap);
            }
    }

    // ---- no production dependency, no side effect

    private static string SourceRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Trazo.Application"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src");
    }

    private static IEnumerable<string> SourceFiles(string root, string project) =>
        Directory.EnumerateFiles(Path.Combine(root, project), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    [Fact]
    public void NoProductionCodeKnowsTheReplayTheRedundancyJudgementOrTheirTypes()
    {
        var root = SourceRoot();
        string[] names = ["GeneratorReplay", "StimulusRedundancy", "StimulusDescriptor", "ReplayGap", "ReplayInputs", "ReplayResult"];
        var offenders = new[] { "Trazo.Application", "Trazo.Training", "Trazo.Infrastructure", "Trazo.Api", "Trazo.Domain" }.SelectMany(p => SourceFiles(root, p))
            .Where(f => names.Any(n => File.ReadAllText(f).Contains(n, StringComparison.Ordinal)))
            .Select(f => Path.GetRelativePath(root, f)).ToArray();
        Assert.Empty(offenders);
    }

    [Fact]
    public void TheReplayReadsNothingAndWritesNothing()
    {
        var file = Path.Combine(Path.GetDirectoryName(SourceRoot())!, "tests", "Trazo.UnitTests", "EngineConfig", "GeneratorReplay.cs");
        var replay = File.ReadAllText(file);
        foreach (var forbidden in new[] { "DbContext", "File.", "HttpClient", "DateTime.", "DateTimeOffset.", "Random", "Environment.", "EngineConfigPublisher", "Activate", "IServiceProvider" })
            Assert.DoesNotContain(forbidden, replay);
        Assert.Equal("0.42.0", TrainingProgramGenerator.EngineVersion);
    }

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    // ---- the report, written only when asked

    [Fact]
    public void TheReportHasEverySectionAndIsWrittenWhenTheDirectoryIsGiven()
    {
        var report = GeneratorReplayEvaluation.Report(All.Value, Set, PriorityCandidateFixture.Catalog);
        foreach (var section in new[] { "== A. Selection comparison", "== B. Continuity and renewal", "== C. Redundancy", "== D. History and tolerance", "== Open incidences", "== E. Reproducibility" })
            Assert.Contains(section, report);
        var dir = Environment.GetEnvironmentVariable("TRAZO_F58_REPORT_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        File.WriteAllText(Path.Combine(dir, "informe.txt"), report);
        File.WriteAllText(Path.Combine(dir, "informe.sha256"), Hash(report) + "\n");
    }
}
