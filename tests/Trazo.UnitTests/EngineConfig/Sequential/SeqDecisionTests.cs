using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.Sequential;

/// <summary>F5.10: what each decision rests on, and what the implemented parts of it guarantee. The evidence tests pin the REASONS of the decisions, so that changing the data changes the decision on purpose.</summary>
public sealed class SelectionModelDecisionTests
{
    private const string Hyp = "hypertrophy-intermediate-4d-gym-s1";
    private static readonly DateOnly Today = new(2026, 12, 22);

    private static PlanProfileInput Input(string[]? equipment) => new(
        "Hypertrophy", "Intermediate", Today, 12, ["Monday", "Wednesday", "Friday"], 60, equipment, [], [], "Automatic", true, 4);


    private static IReadOnlyList<StudyWalk> Study(StudyPolicy policy) =>
        studyCache.GetOrAdd(policy, p => SeqShared.All.Value.Where(r => r.Scenario.Profile.Goal == TrainingGoal.Hypertrophy)
            .Select(r => SeqStudyRunner.Walk(r.Scenario, p, PriorityCandidateFixture.Set, SeqShared.Candidates, SeqShared.Descriptors)).ToList());
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<StudyPolicy, IReadOnlyList<StudyWalk>> studyCache = new();

    // ------------------------------------------------------------------------------------------------ D-29: material

    [Fact]
    public void TheFourAnswersAboutMaterialAreToldApartWithoutAMigration()
    {
        Assert.Equal(EquipmentState.Unspecified, EquipmentAvailability.Of(null));
        Assert.Equal(EquipmentState.Unspecified, EquipmentAvailability.Of([]));
        Assert.Equal(EquipmentState.Unrestricted, EquipmentAvailability.Of([EquipmentAvailability.Unrestricted]));
        Assert.Equal(EquipmentState.None, EquipmentAvailability.Of([PlanProfileParser.NoEquipment]));
        Assert.Equal(EquipmentState.Allowed, EquipmentAvailability.Of(["dumbbell"]));
        Assert.Equal(EquipmentState.Allowed, EquipmentAvailability.Of(["any", "dumbbell"]));   // a list that names material is a list
        Assert.False(EquipmentAvailability.Filters([])); Assert.False(EquipmentAvailability.Filters(["any"]));
        Assert.True(EquipmentAvailability.Filters(["none"])); Assert.True(EquipmentAvailability.Filters(["dumbbell"]));
        Assert.Equal("any", EquipmentAvailability.Unrestricted);
    }

    [Fact]
    public void TheParserKeepsAnyAlonePrefersNamedMaterialOverIt_AndRefusesToSayNothingAndEverythingAtOnce()
    {
        Assert.Equal(["any"], PlanProfileParser.Parse(Input(["any"]), Today).Profile!.AvailableEquipment);
        Assert.Equal(["dumbbell"], PlanProfileParser.Parse(Input(["any", "dumbbell"]), Today).Profile!.AvailableEquipment);
        Assert.Equal(["dumbbell"], PlanProfileParser.Parse(Input(["none", "dumbbell"]), Today).Profile!.AvailableEquipment);
        Assert.Equal(["none"], PlanProfileParser.Parse(Input(["none"]), Today).Profile!.AvailableEquipment);
        Assert.Empty(PlanProfileParser.Parse(Input([]), Today).Profile!.AvailableEquipment);
        Assert.Contains("availableEquipment", PlanProfileParser.Parse(Input(["none", "any"]), Today).Errors.Keys);
    }

    [Fact]
    public void UnrestrictedAppliesNoFilterJustLikeAnEmptyListButNoneStillFilters_SoNothingThatExistedChanges()
    {
        var s = SeqShared.Scenario(Hyp);
        var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
        string[] Plan(string[] equipment) => MesocycleGenerator.Generate(s.Profile with { AvailableEquipment = equipment }, s.Seed, slot, SeqShared.Candidates, rulesBeforeSpecificity: true).Sessions.Select(x => x.PrescriptionJson).ToArray();
        Assert.Equal(Plan([]), Plan(["any"]));
        Assert.NotEqual(Plan([]), Plan(["none"]));
        Assert.True(TrainingProgramGenerator.HasRequiredEquipment(["barbell", "squat-rack"], new HashSet<string>(["any"])));
        Assert.False(TrainingProgramGenerator.HasRequiredEquipment(["barbell"], new HashSet<string>(["none"])));
        Assert.True(TrainingProgramGenerator.HasRequiredEquipment([], new HashSet<string>(["none"])));
    }

    // ------------------------------------------------------------------------------------------------ D-27 (rejected): the reasons

    [Fact]
    public void InsideATierTheRenewalWorksAndNothingRepeatsWhileAnUnusedPeerOfTheSameTierWasAvailable()
    {
        var strict = Study(StudyPolicy.Strict);
        var holes = strict.SelectMany(w => w.Blocks.Skip(1).SelectMany(b => b.Block.Holes.Where(h => h.Kind != GapKind.Main && b.Notes.ContainsKey(h.GapId)).Select(h => (b, h)))).ToList();
        Assert.NotEmpty(holes);
        var previousOf = (StudyWalk w, int index) => w.Blocks[index - 1].Block.Holes.Where(h => h.Kind != GapKind.Main).Select(h => h.Selected!).ToHashSet();
        foreach (var w in strict)
            for (var b = 1; b < w.Blocks.Count; b++)
                foreach (var h in w.Blocks[b].Block.Holes.Where(h => h.Kind != GapKind.Main && w.Blocks[b].Notes.ContainsKey(h.GapId)))
                {
                    var note = w.Blocks[b].Notes[h.GapId];
                    if (note.SetSize > 1 && previousOf(w, b).Contains(h.Selected!)) Assert.Equal(0, note.NotPreviousInSet);
                    Assert.Equal(note.BestRank, note.ChosenRank);   // strict: always inside the best tier
                }
    }

    [Fact]
    public void MostRepetitionComesFromATierWithOneMemberAndTheTieBreakAloneWouldRenewNothing()
    {
        var strict = Study(StudyPolicy.Strict);
        var single = strict.SelectMany(w => w.Blocks.Skip(1).SelectMany(b => b.Block.Holes.Where(h => h.Kind != GapKind.Main && b.Notes.TryGetValue(h.GapId, out var n) && n.SetSize == 1))).Count();
        var all = strict.SelectMany(w => w.Blocks.Skip(1).SelectMany(b => b.Block.Holes.Where(h => h.Kind != GapKind.Main && b.Notes.ContainsKey(h.GapId)))).Count();
        Assert.True(single * 2 > all, "more than half of the accessory holes have a best tier of one member");
        var Rate = (IReadOnlyList<StudyWalk> walks) => Measure(walks);
        Assert.True(Rate(Study(StudyPolicy.TieBreakOnly)) > Rate(Study(StudyPolicy.Strict)), "without the preference for the unused, a tier renews less, not more");
    }

    private static double Measure(IReadOnlyList<StudyWalk> walks)
    {
        int holes = 0, repeats = 0;
        foreach (var w in walks)
            for (var b = 1; b < w.Blocks.Count; b++)
            {
                var previous = w.Blocks[b - 1].Block.Holes.Where(h => h.Kind != GapKind.Main).Select(h => h.Selected!).ToHashSet();
                foreach (var h in w.Blocks[b].Block.Holes.Where(h => h.Kind != GapKind.Main)) { holes++; if (previous.Contains(h.Selected!)) repeats++; }
            }
        return (double)repeats / holes;
    }

    private static double Lateral(IReadOnlyList<StudyWalk> walks)
    {
        var blocks = walks.SelectMany(w => w.Blocks).ToList();
        return (double)blocks.Count(b => b.Block.Exercises.Any(id => SeqShared.Descriptors.TryGetValue(id, out var d) && d.Functions.TryGetValue("LateralDeltoid", out var f) && f == "Direct")) / blocks.Count;
    }

    [Fact]
    public void TheHypothesisOfTheContiguousTierLowersRepetitionOnlyByChangingTheJobAndWhenTheJobIsKeptThereIsNoAlternativeAtAll()
    {
        var strict = Study(StudyPolicy.Strict); var cap = Study(StudyPolicy.AdjacentCap2); var kept = Study(StudyPolicy.AdjacentCap2KeepsFunction);
        Assert.True(Measure(cap) < Measure(strict));                                   // it does lower repetition...
        // ...and, before D-43, the lateral deltoid was no longer trained directly in as many blocks. With the two lateral-raise cells at the same tier the strict rule already
        // trains it less (see the next test), so the exception can no longer lower it further: it is not higher either.
        Assert.True(Lateral(cap) <= Lateral(strict) + 1e-9);
        Assert.Equal(Measure(strict), Measure(kept), 6);                               // with the stated function preserved, nothing can be renewed with this catalog
        Assert.Equal(0, kept.SelectMany(w => w.Blocks.SelectMany(b => b.Notes.Values)).Count(n => n.Adjacent));
    }

    [Fact]
    public void TheHypothesisNeverTouchesPrincipalSlotsAndStrengthHasNoContiguousTier()
    {
        foreach (var policy in new[] { StudyPolicy.AdjacentCap1, StudyPolicy.AdjacentCap2, StudyPolicy.AdjacentCap3, StudyPolicy.AdjacentUncapped })
            Assert.All(Study(policy).SelectMany(w => w.Blocks.SelectMany(b => b.Notes.Values)).Where(n => n.Adjacent), n => Assert.False(n.Principal));
        var strength = SeqStudyRunner.Walk(SeqShared.Scenario("strength-intermediate-4d-gym-s1"), StudyPolicy.AdjacentCap2, PriorityCandidateFixture.Set, SeqShared.Candidates, SeqShared.Descriptors);
        Assert.Empty(strength.Blocks.SelectMany(b => b.Notes.Values).Where(n => n.Adjacent));
    }

    // ------------------------------------------------------------------------------------------------ INC-131, INC-130, INC-134

    [Fact]
    public void OrderingTheGroupDoesNotLoseTheDeltoidPortionsTheCatalogStates()
    {
        // INC-131: the axis is the group; the portion is what the generator's allocation and the catalog's stated functions give. F5.7 must not cover any portion in fewer blocks than the rule in force.
        string[] portions = ["AnteriorDeltoid", "LateralDeltoid", "PosteriorDeltoid"];
        var runs = SeqShared.All.Value.Where(r => r.Scenario.Profile.Goal == TrainingGoal.Hypertrophy).ToList();
        double Cover(Func<SeqResult, SeqWalk> pick, string portion)
        {
            var blocks = runs.SelectMany(r => pick(r).Blocks).ToList();
            return (double)blocks.Count(b => b.Exercises.Any(id => SeqShared.Descriptors.TryGetValue(id, out var d) && d.Functions.TryGetValue(portion, out var f) && f == "Direct")) / blocks.Count;
        }
        // D-43 (F9.6): the two lateral-raise cells are at the same tier, so the lateral deltoid is no longer decided by a single member. The anterior and posterior portions keep the
        // guarantee of INC-131; the lateral one is, by that owner decision, lower than the rule in force. The measured values are pinned so that any further change is seen.
        foreach (var portion in new[] { "AnteriorDeltoid", "PosteriorDeltoid" }) Assert.True(Cover(r => r.B, portion) >= Cover(r => r.A, portion) - 1e-9, portion);
        Assert.InRange(Cover(r => r.B, "LateralDeltoid"), 0.66, 0.67);
        Assert.InRange(Cover(r => r.A, "LateralDeltoid"), 0.86, 0.87);
    }

    [Fact]
    public void TheCatalogDoesNotSayWhetherLegCurlIsLyingOrSeatedSoTheRuleDoesNotAssumeItAndTheJudgementCannotTellThemApart()
    {
        // INC-130: the evidence the cell relies on depends on hip posture; the catalog has no posture field, so the classification stays at the level that assumes nothing.
        var set = PriorityCandidateFixture.Set;
        Assert.Equal(HypertrophyTier.Medium, set.HypertrophyOf("leg-curl", "Hamstrings")!.Tier);
        Assert.Equal(HypertrophyTier.High, set.HypertrophyOf("seated-leg-curl", "Hamstrings")!.Tier);
        var lying = PriorityCandidateFixture.Catalog.First(i => i.Id == "leg-curl");
        Assert.DoesNotContain(lying.MuscleFunctions.Values, v => v.Contains("seated", StringComparison.OrdinalIgnoreCase) || v.Contains("lying", StringComparison.OrdinalIgnoreCase));
        var judgement = StimulusRedundancy.Judge(SeqShared.Descriptors["leg-curl"], SeqShared.Descriptors["seated-leg-curl"]);
        Assert.Contains("resistance-profile", judgement.NotEvaluated);   // the data cannot call them different, and the order does not call them equal
    }

    [Theory]
    [InlineData(2, 84)]
    [InlineData(3, 84)]
    [InlineData(4, 70)]
    [InlineData(5, 56)]
    [InlineData(6, 46)]
    public void TheCapOf40SessionsCutsTheToleranceMemoryForPeopleWhoTrainOftenAndNotForTheOthers(int perWeek, int expectedDays)
    {
        // INC-134: build a daily-rate history, put two complaints about one exercise at day 60-61, and see whether the 40 most recent sessions still contain them.
        var sessions = Enumerable.Range(0, 12 * perWeek).Select(i => new ToleranceExposure("other", SeqRunner.Now.AddDays(-i * 7.0 / perWeek), false)).ToList();
        var complaints = new[] { new ToleranceExposure("x", SeqRunner.Now.AddDays(-60), true), new ToleranceExposure("x", SeqRunner.Now.AddDays(-61), true) };
        var logged = sessions.Concat(complaints).OrderByDescending(e => e.PerformedAt).Take(40).ToList();
        var remembered = ExerciseTolerance.PoorlyTolerated(logged, SeqRunner.Now).Contains("x");
        Assert.Equal(expectedDays > 61, remembered);                                      // the memory reaches day 61 only when 40 sessions span more than that
        var span = Math.Min(84.0, 40.0 / perWeek * 7);
        Assert.True(Math.Abs(expectedDays - span) <= 1.0);
        Assert.True(ExerciseTolerance.PoorlyTolerated(sessions.Concat(complaints), SeqRunner.Now).Contains("x"));   // by date alone, they are always inside the 84 days
    }

    // ------------------------------------------------------------------------------------------------ the study is reproducible

    [Fact]
    public void TheStudyReportOfASubsetIsTheSameWhenBuiltTwiceAndNamesItsLimits()
    {
        var subset = SeqRunner.Battery().Where(s => s.Name is Hyp or "strength-intermediate-4d-gym-s1" or "hypertrophy-intermediate-3d-none-s1").ToList();
        string Build() => SeqStudyReport.Build(subset, PriorityCandidateFixture.Set, SeqShared.Candidates, SeqShared.Descriptors, "subset");
        var one = Build();
        Assert.Equal(SeqReport.Sha(one), SeqReport.Sha(Build()));
        Assert.Contains("every policy is a hypothesis under study", one);
        Assert.Contains("== 8. Tolerance horizon", one);
    }

    [Fact]
    public void NothingInTheProductKnowsTheRenewalHypothesisOrTheStudy()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, "src"))) root = Path.GetDirectoryName(root);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root!, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(file);
            foreach (var name in new[] { "StudyRenewal", "StudyPolicy", "SeqStudy", "RenewalParameters", "KeepsFunction" }) Assert.DoesNotContain(name, text);
        }
    }
}
