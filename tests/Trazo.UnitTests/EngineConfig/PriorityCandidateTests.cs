using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F5.7: the candidate priority set and its hierarchical rule. These tests pin the CANDIDATE (its coverage, its vocabulary, its determinism, its fixed
/// tables and the order of its preferences). They do not say it is right: nothing here is validated by a professional, and none of it is activated.
/// </summary>
public sealed class PriorityCandidateTests
{
    private static readonly PriorityCandidateSet Set = PriorityCandidateFixture.Set;

    private static PriorityCandidateFact F(string id, int legacy = 0, bool high = true, ToleranceState t = ToleranceState.Preferred, bool prev = false, int uses = 0) =>
        new(id, legacy, high, t, prev, uses);

    // ---- the set: coverage, vocabulary, provenance

    [Fact]
    public void TheSetCoversExactlyThePrimaryPairsOfTheCatalogAndEveryLiftPair()
    {
        Assert.Equal(PriorityCandidateFixture.PrimaryPairs.Count, Set.Hypertrophy.Count);
        Assert.Equal(205, PriorityCandidateFixture.PrimaryPairs.Count); // 206 in the whole seed: the inactive exercise is never selectable and is not classified
        Assert.Equal(153 * 4, Set.Lifts.Count);
        var problems = PriorityCandidateValidator.Validate(Set, PriorityCandidateFixture.PrimaryPairs, PriorityCandidateFixture.Catalog.Select(i => i.Id).ToArray(), PriorityCandidateFixture.PatternOf);
        Assert.Empty(problems);
    }

    [Fact]
    public void NoCellClaimsMoreThanAProposalAndTheDirectOnesCiteAStudy()
    {
        Assert.DoesNotContain(Set.Hypertrophy, c => c.Basis == EvidenceBasis.ProductDecision);
        Assert.All(Set.Hypertrophy.Where(c => c.Basis == EvidenceBasis.DirectEvidence), c => Assert.Contains(c.RationaleKey, PriorityCandidateData.CitedKeys));
        // There is no "High" confidence in the vocabulary at all: nothing is professionally validated.
        Assert.Equal(["Low", "Moderate"], Enum.GetNames<CellConfidence>());
        // The direct cells are few, and they say what they are: a single trial each.
        Assert.InRange(Set.Hypertrophy.Count(c => c.Basis == EvidenceBasis.DirectEvidence), 1, 25);
        foreach (var key in PriorityCandidateData.CitedKeys) Assert.Contains("(", PriorityCandidateData.Rationales[key]);
    }

    [Fact]
    public void UnknownIsNotEvaluatedNeverLow()
    {
        var core = Set.Hypertrophy.Where(c => c.RationaleKey is "CORE-NOT-EVALUATED" or "SMALL-NOT-EVALUATED");
        Assert.All(core, c => Assert.Equal(HypertrophyTier.NotEvaluated, c.Tier));
        Assert.Contains(Set.Hypertrophy, c => c.Tier == HypertrophyTier.NotEvaluated);
        // A lift pair of the lift's own pattern that was never rated is NotEvaluated, not "no transfer"; of another pattern it is the pattern default.
        Assert.Equal(LiftRole.NoRelevantTransfer, Set.RoleOf("lateral-raise", "squat"));
        Assert.Equal(LiftRole.NotEvaluated, Set.RoleOf("not-an-exercise", "squat"));
    }

    [Fact]
    public void ContributionIsNotPriority()
    {
        // Same coefficient (1), different tier: the cell is a judgement about the exercise, never a copy of the coefficient.
        var chest = Set.Hypertrophy.Where(c => c.Group == "Chest").Select(c => c.Tier).Distinct().ToArray();
        Assert.True(chest.Length >= 3, "the chest cells must use several tiers");
        Assert.Equal(HypertrophyTier.High, Set.HypertrophyOf("incline-db-press", "Chest")!.Tier);
        Assert.Equal(HypertrophyTier.Low, Set.HypertrophyOf("knee-push-ups", "Chest")!.Tier);
        // A group the exercise does not carry at 1 has no cell: coverage is the contribution set's decision, not this one's.
        Assert.Null(Set.HypertrophyOf("bench-press", "Triceps"));
    }

    [Fact]
    public void ThePriorityOfAnExerciseForAMuscleDoesNotSetItsStrengthOrder()
    {
        // The two axes are independent: the best hypertrophy exercise of a group is not the one that leads a strength gap, and nothing links them.
        var hyp = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Quadriceps", false, 1), [F("hack-squat"), F("squat"), F("goblet-squat")]);
        var str = PriorityCandidateSelector.Decide(Set, PriorityGap.ForLift("squat", true, 1), [F("hack-squat"), F("squat"), F("goblet-squat")]);
        Assert.Equal("squat", str.SelectedId);
        Assert.Contains(hyp.SelectedId, new[] { "hack-squat", "squat" });
        Assert.Equal(LiftRole.Accessory, Set.RoleOf("hack-squat", "squat"));
    }

    [Fact]
    public void SharingAMuscleOrAPatternIsNotTransfer()
    {
        // Hip thrust trains the glutes the deadlift uses, and that earns it the accessory role at most; a row shares the posture and earns nothing.
        Assert.Equal(LiftRole.Accessory, Set.RoleOf("hip-thrust", "deadlift"));
        Assert.Equal(LiftRole.NoRelevantTransfer, Set.RoleOf("barbell-row", "deadlift"));
        Assert.Equal(LiftRole.NoRelevantTransfer, Set.RoleOf("cable-fly", "bench"));
        Assert.Equal(LiftRole.Competition, Set.RoleOf("deadlift", "deadlift"));
        // Every lift has exactly one competition exercise.
        foreach (var lift in PriorityLifts.All.Keys) Assert.Single(Set.Lifts.Where(c => c.Lift == lift && c.Role == LiftRole.Competition));
    }

    [Theory]
    [InlineData(LiftSpecificityLevel.Competition, TransferPaths.None, LiftRole.Competition)]
    [InlineData(LiftSpecificityLevel.High, TransferPaths.Direct, LiftRole.SpecificVariant)]
    [InlineData(LiftSpecificityLevel.High, TransferPaths.Component, LiftRole.Complementary)]
    [InlineData(LiftSpecificityLevel.Medium, TransferPaths.Component, LiftRole.Complementary)]
    [InlineData(LiftSpecificityLevel.Low, TransferPaths.Component, LiftRole.Complementary)]
    [InlineData(LiftSpecificityLevel.Medium, TransferPaths.Musculature, LiftRole.Accessory)]
    [InlineData(LiftSpecificityLevel.Low, TransferPaths.Musculature, LiftRole.Accessory)]
    [InlineData(LiftSpecificityLevel.None, TransferPaths.General, LiftRole.GeneralPreparation)]
    [InlineData(LiftSpecificityLevel.None, TransferPaths.None, LiftRole.NoRelevantTransfer)]
    [InlineData(LiftSpecificityLevel.NotEvaluated, TransferPaths.None, LiftRole.NotEvaluated)]
    [InlineData(LiftSpecificityLevel.Medium, TransferPaths.None, LiftRole.NotEvaluated)]
    [InlineData(LiftSpecificityLevel.Low, TransferPaths.Direct, LiftRole.NotEvaluated)]
    public void TheRoleIsDerivedFromSpecificityAndTransferByAFixedTable(LiftSpecificityLevel s, TransferPaths t, LiftRole expected) =>
        Assert.Equal(expected, PriorityCandidateRules.RoleOf(s, t));

    [Fact]
    public void ValidatorRejectsWhatItMustReject()
    {
        var pairs = PriorityCandidateFixture.PrimaryPairs;
        var ids = PriorityCandidateFixture.Catalog.Select(i => i.Id).ToArray();
        HypertrophyCell Cell(string id, string group) => new(id, group, HypertrophyTier.High, EvidenceBasis.DirectEvidence, CellConfidence.Low, "STABLE-LOADABLE");
        // a missing cell, an extra cell, a duplicate, a Direct cell without a citation
        var set = new PriorityCandidateSet(Set.Hypertrophy.Skip(1).Concat([Cell("bench-press", "Triceps"), Cell("squat", "Quadriceps")]).ToList(), Set.Lifts);
        var problems = PriorityCandidateValidator.Validate(set, pairs, ids, PriorityCandidateFixture.PatternOf);
        Assert.Contains(problems, p => p.StartsWith("missing hypertrophy cell", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("hypertrophy cell outside the primary pairs", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("duplicate hypertrophy cell", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("DirectEvidence without a citation", StringComparison.Ordinal));
        // two competition exercises for one lift; a Direct transfer with Low specificity
        var lifts = Set.Lifts.Select(c => c.ExerciseId == "front-squat" && c.Lift == "squat" ? c with { Specificity = LiftSpecificityLevel.Competition } : c).ToList();
        Assert.Contains(PriorityCandidateValidator.Validate(new(Set.Hypertrophy, lifts), pairs, ids, PriorityCandidateFixture.PatternOf), p => p.StartsWith("lift squat needs exactly one competition", StringComparison.Ordinal));
        lifts = Set.Lifts.Select(c => c.ExerciseId == "hack-squat" && c.Lift == "squat" ? c with { Transfer = TransferPaths.Direct } : c).ToList();
        Assert.Contains(PriorityCandidateValidator.Validate(new(Set.Hypertrophy, lifts), pairs, ids, PriorityCandidateFixture.PatternOf), p => p.StartsWith("Direct transfer needs High", StringComparison.Ordinal));
        Assert.Contains(PriorityCandidateValidator.Validate(new(Set.Hypertrophy, Set.Lifts.Where(c => c.Lift != "ohp").ToList()), pairs, ids, PriorityCandidateFixture.PatternOf), p => p.StartsWith("lift ohp needs exactly one", StringComparison.Ordinal));
    }

    [Fact]
    public void TheHashIsStableAndSensitiveToEveryCell()
    {
        var again = PriorityCandidateFixture.Build();
        Assert.Equal(Set.Hash(), again.Hash());
        var changed = new PriorityCandidateSet(Set.Hypertrophy.Select(c => c.ExerciseId == "squat" && c.Group == "Glutes" ? c with { Tier = HypertrophyTier.Medium } : c).ToList(), Set.Lifts);
        Assert.NotEqual(Set.Hash(), changed.Hash());
        var changedLift = new PriorityCandidateSet(Set.Hypertrophy, Set.Lifts.Select(c => c.ExerciseId == "hack-squat" && c.Lift == "squat" ? c with { Confidence = CellConfidence.Moderate } : c).ToList());
        Assert.NotEqual(Set.Hash(), changedLift.Hash());
        var changedBasis = new PriorityCandidateSet(Set.Hypertrophy.Select(c => c.ExerciseId == "squat" && c.Group == "Glutes" ? c with { Basis = EvidenceBasis.IndirectEvidence } : c).ToList(), Set.Lifts);
        Assert.NotEqual(Set.Hash(), changedBasis.Hash());
        Assert.Equal(64, Set.Hash().Length);
    }

    // ---- the rule: hypertrophy

    [Fact]
    public void HypertrophyTakesTheBestTierAndTheLegacyIntegerDoesNotDecide()
    {
        // pec deck is Medium, the chest press machine High; the legacy integer says the opposite and is ignored.
        var d = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", false, 1), [F("pec-deck", 99), F("chest-press-machine", 1), F("knee-push-ups", 100)]);
        Assert.Equal("chest-press-machine", d.SelectedId);
        Assert.Equal(DecisiveCriterion.IntrinsicPriority, d.Decisive);
        Assert.Equal(["chest-press-machine"], d.EquivalenceSet);
        Assert.Equal(["chest-press-machine", "pec-deck", "knee-push-ups"], d.Order);
    }

    [Fact]
    public void NotEvaluatedIsNeutralAndDeclaredProvisional()
    {
        // Medium and NotEvaluated are one tier: neither beats the other by being known or unknown; the decision is declared provisional.
        var d = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Abdominals", false, 1), [F("plank"), F("cable-crunch")]);
        Assert.Equal(2, d.EquivalenceSet.Count);
        Assert.True(d.Provisional);
        // Against a High cell it loses; against a Low cell it wins.
        var high = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Calves", false, 1), [F("machine-calf-raise"), F("bodyweight-calf-raise")]);
        Assert.Equal("machine-calf-raise", high.SelectedId);
        var hip = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Hamstrings", false, 1), [F("nordic-hamstring-curl"), F("sliding-leg-curl")]);
        Assert.Equal("nordic-hamstring-curl", hip.SelectedId);
    }

    [Fact]
    public void ALoneNotEvaluatedCandidateIsChosenAsUnevaluatedDataNotAsAGoodOne()
    {
        var d = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Abdominals", false, 1), [F("plank")]);
        Assert.Equal("plank", d.SelectedId);
        Assert.Equal(DecisiveCriterion.UnevaluatedData, d.Decisive);
        Assert.True(d.Provisional);
    }

    [Fact]
    public void ToleranceIsAPreferenceInsideTheSetAndNeverChangesTheClassification()
    {
        var d = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", false, 1),
            [F("chest-press-machine", t: ToleranceState.Discouraged), F("incline-db-press"), F("db-bench-press", t: ToleranceState.Discouraged)]);
        Assert.Equal("incline-db-press", d.SelectedId);
        Assert.Equal(DecisiveCriterion.Tolerance, d.Decisive);
        // The discouraged ones stay in the set and in the order; the classification of each is untouched.
        Assert.Equal(3, d.EquivalenceSet.Count);
        Assert.Equal(HypertrophyTier.High, Set.HypertrophyOf("chest-press-machine", "Chest")!.Tier);
    }

    [Fact]
    public void WhenEveryoneInTheBestTierIsDiscouragedTheNextAcceptableTierIsLookedAtButNeverTheLastResort()
    {
        var d = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", false, 1),
            [F("chest-press-machine", t: ToleranceState.Discouraged), F("pec-deck"), F("knee-push-ups")]);
        Assert.Equal("pec-deck", d.SelectedId);
        Assert.Equal(DecisiveCriterion.Tolerance, d.Decisive);
        // Only a Low candidate is preferred: it is not reached; the discouraged High one is used (it is never excluded and Low is last resort).
        var last = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", false, 1), [F("chest-press-machine", t: ToleranceState.Discouraged), F("knee-push-ups")]);
        Assert.Equal("chest-press-machine", last.SelectedId);
        // A lone discouraged candidate is used: tolerance never excludes.
        Assert.Equal("chest-press-machine", PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", false, 1), [F("chest-press-machine", t: ToleranceState.Discouraged)]).SelectedId);
    }

    [Fact]
    public void PrincipalSlotsKeepTheBlocksExerciseAndAccessoriesRenewIt()
    {
        var pool = new[] { F("chest-press-machine", prev: true), F("incline-db-press"), F("db-bench-press") };
        var principal = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", principalSlot: true, 3), pool);
        Assert.Equal("chest-press-machine", principal.SelectedId);
        Assert.Equal(DecisiveCriterion.Continuity, principal.Decisive);
        var accessory = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", principalSlot: false, 3), pool);
        Assert.NotEqual("chest-press-machine", accessory.SelectedId);
        Assert.Equal(DecisiveCriterion.Rotation, accessory.Decisive);
        // Continuity never lifts an exercise out of its tier: a Medium one used before does not beat a High one.
        var tier = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", true, 3), [F("pec-deck", prev: true), F("chest-press-machine")]);
        Assert.Equal("chest-press-machine", tier.SelectedId);
    }

    [Fact]
    public void TheOrderOfPreferencesIsFixedToleranceThenContinuityThenWeekThenTieBreak()
    {
        var gap = PriorityGap.ForGroup("Chest", principalSlot: true, 7);
        var d = PriorityCandidateSelector.Decide(Set, gap, [F("chest-press-machine", t: ToleranceState.Discouraged, prev: true), F("incline-db-press", uses: 2), F("db-bench-press", prev: true, uses: 3)]);
        Assert.Equal("db-bench-press", d.SelectedId); // tolerance first, then continuity, then fewer uses
        var weekly = PriorityCandidateSelector.Decide(Set, gap, [F("incline-db-press", uses: 2), F("db-bench-press", uses: 1)]);
        Assert.Equal("db-bench-press", weekly.SelectedId);
        Assert.Equal(DecisiveCriterion.WeeklyVariety, weekly.Decisive);
        var tie = PriorityCandidateSelector.Decide(Set, gap, [F("incline-db-press"), F("db-bench-press")]);
        Assert.Equal(DecisiveCriterion.TieBreak, tie.Decisive);
    }

    // ---- the rule: strength

    [Fact]
    public void StrengthOrdersByRoleCompetitionThenVariantThenComplementaryThenAccessory()
    {
        var d = PriorityCandidateSelector.Decide(Set, PriorityGap.ForLift("bench", false, 1),
            [F("chest-press-machine"), F("incline-bench-press"), F("paused-bench-press"), F("bench-press")]);
        Assert.Equal(["bench-press", "paused-bench-press", "incline-bench-press", "chest-press-machine"], d.Order);
        Assert.Equal(DecisiveCriterion.LiftSpecificity, d.Decisive);
        Assert.False(d.Provisional);
    }

    [Fact]
    public void WithoutTheCompetitionExerciseTheSpecificVariantLeads()
    {
        var d = PriorityCandidateSelector.Decide(Set, PriorityGap.ForLift("squat", true, 1), [F("goblet-squat", high: false), F("pause-squat"), F("hack-squat")]);
        Assert.Equal("pause-squat", d.SelectedId);
    }

    [Fact]
    public void ALeaderNeedsHighAptitudeWhenAnyoneHasItAndNobodyHavingItExcludesNobody()
    {
        var withHigh = PriorityCandidateSelector.Decide(Set, PriorityGap.ForLift("squat", true, 1), [F("squat", high: false), F("hack-squat", high: true)]);
        Assert.Equal("hack-squat", withHigh.SelectedId);
        var nobody = PriorityCandidateSelector.Decide(Set, PriorityGap.ForLift("squat", true, 1), [F("squat", high: false), F("hack-squat", high: false)]);
        Assert.Equal("squat", nobody.SelectedId);
        var notLeader = PriorityCandidateSelector.Decide(Set, PriorityGap.ForLift("squat", false, 1), [F("squat", high: false), F("hack-squat", high: true)]);
        Assert.Equal("squat", notLeader.SelectedId);
    }

    [Fact]
    public void ANotEvaluatedPairNeverGoesAheadOfAGroundedOneAndGoesAfterTheAccessories()
    {
        var unrated = new PriorityCandidateSet(Set.Hypertrophy, Set.Lifts.Select(c => c.ExerciseId == "paused-bench-press" && c.Lift == "bench" ? c with { Specificity = LiftSpecificityLevel.NotEvaluated, Transfer = TransferPaths.None } : c).ToList());
        var d = PriorityCandidateSelector.Decide(unrated, PriorityGap.ForLift("bench", false, 1), [F("paused-bench-press"), F("chest-press-machine"), F("incline-bench-press")]);
        Assert.Equal(["incline-bench-press", "chest-press-machine", "paused-bench-press"], d.Order);
        var alone = PriorityCandidateSelector.Decide(unrated, PriorityGap.ForLift("bench", false, 1), [F("paused-bench-press")]);
        Assert.Equal(DecisiveCriterion.UnevaluatedData, alone.Decisive);
    }

    // ---- the rule: totality, determinism, invalid input

    [Fact]
    public void TheDecisionDoesNotDependOnTheOrderTheCandidatesArriveIn()
    {
        var pool = PriorityCandidateFixture.Catalog.Where(i => i.MuscleContributions.GetValueOrDefault("Lats") == 1m).Select(i => F(i.Id, i.SelectionPriority)).ToList();
        var reference = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Lats", true, 5), pool);
        var rng = new Random(12345);
        for (var i = 0; i < 25; i++)
        {
            var shuffled = pool.OrderBy(_ => rng.Next()).ToList();
            var again = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Lats", true, 5), shuffled);
            Assert.Equal(reference.SelectedId, again.SelectedId);
            Assert.Equal(reference.Order, again.Order);
            Assert.Equal(reference.Trace, again.Trace);
        }
        Assert.Equal(reference.Order.Count, reference.Order.Distinct().Count());
    }

    [Fact]
    public void TheSeedBreaksTiesAndOnlyTiesAndDifferentSeedsReachDifferentChoices()
    {
        var pool = new[] { F("incline-db-press"), F("db-bench-press"), F("chest-press-machine") };
        var chosen = Enumerable.Range(1, 40).Select(seed => PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", false, seed), pool).SelectedId).Distinct().ToArray();
        Assert.True(chosen.Length > 1, "equally good exercises must not always resolve to the same one");
        Assert.All(chosen, id => Assert.Contains(id, new[] { "incline-db-press", "db-bench-press", "chest-press-machine" }));
    }

    [Fact]
    public void TheTieBreakIsTheEnginesOwn()
    {
        foreach (var seed in new[] { 0, 1, 2, 99, int.MaxValue })
            foreach (var id in PriorityCandidateFixture.Catalog.Select(i => i.Id))
                Assert.Equal(Trazo.Training.TrainingExerciseSelection.TieBreak(seed, id), PriorityTieBreak.Of(seed, id));
    }

    [Fact]
    public void InvalidOrEmptyHolesReturnNoSelectionAndSayWhy()
    {
        Assert.Null(PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", false, 1), []).SelectedId);
        Assert.Equal("no-eligible-candidate", PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", false, 1), []).Trace);
        Assert.StartsWith("invalid-gap", PriorityCandidateSelector.Decide(Set, new PriorityGap(null, null, false, false, 1), [F("squat")]).Trace, StringComparison.Ordinal);
        Assert.StartsWith("invalid-gap", PriorityCandidateSelector.Decide(Set, new PriorityGap("Chest", "squat", false, false, 1), [F("squat")]).Trace, StringComparison.Ordinal);
        // An exercise with no cell for the group is not a source: the rule never invents a classification for it.
        var none = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Chest", false, 1), [F("lateral-raise")]);
        Assert.Null(none.SelectedId);
        Assert.Equal("no-source-for-the-axis", none.Trace);
        Assert.Throws<ArgumentNullException>(() => PriorityCandidateSelector.Decide(null!, PriorityGap.ForGroup("Chest", false, 1), []));
    }

    [Fact]
    public void TheRuleIsInsensitiveToTheLegacyIntegerAndToTheEquipmentOfTheCandidate()
    {
        var a = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Lats", false, 2), [F("lat-pulldown", 10), F("pull-up", 99), F("band-lat-pulldown", 100)]);
        var b = PriorityCandidateSelector.Decide(Set, PriorityGap.ForGroup("Lats", false, 2), [F("lat-pulldown", 99), F("pull-up", 10), F("band-lat-pulldown", 1)]);
        Assert.Equal(a.Order, b.Order);
        // A machine and a free-weight version of the same stimulus share a tier (equipment makes an exercise eligible or not, it does not rank it).
        Assert.Equal(Set.HypertrophyOf("bench-press", "Chest")!.Tier, Set.HypertrophyOf("chest-press-machine", "Chest")!.Tier);
        Assert.Equal(Set.HypertrophyOf("dumbbell-shoulder-press", "Deltoids")!.Tier, Set.HypertrophyOf("machine-shoulder-press", "Deltoids")!.Tier);
    }

    // ---- the transitional projection

    [Fact]
    public void TheProjectionSeparatesTiersFurtherThanThePoolWindowAndLeavesTheLegacyModelUntouched()
    {
        Assert.True(PriorityCandidateProjection.Of(HypertrophyTier.High) - PriorityCandidateProjection.Of(HypertrophyTier.Medium) > 20);
        Assert.True(PriorityCandidateProjection.Of(HypertrophyTier.Medium) - PriorityCandidateProjection.Of(HypertrophyTier.Low) > 20);
        Assert.Equal(PriorityCandidateProjection.Of(HypertrophyTier.Medium), PriorityCandidateProjection.Of(HypertrophyTier.NotEvaluated));
        Assert.True(PriorityCandidateProjection.Of(LiftRole.Competition) > PriorityCandidateProjection.Of(LiftRole.SpecificVariant));
        Assert.True(PriorityCandidateProjection.Of(LiftRole.Accessory) > PriorityCandidateProjection.Of(LiftRole.NotEvaluated));

        var legacy = new PriorityModelContent(PriorityCandidateFixture.Catalog.ToDictionary(i => i.Id, i => i.SelectionPriority, StringComparer.Ordinal), new Dictionary<string, string>());
        var before = legacy.Hash();
        var hyp = PriorityCandidateProjection.ForHypertrophy(Set, legacy);
        var str = PriorityCandidateProjection.ForStrength(Set, legacy, PriorityCandidateFixture.PatternOf);
        Assert.Equal(before, legacy.Hash());
        Assert.Equal(legacy.LegacyPriority.Count, hyp.LegacyPriority.Count);
        Assert.Equal(96, hyp.LegacyPriority["chest-press-machine"]);
        Assert.Equal(44, hyp.LegacyPriority["knee-push-ups"]);
        Assert.Equal(legacy.LegacyPriority["rowing-machine"], hyp.LegacyPriority["rowing-machine"]);
        Assert.Equal(96, str.LegacyPriority["squat"]);
        Assert.Equal(84, str.LegacyPriority["front-squat"]);
        Assert.Equal(56, str.LegacyPriority["hack-squat"]);
        Assert.Equal(96, str.LegacyPriority["lat-pulldown"]); // no lift in its pattern: its hypertrophy tier
        Assert.NotEqual(hyp.Hash(), str.Hash());
    }

    // ---- guarantees about what this is not

    private static string Source(string name) => File.ReadAllText(Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src", "Trazo.Application", "EngineConfig", name));

    [Fact]
    public void ThePriorityCodeIsPureAndDoesNotTouchStimulusFatigueOrCoefficients()
    {
        foreach (var file in new[] { "PriorityCandidateModel.cs", "PriorityCandidateData.cs", "PriorityCandidateSelection.cs", "PriorityCandidateProjection.cs" })
        {
            var source = Source(file);
            foreach (var forbidden in new[] { "DateTime.", "DateTimeOffset.", "new Random", "File.", "Directory.", "HttpClient", "Environment.", "SaveChanges", "Task.Run", "Guid.NewGuid", "TrainingStimulus", "fatigueCost", "FatigueCost", "MuscleContributions", "IContributionProvider" })
                Assert.DoesNotContain(forbidden, source);
        }
    }

    [Fact]
    public void OnlyTheEngineConfigurationFilesOfTheObjectiveRouteKnowTheCandidate()
    {
        var src = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src");
        // F9 gave the candidate a production consumer (until then nothing read it). These are the only files that may name it: the candidate itself, the validator and the
        // consumer in the application's engine-configuration folder, and the two infrastructure files that store and publish it. Not the plan service, not the generator, not an endpoint.
        var own = new[] { "PriorityCandidateModel.cs", "PriorityCandidateData.cs", "PriorityCandidateSelection.cs", "PriorityCandidateProjection.cs",
            "ObjectivePriorities.cs", "ObjectiveSteering.cs", "EngineConfigValidator.cs", "EngineConfigOperations.cs", "EngineConfigStore.cs" };
        var offenders = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => !own.Contains(Path.GetFileName(f)))
            .Where(f => { var text = File.ReadAllText(f, Encoding.UTF8); return text.Contains("PriorityCandidate") || text.Contains("PriorityTieBreak"); })
            .Select(f => Path.GetRelativePath(src, f)).ToArray();
        Assert.Empty(offenders);
        // Nor does the manifest model have a place to name it.
        Assert.DoesNotContain(PriorityCandidateSet.SetId, string.Join('\n', Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories).Where(f => !own.Contains(Path.GetFileName(f)) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")).Select(File.ReadAllText)));
    }
}
