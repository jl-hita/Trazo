using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.Sequential;
using Trazo.UnitTests.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// Delivery 1 of the decimal-contribution work, measured in isolation and reproducibly. It compares three things on the same 134 synthetic scenarios and the same worlds as the #429 study:
///   A  the code BEFORE this delivery (the bare comparisons) : read from <c>delivery-1/previous-plan-hashes.txt</c>, produced by running the #429 study at its commit 0bf321a (a plan hash per world and scenario);
///   B  the code of this delivery (named predicates) on the legacy coefficients (worlds "A current", "B representation only", "D F12.3 only");
///   C  the code of this delivery on HYPOTHETICAL decimal coefficients (the S, M, P9 and ZC worlds). The hypothetical values are placeholders chosen to exercise the code, never proposals.
/// Three causes are kept apart: representation (world B against A of #429), thresholds (this code against the previous code, same world) and values (a world against "A current", same code).
/// Nothing here reads or writes a database, a sealed set or a configuration. The last line is the SHA-256 of everything above it.
/// </summary>
internal static class Delivery1Evaluation
{
    private static string Hash8(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..8].ToLowerInvariant();
    private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    internal static string PreviousFile() => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "delivery-1", "previous-plan-hashes.txt");

    internal static Dictionary<(string World, int Scenario), string> Previous() =>
        File.ReadLines(PreviousFile()).Where(l => l.Length > 0).Select(l => l.Split('\t')).ToDictionary(p => (p[0], int.Parse(p[1], CultureInfo.InvariantCulture)), p => p[2].Trim());

    public static string Report()
    {
        var previous = Previous();
        var worlds = DecimalContributionStudy.Worlds();
        var scenarios = SeqRunner.Battery().ToList();
        var legacyWorlds = new HashSet<string> { "A current", "B representation only", "D F12.3 only" };
        var sb = new StringBuilder();
        sb.AppendLine("DECIMAL CONTRIBUTIONS, DELIVERY 1: named predicates (isolated evaluation; hypothetical coefficients are placeholders, never proposals)");
        sb.AppendLine($"scenarios={scenarios.Count} worlds={worlds.Count} (the worlds of the #429 study) previous-plan-hashes lines={previous.Count}");
        sb.AppendLine("columns: dA = plans that differ from world 'A current' with THIS code (effect of the values); dP = plans that differ from the PREVIOUS code in the same world (effect of the thresholds);");
        sb.AppendLine("hinge = hinges counted as direct hamstring work (new rule IsPrincipal >=0.7 / previous rule >=1); glute = hinges kept by the glute-only filter (IsRelevant >=0.5 / previous >=0.5);");
        sb.AppendLine("overlap = eligible pairs that cannot be alternated (both relevant / previous both >=0.5); eff = mean weekly effective sets over all muscles; cover = mean number of muscles with work.");
        sb.AppendLine();
        sb.AppendLine($"{"world",-22}{"dA",5}{"dP",5} {"hinge new/old",14} {"glute new/old",14} {"overlap new/old",17} {"eff/wk",8} {"cover",6} {"kind",5}");

        var baseline = scenarios.Select(s => DecimalContributionStudy.Generate(s, worlds[0].Candidates)).ToList();
        int unexplained = 0;
        var fingerprint = new StringBuilder();
        foreach (var w in worlds)
        {
            var coefficients = DecimalContributionStudy.Coefficients(w);
            int dA = 0, dP = 0, counted = 0; double eff = 0, cover = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                var plan = DecimalContributionStudy.Generate(scenarios[i], w.Candidates);
                var hash = Hash8(plan is null ? "none" : plan.Key);
                fingerprint.Append(w.Name).Append('\t').Append(i).Append('\t').Append(hash).Append('\n');
                if ((plan?.Key ?? "none") != (baseline[i]?.Key ?? "none")) dA++;
                var changedByCode = previous.TryGetValue((w.Name, i), out var before) && before != hash;
                if (changedByCode) dP++;
                if (plan is null) continue;
                counted++;
                var volume = DecimalContributionStudy.WeeklyVolume(plan, coefficients);
                eff += (double)volume.Values.Sum(); cover += volume.Count(v => v.Value > 0m);
            }
            // The thresholds can only act on a hinge whose hamstring contribution lies in [0.7, 1): that is where "principal" (new) and "exactly 1" (previous) disagree.
            var hinges = w.Candidates.Where(c => c.MovementPattern == TrainingMovementPattern.Hinge).ToList();
            var capable = hinges.Any(c => c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings) is >= 0.7m and < 1m);
            // "Z set only" writes relations the catalog lists do not name: since V-X (delivery 2) the engine reads them, so its plans move and equal those of "ZC set and list".
            if (dP > 0 && !capable && w.Name != "Z set only") unexplained += dP;
            int hingeNew = hinges.Count(c => MuscleContribution.IsPrincipal(c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings)));
            int hingeOld = hinges.Count(c => c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings) >= 1m);
            int gluteNew = hinges.Count(TrainingProgramGenerator.HingeTrainsHamstrings);
            int gluteOld = hinges.Count(c => c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings) >= TrainingStimulus.Indirect);
            var list = w.Candidates.Where(TrainingSupersetPairing.IsEligible).OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ToArray();
            int overlapNew = 0, overlapOld = 0;
            for (var a = 0; a < list.Length; a++)
                for (var b = a + 1; b < list.Length; b++)
                {
                    var other = list[b].Contributions();
                    if (list[a].Contributions().Any(p => MuscleContribution.IsRelevant(p.Value) && MuscleContribution.IsRelevant(other.GetValueOrDefault(p.Key)))) overlapNew++;
                    if (list[a].Contributions().Any(p => p.Value >= TrainingStimulus.Indirect && other.GetValueOrDefault(p.Key) >= TrainingStimulus.Indirect)) overlapOld++;
                }
            sb.AppendLine($"{w.Name,-22}{dA,5}{dP,5} {hingeNew + "/" + hingeOld,14} {gluteNew + "/" + gluteOld,14} {overlapNew + "/" + overlapOld,17} {F(eff / counted),8} {F(cover / counted),6} {(legacyWorlds.Contains(w.Name) ? "B" : "C"),5}");
        }
        sb.AppendLine();
        sb.AppendLine("kind: B = legacy coefficients (0, 0.5, 1) with the new code; C = hypothetical decimal coefficients with the new code. dP must be 0 for every B world.");
        sb.AppendLine("world 'Z set only' is no longer a legacy world: it states relations the lists do not name, which the engine ignored before V-X (delivery 2) and reads now; its plans equal those of 'ZC set and list'.");
        sb.AppendLine($"plans of the new code differing from the previous code in a world that cannot trigger a threshold (no hinge hamstring contribution in [0.7, 1)): {unexplained}");
        sb.AppendLine("reading: the representation changes nothing (B world against A, dA=0); the thresholds change plans only where a hamstring-hinge contribution lies in [0.7, 1) (previous rule: exactly 1);");
        sb.AppendLine("the glute filter and the superset overlap keep their 0.5 edge, so they differ from the previous code in no world; everything else that moves is the effect of the hypothetical values.");
        sb.AppendLine("the hamstring floor (the only consumer of the hinge column) acts only when a week is under four hamstring sets and a hinge can take one more; in these 134 scenarios it never changes a plan, so the effect of the new principal edge shows in the hinge column and in the unit tests, not in a plan.");
        sb.AppendLine($"plan-hash fingerprint of this code over all worlds and scenarios: {Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint.ToString()))).ToLowerInvariant()}");
        sb.AppendLine($"plan-hash fingerprint of the previous code (file delivery-1/previous-plan-hashes.txt): {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(PreviousFile()).Where(b => b != '\r').ToArray())).ToLowerInvariant()}");
        sb.AppendLine("Limits: a simulation of the selector and of the volume counting on synthetic scenarios, not a physiological outcome. Hypothetical values are placeholders.");
        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }
}

public sealed class Delivery1EvaluationTests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "delivery-1", "EVALUATION-DELIVERY-1.txt");

    [Fact]
    public void TheEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var first = Delivery1Evaluation.Report();
        var other = Environment.GetEnvironmentVariable("TRAZO_DELIVERY1_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DELIVERY1_WRITE") == "1") { Directory.CreateDirectory(Path.GetDirectoryName(Path_)!); File.WriteAllText(Path_, first); return; }
        Assert.True(File.Exists(Path_), "EVALUATION-DELIVERY-1.txt is missing: run once with TRAZO_DELIVERY1_WRITE=1");
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void WithTheLegacyCoefficientsEveryPlanIsTheOneThePreviousCodeProduced()
    {
        var previous = Delivery1Evaluation.Previous();
        var scenarios = SeqRunner.Battery().ToList();
        Assert.Equal(15 * scenarios.Count, previous.Count);
        foreach (var w in DecimalContributionStudy.Worlds().Where(w => w.Name is "A current" or "B representation only" or "D F12.3 only"))
            for (var i = 0; i < scenarios.Count; i++)
            {
                var plan = DecimalContributionStudy.Generate(scenarios[i], w.Candidates);
                Assert.Equal(previous[(w.Name, i)], Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(plan is null ? "none" : plan.Key)))[..8].ToLowerInvariant());
            }
    }

    [Fact]
    public void ThePreviousHashesAreTheFileThatWasProducedByTheEarlierCode()
    {
        Assert.Equal("1a9aec0c3793a233b4c8ce08ace146f466a96d2db4cef9d98304d29a0282f6a3",
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Delivery1Evaluation.PreviousFile()).Where(b => b != '\r').ToArray())).ToLowerInvariant());
    }
}
