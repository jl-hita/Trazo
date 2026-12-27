using System.Text.Json;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Trazo.Application.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The eighth research round (F12.15, 2026-12-26): the calibration audit of the 273 positive relations, the audit of the priority classification and the checks that the
/// contribution, the class of participation, the calibration state and the priority role stay four separate things. Registry version 10 and edition 8 do not change.
/// </summary>
public sealed class EighthRoundTests
{
    private static readonly string Root = EngineConfigTestSupport.RepositoryRoot();
    private static string Doc(params string[] parts) => File.ReadAllText(Path.Combine([Root, "docs", .. parts])).ReplaceLineEndings("\n");

    [Fact]
    public void TheCalibrationAuditIsDeterministicAndMatchesTheCommittedFiles()
    {
        var b = CalibrationAudit.Build();
        var json = CalibrationAudit.ToJson(b); var md = CalibrationAudit.Tables(b);
        Assert.Equal(json, CalibrationAudit.ToJson(CalibrationAudit.Build()));
        var other = Environment.GetEnvironmentVariable("TRAZO_CALIBAUDIT_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        var jsonPath = Path.Combine(Root, "docs", "decimal-contributions", "proposal", "CALIBRATION-AUDIT.json");
        var mdPath = Path.Combine(Root, "docs", "decimal-contributions", "research", "AUDIT-TABLES.md");
        if (Environment.GetEnvironmentVariable("TRAZO_CALIBAUDIT_WRITE") == "1") { File.WriteAllText(jsonPath, json); File.WriteAllText(mdPath, md); return; }
        Assert.Equal(json, File.ReadAllText(jsonPath).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(mdPath).ReplaceLineEndings("\n"));
    }

    private static readonly Lazy<CalibrationAudit.Built> Audit = new(CalibrationAudit.Build);

    [Fact]
    public void TheStatesPartitionTheRelationsAndTheSupportedAndProvisionalCountsAgreeWithTheRegistry()
    {
        var b = Audit.Value;
        Assert.Equal(273, b.Rows.Count);
        var n = CalibrationAudit.States.ToDictionary(s => s, s => b.Rows.Count(r => r.State == s));
        Assert.Equal((2, 99, 51, 38, 83), (n["A"], n["B"], n["C"], n["D"], n["E"]));
        Assert.Equal(101, n["A"] + n["B"]);
        Assert.Equal(172, n["C"] + n["D"] + n["E"]);
        Assert.Equal(101, b.Rows.Count(r => r.Foundation is "Solid" or "Reasonable"));
        Assert.Equal(204, b.Rows.Count(r => r.Percent == 100)); Assert.Equal(69, b.Rows.Count(r => r.Percent == 50));
        Assert.Equal(["lat-pulldown/Biceps", "single-arm-db-row/Biceps"], b.Rows.Where(r => r.State == "A").Select(r => $"{r.ExerciseId}/{r.Group}").OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.Equal(b.Rows.Count, b.Rows.Select(r => r.InferenceId).Distinct().Count());
    }

    [Fact]
    public void TheCalibrationStateIsNotAFunctionOfTheClassOfParticipationNorOfThePriorityRole()
    {
        var b = Audit.Value;
        var role = b.V2.Estimates.ToDictionary(e => e.Base.InferenceId, e => e.SelectionRole, StringComparer.Ordinal);
        // State E is only ever class Unknown (the registry rule: an Insufficient foundation means Unknown), but the converse does not hold.
        Assert.All(b.Rows.Where(r => r.State == "E"), r => Assert.Equal("Unknown", r.Class));
        Assert.True(b.Rows.Where(r => r.Class == "Unknown").Select(r => r.State).Distinct().Count() >= 2);
        foreach (var s in new[] { "B", "C", "D", "E" })
        {
            if (s is "D" or "E") { Assert.True(b.Rows.Where(r => r.State == s).Select(r => role[r.InferenceId]).Distinct().Count() >= 3, $"state {s} spans fewer than three roles"); continue; }
            Assert.True(b.Rows.Where(r => r.State == s).Select(r => r.Class).Distinct().Count() >= 2, $"state {s} spans one class only");
            Assert.True(b.Rows.Where(r => r.State == s).Select(r => role[r.InferenceId]).Distinct().Count() >= 3, $"state {s} spans fewer than three roles");
        }
        Assert.True(b.Rows.GroupBy(r => r.Class).Any(g => g.Select(r => r.State).Distinct().Count() >= 3));
    }

    [Fact]
    public void ThePercentageIsTheContributionTimesOneHundredTheScaleHasElevenValuesAndTheRangesAreCoherent()
    {
        var b = Audit.Value;
        foreach (var e in b.V2.Estimates)
        {
            Assert.Contains(e.Base.Percent, new[] { 50, 100 });
            Assert.InRange(e.Base.IntervalLow, 0, 100); Assert.InRange(e.Base.IntervalHigh, 0, 100);
            Assert.True(e.Base.IntervalLow < e.Base.IntervalHigh);
            Assert.Equal(0, e.Base.IntervalLow % 10); Assert.Equal(0, e.Base.IntervalHigh % 10);
            Assert.Contains("not a statistical interval", e.IntervalKind);
        }
        var legacy = ProposalEvaluation.Load(10).Item2[0].Values;
        var scale = Enumerable.Range(0, 11).Select(i => i / 10m).ToHashSet();
        Assert.All(legacy.Values, v => Assert.Contains(v, scale));
        foreach (var e in b.V2.Estimates) Assert.Equal(legacy[(e.Base.ExerciseId, e.Base.Group)] * 100m, e.Base.Percent);
        // A supported relation never has its value outside its range; the provisional ones that do are listed, all at 100 %.
        var outside = CalibrationAudit.OutsideRange(b);
        Assert.Equal(14, outside.Count);
        Assert.All(outside, e => { Assert.Equal("Provisional", e.Base.Support); Assert.Equal(100, e.Base.Percent); Assert.True(e.Base.Percent > e.Base.IntervalHigh); });
        foreach (var r in b.Rows)
            if (r.State is "D" or "E") { Assert.Null(r.IntervalLow); Assert.Null(r.IntervalHigh); Assert.StartsWith("none", r.IntervalKind); }
            else { Assert.NotNull(r.IntervalLow); Assert.Contains("not a statistical interval", r.IntervalKind); }
        Assert.DoesNotContain("confidence interval", CalibrationAudit.ToJson(b), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EveryEstimateIsTraceableToItsInferenceAndItsSourcesAndTheRelationsWithoutEvidenceCarryNoReference()
    {
        var b = Audit.Value; var reg = b.V2.Registry;
        var refs = b.V2.Estimates.ToDictionary(e => e.Base.InferenceId, e => e.Base.References, StringComparer.Ordinal);
        foreach (var r in b.Rows)
        {
            Assert.Contains(reg.Inferences, i => i.Id == r.InferenceId);
            if (r.State is "A" or "B") Assert.NotEmpty(refs[r.InferenceId]);
            if (r.State == "E") Assert.Empty(refs[r.InferenceId]);
            Assert.False(string.IsNullOrWhiteSpace(r.MainLimitation), r.InferenceId);
        }
    }

    [Fact]
    public void NoClassOfParticipationIsTranslatedIntoACoefficientAndNoCoefficientIntoAPriorityTier()
    {
        var b = Audit.Value;
        foreach (var c in new[] { "Principal", "RelevantSynergist" })
            Assert.True(b.Rows.Where(r => r.Class == c).Select(r => r.Percent).Distinct().Count() >= 2, $"class {c} maps to one coefficient only");
        Assert.True(b.Rows.Where(r => r.Percent == 100).Select(r => r.Class).Distinct().Count() >= 3);
        var tiers = b.V2.Estimates.Where(e => e.Base.Percent == 100).Select(e => e.SelectionRole).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(["Alternative", "Lower priority", "Not evaluated", "Priority"], tiers);
        Assert.All(b.V2.Estimates.Where(e => e.Base.Percent == 50), e => Assert.Equal("Not graded", e.SelectionRole));
        Assert.Equal(0, b.RelationsAt100WithoutTier); Assert.Equal(0, b.RelationsAt50WithTier);
        Assert.Contains(b.V2.Estimates, e => e.SelectionRole == "Priority" && e.Base.Class == "Unknown");
        Assert.Contains(b.V2.Estimates, e => e.SelectionRole == "Priority" && e.Base.Support == "Provisional");
        Assert.Contains(b.V2.Estimates, e => e.SelectionRole == "Alternative" && e.Base.Support == "Supported");
        Assert.Equal(50, b.V2.Estimates.Count(e => e.SelectionRole == "Priority"));
        Assert.Equal(47, b.V2.Estimates.Count(e => e.SelectionRole == "Priority" && e.Base.PriorityConfidence == "Low"));
    }

    [Fact]
    public void ThePriorityDataDoesNotReadTheCoefficientAndTheProductiveRoleOfAMuscleIsIndependentOfItsValue()
    {
        var src = File.ReadAllText(Path.Combine(Root, "src", "Trazo.Application", "EngineConfig", "PriorityCandidateData.cs"));
        Assert.DoesNotContain("MuscleContributions", src); Assert.DoesNotContain("ContributionSetContent", src); Assert.DoesNotContain("Percent", src);
        var primary = new[] { "Chest", "Triceps" };
        var values = new Dictionary<string, decimal> { ["Chest"] = 0.3m, ["Triceps"] = 0.7m, ["Deltoids"] = 1.0m };
        Assert.Equal(["Chest", "Triceps"], PrimaryMuscleRole.Groups(values, primary));
        Assert.Equal(["Chest"], PrimaryMuscleRole.Groups(new Dictionary<string, decimal> { ["Chest"] = 0.2m, ["Triceps"] = 0m }, primary));
    }

    [Fact]
    public void TheSeventhAndEighthEvaluationsKeepTheSameLegacyHashAndTheNewWhatIfsMoveNothingForTheFormalVariant()
    {
        var v8 = Doc("decimal-contributions", "proposal", "EVALUATION-V8.txt"); var v9 = Doc("decimal-contributions", "proposal", "EVALUATION-V9.txt");
        Assert.Contains("A 1f18485ab8a3b807", v8); Assert.Contains("A 1f18485ab8a3b807", v9); Assert.Contains("P9 1f18485ab8a3b807", v9);
        Assert.Contains("set hashes equal, A and P9: True", v9); Assert.Contains("plans that differ between A and P9: 0 (of 134)", v9);
        Assert.Contains("baselineFailures=0", v9); Assert.Contains("variants=11", v9);
    }

    [Fact]
    public void TheDocumentsOfTheRoundExistQuoteTheGeneratedNumbersAndDoNotUseTheForbiddenTerms()
    {
        var b = Audit.Value;
        var framework = Doc("decimal-contributions", "HYPERTROPHIC-CALIBRATION-FRAMEWORK.md");
        Assert.Contains("| A | Quantitatively supported", framework); Assert.Contains("| 2 |", framework); Assert.Contains("| 99 |", framework); Assert.Contains("| 51 |", framework); Assert.Contains("| 38 |", framework); Assert.Contains("| 83 |", framework);
        Assert.Contains("Equivalent-set weight", framework); Assert.Contains("a percentage of muscle growth", framework);
        var rubric = Doc("decimal-contributions", "HYPERTROPHIC-COEFFICIENT-RUBRIC.md");
        foreach (var v in new[] { "0.0", "0.1", "0.2", "0.3", "0.4", "0.5", "0.6", "0.7", "0.8", "0.9", "1.0" }) Assert.Contains($"| {v} |", rubric);
        foreach (var edge in new[] { "0.2 against 0.3", "0.3 against 0.4", "0.4 against 0.5", "0.5 against 0.6", "0.6 against 0.7", "0.7 against 0.8", "0.8 against 0.9" }) Assert.Contains(edge, rubric);
        var audit = Doc("decimal-contributions", "HYPERTROPHIC-PRIORITY-AUDIT.md");
        var tables = Doc("decimal-contributions", "research", "AUDIT-TABLES.md").Split('\n');
        var start = Array.FindIndex(tables, l => l.StartsWith("## Priority classification by muscle group", StringComparison.Ordinal));
        foreach (var line in tables.Skip(start + 2).TakeWhile(l => l.StartsWith('|'))) Assert.Contains(line, audit);
        var research = Doc("decimal-contributions", "research", "RESEARCH-V9.md");
        var hash = System.Text.RegularExpressions.Regex.Match(Doc("decimal-contributions", "proposal", "EVALUATION-V9.txt"), @"sha256=([0-9a-f]{64})").Groups[1].Value;
        Assert.Contains(hash, research); Assert.Contains(hash, Doc("decimal-contributions", "research", "DELTOIDS-UPPERBACK-REVIEW.md"));
        foreach (var id in new[] { "D-91", "D-92", "D-93", "D-94", "D-95", "D-96" }) Assert.Contains(id, research);
        foreach (var f in new[] { "ADDUCTORS-REVIEW.md", "DELTOIDS-UPPERBACK-REVIEW.md" }) Assert.True(File.Exists(Path.Combine(Root, "docs", "decimal-contributions", "research", f)));
        // The term is only ever used to say what the percentage is NOT.
        foreach (var name in new[] { "HYPERTROPHIC-CALIBRATION-FRAMEWORK.md", "HYPERTROPHIC-COEFFICIENT-RUBRIC.md", "HYPERTROPHIC-PRIORITY-AUDIT.md" })
            foreach (var line in Doc("decimal-contributions", name).Split('\n').Where(l => l.Contains("percentage of muscle growth", StringComparison.OrdinalIgnoreCase)))
                Assert.True(line.Contains("not", StringComparison.OrdinalIgnoreCase), line);
        var deploy = File.ReadAllText(Path.Combine(Root, ".github", "workflows", "deploy.yml"));
        Assert.Contains("workflow_dispatch:", deploy); Assert.DoesNotContain("push:", deploy); Assert.DoesNotContain("pull_request", deploy);
        Assert.Equal(204, b.Rows.Count(r => r.Percent == 100));
    }
}
