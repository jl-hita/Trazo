using Trazo.Training;
using Trazo.Training.Calibration;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The ninth research round (F12.16, 2026-12-26): participation, magnitude and resolution as three separate things, the reference families, the candidate hypertrophic potential, the 14 inherited values above
/// their range and the evaluation of the 134 scenarios. Everything lives in an inert namespace that nothing of the product reads.
/// </summary>
public sealed class TenthRoundTests
{
    private static readonly string Root = EngineConfigTestSupport.RepositoryRoot();
    private static string Proposal(string name) => Path.Combine(Root, "docs", "decimal-contributions", "proposal", name);
    private static readonly Lazy<IntegratedModel.Built> Model = new(() => IntegratedModel.Build());

    // ---- the committed outputs
    [Fact]
    public void TheIntegratedModelAndTheEvaluationAreDeterministicAndMatchTheCommittedFiles()
    {
        var model = IntegratedModel.Tables(Model.Value); var eval = ProposalEvaluationV10.Report();
        Assert.Equal(model, IntegratedModel.Tables(IntegratedModel.Build()));
        var other = Environment.GetEnvironmentVariable("TRAZO_F1216_OUT");
        if (!string.IsNullOrEmpty(other)) { Directory.CreateDirectory(other); File.WriteAllText(Path.Combine(other, "INTEGRATED-MODEL.txt"), model); File.WriteAllText(Path.Combine(other, "EVALUATION-V10.txt"), eval); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_F1216_WRITE") == "1") { File.WriteAllText(Proposal("INTEGRATED-MODEL.txt"), model); File.WriteAllText(Proposal("EVALUATION-V10.txt"), eval); return; }
        Assert.Equal(model, File.ReadAllText(Proposal("INTEGRATED-MODEL.txt")).ReplaceLineEndings("\n"));
        Assert.Equal(eval, File.ReadAllText(Proposal("EVALUATION-V10.txt")).ReplaceLineEndings("\n"));
    }

    // ---- the vocabulary
    private static StimulusReference Ref(string id = "R1", string muscle = "Chest", ReferenceStatus status = ReferenceStatus.Provisional) =>
        new(id, muscle, null, status, status == ReferenceStatus.NotEstablished ? "" : "a hard set of a press", status == ReferenceStatus.NotEstablished ? [] : ["bench-press"], status == ReferenceStatus.Established ? ["RX-1"] : [], status == ReferenceStatus.Established ? "Moderate" : "Low", "a convention", 1);
    private static StimulusMagnitude Mag(decimal v, decimal? lo = null, decimal? hi = null, IntervalKind? kind = null, string? reference = "R1", EstimateProvenance prov = EstimateProvenance.InheritedAndChecked, ZeroMeaning? zero = null) =>
        new(v, lo, hi, kind, reference, prov, "method", zero);
    private static RelationEstimate Rel(MuscleParticipation p, StimulusMagnitude? m, MagnitudeResolution r, string? basis = "a ground", params string[] ev) =>
        new("ex", "Chest", null, p, m, r, basis, ev);
    private static IReadOnlyList<string> Check(RelationEstimate e, params StimulusReference[] refs) =>
        RelationEstimateValidator.Validate(e, id => refs.FirstOrDefault(r => r.Id == id));

    [Fact]
    public void AValidRelationOfEachResolutionPassesAndTheReadingsAreDistinct()
    {
        var r = Ref(); var established = Ref(status: ReferenceStatus.Established);
        Assert.Empty(Check(Rel(MuscleParticipation.Principal, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Judgement), MagnitudeResolution.ReasonedEstimate, "g", "E1"), r));
        Assert.Empty(Check(Rel(MuscleParticipation.Principal, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Observed), MagnitudeResolution.Quantified, "g", "E1"), established));
        Assert.Empty(Check(Rel(MuscleParticipation.Principal, Mag(1.0m, reference: null, prov: EstimateProvenance.Inherited), MagnitudeResolution.ProvisionalLowConfidence)));
        Assert.Empty(Check(Rel(MuscleParticipation.Marginal, null, MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable)));
        Assert.Empty(Check(Rel(MuscleParticipation.Unknown, null, MagnitudeResolution.NotEvaluated, null)));
        Assert.Empty(Check(Rel(MuscleParticipation.NotInvolved, null, MagnitudeResolution.NotEvaluated, "anatomy")));
        Assert.Empty(Check(Rel(MuscleParticipation.NotInvolved, Mag(0m, reference: null, zero: ZeroMeaning.NoRelevantParticipation), MagnitudeResolution.ProvisionalLowConfidence, "anatomy")));
        var kinds = new[]
        {
            EquivalentSetWeight.Classify(null),
            EquivalentSetWeight.Classify(Rel(MuscleParticipation.NotInvolved, null, MagnitudeResolution.NotEvaluated, "anatomy")),
            EquivalentSetWeight.Classify(Rel(MuscleParticipation.NotInvolved, Mag(0m, reference: null, zero: ZeroMeaning.NoRelevantParticipation), MagnitudeResolution.ProvisionalLowConfidence, "anatomy")),
            EquivalentSetWeight.Classify(Rel(MuscleParticipation.Marginal, null, MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable)),
            EquivalentSetWeight.Classify(Rel(MuscleParticipation.Unknown, null, MagnitudeResolution.NotEvaluated, null)),
            EquivalentSetWeight.Classify(Rel(MuscleParticipation.Principal, Mag(1.0m, reference: null, prov: EstimateProvenance.Inherited), MagnitudeResolution.ProvisionalLowConfidence))
        };
        Assert.Equal([RelationKnowledge.NotDeclared, RelationKnowledge.NotInvolved, RelationKnowledge.ExplicitZero, RelationKnowledge.ParticipatesMagnitudeNotEstimated, RelationKnowledge.ParticipationUnknown, RelationKnowledge.Valued], kinds);
    }

    [Fact]
    public void ContradictoryCombinationsAreRefusedAndTheUnknownNeverBecomesAZero()
    {
        var r = Ref(); var notEstablished = Ref("R0", status: ReferenceStatus.NotEstablished); var established = Ref(status: ReferenceStatus.Established);
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Unknown, Mag(0m, reference: null, zero: ZeroMeaning.NoRelevantParticipation), MagnitudeResolution.ProvisionalLowConfidence)));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0m, reference: null), MagnitudeResolution.ProvisionalLowConfidence)));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.NotInvolved, Mag(0.3m, reference: null), MagnitudeResolution.ProvisionalLowConfidence, "g")));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.5m, reference: null, zero: ZeroMeaning.NoRelevantParticipation), MagnitudeResolution.ProvisionalLowConfidence)));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.55m, reference: null, prov: EstimateProvenance.Inherited), MagnitudeResolution.ProvisionalLowConfidence)));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.5m, 0.7m, 0.9m, IntervalKind.Judgement), MagnitudeResolution.ReasonedEstimate, "g", "E1"), r));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.5m, 0.3m, null, IntervalKind.Judgement), MagnitudeResolution.ReasonedEstimate, "g", "E1"), r));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.5m, 0.3m, 0.7m, null), MagnitudeResolution.ReasonedEstimate, "g", "E1"), r));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Marginal, Mag(0.2m, reference: null, prov: EstimateProvenance.Inherited), MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable)));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Unknown, null, MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable)));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.NotInvolved, null, MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable, "g")));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.NotInvolved, null, MagnitudeResolution.NotEvaluated, null)));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.5m), MagnitudeResolution.NotEvaluated)));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, null, MagnitudeResolution.ProvisionalLowConfidence)));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Judgement, reference: null), MagnitudeResolution.ReasonedEstimate, "g", "E1")));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Judgement, "R0"), MagnitudeResolution.ReasonedEstimate, "g", "E1"), notEstablished));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Judgement), MagnitudeResolution.ReasonedEstimate, "g"), r));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Judgement, prov: EstimateProvenance.Inherited), MagnitudeResolution.ReasonedEstimate, "g", "E1"), r));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Judgement), MagnitudeResolution.ReasonedEstimate, "g", "E1"), Ref(muscle: "Lats")));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Unknown, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Judgement), MagnitudeResolution.ReasonedEstimate, null, "E1"), r));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Observed), MagnitudeResolution.Quantified, "g", "E1"), r));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Judgement), MagnitudeResolution.Quantified, "g", "E1"), established));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.5m, 0.1m, 0.9m, IntervalKind.Observed), MagnitudeResolution.Quantified, "g", "E1"), established));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Principal, Mag(0.5m, reference: null, prov: EstimateProvenance.MeasuredRatio), MagnitudeResolution.ProvisionalLowConfidence)));
        Assert.NotEmpty(Check(Rel(MuscleParticipation.Unknown, Mag(0.5m, reference: null, prov: EstimateProvenance.ProposalRule), MagnitudeResolution.ProvisionalLowConfidence, null)));
        Assert.NotEmpty(RelationEstimateValidator.ValidateSet([Rel(MuscleParticipation.Marginal, null, MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable), Rel(MuscleParticipation.Marginal, null, MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable)], []));
    }

    [Fact]
    public void TheReferenceFamiliesAreValidatedAndAPendingReferenceNamesNoExercise()
    {
        Assert.Empty(StimulusReferenceValidator.Validate([Ref(), Ref("R0", "Calves", ReferenceStatus.NotEstablished), Ref("R2", "Lats", ReferenceStatus.Established)]));
        Assert.NotEmpty(StimulusReferenceValidator.Validate([Ref(), Ref()]));
        Assert.NotEmpty(StimulusReferenceValidator.Validate([Ref() with { Limitations = "" }]));
        Assert.NotEmpty(StimulusReferenceValidator.Validate([Ref() with { Confidence = "Certain" }]));
        Assert.NotEmpty(StimulusReferenceValidator.Validate([Ref() with { Version = 0 }]));
        Assert.NotEmpty(StimulusReferenceValidator.Validate([Ref("R0", "Calves", ReferenceStatus.NotEstablished) with { ReferenceExercises = ["standing-calf-raise"] }]));
        Assert.NotEmpty(StimulusReferenceValidator.Validate([Ref() with { ReferenceExercises = [] }]));
        Assert.NotEmpty(StimulusReferenceValidator.Validate([Ref(status: ReferenceStatus.Established) with { EvidenceIds = [] }]));
        Assert.NotEmpty(StimulusReferenceValidator.Validate([Ref(status: ReferenceStatus.Established) with { Confidence = "Low" }]));
    }

    // ---- reading the weights
    [Fact]
    public void ARelationWithoutANumberNeverCountsAndThePolicyIsExplicit()
    {
        var only = Rel(MuscleParticipation.Marginal, null, MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable) with { ExerciseId = "a" };
        var unknown = Rel(MuscleParticipation.Unknown, null, MagnitudeResolution.NotEvaluated, null) with { ExerciseId = "b" };
        var provisional = Rel(MuscleParticipation.Principal, Mag(1.0m, reference: null, prov: EstimateProvenance.Inherited), MagnitudeResolution.ProvisionalLowConfidence) with { ExerciseId = "c" };
        var reasoned = Rel(MuscleParticipation.Principal, Mag(0.8m, 0.6m, 1.0m, IntervalKind.Judgement), MagnitudeResolution.ReasonedEstimate, "g", "E1") with { ExerciseId = "d" };
        foreach (var policy in Enum.GetValues<WeightPolicy>())
        {
            Assert.Null(EquivalentSetWeight.Of(only, policy).Value); Assert.False(EquivalentSetWeight.CountsAsContribution(only, policy)); Assert.Equal(0m, EquivalentSetWeight.Of(only, policy).ToAdd);
            Assert.Null(EquivalentSetWeight.Of(unknown, policy).Value); Assert.False(EquivalentSetWeight.Of(unknown, policy).UnquantifiedParticipation);
            Assert.Null(EquivalentSetWeight.Of(null, policy).Value);
            Assert.Equal(0.8m, EquivalentSetWeight.Of(reasoned, policy).Value);
        }
        Assert.True(EquivalentSetWeight.Of(only, WeightPolicy.IncludeProvisional).UnquantifiedParticipation);
        Assert.Equal(1.0m, EquivalentSetWeight.Of(provisional, WeightPolicy.IncludeProvisional).Value);
        Assert.Null(EquivalentSetWeight.Of(provisional, WeightPolicy.ReasonedAndQuantifiedOnly).Value);
        var projected = LossyLegacyProjection.Project([only, unknown, provisional, reasoned]);
        Assert.Equal(2, projected.Values.Count); Assert.Equal(2, projected.RelationsWithoutNumber);
    }

    // ---- the legacy sets are read without inventing anything
    [Fact]
    public void TheLegacySetIsReadIntoTheVocabularyAndProjectedBackExactly()
    {
        var (_, variants) = ProposalEvaluation.Load(10);
        var legacy = variants[0];
        var relations = legacy.Values.Select(p => LegacyContributionAdapter.FromLegacy(p.Key.Exercise, p.Key.Group, p.Value, p.Value >= 1m)!).ToList();
        Assert.Empty(RelationEstimateValidator.ValidateSet(relations, []));
        Assert.All(relations.Where(r => r.Magnitude is not null), r => { Assert.Equal(EstimateProvenance.Inherited, r.Magnitude!.Provenance); Assert.Equal(MagnitudeResolution.ProvisionalLowConfidence, r.Resolution); });
        var projection = new RelationEstimateSet(relations, []).Projection();
        Assert.Equal(legacy.Values.Count(p => p.Value > 0m), projection.Sum(e => e.Value.Count));
        foreach (var ((exercise, group), value) in legacy.Values.Where(p => p.Value > 0m)) Assert.Equal(value, projection[exercise][group]);
        Assert.Null(LegacyContributionAdapter.FromLegacy("e", "Chest", null, true));
        var zero = LegacyContributionAdapter.FromLegacy("e", "Chest", 0m, true)!;
        Assert.Equal((MuscleParticipation.Unknown, MagnitudeResolution.NotEvaluated), (zero.Participation, zero.Resolution)); Assert.Null(zero.Magnitude);
        Assert.Equal(RelationKnowledge.ParticipationUnknown, EquivalentSetWeight.Classify(zero));
        Assert.Equal("1f18485ab8a3b807", DecimalContributionStudy.ContributionSetOf(ProposalEvaluation.Build(legacy).Items).Hash()[..16]);
    }

    // ---- the companion set
    [Fact]
    public void TheCompanionSetHasACanonicalTextAndAHashThatChangeWithAnyFieldAndItsOrderDoesNotMatter()
    {
        var a = Rel(MuscleParticipation.Marginal, null, MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable) with { ExerciseId = "a" };
        var b = Rel(MuscleParticipation.Principal, Mag(1.0m, reference: null, prov: EstimateProvenance.Inherited), MagnitudeResolution.ProvisionalLowConfidence) with { ExerciseId = "b" };
        var set = new RelationEstimateSet([a, b], [Ref()]);
        Assert.Equal(set.Hash(), new RelationEstimateSet([b, a], [Ref()]).Hash());
        Assert.NotEqual(set.Hash(), new RelationEstimateSet([a, b with { Magnitude = b.Magnitude! with { Value = 0.9m } }], [Ref()]).Hash());
        Assert.NotEqual(set.Hash(), new RelationEstimateSet([a with { Participation = MuscleParticipation.Unknown }, b], [Ref()]).Hash());
        Assert.NotEqual(set.Hash(), new RelationEstimateSet([a, b], [Ref() with { Version = 2 }]).Hash());
        Assert.NotEqual(set.Hash(), new RelationEstimateSet([a, b], [Ref()], "abc").Hash());
        Assert.NotEqual(set.Hash(), new RelationEstimateSet([a, b], [Ref() with { Limitations = "a|b" }]).Hash());
        Assert.StartsWith(RelationEstimateSet.SchemaId + "\n", set.ToCanonicalText());
        Assert.DoesNotContain("\r", set.ToCanonicalText());
        Assert.Empty(set.Validate());
    }

    // ---- the potential
    private static PotentialInput P(PotentialLevel tier = PotentialLevel.Medium, PotentialBasis basis = PotentialBasis.ReasonedInference, string confidence = "Low", string rule = "STABLE-LOADABLE", bool target = true,
        MuscleParticipation part = MuscleParticipation.Principal, GrowthEvidence ev = GrowthEvidence.None) => new("e", "Deltoids", null, tier, basis, confidence, rule, target, part, ev);

    private static PotentialDecision Decide(PotentialInput i)
    {
        var d = HypertrophicPotentialRules.Decide(i);
        Assert.Empty(HypertrophicPotentialRules.Validate(i, d));
        return d;
    }

    [Fact]
    public void TheCandidatePotentialDoesNotPenaliseIsolationDoesNotRewardBreadthAndDoesNotTurnLowConfidenceIntoHigh()
    {
        Assert.Equal(PotentialLevel.High, Decide(P(PotentialLevel.Medium, rule: "ISOLATION", ev: GrowthEvidence.Direct)).Level);
        Assert.Equal(PotentialLevel.Medium, Decide(P(PotentialLevel.Medium, rule: "ISOLATION", ev: GrowthEvidence.Indirect)).Level);
        Assert.Equal(PotentialLevel.Medium, Decide(P(PotentialLevel.High, rule: "STABLE-LOADABLE")).Level);
        Assert.Equal(PotentialLevel.High, Decide(P(PotentialLevel.High, confidence: "Moderate")).Level);
        Assert.Equal(PotentialLevel.High, Decide(P(PotentialLevel.High, basis: PotentialBasis.IndirectEvidence)).Level);
        Assert.Equal(PotentialLevel.High, Decide(P(PotentialLevel.High, ev: GrowthEvidence.Indirect)).Level);
        Assert.Equal(PotentialLevel.NotEvaluated, Decide(P(PotentialLevel.NotEvaluated)).Level);
        Assert.Equal(PotentialLevel.Low, Decide(P(PotentialLevel.Low)).Level);
        Assert.Equal(PotentialLevel.NotEvaluated, Decide(P(part: MuscleParticipation.NotInvolved)).Level);
        Assert.Equal(PotentialLevel.NotEvaluated, Decide(P(target: false, part: MuscleParticipation.Marginal)).Level);
        Assert.Equal(PotentialLevel.Medium, Decide(P(PotentialLevel.NotEvaluated, target: false, part: MuscleParticipation.RelevantSynergist, ev: GrowthEvidence.Direct)).Level);
        Assert.Equal(PotentialLevel.NotEvaluated, Decide(P(PotentialLevel.NotEvaluated, target: false, part: MuscleParticipation.RelevantSynergist, ev: GrowthEvidence.Indirect)).Level);
        Assert.Equal(PotentialLevel.Medium, Decide(P(PotentialLevel.Medium, part: MuscleParticipation.Unknown)).Level);
        // the input has no field that could carry a magnitude
        Assert.DoesNotContain(typeof(PotentialInput).GetProperties(), p => p.PropertyType == typeof(decimal) || p.PropertyType == typeof(double) || p.PropertyType == typeof(decimal?) || p.PropertyType == typeof(StimulusMagnitude));
    }

    // ---- the real data
    [Fact]
    public void TheRealRelationsPassTheValidatorAndTheCountsAreTheDocumentedOnes()
    {
        var b = Model.Value;
        Assert.Empty(b.Problems); Assert.Empty(b.PotentialProblems);
        Assert.Equal((273, 42, 15, 132), (b.Legacy273, b.Marginal42, b.NotInvolved, b.Unknown));
        Assert.Equal(462, b.Relations.Count);
        Assert.Equal(15, b.References.Count);
        Assert.DoesNotContain(b.References, r => r.Status == ReferenceStatus.Established);
        Assert.Equal(0, b.Relations.Count(r => r.Resolution == MagnitudeResolution.Quantified));
        Assert.Equal(51, b.Relations.Count(r => r.Resolution == MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable));
        foreach (var g in new[] { "UpperBack", "Deltoids", "Calves", "Abdominals", "Obliques", "Adductors", "Forearms" })
            Assert.DoesNotContain(b.Relations, r => r.Muscle == g && r.Resolution == MagnitudeResolution.ReasonedEstimate);
        Assert.DoesNotContain(b.Relations, r => r.Magnitude is { Value: 0m });
        var ids = DecimalContributionStudy.Copy().Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var e in b.References.SelectMany(r => r.ReferenceExercises)) Assert.Contains(e, ids);
    }

    [Fact]
    public void TheFourteenInheritedValuesAboveTheirRangeAreDecidedOneByOneAndNoneChangesTheNumericSet()
    {
        var b = Model.Value;
        Assert.Equal(14, b.Outside.Count);
        Assert.DoesNotContain(b.Outside, x => x.Proposal == "pending");
        Assert.Equal(11, b.Outside.Count(x => x.Proposal == IntegratedModel.PendingNotEstimable));
        Assert.Equal(["seated-calf-raise", "seated-dumbbell-calf-raise", "sumo-deadlift"], b.Outside.Where(x => x.Proposal == IntegratedModel.KeepFlagged).Select(x => x.ExerciseId).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.All(b.Outside, x => { Assert.Equal(100, x.Percent); Assert.False(string.IsNullOrWhiteSpace(x.Resolves)); });
        foreach (var x in b.Outside)
        {
            var rel = b.Relations.Single(r => r.ExerciseId == x.ExerciseId && r.Muscle == x.Group);
            if (x.Proposal == IntegratedModel.PendingNotEstimable) { Assert.Null(rel.Magnitude); Assert.Contains("compatibility", rel.Note); }
            else { Assert.Equal(1.0m, rel.Magnitude!.Value); Assert.Equal(MagnitudeResolution.ProvisionalLowConfidence, rel.Resolution); Assert.Contains("above its judgement range", rel.Note); }
        }
        var (_, variants) = ProposalEvaluation.Load(10);
        foreach (var x in b.Outside) Assert.Equal(1.0m, variants[0].Values[(x.ExerciseId, x.Group)]);
    }

    [Fact]
    public void ThePotentialResolvesTheInversionsOfTheActiveRuleAndLeavesTheContributionAlone()
    {
        var b = Model.Value;
        IntegratedModel.PotentialRow Of(string ex, string g) => b.Potential.Single(p => p.ExerciseId == ex && p.Group == g);
        Assert.Equal(("Medium", "High"), (Of("lateral-raise", "Deltoids").ActiveTier, Of("lateral-raise", "Deltoids").Candidate));
        Assert.Equal(("High", "Medium"), (Of("ohp", "Deltoids").ActiveTier, Of("ohp", "Deltoids").Candidate));
        Assert.Equal(("Medium", "High"), (Of("db-fly", "Chest").ActiveTier, Of("db-fly", "Chest").Candidate));
        Assert.Equal("High", Of("cable-curl", "Biceps").Candidate);
        Assert.Equal(0, b.Potential.Count(p => p.ActiveTier == "NotEvaluated" && p.Candidate != "NotEvaluated"));
        Assert.Equal(0, b.Potential.Count(p => p.ActiveTier != "Low" && p.Candidate == "Low"));
        Assert.DoesNotContain(b.Potential, p => !p.Target && p.Candidate == "High");
        Assert.Equal(7, b.Potential.Count(p => p.Target && p.ActiveTier == "Medium" && p.Candidate == "High"));
        Assert.Equal(10, b.Potential.Count(p => p.Target && p.ActiveTier == "High" && p.Candidate == "Medium"));
        Assert.Equal(14, b.Potential.Count(p => !p.Target && p.Candidate == "Medium"));
        Assert.Equal(47, b.Potential.Count(p => p.Candidate == "High"));
    }

    // ---- the evaluation
    [Fact]
    public void TheEvaluationKeepsTheHistoricalSetAndTheUnknownIsNotANumber()
    {
        var text = ProposalEvaluationV10.Report();
        Assert.Contains("C1 hash equals A: True", text); Assert.Contains("C2 hash equals A: True and dPlan 0", text);
        var lines = text.Split('\n');
        int Cell(string name, int column) => int.Parse(lines.First(l => l.StartsWith(name, StringComparison.Ordinal)).Substring(30).Split(' ', StringSplitOptions.RemoveEmptyEntries)[column], System.Globalization.CultureInfo.InvariantCulture);
        foreach (var v in new[] { "A legacy", "C1 adapter round trip", "C2 + 42 participation only" }) Assert.Equal(0, Cell(v, 0));
        foreach (var v in new[] { "C3 not-estimable carry none", "C4 reasoned only" }) { Assert.Equal(0, Cell(v, 3)); Assert.Equal(0, Cell(v, 4)); }
        Assert.Equal("1f18485ab8a3b807", lines.First(l => l.StartsWith("A legacy", StringComparison.Ordinal)).Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1]);
    }

    // ---- the candidate layer is inert and the product is untouched
    [Fact]
    public void NothingOfTheProductReadsTheCandidateLayer()
    {
        var calibration = Path.Combine(Root, "src", "Trazo.Training", "Calibration");
        Assert.True(Directory.Exists(calibration));
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.StartsWith(calibration, StringComparison.OrdinalIgnoreCase)))
            Assert.DoesNotContain("Trazo.Training.Calibration", File.ReadAllText(file));
        foreach (var file in Directory.EnumerateFiles(calibration, "*.cs"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("using Trazo.Application", text); Assert.DoesNotContain("using Trazo.Infrastructure", text);
        }
        var deploy = File.ReadAllText(Path.Combine(Root, ".github", "workflows", "deploy.yml"));
        Assert.Contains("workflow_dispatch:", deploy); Assert.DoesNotContain("push:", deploy); Assert.DoesNotContain("pull_request", deploy);
    }

    // ---- the documents
    [Fact]
    public void TheDocumentsExistQuoteTheGeneratedNumbersAndSayTheyAreInert()
    {
        string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, "docs", "decimal-contributions", .. parts])).ReplaceLineEndings("\n");
        var model = Read("INTEGRATED-MODEL.md"); var research = Read("research", "RESEARCH-V10.md");
        Assert.Contains("equivalent-set weight", model); Assert.Contains("candidate layer, inert", model); Assert.Contains("1f18485ab8a3b807", model);
        Assert.Contains("D-97", research); Assert.Contains("D-104", research);
        var b = Model.Value;
        Assert.Contains($"{b.Relations.Count(r => r.Magnitude is not null)} relations that carry a number", model.Replace("Of the 262 relations that carry a number", "262 relations that carry a number"));
        Assert.Contains("| C3 the 11 not-estimable relations carry no number | 94 | 89 | 104.74 | 0 | 0 |", model);
        foreach (var text in new[] { model, research, Read("proposal", "INTEGRATED-MODEL.txt"), Read("proposal", "EVALUATION-V10.txt") })
            foreach (var word in new[] { "Claude", "Anthropic", "ChatGPT", "assistant", "language model" }) Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root, "src", "Trazo.Training", "Calibration"), "*.cs"))
            foreach (var word in new[] { "Claude", "Anthropic" }) Assert.DoesNotContain(word, File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);
    }
}
