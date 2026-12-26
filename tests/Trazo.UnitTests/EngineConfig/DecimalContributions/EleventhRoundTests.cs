using Trazo.Training.Calibration;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The tenth research round (F12.17, 2026-12-26): the shadow consumer of the candidate layer, the catalogue-wide table, the comparison of the synergist rules, the programmatic need kept apart from the intrinsic
/// potential, the three policies for the 11 relations without a magnitude, the criteria for a reference, the matrix of the weekly targets and the 134 scenarios in eleven variants.
/// </summary>
public sealed class EleventhRoundTests
{
    private static readonly string Root = EngineConfigTestSupport.RepositoryRoot();
    private static string Proposal(string name) => Path.Combine(Root, "docs", "decimal-contributions", "proposal", name);
    private static ShadowFixture.Fixture Fx => ShadowFixture.Get();

    [Fact]
    public void TheReportsAreDeterministicAndMatchTheCommittedFiles()
    {
        var f = Fx;
        var tsv = ShadowFixture.CatalogTsv(f); var report = ShadowFixture.Report(f); var eval = ProposalEvaluationV11.Report();
        Assert.Equal(f.Report.Fingerprint, ShadowEvaluator.Evaluate(f.Input).Fingerprint);
        var other = Environment.GetEnvironmentVariable("TRAZO_F1217_OUT");
        if (!string.IsNullOrEmpty(other)) { Directory.CreateDirectory(other); File.WriteAllText(Path.Combine(other, "SHADOW-CATALOG.tsv"), tsv); File.WriteAllText(Path.Combine(other, "SHADOW-REPORT.txt"), report); File.WriteAllText(Path.Combine(other, "EVALUATION-V11.txt"), eval); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_F1217_WRITE") == "1") { File.WriteAllText(Proposal("SHADOW-CATALOG.tsv"), tsv); File.WriteAllText(Proposal("SHADOW-REPORT.txt"), report); File.WriteAllText(Proposal("EVALUATION-V11.txt"), eval); return; }
        Assert.Equal(tsv, File.ReadAllText(Proposal("SHADOW-CATALOG.tsv")).ReplaceLineEndings("\n"));
        Assert.Equal(report, File.ReadAllText(Proposal("SHADOW-REPORT.txt")).ReplaceLineEndings("\n"));
        Assert.Equal(eval, File.ReadAllText(Proposal("EVALUATION-V11.txt")).ReplaceLineEndings("\n"));
    }

    // ---- validation of the input
    private static ShadowInput With(ShadowInput i, RelationEstimateSet? companion = null, string? hash = null, string? schema = null, IReadOnlyList<ShadowCatalogEntry>? catalog = null,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>>? numeric = null, IReadOnlyDictionary<(string Exercise, string Muscle), PotentialInput>? potential = null) =>
        i with { Companion = companion ?? i.Companion, NumericSetHash = hash ?? i.NumericSetHash, ExpectedSchema = schema ?? i.ExpectedSchema, Catalog = catalog ?? i.Catalog, NumericSet = numeric ?? i.NumericSet, PotentialInputs = potential ?? i.PotentialInputs };

    [Fact]
    public void TheRealInputIsValidAndEveryRefusalOfTheValidatorIsExercised()
    {
        var f = Fx; var input = f.Input;
        Assert.True(f.Report.Valid); Assert.DoesNotContain(f.Report.Findings, x => x.Severity != "info");
        Assert.Contains(ShadowEvaluator.Validate(With(input, hash: "other")), x => x.Code == "S01" && x.Severity == "error");
        Assert.Contains(ShadowEvaluator.Validate(With(input, companion: new RelationEstimateSet(input.Companion.Relations, input.Companion.References))), x => x.Code == "S01" && x.Severity == "warning");
        Assert.Contains(ShadowEvaluator.Validate(With(input, schema: "relation-estimates/2")), x => x.Code == "S02");
        var broken = input.Companion.Relations.ToList(); broken[0] = broken[0] with { Resolution = MagnitudeResolution.ReasonedEstimate, Magnitude = null };
        Assert.Contains(ShadowEvaluator.Validate(With(input, companion: new RelationEstimateSet(broken, input.Companion.References, input.NumericSetHash))), x => x.Code == "S03");
        var ghost = input.Companion.Relations.Append(input.Companion.Relations[0] with { ExerciseId = "no-such-exercise" }).ToList();
        Assert.Contains(ShadowEvaluator.Validate(With(input, companion: new RelationEstimateSet(ghost, input.Companion.References, input.NumericSetHash))), x => x.Code == "S04" && x.Severity == "error");
        var inactive = input.Catalog.Select(c => c.ExerciseId == input.Companion.Relations[0].ExerciseId ? c with { Active = false } : c).ToList();
        Assert.Contains(ShadowEvaluator.Validate(With(input, catalog: inactive)), x => x.Code == "S04" && x.Severity == "warning");
        var numeric = input.NumericSet.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, decimal>)p.Value.ToDictionary(q => q.Key, q => q.Value));
        var firstValued = input.Companion.Relations.First(r => r.Magnitude is { Value: > 0m });
        var changed = numeric.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, decimal>)p.Value.ToDictionary(q => q.Key, q => p.Key == firstValued.ExerciseId && q.Key == firstValued.Muscle ? 0.4m : q.Value));
        Assert.Contains(ShadowEvaluator.Validate(With(input, numeric: changed)), x => x.Code == "S05" && x.Severity == "error");
        var extra = numeric.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, decimal>)new Dictionary<string, decimal>(p.Value)); extra[input.Catalog.First(c => c.Active).ExerciseId] = new Dictionary<string, decimal> { ["Forearms"] = 0.5m, ["RotatorCuff"] = 0.5m, ["HipFlexors"] = 0.5m, ["Calves"] = 0.5m, ["Abdominals"] = 0.5m, ["Obliques"] = 0.5m, ["Glutes"] = 0.5m };
        Assert.Contains(ShadowEvaluator.Validate(With(input, numeric: extra)), x => x.Code == "S05" && x.Severity == "warning");
        var referenced = input.Companion.Relations.First(r => r.Magnitude is { Value: > 0m, ReferenceId: not null });
        var notEstablished = input.Companion.References.Select(r => r.Id == referenced.Magnitude!.ReferenceId ? r with { Status = ReferenceStatus.NotEstablished, ReferenceExercises = [] } : r).ToList();
        Assert.Contains(ShadowEvaluator.Validate(With(input, companion: new RelationEstimateSet(input.Companion.Relations, notEstablished, input.NumericSetHash))), x => x.Code is "S03" or "S07");
        var firstPotential = input.PotentialInputs.First();
        var badPotential = input.PotentialInputs.ToDictionary(p => p.Key, p => p.Key == firstPotential.Key ? p.Value with { Participation = MuscleParticipation.NotInvolved, TargetMuscle = true, ActiveTier = PotentialLevel.High } : p.Value);
        Assert.DoesNotContain(ShadowEvaluator.Validate(With(input, potential: badPotential)), x => x.Code == "S08");   // the rule itself keeps a not-involved muscle out, so a bad input is graded NotEvaluated, not refused
    }

    [Fact]
    public void TheEvaluatorIsPureItWritesNothingAndLeavesItsInputUntouched()
    {
        var f = Fx; var before = f.Input.Companion.Hash(); var numericBefore = string.Join("|", f.Input.NumericSet.OrderBy(p => p.Key, StringComparer.Ordinal).SelectMany(p => p.Value.OrderBy(q => q.Key, StringComparer.Ordinal).Select(q => p.Key + q.Key + q.Value)));
        var first = ShadowEvaluator.Evaluate(f.Input); var second = ShadowEvaluator.Evaluate(f.Input);
        Assert.Equal(first.Fingerprint, second.Fingerprint); Assert.Equal(before, f.Input.Companion.Hash());
        Assert.Equal(numericBefore, string.Join("|", f.Input.NumericSet.OrderBy(p => p.Key, StringComparer.Ordinal).SelectMany(p => p.Value.OrderBy(q => q.Key, StringComparer.Ordinal).Select(q => p.Key + q.Key + q.Value))));
        // the source of the candidate layer has no way to write, to reach a database or the network, or to read the environment
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root, "src", "Trazo.Training", "Calibration"), "*.cs"))
        {
            var text = File.ReadAllText(file);
            foreach (var forbidden in new[] { "System.IO", "File.", "HttpClient", "DbContext", "Environment.", "using Trazo.Application", "using Trazo.Infrastructure", "Process." })
                Assert.DoesNotContain(forbidden, text);
        }
    }

    // ---- the catalogue-wide table
    [Fact]
    public void EveryRelationOfEveryActiveExerciseIsInTheTableWithItsReasonAndNothingIsInvented()
    {
        var f = Fx; var rows = f.Report.Rows;
        var active = f.Catalog.Where(c => c.Active).Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(153, active.Count);
        Assert.Equal(f.Input.Companion.Relations.Count(r => active.Contains(r.ExerciseId)), rows.Count);
        Assert.Equal(rows.Count, rows.Select(r => (r.ExerciseId, r.Muscle)).Distinct().Count());
        Assert.All(rows, r => { Assert.NotEmpty(r.DataUsed); Assert.NotEmpty(r.Rule); Assert.NotEmpty(r.DifferenceReason); Assert.Contains(r.ExerciseId, active); });
        // unknown is not a zero; a relation without a number keeps that state and carries no invented number
        Assert.All(rows.Where(r => r.Knowledge == "ParticipationUnknown"), r => { Assert.Null(r.CandidateValue); Assert.Contains("participation unknown", r.Unknown); });
        Assert.All(rows.Where(r => r.Knowledge == "ParticipatesMagnitudeNotEstimated"), r => { Assert.Null(r.CandidateValue); Assert.Null(r.MagnitudePercent); Assert.Contains("magnitude not estimated", r.Unknown); });
        Assert.DoesNotContain(rows, r => r.CandidateValue == 0m);
        // the number of every valued relation is the legacy number, unchanged
        Assert.All(rows.Where(r => r.CandidateValue is not null), r => { Assert.Equal(r.LegacyValue, r.CandidateValue); Assert.Equal(0m, r.Difference); });
        Assert.Equal(262, rows.Count(r => r.CandidateValue is not null));
        // every evidence kind is a kind of the list and the absence of evidence is Insufficient, never a participation statement
        Assert.All(rows.Where(r => r.EvidenceKind == "Insufficient"), r => Assert.Contains(r.Participation, new[] { "Unknown", "Principal", "RelevantSynergist" }));
        Assert.Equal(215, rows.Count(r => r.EvidenceKind == "Insufficient"));
        Assert.Equal(6, rows.Select(r => r.EvidenceKind).Distinct().Count()); Assert.DoesNotContain(rows, r => r.EvidenceKind == "IndirectHypertrophy");
        // tsv: header plus one line per row, 26 columns each
        var lines = ShadowFixture.CatalogTsv(f).TrimEnd('\n').Split('\n');
        Assert.Equal(rows.Count + 1, lines.Length); Assert.All(lines, l => Assert.Equal(26, l.Split('\t').Length));
    }

    [Fact]
    public void TheElevenAndTheFourteenKeepTheirSemanticStateTheParticipationTheHistoricalNumberAndTheTrace()
    {
        var f = Fx; var rows = f.Report.Rows.ToDictionary(r => (r.ExerciseId, r.Muscle));
        var pending = f.Model.Outside.Where(x => x.Proposal == IntegratedModel.PendingNotEstimable).ToList();
        Assert.Equal(11, pending.Count);
        foreach (var x in pending) { var r = rows[(x.ExerciseId, x.Group)]; Assert.Equal(1.0m, r.LegacyValue); Assert.Null(r.CandidateValue); Assert.Equal(-1.0m, r.Difference); Assert.Contains("fallback", r.DifferenceReason); Assert.Contains(r.Resolution, new[] { "ParticipationOnlyMagnitudeNotEstimable", "NotEvaluated" }); }
        foreach (var id in new[] { "seated-calf-raise", "seated-dumbbell-calf-raise" })
        {
            var r = rows[(id, "Calves")];
            Assert.Equal((1.0m, 1.0m, "ProvisionalLowConfidence"), (r.LegacyValue, r.CandidateValue, r.Resolution));      // the owner decision stands, and it is not a claim of demonstrated equivalence
            Assert.Equal("-", r.ReferenceId); Assert.Contains("equivalence to a reference family cannot be stated", r.Undecided);
        }
        Assert.Equal(1.0m, rows[("sumo-deadlift", "Adductors")].CandidateValue);
        Assert.Equal(14, f.Model.Outside.Count);
    }

    // ---- potential
    [Fact]
    public void TheAlternativeForSynergistsDiffersOnlyWhereTheConditionsHoldAndNeverForATarget()
    {
        var f = Fx; var rows = f.Report.Rows;
        var diff = rows.Where(r => r.PotentialP2 != r.PotentialAlternative).ToList();
        Assert.Equal(["bench-press/Triceps", "lat-pulldown/Biceps", "single-arm-db-row/Biceps"], diff.Select(r => r.ExerciseId + "/" + r.Muscle).OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.All(diff, r => { Assert.Equal(("Medium", "High", "NotGraded"), (r.PotentialP2, r.PotentialAlternative, r.PotentialActive)); Assert.Equal("DirectHypertrophy", r.EvidenceKind); Assert.Equal("ReasonedEstimate", r.Resolution); Assert.Contains(r.Foundation, new[] { "Solid", "Reasonable" }); });
        Assert.Equal(14, rows.Count(r => r.PotentialP2 == "Medium" && r.PotentialActive == "NotGraded"));
        Assert.Equal(47, rows.Count(r => r.PotentialP2 == "High")); Assert.Equal(50, rows.Count(r => r.PotentialAlternative == "High"));
        // the alternative is the rule of P2 whenever its conditions fail
        var i = f.Model.Inputs[("bench-press", "Triceps")];
        Assert.Equal(PotentialLevel.High, HypertrophicPotentialAlternative.Decide(i, "Reasonable", MagnitudeResolution.ReasonedEstimate).Level);
        Assert.Equal(PotentialLevel.Medium, HypertrophicPotentialAlternative.Decide(i, "Weak", MagnitudeResolution.ReasonedEstimate).Level);
        Assert.Equal(PotentialLevel.Medium, HypertrophicPotentialAlternative.Decide(i, "Reasonable", MagnitudeResolution.ProvisionalLowConfidence).Level);
        Assert.Equal(PotentialLevel.NotEvaluated, HypertrophicPotentialAlternative.Decide(i with { Evidence = GrowthEvidence.Indirect }, "Solid", MagnitudeResolution.ReasonedEstimate).Level);
        Assert.Equal(PotentialLevel.NotEvaluated, HypertrophicPotentialAlternative.Decide(i with { Participation = MuscleParticipation.Marginal }, "Solid", MagnitudeResolution.ReasonedEstimate).Level);
        // a rule never turns NotEvaluated into Low and the isolation exercises of the round are graded
        Assert.DoesNotContain(rows, r => r.PotentialActive == "NotEvaluated" && r.PotentialP2 == "Low");
        string P2(string ex, string g) => rows.Single(r => r.ExerciseId == ex && r.Muscle == g).PotentialP2;
        Assert.Equal("High", P2("lateral-raise", "Deltoids")); Assert.Equal("High", P2("cable-curl", "Biceps")); Assert.Equal("High", P2("db-fly", "Chest"));
        Assert.Equal("Medium", P2("ohp", "Deltoids"));
    }

    // ---- intrinsic and programmatic
    [Fact]
    public void ThePotentialAndTheProgrammaticNeedAreTwoDimensionsAndNothingCombinesThem()
    {
        Assert.DoesNotContain(typeof(ExerciseAssessment).GetProperties(), p => p.Name.Contains("Score", StringComparison.OrdinalIgnoreCase) || p.PropertyType == typeof(decimal) || p.PropertyType == typeof(double));
        var d = new PotentialDecision(PotentialLevel.High, true, "r", false, false);
        ExerciseAssessment A(decimal without, decimal target, bool available = true, int others = 0) => ProgrammaticPriority.Assess("e", d, "Low", MagnitudeResolution.ReasonedEstimate, new ProgrammaticContext("Chest", target, without, others, available));
        Assert.Equal(ProgrammaticNeed.Low, A(14m, 13m).Need);            // High potential, target met without it
        Assert.Equal(ProgrammaticNeed.Medium, A(8m, 13m).Need);
        Assert.Equal(ProgrammaticNeed.High, A(2m, 13m).Need);
        Assert.Equal(ProgrammaticNeed.NotApplicable, A(2m, 0m).Need);
        Assert.Equal(ProgrammaticNeed.NotApplicable, A(2m, 13m, available: false).Need);
        Assert.Equal(PotentialLevel.High, A(14m, 13m).Intrinsic);        // the potential is not moved by the need
        Assert.Equal(A(2m, 13m).Need, A(2m, 13m, others: 5).Need); Assert.Equal(5, A(2m, 13m, others: 5).Redundancy);   // redundancy is reported apart
        var text = ProposalEvaluationV11.Report();
        Assert.Matches(@"High intrinsic with Low need [1-9]\d*; Medium intrinsic with High need [1-9]\d*", text);
    }

    // ---- the three policies
    [Fact]
    public void TheThreePoliciesForANotEstimableRelationDoWhatTheyDeclare()
    {
        var rel = new RelationEstimate("e", "Abdominals", null, MuscleParticipation.RelevantSynergist, null, MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable, "g", []);
        var a = VolumeAccounting.Of(rel, 1.0m, NonEstimablePolicy.HistoricalProjectionOnly, forGenerator: true);
        var aNew = VolumeAccounting.Of(rel, 1.0m, NonEstimablePolicy.HistoricalProjectionOnly, forGenerator: false);
        var b = VolumeAccounting.Of(rel, 1.0m, NonEstimablePolicy.ExcludeFromVolume, forGenerator: true);
        var c = VolumeAccounting.Of(rel, 1.0m, NonEstimablePolicy.ExplicitFallback, forGenerator: false);
        Assert.Equal((1.0m, VolumeBucket.Fallback, true), (a.Value, a.Bucket, a.Counts));
        Assert.Equal((0m, VolumeBucket.Unquantified, false), (aNew.Value, aNew.Bucket, aNew.Counts));
        Assert.Equal((0m, VolumeBucket.Unquantified, false), (b.Value, b.Bucket, b.Counts));
        Assert.Equal((1.0m, VolumeBucket.Fallback, true), (c.Value, c.Bucket, c.Counts));
        // without a historical number nothing is invented under any policy
        foreach (var p in Enum.GetValues<NonEstimablePolicy>()) Assert.False(VolumeAccounting.Of(rel, null, p, true).Counts);
        // a reasoned relation is equivalent, a provisional one inherited, an unknown one nothing
        var reasoned = rel with { Participation = MuscleParticipation.Principal, Resolution = MagnitudeResolution.ReasonedEstimate, Magnitude = new(0.8m, 0.6m, 1.0m, IntervalKind.Judgement, "R", EstimateProvenance.InheritedAndChecked, "m") };
        Assert.Equal(VolumeBucket.Equivalent, VolumeAccounting.Of(reasoned, 0.8m, NonEstimablePolicy.ExcludeFromVolume, true).Bucket);
        Assert.Equal(VolumeBucket.Inherited, VolumeAccounting.Of(reasoned with { Resolution = MagnitudeResolution.ProvisionalLowConfidence }, 0.8m, NonEstimablePolicy.ExcludeFromVolume, true).Bucket);
        Assert.Equal(VolumeBucket.None, VolumeAccounting.Of(new RelationEstimate("e", "Chest", null, MuscleParticipation.Unknown, null, MagnitudeResolution.NotEvaluated, null, []), null, NonEstimablePolicy.ExplicitFallback, true).Bucket);
        Assert.Equal(VolumeBucket.None, VolumeAccounting.Of(null, null, NonEstimablePolicy.ExplicitFallback, true).Bucket);
    }

    // ---- the references
    [Fact]
    public void TheCriteriaForAReferenceAreVerifiableAndNoneOfTheFifteenIsEstablishedByConvenience()
    {
        CriterionAssessment M(ReferenceCriterion c, CriterionState s = CriterionState.Met) => new(c, s, "b");
        var all = Enum.GetValues<ReferenceCriterion>().Select(c => M(c)).ToList();
        Assert.Equal(ReferenceStatus.Established, ReferenceCriteria.StatusOf(all));
        Assert.Equal(ReferenceStatus.Established, ReferenceCriteria.StatusOf(all.Select(a => a.Criterion is ReferenceCriterion.Homogeneity or ReferenceCriterion.Reproducibility ? a with { State = CriterionState.Partial } : a).ToList()));   // heterogeneity may be stated
        Assert.Equal(ReferenceStatus.Provisional, ReferenceCriteria.StatusOf(all.Select(a => a.Criterion == ReferenceCriterion.UncertaintyEstimation ? a with { State = CriterionState.NotMet } : a).ToList()));
        Assert.Equal(ReferenceStatus.Provisional, ReferenceCriteria.StatusOf(all.Select(a => a.Criterion == ReferenceCriterion.Homogeneity ? a with { State = CriterionState.NotMet } : a).ToList()));
        Assert.Equal(ReferenceStatus.NotEstablished, ReferenceCriteria.StatusOf(all.Select(a => a.Criterion == ReferenceCriterion.ReferenceExercises ? a with { State = CriterionState.NotMet } : a).ToList()));
        Assert.Equal(ReferenceStatus.NotEstablished, ReferenceCriteria.StatusOf([]));
        Assert.Equal([ReferenceCriterion.UncertaintyEstimation], ReferenceCriteria.Missing(all.Select(a => a.Criterion == ReferenceCriterion.UncertaintyEstimation ? a with { State = CriterionState.NotMet } : a).ToList(), ReferenceStatus.Established));
        // the audit of the real families: the status the criteria support is the status declared, and none is established
        var audit = ShadowFixture.ReferenceAudit(Fx);
        Assert.Equal(15, audit.Count);
        Assert.All(audit, a => Assert.Equal(a.Ref.Status, a.Supported));
        Assert.DoesNotContain(audit, a => a.Supported == ReferenceStatus.Established);
        Assert.Equal(8, audit.Count(a => a.Supported == ReferenceStatus.Provisional)); Assert.Equal(7, audit.Count(a => a.Supported == ReferenceStatus.NotEstablished));
        Assert.All(audit, a => Assert.False(string.IsNullOrWhiteSpace(a.Missing)));
        Assert.All(audit, a => Assert.Contains(a.Ref.Status == ReferenceStatus.NotEstablished ? "ReferenceExercises" : "UncertaintyEstimation", a.Missing.Split(", ")));
    }

    // ---- the evaluation
    [Fact]
    public void TheEvaluationKeepsTheHistoricalSetAndEveryVariantThatReadsItReproducesItsPlans()
    {
        var text = ProposalEvaluationV11.Report(); var lines = text.Split('\n');
        Assert.Contains("round trip hash equals A: True", text);
        int[] Plans(string name) => lines.First(l => l.StartsWith(name + " ", StringComparison.Ordinal)).Substring(26).Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(int.Parse).ToArray();
        foreach (var v in new[] { "A legacy", "B round trip", "C new model, no change", "D P2 in shadow", "E synergist alternative", "F priority separated", "G policy A", "I policy C", "J2 C + alt + separated" }) Assert.Equal([0, 0, 0, 0, 0, 0], Plans(v));
        foreach (var v in new[] { "H policy B", "J1 B + alt + separated" }) Assert.Equal([94, 89, 56, 95, 0, 0], Plans(v));
        Assert.Contains("numeric sets: A 1f18485ab8a3b807, round trip 1f18485ab8a3b807", text);
    }

    [Fact]
    public void NothingOfTheProductReadsTheCandidateLayerAndDeploymentStaysManual()
    {
        var calibration = Path.Combine(Root, "src", "Trazo.Training", "Calibration");
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.StartsWith(calibration, StringComparison.OrdinalIgnoreCase)))
            Assert.DoesNotContain("Trazo.Training.Calibration", File.ReadAllText(file));
        foreach (var project in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)) Assert.DoesNotContain("Calibration", File.ReadAllText(project));
        var deploy = File.ReadAllText(Path.Combine(Root, ".github", "workflows", "deploy.yml"));
        Assert.Contains("workflow_dispatch:", deploy); Assert.DoesNotContain("push:", deploy); Assert.DoesNotContain("pull_request", deploy); Assert.DoesNotContain("workflow_run", deploy);
    }

    [Fact]
    public void TheDocumentsExistQuoteTheGeneratedNumbersAndMentionNoTool()
    {
        string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, "docs", "decimal-contributions", .. parts])).ReplaceLineEndings("\n");
        var shadow = Read("SHADOW-EVALUATOR.md"); var research = Read("research", "RESEARCH-V11.md");
        Assert.Contains("D-105", research); Assert.Contains("D-112", research);
        Assert.Contains(Fx.Report.Fingerprint[..16], shadow); Assert.Contains(Fx.NumericHash[..16], shadow);
        foreach (var text in new[] { shadow, research, Read("proposal", "SHADOW-REPORT.txt"), Read("proposal", "EVALUATION-V11.txt") })
            foreach (var word in new[] { "Claude", "Anthropic", "ChatGPT", "assistant", "language model" }) Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase);
    }
}
