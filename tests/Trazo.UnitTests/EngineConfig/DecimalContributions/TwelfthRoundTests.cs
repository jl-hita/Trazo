using System.Globalization;
using Trazo.Training.Calibration;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The eleventh research round (F12.18): the integrated manifest of schema 2 and its reader, the read-only comparison over the snapshot of the real configuration, the candidate potential, the reference protocol,
/// the conditions of the transition and the extended evaluation. The generated reports are compared with the committed files, or written with TRAZO_F1218_WRITE=1, or written to TRAZO_F1218_OUT for the two-process comparison.
/// </summary>
public sealed class TwelfthRoundTests
{
    private static readonly string Root = EngineConfigTestSupport.RepositoryRoot();
    private static string Proposal(string name) => Path.Combine(Root, "docs", "decimal-contributions", "proposal", name);
    private static ManifestFixture.World W => ManifestFixture.Get();

    [Fact]
    public void TheReportsAreDeterministicAndMatchTheCommittedFiles()
    {
        var w = W;
        var files = new Dictionary<string, string>
        {
            ["SHADOW-REAL-REPORT.txt"] = ShadowRealReport.Report(w), ["COMPARISON-V12.tsv"] = ShadowRealReport.Tsv(w).ReplaceLineEndings("\n"), ["EVALUATION-V12.txt"] = ProposalEvaluationV12.Report()
        };
        var other = Environment.GetEnvironmentVariable("TRAZO_F1218_OUT");
        if (!string.IsNullOrEmpty(other)) { Directory.CreateDirectory(other); foreach (var (name, text) in files) File.WriteAllText(Path.Combine(other, name), text); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_F1218_WRITE") == "1") { foreach (var (name, text) in files) File.WriteAllText(Proposal(name), text); return; }
        foreach (var (name, text) in files) Assert.Equal(text, File.ReadAllText(Proposal(name)).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void TheReportsDoNotDependOnTheCurrentCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("es-ES");
            Assert.Equal(File.ReadAllText(Proposal("SHADOW-REAL-REPORT.txt")).ReplaceLineEndings("\n"), ShadowRealReport.Report(W));
            Assert.Equal(File.ReadAllText(Proposal("COMPARISON-V12.tsv")).ReplaceLineEndings("\n"), ShadowRealReport.Tsv(W).ReplaceLineEndings("\n"));
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    // ---- helpers that rebuild a configuration with something changed, bound consistently so that only the change is under test
    private sealed record Built(IntegratedManifest Manifest, SnapshotComponentSource Source);

    private static Built Rebuild(Action<Dictionary<string, Dictionary<string, decimal>>>? alterNumeric = null, Func<List<RelationEstimate>, List<RelationEstimate>>? alterRelations = null,
        Func<RelationEstimateSet, RelationEstimateSet>? alterSet = null)
    {
        var w = W;
        var values = w.Numeric.Values.ToDictionary(p => p.Key, p => new Dictionary<string, decimal>(p.Value), StringComparer.Ordinal);
        alterNumeric?.Invoke(values);
        var numericHash = alterNumeric is null ? w.NumericHash : "changed-" + w.NumericHash;
        var numeric = new NumericSetComponent(1, numericHash, values.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, decimal>)p.Value, StringComparer.Ordinal));
        var relations = alterRelations is null ? w.Shadow.Model.Relations.ToList() : alterRelations(w.Shadow.Model.Relations.ToList());
        var set = new RelationEstimateSet(relations, w.Shadow.Model.References, numericHash);
        if (alterSet is not null) set = alterSet(set);
        var stored = new StoredCompanion("calibration-companion", 1, set.Hash(), set.ToCanonicalText());
        var manifest = w.Candidate with { ContributionSet = new(1, numericHash), Companion = new("calibration-companion", 1, RelationEstimateSet.SchemaId, stored.StoredHash) };
        return new(manifest, new([numeric], new Dictionary<int, string> { [0] = w.PriorityModelHash }, new Dictionary<int, string> { [0] = w.SelectionRuleHash }, [stored], w.Catalog));
    }

    private static IntegratedConfigReading Read(Built b) => IntegratedConfigReader.Read(b.Manifest, b.Source);
    private static IEnumerable<string> Errors(IntegratedConfigReading r) => r.Findings.Where(f => f.Severity == "error").Select(f => f.Code).Distinct();

    // ---- the manifest and its reader
    [Fact]
    public void TheRealSnapshotReadsAsLegacyAndAsIntegratedAndTheTwoNameTheSameNumbers()
    {
        var w = W;
        Assert.True(w.Capture.Accepted); Assert.Equal(155, w.Capture.Rows); Assert.Equal(153, w.Capture.ActiveRows);
        var legacy = IntegratedConfigReader.Read(w.Legacy, w.Source()); var candidate = IntegratedConfigReader.Read(w.Candidate, w.Source());
        Assert.Equal(ReadingMode.LegacyNumericOnly, legacy.Mode); Assert.Null(legacy.Companion); Assert.Equal(ReadingMode.Integrated, candidate.Mode);
        Assert.Empty(Errors(legacy)); Assert.Empty(Errors(candidate));
        Assert.Equal(legacy.Numeric!.Hash, candidate.Numeric!.Hash); Assert.Equal(w.Legacy.PriorityModel, w.Candidate.PriorityModel); Assert.Equal(w.Legacy.SelectionRule, w.Candidate.SelectionRule);
        Assert.NotEqual(w.Legacy.Hash(), w.Candidate.Hash());
        // the real set keeps its explicit zeros, and the study set (positive values only) is exactly its positive part
        Assert.Equal(191, w.Numeric.Values.Sum(p => p.Value.Count(q => q.Value == 0m)));
        Assert.All(w.Shadow.Input.NumericSet, e => Assert.All(e.Value, m => Assert.Equal(m.Value, w.Numeric.Values[e.Key][m.Key])));
        Assert.Equal(2, candidate.Findings.Count(f => f.Severity == "warning" && f.Code == "M14"));
        Assert.Contains(candidate.Findings, f => f.Code == "M14" && f.Severity == "info" && f.Message.StartsWith("9 relations", StringComparison.Ordinal));
        // the reading is the same every time and the identity of the manifest is a function of its text
        Assert.Equal(candidate.Companion!.Hash(), IntegratedConfigReader.Read(w.Candidate, w.Source()).Companion!.Hash());
        Assert.NotEqual(w.Candidate.Hash(), (w.Candidate with { Companion = w.Candidate.Companion! with { Version = 2 } }).Hash());
    }

    [Fact]
    public void ARefusedReadingExposesNothingAndNeverFallsBackToAnotherConfiguration()
    {
        var w = W;
        var missingSet = IntegratedConfigReader.Read(w.Candidate with { ContributionSet = new(9, "x") }, w.Source());
        Assert.Contains("M02", Errors(missingSet)); Assert.Equal(ReadingMode.Failed, missingSet.Mode); Assert.Null(missingSet.Numeric); Assert.Null(missingSet.Companion);
        Assert.Contains("M03", Errors(IntegratedConfigReader.Read(w.Candidate with { ContributionSet = new(1, "wrong") }, w.Source())));
        Assert.Contains("M04", Errors(IntegratedConfigReader.Read(w.Candidate with { PriorityModel = new(7, "x") }, w.Source())));
        Assert.Contains("M04", Errors(IntegratedConfigReader.Read(w.Candidate with { PriorityModel = new(0, "wrong") }, w.Source())));
        Assert.Contains("M05", Errors(IntegratedConfigReader.Read(w.Candidate with { SelectionRule = new(7, "x") }, w.Source())));
        Assert.Contains("M05", Errors(IntegratedConfigReader.Read(w.Candidate with { SelectionRule = new(0, "wrong") }, w.Source())));
        Assert.Contains("M01", Errors(IntegratedConfigReader.Read(w.Candidate with { SchemaVersion = 3 }, w.Source())));
        Assert.Contains("M01", Errors(IntegratedConfigReader.Read(w.Candidate with { SchemaVersion = 1 }, w.Source())));     // schema 1 cannot name a companion
        Assert.Throws<InvalidOperationException>(() => IntegratedConfigReader.Read(w.Candidate with { SchemaVersion = 3 }, w.Source()).RequireValid());
        // a source that cannot be read is a failure of the reading, not a reason to read something else
        var broken = IntegratedConfigReader.Read(w.Candidate, new ThrowingSource());
        Assert.Contains("M16", Errors(broken)); Assert.Null(broken.Numeric); Assert.False(broken.Valid);
    }

    private sealed class ThrowingSource : ICalibrationComponentSource
    {
        public NumericSetComponent? ContributionSet(int id) => throw new IOException("the snapshot is unavailable");
        public string? PriorityModelHash(int id) => null;
        public string? SelectionRuleHash(int id) => null;
        public StoredCompanion? Companion(string id, int version) => null;
        public CatalogComponent Catalog() => new("none", []);
    }

    [Fact]
    public void TheCompanionIsCheckedAsTheManifestNamesItAndNothingIsTrustedFromThePointer()
    {
        var w = W; var good = w.Candidate.Companion!;
        var models = new Dictionary<int, string> { [0] = w.PriorityModelHash }; var rules = new Dictionary<int, string> { [0] = w.SelectionRuleHash };
        Assert.Contains("M06", Errors(IntegratedConfigReader.Read(w.Candidate with { Companion = good with { Hash = "" } }, w.Source())));
        Assert.Contains("M06", Errors(IntegratedConfigReader.Read(w.Candidate with { Companion = good with { Version = 0 } }, w.Source())));
        Assert.Contains("M07", Errors(IntegratedConfigReader.Read(w.Candidate with { Companion = good with { Version = 2 } }, w.Source())));
        Assert.Contains("M08", Errors(IntegratedConfigReader.Read(w.Candidate with { Companion = good with { Hash = new string('0', 64) } }, w.Source())));
        // altered after sealing: the text no longer hashes to the hash it was stored with
        var tampered = new StoredCompanion(w.Stored.Id, 1, w.Stored.StoredHash, w.Stored.CanonicalText.Replace("Principal", "RelevantSynergist", StringComparison.Ordinal));
        Assert.Contains("M09", Errors(IntegratedConfigReader.Read(w.Candidate, new SnapshotComponentSource([w.Numeric], models, rules, [tampered], w.Catalog))));
        Assert.Contains("M10", Errors(IntegratedConfigReader.Read(w.Candidate with { Companion = good with { Schema = "relation-estimates/2" } }, w.Source())));
        // sealed but not a companion
        var junk = "relation-estimates/1\nprojects|-\nrelation|only|three\n";
        var junkHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(junk))).ToLowerInvariant();
        Assert.Contains("M11", Errors(IntegratedConfigReader.Read(w.Candidate with { Companion = good with { Hash = junkHash } }, new SnapshotComponentSource([w.Numeric], models, rules, [new StoredCompanion(good.Id, 1, junkHash, junk)], w.Catalog))));
        Assert.Throws<FormatException>(() => RelationEstimateSet.Parse("not a companion"));
        // sealed and readable but invalid: a reasoned estimate without a magnitude
        Assert.Contains("M12", Errors(Read(Rebuild(alterRelations: r => { r[0] = r[0] with { Resolution = MagnitudeResolution.ReasonedEstimate, Magnitude = null }; return r; }))));
        // bound to another numeric set, or to none
        Assert.Contains("M13", Errors(Read(Rebuild(alterSet: s => new RelationEstimateSet(s.Relations, s.References, "someone-else")))));
        Assert.Contains("M13", Errors(Read(Rebuild(alterSet: s => new RelationEstimateSet(s.Relations, s.References)))));
    }

    [Fact]
    public void TheStoredCompanionReadsBackExactlyAsItWasSealed()
    {
        var w = W; var parsed = RelationEstimateSet.Parse(w.Stored.CanonicalText);
        Assert.Equal(w.Stored.StoredHash, parsed.Hash()); Assert.Equal(w.Stored.CanonicalText, parsed.ToCanonicalText());
        Assert.Equal(w.Shadow.Model.Relations.Count, parsed.Relations.Count); Assert.Equal(15, parsed.References.Count);
        Assert.Equal(w.NumericHash, parsed.ProjectedContributionSetHash);
        Assert.Empty(parsed.Validate());
        // the states survive the round trip: the unknown stays unknown, the participation without a number stays without one
        Assert.Equal(w.Shadow.Model.Relations.Count(r => r.Participation == MuscleParticipation.Unknown), parsed.Relations.Count(r => r.Participation == MuscleParticipation.Unknown));
        Assert.Equal(w.Shadow.Model.Relations.Count(r => r.Magnitude is null), parsed.Relations.Count(r => r.Magnitude is null));
        // a text with a separator, a backslash and a line break in free-text fields reads back the same
        var tricky = new RelationEstimateSet([new RelationEstimate("e", "Chest", null, MuscleParticipation.Principal,
            new StimulusMagnitude(1.0m, 0.8m, 1.0m, IntervalKind.Judgement, null, EstimateProvenance.Inherited, "a|b\\c\nd"), MagnitudeResolution.ProvisionalLowConfidence, "x|y", [], null)], []);
        Assert.Equal(tricky.ToCanonicalText(), RelationEstimateSet.Parse(tricky.ToCanonicalText()).ToCanonicalText());
    }

    [Fact]
    public void TheNumbersAndTheScientificStatesMustTellTheSameStory()
    {
        var relations = W.Shadow.Model.Relations;
        var valued = relations.First(r => r.Magnitude is { Value: > 0m } && r.Participation == MuscleParticipation.Principal && r.Portion is null);
        Assert.Contains("M14", Errors(Read(Rebuild(alterNumeric: v => v[valued.ExerciseId][valued.Muscle] = 0.4m))));                                   // a different number
        var notInvolved = relations.First(r => r.Participation == MuscleParticipation.NotInvolved && r.Portion is null);
        Assert.Contains("M14", Errors(Read(Rebuild(alterNumeric: v => v[notInvolved.ExerciseId][notInvolved.Muscle] = 0.5m))));                         // a number for a muscle reasoned as not involved
        var withoutNumber = relations.First(r => r.Resolution == MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable && r.Participation is MuscleParticipation.Principal or MuscleParticipation.RelevantSynergist);
        Assert.Contains("M14", Errors(Read(Rebuild(alterNumeric: v => v[withoutNumber.ExerciseId][withoutNumber.Muscle] = 0m))));                       // an explicit zero against a participation that is shown
        Assert.Contains("M14", Errors(Read(Rebuild(alterNumeric: v => v[valued.ExerciseId]["Forearms"] = 0.5m))));                                      // a number nobody declared for a covered exercise
        // an explicit zero for a muscle whose participation is unknown says nothing about it and is accepted; the real set has hundreds
        Assert.Empty(Errors(Read(Rebuild())));
        Assert.Contains(relations, r => r.Magnitude is null && r.Participation is not (MuscleParticipation.Principal or MuscleParticipation.RelevantSynergist) && W.Numeric.Values.TryGetValue(r.ExerciseId, out var m) && m.TryGetValue(r.Muscle, out var v) && v == 0m);
        // an absent numeric relation is never an error and never read as a zero
        var unknown = relations.First(r => r.Participation == MuscleParticipation.Unknown && r.Magnitude is null && r.Portion is null);
        var absent = Read(Rebuild(alterNumeric: v => v[unknown.ExerciseId].Remove(unknown.Muscle)));
        Assert.Empty(Errors(absent)); Assert.DoesNotContain(absent.Findings, f => f.Subject == $"{unknown.ExerciseId}/{unknown.Muscle}");
        // the catalogue
        Assert.Contains("M15", Errors(Read(Rebuild(alterRelations: r => { r.Add(r[0] with { ExerciseId = "no-such-exercise" }); return r; }))));
        Assert.Contains("M15", Errors(Read(Rebuild(alterNumeric: v => v["no-such-exercise"] = new Dictionary<string, decimal> { ["Chest"] = 1m }))));
    }

    [Fact]
    public void ReadingsAreIdenticalWhenTheyRunAtTheSameTimeAndTheSourceIsNotChanged()
    {
        var w = W; var source = w.Source(); var before = w.Numeric.Values.Sum(p => p.Value.Sum(q => q.Value));
        var results = new IntegratedConfigReading[32];
        Parallel.For(0, results.Length, i => results[i] = IntegratedConfigReader.Read(w.Candidate, source));
        Assert.All(results, r => { Assert.True(r.Valid); Assert.Equal(results[0].Companion!.Hash(), r.Companion!.Hash()); Assert.Equal(results[0].Findings.Count, r.Findings.Count); });
        Assert.Equal(before, w.Numeric.Values.Sum(p => p.Value.Sum(q => q.Value)));
    }

    // ---- the comparison
    [Fact]
    public void TheComparisonSeparatesNumbersFromMeaningAndRefusesAFailedCandidate()
    {
        var (a, b, c, traces) = ShadowRealReport.Compare(W);
        Assert.All(new[] { a, b, c }, r => Assert.False(r.Refused));
        Assert.Equal(467, c.Rows.Count);
        static int Numeric(ComparisonResult r) => r.Rows.Count(x => x.Kind is DifferenceKind.Numeric or DifferenceKind.NumericAndSemantic);
        Assert.Equal((0, 11, 0), (Numeric(a), Numeric(b), Numeric(c)));
        Assert.Equal(11, b.Rows.Count(x => x.Assessment == DifferenceAssessment.PotentiallyProblematic));
        Assert.Equal(0, c.Rows.Count(x => x.Assessment == DifferenceAssessment.PotentiallyProblematic));
        Assert.All(b.Rows.Where(x => x.Assessment == DifferenceAssessment.PotentiallyProblematic), x => { Assert.Equal(1.0m, x.CurrentValue); Assert.Null(x.CandidateValue); Assert.Contains(DifferenceCause.VolumePolicy, x.Causes); });
        // an unknown participation is reported as not evaluable, and the absence of a number does not become a zero in either reading
        Assert.All(c.Rows.Where(x => x.CandidateState == "participation unknown, no number" && x.CurrentValue is null), x => { Assert.Null(x.CandidateValue); Assert.Equal(DifferenceAssessment.NotEvaluable, x.Assessment); });
        Assert.DoesNotContain(c.Rows, x => x.CandidateValue == 0m);
        // the potential differences carry the dimension that caused them
        Assert.All(c.Rows.Where(x => x.PotentialActive != x.PotentialCandidate && x.PotentialActive != "-"), x => Assert.Contains(DifferenceCause.Potential, x.Causes));
        Assert.Equal(c.Fingerprint, ShadowRealReport.Compare(W).C.Fingerprint);
        // a failed candidate is refused: the comparison never reads the other side in its place
        var failed = IntegratedConfigReader.Read(W.Candidate with { SchemaVersion = 3 }, W.Source());
        var refused = ConfigComparer.Compare(IntegratedConfigReader.Read(W.Legacy, W.Source()), failed, NonEstimablePolicy.ExplicitFallback, traces);
        Assert.True(refused.Refused); Assert.Empty(refused.Rows); Assert.Contains(refused.Findings, f => f.Subject.StartsWith("candidate", StringComparison.Ordinal));
        var noCompanion = ConfigComparer.Compare(IntegratedConfigReader.Read(W.Legacy, W.Source()), IntegratedConfigReader.Read(W.Legacy, W.Source()), NonEstimablePolicy.ExplicitFallback, traces);
        Assert.True(noCompanion.Refused); Assert.Contains(noCompanion.Findings, f => f.Code == "C01");
    }

    // ---- the potential
    [Fact]
    public void TheCapOfTheCandidatePotentialTouchesTheElevenRelationsAndNothingElse()
    {
        var w = W; var traces = ShadowRealReport.Compare(w).Potential;
        var capped = traces.Values.Where(t => t.CappedByEvidence).ToList();
        Assert.Equal(11, capped.Count);
        Assert.All(capped, t => { Assert.Equal(EvidenceKind.Insufficient, t.Evidence); Assert.Equal(PotentialLevel.High, t.P2Level); Assert.Equal(PotentialLevel.Medium, t.Candidate); Assert.Equal(HypertrophicPotentialCandidate2.RuleVersion, t.Rule); Assert.Contains("D-112", t.Reason); });
        Assert.Equal(47, traces.Values.Count(t => t.P2Level == PotentialLevel.High)); Assert.Equal(36, traces.Values.Count(t => t.Candidate == PotentialLevel.High));
        // nothing else moves: the level is P2's everywhere the cap does not apply, a NotEvaluated stays NotEvaluated and is never Low, and the potential reads no number
        Assert.All(traces.Values.Where(t => !t.CappedByEvidence), t => Assert.Equal(t.P2Level, t.Candidate));
        Assert.DoesNotContain(traces.Values, t => t.ActiveTier == PotentialLevel.NotEvaluated && t.Candidate == PotentialLevel.Low);
        Assert.DoesNotContain(typeof(PotentialInput).GetProperties(), p => p.PropertyType == typeof(decimal) || p.PropertyType == typeof(StimulusMagnitude));
        // isolation with direct growth evidence is not penalised by the cap
        Assert.Equal(PotentialLevel.High, traces[("lateral-raise", "Deltoids")].Candidate); Assert.Equal(PotentialLevel.High, traces[("cable-curl", "Biceps")].Candidate);
        // the numbers are the same before and after: the cap is a statement about knowledge
        static Dictionary<(string, string, string), decimal?> Values(IEnumerable<RelationEstimate> rs) => rs.ToDictionary(r => (r.ExerciseId, r.Muscle, r.Portion ?? ""), r => r.Magnitude?.Value);
        Assert.Equal(Values(w.Shadow.Model.Relations).OrderBy(p => p.Key).ToList(), Values(RelationEstimateSet.Parse(w.Stored.CanonicalText).Relations).OrderBy(p => p.Key).ToList());
    }

    [Fact]
    public void TheThreeSynergistCasesAreResolvedFromTheTrialsTheRegistryRecordsAndNeitherAlternativeIsAdopted()
    {
        var w = W; var registry = File.ReadAllText(Path.Combine(Root, "docs", "muscle-evidence-registry", "evidence.json"));
        // the figures quoted in the report are in the registry
        Assert.Contains("+6.10 % against +5.83 %", registry); Assert.Contains("+5.16 %", registry); Assert.Contains("+11.06 %", registry);
        Assert.Contains("INF-bench-press-Triceps", registry);
        foreach (var ((ex, mu), trial) in ShadowRealReport.Trials)
        {
            var input = w.Shadow.Model.Inputs[(ex, mu)]; var foundation = w.Shadow.Input.Evidence[(ex, mu)].Foundation;
            var resolution = w.Shadow.Model.Relations.Single(r => r.ExerciseId == ex && r.Muscle == mu).Resolution;
            Assert.Equal(PotentialLevel.Medium, HypertrophicPotentialRules.Decide(input).Level);
            Assert.Equal(PotentialLevel.High, HypertrophicPotentialAlternative.Decide(input, foundation, resolution).Level);
            Assert.Equal(trial.Outcome == ComparativeOutcome.NoDifference ? PotentialLevel.High : PotentialLevel.Medium, HypertrophicPotentialAlternative2.Decide(input, foundation, resolution, trial.Outcome).Level);
        }
        Assert.Equal(ComparativeOutcome.LowerThanReference, ShadowRealReport.Trials[("single-arm-db-row", "Biceps")].Outcome);
        Assert.Equal(ComparativeOutcome.NoComparison, ShadowRealReport.Trials[("bench-press", "Triceps")].Outcome);
        // the pulldown trial's ratio lies outside the range the candidate records; the row's lies inside it. Nothing is changed: it is flagged
        var pulldown = w.Shadow.Model.Relations.Single(r => r.ExerciseId == "lat-pulldown" && r.Muscle == "Biceps").Magnitude!;
        var row = w.Shadow.Model.Relations.Single(r => r.ExerciseId == "single-arm-db-row" && r.Muscle == "Biceps").Magnitude!;
        Assert.True(6.10m / 5.83m > pulldown.High); Assert.InRange(5.16m / 11.06m, row.Low!.Value, row.High!.Value);
        Assert.Equal(0.5m, pulldown.Value);
        // every other condition of the first alternative still has to hold
        var input2 = w.Shadow.Model.Inputs[("lat-pulldown", "Biceps")];
        Assert.Equal(PotentialLevel.Medium, HypertrophicPotentialAlternative2.Decide(input2, "Weak", MagnitudeResolution.ReasonedEstimate, ComparativeOutcome.NoDifference).Level);
        Assert.Equal(PotentialLevel.Medium, HypertrophicPotentialAlternative2.Decide(input2, "Solid", MagnitudeResolution.ProvisionalLowConfidence, ComparativeOutcome.NoDifference).Level);
        Assert.Equal(PotentialLevel.Medium, HypertrophicPotentialAlternative2.Decide(input2, "Solid", MagnitudeResolution.ReasonedEstimate, ComparativeOutcome.LowerThanReference).Level);
        Assert.Equal(PotentialLevel.High, HypertrophicPotentialAlternative2.Decide(input2, "Solid", MagnitudeResolution.ReasonedEstimate, ComparativeOutcome.HigherThanReference).Level);
    }

    // ---- the protocol and the transition
    [Fact]
    public void AReferenceIsEstablishedOnlyWhenEveryConditionAndTheOwnersApprovalAreOnRecord()
    {
        static CriterionAssessment Met(ReferenceCriterion c) => new(c, CriterionState.Met, "b");
        var all = Enum.GetValues<ReferenceCriterion>().Select(Met).ToList();
        var approval = new OwnerApproval("REF-X", 1, "owner", "2026-12-26", "decision record");
        Assert.Equal(ReferenceStatus.Provisional, ReferenceProtocol.Evaluate("REF-X", 1, all, CriterionState.Met, CriterionState.Met, null).Final);
        Assert.Equal(ApprovalState.Missing, ReferenceProtocol.Evaluate("REF-X", 1, all, CriterionState.Met, CriterionState.Met, null).Approval);
        Assert.Equal(ReferenceStatus.Established, ReferenceProtocol.Evaluate("REF-X", 1, all, CriterionState.Met, CriterionState.Met, approval).Final);
        // the approval has to name this reference and this version, who approved, when and where it is written
        Assert.Equal(ApprovalState.Invalid, ReferenceProtocol.Evaluate("REF-X", 2, all, CriterionState.Met, CriterionState.Met, approval).Approval);
        Assert.Equal(ApprovalState.Invalid, ReferenceProtocol.Evaluate("REF-X", 1, all, CriterionState.Met, CriterionState.Met, approval with { ApprovedBy = " " }).Approval);
        Assert.Equal(ApprovalState.Invalid, ReferenceProtocol.Evaluate("REF-Y", 1, all, CriterionState.Met, CriterionState.Met, approval).Approval);
        // an approval does not establish what the criteria do not support
        var weak = all.Select(a => a.Criterion == ReferenceCriterion.UncertaintyEstimation ? a with { State = CriterionState.NotMet } : a).ToList();
        Assert.Equal(ReferenceStatus.Provisional, ReferenceProtocol.Evaluate("REF-X", 1, weak, CriterionState.Met, CriterionState.Met, approval).Final);
        Assert.Equal(ApprovalState.NotRequested, ReferenceProtocol.Evaluate("REF-X", 1, weak, CriterionState.Met, CriterionState.Met, approval).Approval);
        // biomechanical incoherence or an unstated scope keep it provisional whatever the studies say
        Assert.Equal(ReferenceStatus.Provisional, ReferenceProtocol.Evaluate("REF-X", 1, all, CriterionState.NotMet, CriterionState.Met, approval).Final);
        Assert.Equal(ReferenceStatus.Provisional, ReferenceProtocol.Evaluate("REF-X", 1, all, CriterionState.Met, CriterionState.NotAssessable, approval).Final);
        // the register: parsed, never invented; the real one is empty and none of the 15 is established
        Assert.Single(ReferenceProtocol.ParseRegister("h\nREF-X\t1\towner\t2026-12-26\trecord\n"));
        Assert.Throws<FormatException>(() => ReferenceProtocol.ParseRegister("h\nREF-X\tone\towner\t2026-12-26\trecord\n"));
        Assert.Empty(ReferenceProtocol.ParseRegister(File.ReadAllText(Proposal("REFERENCE-APPROVALS.tsv"))));
        foreach (var (reference, assessments, _, _) in ShadowFixture.ReferenceAudit(W.Shadow))
        {
            var (coherence, scope) = ShadowRealReport.ProtocolJudgements.GetValueOrDefault(reference.Id, (CriterionState.NotAssessable, CriterionState.NotAssessable));
            var result = ReferenceProtocol.Evaluate(reference.Id, reference.Version, assessments, coherence, scope, null);
            Assert.NotEqual(ReferenceStatus.Established, result.Final); Assert.Equal(reference.Status, result.Final); Assert.NotEmpty(result.Missing);
        }
    }

    [Fact]
    public void TheTransitionToTheDestinationIsNotCompleteWhileAConsumerReadsAnAbsentNumberAsZero()
    {
        var facts = ProposalEvaluationV12.TransitionFacts(W);
        Assert.Equal(ProposalEvaluationV12.ConsumerFiles.Length, facts.Consumers.Count);
        Assert.All(facts.Consumers, c => Assert.False(c.AdmitsParticipatesNotEstimated));
        Assert.True(facts.Reproducible); Assert.True(facts.HistoricalCompatible);
        var criteria = TransitionAssessment.Evaluate(facts.Consumers, false, facts.Reproducible, false, facts.HistoricalCompatible, true, false);
        Assert.False(TransitionAssessment.Complete(criteria));
        Assert.Equal(new[] { Readiness.NotReady, Readiness.NotReady, Readiness.Ready, Readiness.NotReady, Readiness.Ready, Readiness.Ready, Readiness.NotReady }, criteria.Select(c => c.State).ToArray());
        // it completes only when every condition is ready, and a single consumer that does not admit the state is enough to prevent it
        var ready = facts.Consumers.Select(c => c with { AdmitsParticipatesNotEstimated = true }).ToList();
        Assert.True(TransitionAssessment.Complete(TransitionAssessment.Evaluate(ready, true, true, true, true, true, true)));
        Assert.False(TransitionAssessment.Complete(TransitionAssessment.Evaluate(ready.Take(7).Append(ready[7] with { AdmitsParticipatesNotEstimated = false }).ToList(), true, true, true, true, true, true)));
    }

    // ---- the evaluation
    [Fact]
    public void TheExtendedEvaluationKeepsTheHistoricalPlansAndSaysWhatEachVariantMoves()
    {
        var text = ProposalEvaluationV12.Report(); var lines = text.Split('\n');
        int[] Plans(string name) => lines.First(l => l.StartsWith(name + " ", StringComparison.Ordinal)).Substring(28).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(6).Select(int.Parse).ToArray();
        foreach (var v in new[] { "A current", "R real capture", "C transition" }) Assert.Equal([0, 0, 0, 0, 0, 0], Plans(v));
        Assert.Equal([94, 89, 56, 95, 0, 0], Plans("B F12.17 destination"));
        Assert.All(new[] { "D pulldown at trial ratio", "S1 arm secondary x 0", "S2 arm secondary x 0.5", "S3 pulldown family 1.0" }, v => Assert.Equal(0, Plans(v)[4]));   // no unexplained plan
        Assert.Contains("numeric sets: A 1f18485ab8a3b807, real capture caafb98f4ffe5745", text);
        Assert.Contains("transition complete: False", text);
    }

    [Fact]
    public void NothingOfTheProductReadsTheCandidateLayerAndTheLayerCannotWriteAnything()
    {
        var calibration = Path.Combine(Root, "src", "Trazo.Training", "Calibration");
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.StartsWith(calibration, StringComparison.OrdinalIgnoreCase)))
            Assert.DoesNotContain("Trazo.Training.Calibration", File.ReadAllText(file));
        foreach (var file in Directory.EnumerateFiles(calibration, "*.cs"))
        {
            var text = File.ReadAllText(file);
            foreach (var forbidden in new[] { "System.IO", "File.", "HttpClient", "DbContext", "Environment.", "using Trazo.Application", "using Trazo.Infrastructure", "Process.", "SqlConnection", "Npgsql" })
                Assert.DoesNotContain(forbidden, text);
        }
        var deploy = File.ReadAllText(Path.Combine(Root, ".github", "workflows", "deploy.yml"));
        Assert.Contains("workflow_dispatch:", deploy); Assert.DoesNotContain("push:", deploy); Assert.DoesNotContain("pull_request", deploy); Assert.DoesNotContain("workflow_run", deploy);
    }

    [Fact]
    public void TheDocumentsExistQuoteTheGeneratedHashesAndMentionNoTool()
    {
        string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, "docs", "decimal-contributions", .. parts])).ReplaceLineEndings("\n");
        var doc = Read("INTEGRATED-MANIFEST-V2.md"); var research = Read("research", "RESEARCH-V12.md");
        Assert.Contains("D-113", research); Assert.Contains("D-121", research);
        Assert.Contains(W.NumericHash[..16], doc); Assert.Contains(W.Candidate.Hash()[..16], doc); Assert.Contains(W.Stored.StoredHash[..16], doc);
        foreach (var text in new[] { doc, research, Read("proposal", "SHADOW-REAL-REPORT.txt"), Read("proposal", "EVALUATION-V12.txt") })
            foreach (var word in new[] { "Claude", "Anthropic", "ChatGPT", "assistant", "language model" }) Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase);
    }
}
