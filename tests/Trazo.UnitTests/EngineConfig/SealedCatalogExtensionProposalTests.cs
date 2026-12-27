using System.Text;
using System.Text.Json;
using Xunit;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Seeding;
using Trazo.UnitTests.Planning;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// Evidence for the proposal that follows the failed deployment of 27 December 2026. It seals, publishes and activates NOTHING: it builds both contents in memory.
/// The reference of configuration 1 is the engine columns of the seed of the release that was in production when it was captured
/// (<c>Reference/sealed-1-reference.json</c>); the real captured hashes come from the production dry run and must be compared with the ones this test prints.
/// Set TRAZO_SEAL_PROPOSAL_REPORT_DIR to write the full report.
/// </summary>
public sealed class SealedCatalogExtensionProposalTests
{
    private static readonly string[] AddedIds = ["dumbbell-pullover", "seated-dumbbell-overhead-tricep-extension"];

    private static LegacyCapture Reference()
    {
        var path = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "tests", "Trazo.UnitTests", "EngineConfig", "Reference", "sealed-1-reference.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var rows = doc.RootElement.GetProperty("exercises").EnumerateArray().Select(e => new CapturedRow(
            e.GetProperty("id").GetString()!, e.GetProperty("isActive").GetBoolean(),
            e.GetProperty("muscleContributions").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDecimal()),
            e.GetProperty("selectionPriority").GetInt32(),
            e.TryGetProperty("liftSpecificity", out var lift) && lift.ValueKind == JsonValueKind.String ? lift.GetString()! : "")).ToList();
        return EngineLegacyCapture.From(rows);
    }

    private static async Task<LegacyCapture> CurrentSeedAsync()
    {
        var seed = await ExerciseSeed.LoadAsync(EngineConfigTestSupport.SeedFolder());
        return EngineLegacyCapture.From(seed.Entries.Select(e => new CapturedRow(e.Id, e.IsActive,
            (e.MuscleContributions ?? new Dictionary<string, decimal>()).ToDictionary(p => p.Key, p => p.Value), e.SelectionPriority, e.LiftSpecificity ?? "")));
    }

    private static EngineContext Context(LegacyCapture c) => new(new SealedContributionProvider(c.Set), new SealedPriorityProvider(c.Model));

    [Fact]
    public async Task TheFailureOfTheDeploymentIsReproducedWithConfiguration1AndTheCurrentCatalog()
    {
        var one = Reference();
        Assert.True(one.Accepted);
        Assert.Equal(153, one.Rows);
        var report = EngineFunctionalCheck.Run(RealCatalog.Items(), Context(one));
        Assert.False(report.Passed);
        Assert.Contains(report.Results, r => r.Name == "contribution-provider-covers-catalog" && !r.Passed && r.Detail.StartsWith("152/153"));
        Assert.Contains(report.Results, r => r.Name == "priority-provider-covers-catalog" && !r.Passed && r.Detail.StartsWith("152/153"));
        Assert.Equal(2, report.Results.Count(r => !r.Passed));
    }

    [Fact]
    public async Task TheProposalKeepsEveryExistingValueExactlyAndOnlyAddsTheTwoDeliberateExercises()
    {
        var one = Reference();
        var two = await CurrentSeedAsync();
        Assert.True(two.Accepted);

        Assert.Equal(AddedIds.Order(StringComparer.Ordinal), two.Set.Exercises.Keys.Except(one.Set.Exercises.Keys).Order(StringComparer.Ordinal));
        Assert.Empty(one.Set.Exercises.Keys.Except(two.Set.Exercises.Keys));
        foreach (var (id, values) in one.Set.Exercises)
            Assert.Equal(EngineCanonical.Object(values.Select(v => new KeyValuePair<string, string>(v.Key, EngineCanonical.Number(v.Value)))),
                EngineCanonical.Object(two.Set.Exercises[id].Select(v => new KeyValuePair<string, string>(v.Key, EngineCanonical.Number(v.Value)))));
        foreach (var (id, priority) in one.Model.LegacyPriority) Assert.Equal(priority, two.Model.LegacyPriority[id]);
        foreach (var (id, lift) in one.Model.LiftSpecificity) Assert.Equal(lift, two.Model.LiftSpecificity[id]);
        Assert.Equal(AddedIds.Order(StringComparer.Ordinal), two.Model.LegacyPriority.Keys.Except(one.Model.LegacyPriority.Keys).Order(StringComparer.Ordinal));
        Assert.Empty(two.Set.States ?? new Dictionary<string, IReadOnlyDictionary<string, ContributionDeclaration>>());
        Assert.NotEqual(one.Set.Hash(), two.Set.Hash());
    }

    [Fact]
    public async Task TheProposalCoversTheWholeCatalogAndPassesTheFullSmoke()
    {
        var two = await CurrentSeedAsync();
        var items = RealCatalog.Items();
        Assert.Equal(153, items.Count);
        var report = EngineFunctionalCheck.Run(items, Context(two));
        Assert.True(report.Passed, string.Join("; ", report.Results.Where(r => !r.Passed).Select(r => $"{r.Name}: {r.Detail}")));
        Assert.Equal(19, report.Results.Count);
        Assert.Contains(report.Results, r => r.Name == "contribution-provider-covers-catalog" && r.Detail.StartsWith("153/153"));
        Assert.Contains(report.Results, r => r.Name == "priority-provider-covers-catalog" && r.Detail.StartsWith("153/153"));
    }

    [Fact]
    public async Task TheContentIsReproducible()
    {
        var a = await CurrentSeedAsync();
        var b = await CurrentSeedAsync();
        Assert.Equal(a.Set.Hash(), b.Set.Hash());
        Assert.Equal(a.Model.Hash(), b.Model.Hash());
        var (set, model, _) = EngineConfigPublisher.LegacyContent((await ExerciseSeed.LoadAsync(EngineConfigTestSupport.SeedFolder())).Entries);
        Assert.Equal(a.Set.Hash(), set.Hash());
        Assert.Equal(a.Model.Hash(), model.Hash());
    }

    [Fact]
    public async Task TheTwoAdditionsAreStatedWithoutInventingEvidence()
    {
        var two = await CurrentSeedAsync();
        // Seated overhead extension: one set for the triceps and nothing else stated. Pullover (inactive): one set for the lats, chest and triceps listed at 0.
        Assert.Equal(new Dictionary<string, decimal> { ["Triceps"] = 1m }, two.Set.Exercises["seated-dumbbell-overhead-tricep-extension"].ToDictionary(p => p.Key, p => p.Value));
        Assert.Equal(new Dictionary<string, decimal> { ["Lats"] = 1m, ["Chest"] = 0m, ["Triceps"] = 0m }, two.Set.Exercises["dumbbell-pullover"].ToDictionary(p => p.Key, p => p.Value));
        Assert.Equal(50, two.Model.LegacyPriority["seated-dumbbell-overhead-tricep-extension"]);
        Assert.Equal(50, two.Model.LegacyPriority["dumbbell-pullover"]);
    }

    [Fact]
    public async Task ReportIsWrittenWhenAsked()
    {
        var folder = Environment.GetEnvironmentVariable("TRAZO_SEAL_PROPOSAL_REPORT_DIR");
        if (string.IsNullOrWhiteSpace(folder)) return;
        var one = Reference(); var two = await CurrentSeedAsync();
        var sb = new StringBuilder();
        sb.AppendLine("Reference of configuration 1 (seed of release 4fd8348d78e3, 153 exercises, 152 active)");
        sb.AppendLine($"  contribution set hash {one.Set.Hash()}");
        sb.AppendLine($"  priority model hash   {one.Model.Hash()}");
        sb.AppendLine("Proposal (current seed, 155 exercises, 153 active)");
        sb.AppendLine($"  contribution set hash {two.Set.Hash()}");
        sb.AppendLine($"  priority model hash   {two.Model.Hash()}");
        sb.AppendLine("Added to the contribution set and to the priority model:");
        foreach (var id in AddedIds)
            sb.AppendLine($"  + {id}: {string.Join(", ", two.Set.Exercises[id].Select(v => $"{v.Key}={EngineCanonical.Number(v.Value)}"))}; priority {two.Model.LegacyPriority[id]}; lift {(two.Model.LiftSpecificity.TryGetValue(id, out var l) ? l : "none")}");
        sb.AppendLine($"Changed existing values: 0 of {one.Set.Exercises.Count} exercises");
        sb.AppendLine($"Findings of the proposal: {string.Join(" | ", two.Findings.DefaultIfEmpty("none"))}");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "sealed-proposal.txt"), sb.ToString());
    }
}
