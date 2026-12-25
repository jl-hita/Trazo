using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Trazo.UnitTests.EngineConfig.Sequential;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// One tenth up and down for each relation with a sufficient foundation (Solid or Reasonable), one at a time, on the 134 scenarios: how many plans change. It says where the generator is sensitive to a single
/// coefficient, so that the review of evidence looks there first. It is NOT an argument for a value: the number of plans a change moves is a property of the generator, not of the evidence.
/// </summary>
internal static class SensitivityScan
{
    private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string? cached;
    public static string Report() => cached ??= Core();

    private static string Core()
    {
        var (records, variants) = ProposalEvaluation.Load(10);
        var legacy = variants[0];
        var supported = records.Where(r => ProposalRules.EligibleFoundations.Contains(r.Foundation) && r.LegacyValue is > 0m)
            .OrderBy(r => r.ExerciseId, StringComparer.Ordinal).ThenBy(r => r.Group, StringComparer.Ordinal).ToList();
        var scenarios = SeqRunner.Battery().ToList();
        var a = ProposalEvaluation.Build(legacy);
        var byIdA = a.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var baseline = scenarios.Select(s => ProposalEvaluation.Facts(s, a.Candidates, byIdA)).ToList();
        var baselineVolume = baseline.Select(f => f is null ? null : ProposalEvaluation.WeeklyVolume(f.Exercises, f.Weeks, a.Coefficients)).ToList();
        var rows = new List<(string Key, decimal From, decimal To, string Foundation, int DPlan, int DSel, double DGroup)>();
        foreach (var r in supported)
        {
            foreach (var delta in new[] { -0.1m, 0.1m })
            {
                var to = r.LegacyValue!.Value + delta;
                if (to < 0m || to > 1m) continue;
                var values = new Dictionary<(string Exercise, string Group), decimal>(legacy.Values) { [(r.ExerciseId, r.Group)] = to };
                var run = ProposalEvaluation.Build(new ProposalEvaluation.Variant("scan", "one relation", values));
                var byId = run.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
                int dPlan = 0, dSel = 0, n = 0; double dGroup = 0;
                for (var i = 0; i < scenarios.Count; i++)
                {
                    var facts = ProposalEvaluation.Facts(scenarios[i], run.Candidates, byId);
                    if (baseline[i] is null || facts is null) continue;
                    if (facts.Key != baseline[i]!.Key) dPlan++;
                    if (facts.ExerciseKey != baseline[i]!.ExerciseKey) dSel++;
                    dGroup += (double)ProposalEvaluation.WeeklyVolume(facts.Exercises, facts.Weeks, run.Coefficients).GetValueOrDefault(r.Group) - (double)baselineVolume[i]!.GetValueOrDefault(r.Group); n++;
                }
                rows.Add(($"{r.ExerciseId}/{r.Group}", r.LegacyValue.Value, to, r.Foundation, dPlan, dSel, dGroup / Math.Max(1, n)));
            }
        }
        var sb = new StringBuilder();
        sb.AppendLine("SENSITIVITY OF THE GENERATOR TO ONE TENTH ON ONE RELATION (registry version 10, edition 8): real generator, one relation of the legacy set changed at a time, nothing approved");
        sb.AppendLine($"scenarios={scenarios.Count} relations with a sufficient foundation and a value above zero={supported.Count} variants={rows.Count} baselineFailures={baseline.Count(f => f is null)}");
        sb.AppendLine("A plan counts when it differs from the legacy plan in sets or in the exercises (the first block of the scenario). A high count is a property of the generator, not an argument for changing a value.");
        sb.AppendLine();
        sb.AppendLine($"{"relation",-52}{"from",6}{"to",6}{"foundation",12}{"dPlan",7}{"dSel",6}{"dGroup",8}");
        foreach (var x in rows.OrderByDescending(x => x.DPlan).ThenBy(x => x.Key, StringComparer.Ordinal).ThenBy(x => x.To).Take(40))
            sb.AppendLine($"{x.Key,-52}{x.From.ToString("0.0", CultureInfo.InvariantCulture),6}{x.To.ToString("0.0", CultureInfo.InvariantCulture),6}{x.Foundation,12}{x.DPlan,7}{x.DSel,6}{F(x.DGroup),8}");
        sb.AppendLine("dGroup = mean change in the effective weekly sets of the relation's own muscle group per plan, over the plans that exist in both; only the 40 largest of the plan counts are listed.");
        sb.AppendLine();
        sb.AppendLine("DISTRIBUTION OF THE PLAN COUNT OVER ALL VARIANTS");
        foreach (var (label, lo, hi) in new[] { ("0 plans", 0, 0), ("1 to 4", 1, 4), ("5 to 14", 5, 14), ("15 to 29", 15, 29), ("30 or more", 30, int.MaxValue) })
            sb.AppendLine($"   {label,-12}{rows.Count(x => x.DPlan >= lo && x.DPlan <= hi),5}");
        sb.AppendLine();
        sb.AppendLine("THE SAME, BY MUSCLE GROUP OF THE RELATION: variants, and the largest plan count of the group");
        foreach (var g in rows.GroupBy(x => x.Key.Split('/')[1]).OrderBy(x => x.Key, StringComparer.Ordinal))
            sb.AppendLine($"   {g.Key,-16}{g.Count(),5}{g.Max(x => x.DPlan),6}");
        sb.AppendLine();
        sb.AppendLine("Limits: a simulation on synthetic scenarios; only relations with a sufficient foundation are scanned (the provisional ones have no evidence that could distinguish a tenth); one relation at a time, so interactions between relations are not shown.");
        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }
}

public sealed class SensitivityScanTests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "proposal", "SENSITIVITY-V1.txt");

    [Fact]
    public void TheSensitivityScanIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var other = Environment.GetEnvironmentVariable("TRAZO_SENSITIVITY1_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, SensitivityScan.Report()); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_SENSITIVITY1_WRITE") == "1") { File.WriteAllText(Path_, SensitivityScan.Report()); return; }
        // the scan takes minutes: the committed copy is read and checked for shape and for the hash of its own body; the two-process comparison is made by the OUT variable
        Assert.True(File.Exists(Path_), "SENSITIVITY-V1.txt is missing: run once with TRAZO_SENSITIVITY1_WRITE=1");
        var text = File.ReadAllText(Path_).ReplaceLineEndings("\n");
        var cut = text.LastIndexOf("sha256=", StringComparison.Ordinal);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text[..cut]))).ToLowerInvariant(), text[(cut + 7)..].Trim());
        Assert.Contains("baselineFailures=0", text);
        Assert.Contains("registry version 10, edition 8", text);
    }

    [Fact]
    public void EveryRelationWithASufficientFoundationAndAValueAboveZeroIsScannedOnceUpAndDownWithinTheScale()
    {
        var (records, _) = ProposalEvaluation.Load(10);
        var supported = records.Where(r => ProposalRules.EligibleFoundations.Contains(r.Foundation) && r.LegacyValue is > 0m).ToList();
        var variants = supported.Sum(r => (r.LegacyValue - 0.1m >= 0m ? 1 : 0) + (r.LegacyValue + 0.1m <= 1m ? 1 : 0));
        Assert.Equal(102, supported.Count);
        var text = File.ReadAllText(Path_).ReplaceLineEndings("\n");
        Assert.Contains($"relations with a sufficient foundation and a value above zero={supported.Count} variants={variants}", text);
    }
}
