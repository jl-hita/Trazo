using Xunit;

namespace Trazo.UnitTests.EngineConfig.EvidenceRegistry;

public sealed class ProposalTests
{
    private static readonly EvidenceRegistryData Reg = EvidenceRegistryData.Load();
    private static readonly ProposalSet Set = ProposalSet.Derive(Reg);
    private static bool Write => Environment.GetEnvironmentVariable("TRAZO_F123_WRITE") == "1";

    private static void Check(string name, string text)
    {
        var path = Path.Combine(ProposalSet.Folder(), name);
        if (Write) { File.WriteAllText(path, text); return; }
        Assert.True(File.Exists(path), $"{name} is missing: run once with TRAZO_F123_WRITE=1");
        Assert.Equal(text, File.ReadAllText(path).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void TheCommittedProposalsAreExactlyWhatTheRuleProducesFromTheRegistryAndTheInputs()
    {
        Check("proposals-v1.json", Set.ToJson());
        Check("PROPOSALS.md", ProposalReport.Markdown(Reg, Set));
        Check("source-grading.json", SourceGrading.ToJson(Reg));
        Check("SOURCE-GRADING.md", SourceGrading.Markdown(Reg));
        Assert.Equal(Set.ToJson(), ProposalSet.Derive(EvidenceRegistryData.Load()).ToJson());   // deterministic: a second derivation gives the same bytes
    }

    [Fact]
    public void EveryProposalIsValidAgainstTheCatalogAndNothingIsBornApproved() => Assert.Empty(Set.Validate(ProposalReport.CatalogValues()));

    [Fact]
    public void OnlyASolidOrReasonableFoundationCanModifyAValueAndWeakOrInsufficientNeverDo()
    {
        Assert.All(Set.Proposals.Where(p => p.Foundation is "Weak" or "Insufficient"), p => { Assert.NotEqual("ProposeChange", p.Decision); Assert.Equal(p.LegacyValue, p.ProposedValue); });
        Assert.All(Set.Proposals.Where(p => p.Decision == "ProposeChange"), p => Assert.Contains(p.Foundation, ProposalRules.EligibleFoundations));
        Assert.Contains(Set.Proposals, p => p.Foundation == "Weak" && p.ReferenceValue != p.LegacyValue && p.Reasons.Contains("REFERENCE_VALUE_NOT_APPLIED"));   // the threshold really blocks something
    }

    [Fact]
    public void UnknownIsNotZeroAndAbsentEvidenceNeverProducesAValue()
    {
        Assert.All(Set.Proposals.Where(p => p.Class == "Unknown"), p => { Assert.Equal(p.LegacyValue, p.ProposedValue); Assert.NotEqual("ProposeChange", p.Decision); });
        Assert.All(Set.Proposals.Where(p => Reg.Inferences.First(i => i.Id == p.InferenceId).EvidenceState == "AbsentNotLocated"), p => Assert.Equal(p.LegacyValue, p.ProposedValue));
        Assert.DoesNotContain(Set.Proposals, p => p.Class == "Unknown" && p.ProposedValue == 0m && p.LegacyValue != 0m);
    }

    [Fact]
    public void AnEligibleFoundationIsAMinimumNotAGuaranteeAndTheLegacyValueIsRetainedInsideTheRange()
    {
        var eligible = Set.Proposals.Where(p => ProposalRules.EligibleFoundations.Contains(p.Foundation) && p.Decision is "Retain" or "ProposeChange").ToList();
        Assert.True(eligible.Count(p => p.Decision == "Retain") > eligible.Count(p => p.Decision == "ProposeChange"));
        Assert.All(Set.Proposals.Where(p => p.Reasons.Contains("LEGACY_INSIDE_RANGE")), p => Assert.Equal(p.LegacyValue, p.ProposedValue));
        Assert.All(Set.Proposals.Where(p => p.Decision == "ProposeChange"), p => { Assert.True(p.LegacyValue < p.PlausibleRange![0] || p.LegacyValue > p.PlausibleRange[1]); Assert.InRange(p.ProposedValue!.Value, p.PlausibleRange[0], p.PlausibleRange[1]); });
    }

    [Fact]
    public void AClassIsNotAFixedValueButAValueMustStayInsideTheBandOfItsClassAndOnTheTenthScale()
    {
        Assert.All(Set.Proposals.Where(p => p.ProposedValue is not null && p.Class != "Unknown"), p =>
        {
            Assert.Equal(Math.Round(p.ProposedValue!.Value, 1), p.ProposedValue);
            Assert.InRange(p.ProposedValue.Value, 0m, 1m);
        });
        Assert.All(Set.Proposals.Where(p => p.Decision == "ProposeChange"), p => { var b = ProposalRules.Band(p.Class)!.Value; Assert.InRange(p.ProposedValue!.Value, b.Lo, b.Hi); });
        Assert.Null(ProposalRules.Band("Unknown"));
        Assert.NotEqual(ProposalRules.Band("Principal")!.Value.Lo, ProposalRules.Band("Principal")!.Value.Hi);   // Principal is a band, not "1.0"
        Assert.NotEqual(ProposalRules.Band("Marginal")!.Value, (0m, 0m));                                          // Marginal is not zero
    }

    [Fact]
    public void ProposalsDoNotAlterTheLegacySetAndCarryNoDecisionOfTheirOwn()
    {
        var catalog = ProposalReport.CatalogValues();
        foreach (var p in Set.Proposals.Where(p => p.LegacyValue is not null && p.Decision != "NotEvaluable")) Assert.Equal(p.LegacyValue, catalog[p.ExerciseId][p.Group]);
        Assert.Empty(Set.Approvals);                                                       // nothing is approved in version 1
        var approved = Set.ApprovedValues();
        Assert.All(approved, kv => Assert.Equal(kv.Value, catalog[kv.Key.Item1][kv.Key.Item2]));   // with no approval the approved set IS the legacy set
    }

    [Fact]
    public void ReviewIsSeparateFromProposalAnApprovalMustMatchTheProposalHashAndOnlyAChangeCanBeApproved()
    {
        // From registry version 6 the rule proposes no change at all; the approval mechanics are exercised on the registry of version 5, the last one whose rule proposed a change (a fixture only: nothing of it is a proposal).
        var set = Set.Proposals.Any(p => p.Decision == "ProposeChange") ? Set : ProposalSet.Derive(EvidenceRegistryData.LoadVersion(5));
        var change = set.Proposals.First(p => p.Decision == "ProposeChange");
        var retain = set.Proposals.First(p => p.Decision == "Retain");
        ProposalSet With(params ReviewApproval[] a) => new() { RegistryInferencesHash = set.RegistryInferencesHash, Inputs = set.Inputs, Proposals = set.Proposals, Approvals = a.ToList() };
        var good = With(new ReviewApproval(change.Id, change.Hash, "Reviewer", "2026-12-24", "Approved", null));
        Assert.Empty(good.Validate(ProposalReport.CatalogValues()));
        Assert.Equal(change.ProposedValue, good.ApprovedValues()[(change.ExerciseId, change.Group)]);
        Assert.Equal(change.LegacyValue, set.ApprovedValues()[(change.ExerciseId, change.Group)]);                // the proposal alone changed nothing
        Assert.Contains(With(new ReviewApproval(change.Id, "stale", "R", "2026-12-24", "Approved", null)).Validate(ProposalReport.CatalogValues()), x => x.Contains("another version"));
        Assert.Contains(With(new ReviewApproval(retain.Id, retain.Hash, "R", "2026-12-24", "Approved", null)).Validate(ProposalReport.CatalogValues()), x => x.Contains("only a proposed change"));
        Assert.Contains(With(new ReviewApproval(change.Id, change.Hash, "", "2026-12-24", "Approved", null)).Validate(ProposalReport.CatalogValues()), x => x.Contains("reviewer and date"));
        var stale = With(new ReviewApproval(change.Id, "stale", "R", "2026-12-24", "Approved", null));
        Assert.Equal(change.LegacyValue, stale.ApprovedValues()[(change.ExerciseId, change.Group)]);                // a stale approval changes nothing
    }

    [Fact]
    public void EveryProposalTracesToItsInferenceItsEvidenceAndItsSources()
    {
        var infs = Reg.Inferences.ToDictionary(i => i.Id); var ev = Reg.Evidence.ToDictionary(e => e.Id); var src = Reg.Sources.ToDictionary(s => s.Id);
        foreach (var p in Set.Proposals.Where(p => p.Decision == "ProposeChange"))
        {
            var inf = infs[p.InferenceId];
            Assert.NotEmpty(inf.EvidenceIds);
            Assert.All(inf.EvidenceIds, id => Assert.Contains(ev[id].SourceId, src.Keys));
        }
        Assert.Equal(Reg.Manifest.Files["inferences.json"], Set.RegistryInferencesHash);
    }

    [Fact]
    public void ChangingTheThresholdIsVisibleAndTheDefaultMatchesTheOwnersDecision()
    {
        Assert.Equal(["Solid", "Reasonable"], ProposalRules.EligibleFoundations);
        var weak = ProposalSet.Derive(Reg, ["Solid", "Reasonable", "Weak"]);
        Assert.True(weak.Proposals.Count(p => p.Decision == "ProposeChange") >= Set.Proposals.Count(p => p.Decision == "ProposeChange"));
    }

    // ---- source grading
    [Fact]
    public void SourceGradingKeepsQualityApartFromAccessAndNeverInventsTheMissingDetails()
    {
        var grades = Reg.Sources.Select(SourceGrading.Grade).ToList();
        var bySource = Reg.Sources.ToDictionary(s => s.Id);
        Assert.All(grades, g => { Assert.Contains("Duration", g.NotRecorded); Assert.Contains("SampleSize", g.NotRecorded); });
        // An abstract is graded, with limited confidence; the same design and measurement give the same tier whatever was read.
        Assert.Contains(grades, g => bySource[g.SourceId].TextAccess == "AbstractOnly" && g.QualityTier is "High" or "Moderate" && g.GradingConfidence == "Limited");
        Assert.All(grades.Where(g => bySource[g.SourceId].TextAccess == "AbstractOnly"), g => Assert.Equal("MethodsBeyondTheAbstractNotAssessed", g.DocumentLimit));
        Assert.All(grades.Where(g => g.GradingConfidence == "Full"), g => Assert.Equal("FullText", bySource[g.SourceId].TextAccess));
        Assert.All(grades.Where(g => g.GradingConfidence == "None"), g => Assert.NotNull(g.PendingReason));
        var a = Reg.Sources.First(s => s.TextAccess == "AbstractOnly"); var asFull = SourceGrading.Grade(a with { TextAccess = "FullText" });
        Assert.Equal(SourceGrading.Grade(a).QualityTier, asFull.QualityTier);
    }

    [Fact]
    public void ActivationOrPublishingIsNotReachableFromTheResearchCode()
    {
        foreach (var f in Directory.EnumerateFiles(Path.GetDirectoryName(typeof(ProposalTests).Assembly.Location)!, "*.nothing")) _ = f;   // placeholder to keep the intent explicit
        var source = File.ReadAllText(Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "tests", "Trazo.UnitTests", "EngineConfig", "EvidenceRegistry", "ProposalRules.cs"));
        foreach (var banned in new[] { "EngineConfigPublisher", "EngineConfigOperations", "Activate(", "Publish(", "DbContext", "SaveChanges" }) Assert.DoesNotContain(banned, source);
    }
}
