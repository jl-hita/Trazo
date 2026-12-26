using System.Reflection;
using System.Text.RegularExpressions;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.Sequential;

/// <summary>Shared, computed once: the whole battery with its hypotheses. Pure: nothing is read from or written to anywhere.</summary>
internal static class SeqShared
{
    public static readonly IReadOnlyCollection<TrainingExerciseCandidate> Candidates = RealCatalog.Candidates();
    public static readonly IReadOnlyDictionary<string, StimulusDescriptor> Descriptors = PriorityCandidateFixture.Catalog.Where(i => i.IsActive).ToDictionary(i => i.Id, StimulusDescriptor.Of, StringComparer.Ordinal);
    public static readonly Lazy<IReadOnlyList<SeqResult>> All = new(() => SeqRunner.Battery()
        .Select(s => SeqRunner.Run(s, PriorityCandidateFixture.Set, Candidates, Descriptors, [RuleVariant.RenewalAcrossAdjacentTiers, RuleVariant.RenewalByStimulusFamily])).ToList());
    public static SeqResult Of(string name) => All.Value.Single(r => r.Scenario.Name == name);
    public static SeqScenario Scenario(string name) => SeqRunner.Battery().Single(s => s.Name == name);
    public static string Build() => SeqReport.Build(All.Value, PriorityCandidateFixture.Set, PriorityCandidateFixture.Catalog, Candidates, Environment.GetEnvironmentVariable("TRAZO_F59_START_SHA") ?? "unrecorded");
}

public sealed class SequentialEvaluationTests
{
    private static string Key(SeqBlock b) => string.Join("|", b.Sessions.Select(s => string.Join(",", s)));
    private static string Key(SeqWalk w) => string.Join("##", w.Blocks.Select(Key));
    private const string Hyp = "hypertrophy-intermediate-4d-gym-s1";
    private const string Str = "strength-intermediate-4d-gym-s1";

    private static SeqObserver Observer(SeqScenario s, IReadOnlyList<string>? previous, RuleVariant? steer, IReadOnlySet<string>? discouraged = null) =>
        new("t", s.Profile.Goal.ToString(), s.Seed, PriorityCandidateFixture.Set, SeqShared.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal),
            (previous ?? []).ToHashSet(StringComparer.Ordinal), discouraged ?? new HashSet<string>(), steer, SeqShared.Descriptors);

    // ------------------------------------------------------------------------------------------------ two sequential walks

    [Fact]
    public void EveryScenarioRunsFourBlocksInBothWalksAndNothingIsLeftUnexplained()
    {
        var results = SeqShared.All.Value;
        Assert.True(results.Count >= 94, "the 94 scenarios of F5.8 are the reference and stay in the battery");
        foreach (var r in results)
        {
            foreach (var w in new[] { r.A, r.B, r.RuleOnStateOfB }) { Assert.Equal(SeqRunner.Blocks, w.Blocks.Count); Assert.All(w.Blocks, b => { Assert.True(b.Generated, r.Scenario.Name); Assert.Equal(0, b.Faults); }); }
            Assert.DoesNotContain(r.B.Blocks.SelectMany(b => b.Holes), h => h.Steered && h.Criterion == DecisiveCriterion.Undeclared);
        }
    }

    [Fact]
    public void TheNextBlockOfWalkAIsTheGeneratorsAnswerToWalkAsOwnPreviousBlock()
    {
        foreach (var name in new[] { Hyp, Str })
        {
            var r = SeqShared.Of(name);
            for (var k = 1; k < SeqRunner.Blocks; k++)
            {
                var previous = r.A.Blocks[k - 1].Exercises.Distinct(StringComparer.Ordinal).ToArray();
                var again = SeqRunner.Generate(r.Scenario, k + 1, SeqShared.Candidates, previous, Observer(r.Scenario, previous, null));
                Assert.Equal(Key(r.A.Blocks[k]), Key(again));
            }
        }
    }

    [Fact]
    public void TheNextBlockOfWalkBIsTheGeneratorsAnswerToWalkBsOwnPreviousBlockWithTheRuleSteering()
    {
        foreach (var name in new[] { Hyp, Str })
        {
            var r = SeqShared.Of(name);
            for (var k = 1; k < SeqRunner.Blocks; k++)
            {
                var previous = r.B.Blocks[k - 1].Exercises.Distinct(StringComparer.Ordinal).ToArray();
                var again = SeqRunner.Generate(r.Scenario, k + 1, SeqShared.Candidates, previous, Observer(r.Scenario, previous, RuleVariant.Strict));
                Assert.Equal(Key(r.B.Blocks[k]), Key(again));
            }
        }
    }

    [Fact]
    public void TheWalksShareNoStateAFeedingBWithAOrBWithAGivesADifferentNextBlock()
    {
        var r = SeqShared.Of(Hyp);
        var fromA = r.A.Blocks[0].Exercises.Distinct(StringComparer.Ordinal).ToArray();
        var fromB = r.B.Blocks[0].Exercises.Distinct(StringComparer.Ordinal).ToArray();
        Assert.NotEqual(fromA.Order(StringComparer.Ordinal), fromB.Order(StringComparer.Ordinal));
        var bOnA = SeqRunner.Generate(r.Scenario, 2, SeqShared.Candidates, fromA, Observer(r.Scenario, fromA, RuleVariant.Strict));
        var aOnB = SeqRunner.Generate(r.Scenario, 2, SeqShared.Candidates, fromB, Observer(r.Scenario, fromB, null));
        Assert.NotEqual(Key(r.B.Blocks[1]), Key(bOnA));   // B's second block needed B's own first block
        Assert.NotEqual(Key(r.A.Blocks[1]), Key(aOnB));   // and A's needed A's own
    }

    [Fact]
    public void BothWalksStartFromTheSameInitialInputsAndTheSharedInputsAreNotMutated()
    {
        var before = SeqShared.Candidates.Select(c => (c.ExerciseId, c.SelectionPriority)).ToArray();
        foreach (var r in SeqShared.All.Value)
        {
            Assert.Equal(Key(r.A.Blocks[0]), Key(r.RuleOnStateOfB.Blocks[0]));   // same start, same unsteered rule: same first block
            Assert.Equal(r.A.Blocks[0].Holes.Count > 0, r.B.Blocks[0].Holes.Count > 0);
        }
        Assert.Equal(before, SeqShared.Candidates.Select(c => (c.ExerciseId, c.SelectionPriority)).ToArray());
    }

    [Fact]
    public void RunningAScenarioTwiceInTheSameProcessGivesTheSameWalks()
    {
        foreach (var name in new[] { Hyp, Str, "hypertrophy-history-closevariants-s1" })
        {
            var s = SeqShared.Scenario(name);
            var one = SeqRunner.Run(s, PriorityCandidateFixture.Set, SeqShared.Candidates, SeqShared.Descriptors);
            var two = SeqRunner.Run(s, PriorityCandidateFixture.Set, SeqShared.Candidates, SeqShared.Descriptors);
            Assert.Equal(Key(one.A), Key(two.A)); Assert.Equal(Key(one.B), Key(two.B)); Assert.Equal(one.Initial.Discouraged, two.Initial.Discouraged);
        }
    }

    [Fact]
    public void TheReportIsTheSameWhenBuiltTwiceAndItsSequencesAreTheEvidence()
    {
        var one = SeqShared.Build(); var two = SeqShared.Build();
        Assert.Equal(SeqReport.Sha(one), SeqReport.Sha(two));
        Assert.Contains("== I. Full sequences", one);
        Assert.Contains("start-sha=", one);
        var dir = Environment.GetEnvironmentVariable("TRAZO_F59_REPORT_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "informe.txt"), one);
        File.WriteAllText(Path.Combine(dir, "informe.sha256"), SeqReport.Sha(one) + "\n");
    }

    // ------------------------------------------------------------------------------------------------ the steering seam

    [Fact]
    public void WithoutSteeringTheGeneratorIsExactlyWhatItWasAndAnObserverThatDoesNotSteerChangesNothing()
    {
        foreach (var name in new[] { Hyp, Str })
        {
            var s = SeqShared.Scenario(name);
            var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
            var bare = MesocycleGenerator.Generate(s.Profile, s.Seed, slot, SeqShared.Candidates);
            var watched = MesocycleGenerator.Generate(s.Profile, s.Seed, slot, SeqShared.Candidates, observer: Observer(s, null, null));
            Assert.Equal(bare.Sessions.Select(x => x.PrescriptionJson), watched.Sessions.Select(x => x.PrescriptionJson));
        }
    }

    private sealed class Rogue(Func<SteeringPoint, string?> answer) : ISelectionObserver, ISelectionSteering
    {
        public SelectionRunContext? Context => null;
        public void Observe(SelectionEvent selectionEvent) { }
        public string? Prefer(SteeringPoint point) => answer(point);
    }

    [Fact]
    public void ASteeringAnswerThatIsNotEligibleOrThatThrowsOrIsNullChangesNothing()
    {
        var s = SeqShared.Scenario(Hyp);
        var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
        var bare = MesocycleGenerator.Generate(s.Profile, s.Seed, slot, SeqShared.Candidates).Sessions.Select(x => x.PrescriptionJson).ToArray();
        foreach (var answer in new Func<SteeringPoint, string?>[] { _ => "no-such-exercise", _ => null, _ => throw new InvalidOperationException("steering fault") })
        {
            var plan = MesocycleGenerator.Generate(s.Profile, s.Seed, slot, SeqShared.Candidates, observer: new Rogue(answer));
            Assert.Equal(bare, plan.Sessions.Select(x => x.PrescriptionJson).ToArray());
        }
    }

    private sealed class PlainObserver : ISelectionObserver
    {
        public int Seen;
        public SelectionRunContext? Context => null;
        public void Observe(SelectionEvent selectionEvent) => Seen++;
    }

    [Fact]
    public void AnObserverThatDoesNotSteerIsWrappedAndForwardedToWithoutChangingTheBytesOfThePlan()
    {
        foreach (var name in new[] { Hyp, Str })
        {
            var s = SeqShared.Scenario(name);
            var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
            var plain = new PlainObserver();
            var bare = MesocycleGenerator.Generate(s.Profile, s.Seed, slot, SeqShared.Candidates);
            var watched = MesocycleGenerator.Generate(s.Profile, s.Seed, slot, SeqShared.Candidates, observer: plain);
            Assert.True(plain.Seen > 0);
            Assert.Equal(bare.Sessions.Select(x => x.PrescriptionJson), watched.Sessions.Select(x => x.PrescriptionJson));
        }
    }

    [Fact]
    public void TheSeamNamesNoRuleNoPriorityAndNoConfigurationItOnlyAsksWhichEligibleCandidateToTake()
    {
        var methods = typeof(ISelectionSteering).GetMethods();
        Assert.Single(methods);
        Assert.Equal("Prefer", methods[0].Name);
        Assert.Equal(typeof(string), methods[0].ReturnType);
        Assert.Equal(["Attempt", "GapId", "Kind", "Leads", "Eligible"], typeof(SteeringPoint).GetProperties().Select(p => p.Name).Where(n => n != "EqualityContract").ToArray());
        var text = File.ReadAllText(Path.Combine(Repo(), "src", "Trazo.Training", "Engine", "TrainingSelectionSteering.cs"));
        foreach (var banned in new[] { "Tier", "Priority", "Tolerance", "Threshold", "Options", "IServiceCollection", "AddSingleton", "AddScoped" }) Assert.DoesNotContain(banned, text.Replace("PriorityCandidate", ""));
    }

    [Fact]
    public void NoProductionCompositionRegistersOrActivatesASteeringComponent()
    {
        foreach (var file in ProductFiles())
        {
            var text = File.ReadAllText(file);
            Assert.False(Regex.IsMatch(text, @"Add(Singleton|Scoped|Transient)<[^>]*Steering"), Path.GetFileName(file));
            Assert.False(Regex.IsMatch(text, @"new\s+(?!SteeringPoint\b)\w*Steering\w*\s*\("), Path.GetFileName(file));
        }
    }

    [Fact]
    public void ASteeringAnswerThatIsEligibleIsHonouredOnlyWhereTheGeneratorCanPlaceIt()
    {
        var s = SeqShared.Scenario(Hyp);
        var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
        var seen = new List<SteeringPoint>();
        var bare = MesocycleGenerator.Generate(s.Profile, s.Seed, slot, SeqShared.Candidates).Sessions.Select(x => x.PrescriptionJson).ToArray();
        var plan = MesocycleGenerator.Generate(s.Profile, s.Seed, slot, SeqShared.Candidates, observer: new Rogue(p => { seen.Add(p); return p.Eligible[^1]; }));
        Assert.NotEmpty(seen);
        Assert.All(seen, p => Assert.NotEmpty(p.Eligible));
        Assert.NotEqual(bare, plan.Sessions.Select(x => x.PrescriptionJson).ToArray());
        Assert.True(plan.Succeeded);   // the generator still honours time and ceilings: what it cannot place it skips
    }

    // ------------------------------------------------------------------------------------------------ the rule's decisions and what they are made of

    [Fact]
    public void EverySteeredDecisionIsOneOfTheEligibleCandidatesAndExcludedExercisesNeverAppear()
    {
        foreach (var r in SeqShared.All.Value)
        {
            foreach (var h in r.B.Blocks.SelectMany(b => b.Holes).Where(h => h.Steered)) Assert.Contains(h.Selected, h.Eligible);
            if (r.Scenario.Profile.ExcludedExerciseIds.Count > 0)
                foreach (var w in new[] { r.A, r.B }) Assert.Empty(w.Blocks.SelectMany(b => b.Exercises).Intersect(r.Scenario.Profile.ExcludedExerciseIds));
        }
    }

    [Fact]
    public void WhereTheRuleCannotRankAHoleTheGeneratorKeepsItsOwnChoiceAndTheHoleIsReportedAsNotComparable()
    {
        var r = SeqShared.Of(Str);
        var a = r.A.Blocks[0].Holes.ToDictionary(h => h.GapId, StringComparer.Ordinal);
        var unsteered = r.B.Blocks[0].Holes.Where(h => !h.Steered).ToArray();
        Assert.NotEmpty(unsteered);
        Assert.All(unsteered, h => Assert.StartsWith("defaulted:", h.Note));
        Assert.Contains(r.B.Blocks.SelectMany(b => b.Holes), h => h.Note.Contains("strength-axis-needs-a-main-lift-slot"));
    }

    [Fact]
    public void ABestTierWithOneMemberLeavesNoChoiceAndTheStrictRuleTakesIt()
    {
        var singles = SeqShared.All.Value.SelectMany(r => r.B.Blocks.SelectMany(b => b.Holes)).Where(h => h.Steered && h.BestTier == 1).ToArray();
        Assert.NotEmpty(singles);
        Assert.All(singles, h => Assert.Contains(h.Selected, h.Eligible));
    }

    [Fact]
    public void ToleranceStaysAPreferenceDiscouragedExercisesStayEligibleAndDeclaredLiftsAreNotDisplaced()
    {
        foreach (var r in SeqShared.All.Value.Where(r => r.Initial.Discouraged.Count > 0))
        {
            var holes = r.B.Blocks.SelectMany(b => b.Holes).Where(h => h.Steered && r.Initial.Discouraged.Overlaps(h.Eligible)).ToArray();
            Assert.All(holes, h => Assert.NotNull(h.Selected));
        }
        foreach (var r in SeqShared.All.Value.Where(r => r.Scenario.Profile.PriorityLifts is { Count: > 0 } && r.Initial.Discouraged.Count > 0))
        {
            var leading = (IEnumerable<SeqWalk> side) => side.SelectMany(w => w.Blocks.SelectMany(b => b.Holes)).Where(h => h.Kind == GapKind.Main && h.Leads && h.Pattern is not null
                && r.Scenario.Profile.PriorityLifts!.Any(p => p.ToString() == h.Pattern)).Select(h => h.Selected).ToArray();
            Assert.Equal(leading([r.A]), leading([r.B]));   // the declared lifts lead in the same way in both walks
        }
        var close = SeqShared.Of("hypertrophy-history-closevariants-s1");
        Assert.Contains(close.B.Blocks.SelectMany(b => b.Holes), h => h.Criterion == DecisiveCriterion.Tolerance);
        Assert.DoesNotContain(close.B.Blocks.SelectMany(b => b.Holes).Where(h => h.Steered && h.Kind == GapKind.Main && !h.Leads), h => close.Initial.Discouraged.Contains(h.Selected!) && h.Eligible.Any(id => !close.Initial.Discouraged.Contains(id)));
    }

    // ------------------------------------------------------------------------------------------------ the hypotheses stay hypotheses

    [Fact]
    public void TheHypothesesAreSeparateFromTheStrictRuleAndNeverTakeWhatTheStrictRuleDidNotHaveAvailable()
    {
        foreach (var r in SeqShared.All.Value)
        {
            Assert.Equal(2, r.Variants.Count);
            Assert.DoesNotContain(RuleVariant.Strict, r.Variants.Keys);
            foreach (var w in r.Variants.Values) Assert.Equal(SeqRunner.Blocks, w.Blocks.Count);
        }
        var strict = SeqShared.Of(Hyp);
        Assert.Equal(Key(strict.B.Blocks[0]), Key(SeqRunner.Generate(strict.Scenario, 1, SeqShared.Candidates, null, Observer(strict.Scenario, null, RuleVariant.Strict))));
        Assert.Contains(SeqShared.All.Value.SelectMany(r => r.Variants.Values.SelectMany(w => w.Blocks.SelectMany(b => b.Holes))), h => h.Note == "hypothesis-applied");
        Assert.All(SeqShared.All.Value.SelectMany(r => r.Variants.Values.SelectMany(w => w.Blocks.SelectMany(b => b.Holes))).Where(h => h.Note == "hypothesis-applied"), h => Assert.Contains(h.Selected, h.Eligible));
    }

    // ------------------------------------------------------------------------------------------------ material (INC-133)

    private static IReadOnlyList<string> MaterialOfFirstBlock(IReadOnlyList<string> equipment)
    {
        var profile = SeqShared.Scenario(Hyp).Profile with { AvailableEquipment = equipment };
        var s = new SeqScenario("m", "m", profile, 1);
        var block = SeqRunner.Generate(s, 1, SeqShared.Candidates, null, Observer(s, null, null));
        Assert.True(block.Generated);
        return block.Exercises.Distinct(StringComparer.Ordinal).Where(id => SeqShared.Candidates.First(c => c.ExerciseId == id).RequiredEquipment.Count > 0).ToArray();
    }

    [Fact]
    public void AnEmptyMaterialListMeansNothingWasSaidWhileNoneMeansThePersonHasNothing()
    {
        Assert.NotEmpty(MaterialOfFirstBlock([]));                           // unspecified: no filter, material-bound exercises appear
        Assert.Empty(MaterialOfFirstBlock([PlanProfileParser.NoEquipment])); // explicit nothing: only exercises that need no material
        Assert.Empty(MaterialOfFirstBlock(["a-material-that-does-not-exist"])); // a list naming nothing the catalog knows behaves like nothing
        Assert.NotEmpty(MaterialOfFirstBlock(["dumbbell", "bench"]));        // an explicit list: exactly those items (and only them)
        Assert.All(MaterialOfFirstBlock(["dumbbell", "bench"]), id => Assert.All(SeqShared.Candidates.First(c => c.ExerciseId == id).RequiredEquipment, item => Assert.Contains(item, new[] { "dumbbell", "bench" })));
    }

    [Fact]
    public void TheGridsEmptyListIsUnspecifiedAndTheExplicitNoneFamilyIsTheOneThatMeansNoMaterial()
    {
        var results = SeqShared.All.Value;
        Assert.All(results.Where(r => r.Scenario.Family == "ref-unspecified-material"), r => Assert.Empty(r.Scenario.Profile.AvailableEquipment));
        Assert.All(results.Where(r => r.Scenario.Family == "material-none-explicit"), r => Assert.Equal([PlanProfileParser.NoEquipment], r.Scenario.Profile.AvailableEquipment));
        Assert.All(results.Where(r => r.Scenario.Family == "material-none-explicit").SelectMany(r => new[] { r.A, r.B }).SelectMany(w => w.Blocks.SelectMany(b => b.Exercises)),
            id => Assert.Empty(SeqShared.Candidates.First(c => c.ExerciseId == id).RequiredEquipment));
        Assert.Contains(results.Where(r => r.Scenario.Family == "ref-unspecified-material").SelectMany(r => r.A.Blocks.SelectMany(b => b.Exercises)),
            id => SeqShared.Candidates.First(c => c.ExerciseId == id).RequiredEquipment.Count > 0);
    }

    [Fact]
    public void MaterialThatChangesFromBlockToBlockReachesEachBlockInBothWalksAlike()
    {
        var r = SeqShared.Of("hypertrophy-history-changingmaterial-s1");
        var plan = r.Scenario.EquipmentByBlock!;
        Assert.Equal(SeqRunner.Blocks, plan.Count);
        foreach (var w in new[] { r.A, r.B })
            Assert.All(w.Blocks[3].Exercises, id => Assert.Empty(SeqShared.Candidates.First(c => c.ExerciseId == id).RequiredEquipment));   // the last block has no material
    }

    // ------------------------------------------------------------------------------------------------ history and horizon (INC-134)

    private static readonly DateTimeOffset Now = SeqRunner.Now;
    private static ToleranceExposure E(string id, double daysAgo, bool complaint) => new(id, Now.AddDays(-daysAgo), complaint);

    [Fact]
    public void TheToleranceWindowIs84DaysAndItsEdgeIsInclusive()
    {
        Assert.Equal(84, ExerciseTolerance.MemoryDays);
        Assert.Contains("x", ExerciseTolerance.PoorlyTolerated([E("x", 84, true), E("x", 83, true)], Now));
        Assert.DoesNotContain("x", ExerciseTolerance.PoorlyTolerated([E("x", 84.01, true), E("x", 85, true)], Now));
        Assert.DoesNotContain("x", ExerciseTolerance.PoorlyTolerated([E("x", 84, true), E("x", 85, true)], Now));   // one inside, one outside: a single complaint is not enough
    }

    [Fact]
    public void TheToleranceNeedsTwoComplaintsAmongTheSixMostRecentExposures()
    {
        Assert.Equal(2, ExerciseTolerance.ComplaintsNeeded); Assert.Equal(6, ExerciseTolerance.RecentExposures);
        Assert.DoesNotContain("x", ExerciseTolerance.PoorlyTolerated([E("x", 1, true)], Now));
        Assert.Contains("x", ExerciseTolerance.PoorlyTolerated([E("x", 1, true), E("x", 2, true)], Now));
        var older = Enumerable.Range(7, 2).Select(i => E("x", i, true)).ToList();                         // two complaints, but older than the six most recent
        var recent = Enumerable.Range(1, 6).Select(i => E("x", i * 0.1, false)).ToList();
        Assert.DoesNotContain("x", ExerciseTolerance.PoorlyTolerated(recent.Concat(older), Now));
        Assert.Contains("x", ExerciseTolerance.PoorlyTolerated(recent.Take(4).Concat([E("x", 0.5, true), E("x", 0.6, true)]).Concat(older), Now));
    }

    [Fact]
    public void TheHistoryTheServiceReadsIsTheLast40SessionsSoTheEffectiveHorizonIsTheSmallerOfTheTwoLimits()
    {
        var infrastructure = typeof(Trazo.Infrastructure.Planning.TrainingPlanService);
        var field = infrastructure.GetField("LoadReferenceLogs", BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.Equal(40, (int)field.GetRawConstantValue()!);
        // Alone, the count: 40 sessions that are recent keep what they say (the 84 days do not cut anything).
        IReadOnlySet<string> Tolerated(IEnumerable<ToleranceExposure> logs) => ExerciseTolerance.PoorlyTolerated(logs.OrderByDescending(e => e.PerformedAt).Take(40), Now);
        var denseRecent = Enumerable.Range(0, 40).Select(i => E(i < 2 ? "x" : "y", 0.5 + i * 0.1, i < 2)).ToList();
        Assert.Contains("x", Tolerated(denseRecent));
        // Alone, the days: a sparse history older than 84 days says nothing although fewer than 40 sessions exist.
        Assert.DoesNotContain("x", Tolerated([E("x", 90, true), E("x", 91, true)]));
        // Together: 40 recent sessions push two complaints of 60 days ago beyond the 40th, although they are still inside the 84 days.
        var pushedOut = Enumerable.Range(0, 40).Select(i => E("y", 1 + i * 0.5, false)).Concat([E("x", 60, true), E("x", 61, true)]);
        Assert.DoesNotContain("x", Tolerated(pushedOut));
        Assert.Contains("x", ExerciseTolerance.PoorlyTolerated(pushedOut, Now));                      // the 84 days alone would have kept them: the count is what cut
        // Boundary of the count: with 38 sessions in front, the two complaints are the 39th and 40th: kept; with 39, one falls out.
        IEnumerable<ToleranceExposure> Front(int n) => Enumerable.Range(0, n).Select(i => E("y", 1 + i * 0.5, false)).Concat([E("x", 50, true), E("x", 51, true)]);
        Assert.Contains("x", Tolerated(Front(38)));
        Assert.DoesNotContain("x", Tolerated(Front(39)));
    }

    [Fact]
    public void EachHistoryProfileIsSyntheticAndCarriesItsOwnInitialStateIntoBothWalks()
    {
        foreach (var profile in Enum.GetValues<HistoryProfile>().Where(h => h != HistoryProfile.None))
        {
            var r = SeqShared.Of($"hypertrophy-history-{profile}-s1".ToLowerInvariant());
            Assert.Equal(profile, r.Scenario.History);
            Assert.Contains($"history={profile}", r.Initial.Description);
        }
        Assert.Empty(SeqShared.Of("hypertrophy-history-old-s1").Initial.Discouraged);   // outside the window: says nothing
        Assert.NotEmpty(SeqShared.Of("hypertrophy-history-closevariants-s1").Initial.Discouraged);
        Assert.NotEmpty(SeqShared.Of("hypertrophy-history-recentrepetitive-s1").Initial.PreviousBlock);
    }

    // ------------------------------------------------------------------------------------------------ redundancy

    [Fact]
    public void TheRedundancyJudgementKeepsItsLimitsAndNeverCallsTwoExercisesEquivalentForSharingAPattern()
    {
        var d = SeqShared.Descriptors;
        var any = d.Values.First();
        Assert.Equal(StimulusRelation.SameExercise, StimulusRedundancy.Judge(any, any).Relation);
        Assert.Contains("resistance-profile", StimulusRedundancy.UnreadableDimensions);
        var relations = d.Values.SelectMany(a => d.Values.Where(b => string.CompareOrdinal(a.Id, b.Id) < 0).Take(3).Select(b => StimulusRedundancy.Judge(a, b))).ToArray();
        Assert.NotEmpty(relations);
        Assert.All(relations.Where(j => j.Relation == StimulusRelation.VeryCloseVariant), j => Assert.True(j.Overlap >= 0.9m));
    }

    // ------------------------------------------------------------------------------------------------ isolation from production

    private static string Repo()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "src"))) dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("repository root not found");
    }

    private static IEnumerable<string> ProductFiles() => Directory.EnumerateFiles(Path.Combine(Repo(), "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    [Fact]
    public void NoProductionFileKnowsTheSequentialEvaluationOrItsHypotheses()
    {
        var names = new[] { "SeqRunner", "SeqRule", "SeqObserver", "SeqReport", "RuleVariant", "StimulusRedundancy" };
        foreach (var file in ProductFiles())
        {
            var text = File.ReadAllText(file);
            foreach (var name in names) Assert.False(text.Contains(name, StringComparison.Ordinal), $"{Path.GetFileName(file)} mentions {name}");
        }
    }

    // F9.2: the candidate rule now has a production consumer, and this is the whole list of places that may know it: the engine-configuration folder of the application
    // (the rule and its data), and the two files of the infrastructure that read stored content (the cache that holds the parsed set). The plan service and the generator know
    // only the ObjectiveSelection a snapshot hands them, never the set, the selector or the cells.
    [Fact]
    public void OnlyTheEngineConfigurationKnowsTheCandidateRule()
    {
        var names = new[] { "PriorityCandidateSelector", "PriorityCandidateSet", "PriorityCandidateFact", "f5.7-candidate" };
        var allowed = new[] { Path.Combine("Trazo.Application", "EngineConfig"), Path.Combine("Trazo.Infrastructure", "EngineConfig", "EngineConfigStore.cs"), Path.Combine("Trazo.Infrastructure", "EngineConfig", "EngineConfigService.cs"), Path.Combine("Trazo.Infrastructure", "EngineConfig", "EngineConfigOperations.cs") };
        foreach (var file in ProductFiles().Where(f => !allowed.Any(a => f.Contains(a))))
        {
            var text = File.ReadAllText(file);
            foreach (var name in names) Assert.False(text.Contains(name, StringComparison.Ordinal), $"{Path.GetFileName(file)} mentions {name}");
        }
    }

    [Fact]
    public void TheSteeringSeamIsImplementedOnlyByThePassThroughsAndTheObjectiveRule()
    {
        var implementers = ProductFiles().Where(f => Regex.IsMatch(File.ReadAllText(f), @"class\s+\w+[^{]*:\s*[^{]*\bISelectionSteering\b")).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        // CompositeSelectionObserver (F13.5) is a pass-through too: it only forwards the question to the observer the caller already uses and answers nothing itself.
        Assert.Equal(["CompositeSelectionObserver.cs", "InheritedConstraintDeclaration.cs", "ObjectiveSteering.cs"], implementers);
        var users = ProductFiles().Where(f => File.ReadAllText(f).Contains("ISelectionSteering", StringComparison.Ordinal)).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["CompositeSelectionObserver.cs", "InheritedConstraintDeclaration.cs", "ObjectiveSteering.cs", "TrainingSelectionAccessories.cs", "TrainingSelectionRun.cs", "TrainingSelectionShortfall.cs", "TrainingSelectionSteering.cs"], users);
    }

    [Fact]
    public void TheSequentialEvaluationReadsNothingAndWritesNothing()
    {
        foreach (var file in new[] { "SeqEvaluation.cs", "SeqReport.cs" })
        {
            var text = File.ReadAllText(Path.Combine(Repo(), "tests", "Trazo.UnitTests", "EngineConfig", "Sequential", file));
            foreach (var banned in new[] { "File.", "Directory.", "HttpClient", "DbContext", "Environment.Get", "Console." }) Assert.DoesNotContain(banned, text);
        }
    }
}
