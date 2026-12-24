using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Application.Catalog;
using Trazo.Infrastructure.Seeding;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.Sequential;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// Delivery 3 (catalog and scale), measured in isolation. D is the catalog column with decimal values (hypothetical, in an experimental copy of the catalog; the real catalog is not touched) admitted through the real
/// catalog validator, then read by the engine through a set built from that column, on the same 134 scenarios as the earlier evaluations. A is the legacy code (plan hashes of #429). Hypothetical values are placeholders.
/// </summary>
internal static class Delivery3Evaluation
{
    private static string Hash8(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..8].ToLowerInvariant();
    private static readonly decimal[] OldQuarters = [0m, 0.25m, 0.5m, 0.75m, 1m];

    /// <summary>The catalog rule before delivery 3, for contrast: quarters only, a primary counts a whole set (zero in cardio), a secondary counts less than a whole set.</summary>
    private static bool OldRuleAccepts(Trazo.Domain.Training.ExerciseCatalogItem item)
    {
        var cardio = item.MovementPattern == "Cardio";
        foreach (var (muscle, value) in item.MuscleContributions)
        {
            if (!OldQuarters.Contains(value)) return false;   // the effective-secondary list rule is common to both rules and is checked by the validator itself
            if (item.PrimaryMuscles.Contains(muscle) && value != 1m && !(cardio && value == 0m)) return false;
            if (!item.PrimaryMuscles.Contains(muscle) && value >= 1m) return false;
        }
        return true;
    }

    public static string Report()
    {
        var previous = Delivery1Evaluation.Previous();
        var worlds = DecimalContributionStudy.Worlds();
        var scenarios = SeqRunner.Battery().ToList();
        var sb = new StringBuilder();
        sb.AppendLine("DECIMAL CONTRIBUTIONS, DELIVERY 3: the catalog column admits the tenths (isolated evaluation; experimental catalog copies with hypothetical values, the real catalog is not touched)");
        sb.AppendLine($"scenarios={scenarios.Count} worlds={worlds.Count} exercises per world={worlds[0].Items.Count}");
        sb.AppendLine("columns: new = exercises the catalog validator admits now; old = the ones the catalog rule of before delivery 3 admitted; refused-new = refused now (with the first reason in the section below);");
        sb.AppendLine("dP = plans that differ from the legacy code (hashes of #429) when the engine reads a set built from that column; a non-zero dP only where a relation sits outside the lists (V-X, delivery 2).");
        sb.AppendLine();
        sb.AppendLine($"{"world",-22}{"new",6}{"old",6}{"refused-new",12}{"dP",6}");
        var firstReasons = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var legacyRefusedNew = 0;
        foreach (var w in worlds)
        {
            int accepted = 0, oldAccepted = 0, refused = 0;
            foreach (var item in w.Items)
            {
                var validation = ExerciseMetadataValidator.Validate(ExerciseSeedReportService.Metadata(item));
                var contributionErrors = (validation.Errors.GetValueOrDefault("muscleContributions") ?? []).Concat(validation.Errors.GetValueOrDefault("effectiveSecondaryMuscles") ?? []).ToArray();
                if (contributionErrors.Length == 0) accepted++; else { refused++; firstReasons.TryAdd(w.Name, $"{item.Id}: {contributionErrors[0]}"); }
                if (OldRuleAccepts(item)) oldAccepted++;
            }
            int dP = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                var plan = DecimalContributionStudy.Generate(scenarios[i], w.Candidates);
                if (previous.TryGetValue((w.Name, i), out var before) && before != Hash8(plan is null ? "none" : plan.Key)) dP++;
            }
            if (w.Name is "A current" or "B representation only") legacyRefusedNew += refused;
            sb.AppendLine($"{w.Name,-22}{accepted,6}{oldAccepted,6}{refused,12}{dP,6}");
        }
        sb.AppendLine();
        sb.AppendLine("first refusal of each world that has one (the catalog still protects its own invariants):");
        foreach (var (world, reason) in firstReasons) sb.AppendLine($"   {world}: {reason}");
        sb.AppendLine();
        sb.AppendLine($"exercises of the two legacy-coefficient worlds refused by the new catalog rule: {legacyRefusedNew}");
        sb.AppendLine("world 'D F12.3 only' is the one documented proposal (seated-calf-raise, Calves 1.0 to 0.7, a primary below a whole set): the old catalog rule refused it, the new one admits it, the role stays primary.");
        sb.AppendLine("world 'Z set only' states relations the catalog's lists do not count: the catalog refuses 122 of its exercises (its effective-secondary list must equal the muscles that count), so such a relation can only be written in a set (V-X, delivery 2), never in the column.");
        sb.AppendLine("reading: the current catalog (0, 0.5, 1) is admitted exactly as before; the hypothetical secondaries and principals of the decimal worlds, which the old catalog rule refused, are admitted now when they keep the catalog's own invariants");
        sb.AppendLine("(the effective-secondary list equals the muscles that count, a primary takes part, a coefficient names a muscle of the exercise). Plans are those of delivery 2 for the same set: the column is the origin of a set and the engine reads the set (D-1).");
        sb.AppendLine("Limits: values are hypothetical; admitting a value is not approving it; no set is built, sealed or activated by this evaluation.");
        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }
}

public sealed class Delivery3EvaluationTests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "delivery-3", "EVALUATION-DELIVERY-3.txt");

    [Fact]
    public void TheEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var first = Delivery3Evaluation.Report();
        var other = Environment.GetEnvironmentVariable("TRAZO_DELIVERY3_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DELIVERY3_WRITE") == "1") { Directory.CreateDirectory(Path.GetDirectoryName(Path_)!); File.WriteAllText(Path_, first); return; }
        Assert.True(File.Exists(Path_), "EVALUATION-DELIVERY-3.txt is missing: run once with TRAZO_DELIVERY3_WRITE=1");
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void TheCurrentCatalogIsAdmittedAsBeforeAndTheLegacyPlansDoNotMove()
    {
        var text = Delivery3Evaluation.Report();
        Assert.Contains("refused by the new catalog rule: 0", text);
        foreach (var line in text.Split('\n').Where(l => l.StartsWith("A current") || l.StartsWith("B representation")))
        {
            var cells = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(cells[^3], cells[^4]);     // new == old
            Assert.Equal("0", cells[^1]);           // dP == 0
        }
    }
}
