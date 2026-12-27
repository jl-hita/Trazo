using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.Sequential;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// Delivery 2 (V-X and unified validation), measured in isolation on the 134 scenarios and the 15 worlds of the #429 study. A is the code of #429 (plan hashes in delivery-1/previous-plan-hashes.txt;
/// the code of #430 produced the same plans in every world), C is this code. Hypothetical values are placeholders chosen to exercise the code, never proposals. Nothing touches a database,
/// a sealed set or a configuration.
/// </summary>
internal static class Delivery2Evaluation
{
    private static string Hash8(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..8].ToLowerInvariant();
    private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Report()
    {
        var previous = Delivery1Evaluation.Previous();
        var worlds = DecimalContributionStudy.Worlds();
        var scenarios = SeqRunner.Battery().ToList();
        var baseline = scenarios.Select(s => DecimalContributionStudy.Generate(s, worlds[0].Candidates)).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("DECIMAL CONTRIBUTIONS, DELIVERY 2: V-X, relation states, role and size apart (isolated evaluation; hypothetical coefficients are placeholders, never proposals)");
        sb.AppendLine($"scenarios={scenarios.Count} worlds={worlds.Count} previous-plan-hashes lines={previous.Count} (code of #429; #430 produced the same plans)");
        sb.AppendLine("columns: rel = relations above zero in the set; ignored = of them, relations no catalog list names (the engine ignored them before V-X, reads them now); dP = plans that differ from the previous code;");
        sb.AppendLine("dA = plans that differ from world 'A current' with this code; old V-O10 = what the old rule 'principal if and only if primary' would have refused (now only noted); V-O10 = errors now; eff/cover as in delivery 1.");
        sb.AppendLine();
        sb.AppendLine($"{"world",-22}{"rel",5}{"ignored",8}{"dP",5}{"dA",5}{"old V-O10",10}{"V-O10",7}{"eff/wk",8}{"cover",7}");
        int unexplained = 0, legacyChanged = 0;
        var fingerprint = new StringBuilder();
        foreach (var w in worlds)
        {
            var coefficients = DecimalContributionStudy.Coefficients(w);
            var rel = w.Items.Sum(i => i.MuscleContributions.Count(p => p.Value > 0m));
            var ignored = w.Items.Sum(i => i.MuscleContributions.Count(p => p.Value > 0m && !i.PrimaryMuscles.Contains(p.Key) && !i.EffectiveSecondaryMuscles.Contains(p.Key)));
            int dA = 0, dP = 0, counted = 0; double eff = 0, cover = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                var plan = DecimalContributionStudy.Generate(scenarios[i], w.Candidates);
                var hash = Hash8(plan is null ? "none" : plan.Key);
                fingerprint.Append(w.Name).Append('\t').Append(i).Append('\t').Append(hash).Append('\n');
                if ((plan?.Key ?? "none") != (baseline[i]?.Key ?? "none")) dA++;
                if (previous.TryGetValue((w.Name, i), out var before) && before != hash) dP++;
                if (plan is null) continue;
                counted++;
                var volume = DecimalContributionStudy.WeeklyVolume(plan, coefficients);
                eff += (double)volume.Values.Sum(); cover += volume.Count(v => v.Value > 0m);
            }
            var entries = DecimalContributionStudy.CatalogEntries(w.Items);
            var notes = PrimaryMuscleRole.Observations(w.Set(), entries).Count;
            var errors = PrimaryMuscleRole.Consistency(w.Set(), entries).Count;
            // A world can move plans against the previous code only through a relation the lists do not name (V-X); everything else must be identical.
            if (dP > 0 && ignored == 0) unexplained += dP;
            if (ignored == 0 && w.Name is "A current" or "B representation only" or "D F12.3 only") legacyChanged += dP;
            sb.AppendLine($"{w.Name,-22}{rel,5}{ignored,8}{dP,5}{dA,5}{notes,10}{errors,7}{F(eff / counted),8}{F(cover / counted),7}");
        }
        sb.AppendLine();

        // Relation states in the legacy world: the three answers kept apart for every muscle the lists name.
        var legacy = worlds[0];
        int stated = 0, zero = 0, notStated = 0, listedCount = 0;
        foreach (var c in legacy.Candidates)
            foreach (var m in c.PrimaryMuscleGroups.Concat(c.EffectiveSecondaryMuscleGroups ?? []))
            {
                listedCount++;
                switch (TrainingStimulus.Read(c.PrimaryMuscleGroups, c.EffectiveSecondaryMuscleGroups, c.MuscleContributions, m).State)
                {
                    case RelationState.StatedPositive: stated++; break;
                    case RelationState.StatedZero: zero++; break;
                    default: notStated++; break;
                }
            }
        sb.AppendLine($"relation states over the muscles the lists name in the current catalog (set 1): listed={listedCount} statedPositive={stated} statedZero={zero} notStated={notStated} (absence is read as the list default, never as zero)");
        sb.AppendLine($"plans of the new code differing from the previous code in a world with no relation outside the lists: {unexplained}; in the three legacy-coefficient worlds: {legacyChanged}");
        sb.AppendLine("reading: V-X moves plans only where the set states a relation the lists do not name ('Z set only'); there it makes the engine read what the set states, and 'Z set only' plans become those of 'ZC set and list'.");
        sb.AppendLine("The role/size observations are no longer validation errors: every world has 0 V-O10 errors, and a primary below 0.7 or a non-primary at 0.7 or more is a legitimate decimal relation that is only noted.");
        sb.AppendLine($"plan-hash fingerprint of this code over all worlds and scenarios: {Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint.ToString()))).ToLowerInvariant()}");
        sb.AppendLine("Limits: a simulation of the selector and of the volume counting on synthetic scenarios, not a physiological outcome. A larger cover is not a demonstrated hypertrophy benefit. Hypothetical values are placeholders.");
        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }
}

public sealed class Delivery2EvaluationTests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "delivery-2", "EVALUATION-DELIVERY-2.txt");

    [Fact]
    public void TheEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var first = Delivery2Evaluation.Report();
        var other = Environment.GetEnvironmentVariable("TRAZO_DELIVERY2_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DELIVERY2_WRITE") == "1") { Directory.CreateDirectory(Path.GetDirectoryName(Path_)!); File.WriteAllText(Path_, first); return; }
        Assert.True(File.Exists(Path_), "EVALUATION-DELIVERY-2.txt is missing: run once with TRAZO_DELIVERY2_WRITE=1");
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void NothingMovesWithoutARelationOutsideTheListsAndNoWorldHasAnErrorOfTheRole()
    {
        var text = Delivery2Evaluation.Report();
        Assert.Contains("with no relation outside the lists: 0; in the three legacy-coefficient worlds: 0", text);
        Assert.All(text.Split('\n').Where(l => l.Length > 60 && char.IsLetter(l[0]) && l.Contains("  ") && (l.StartsWith("S0.") || l.StartsWith("P9") || l.StartsWith("Z") || l.StartsWith("M "))),
            l => Assert.Equal("0", l.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^3]));   // the V-O10 column: errors of the role in every hypothetical world
    }
}
