using System.Text.RegularExpressions;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Infrastructure.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.F9;

/// <summary>F9.2: the production consumer of the objective rule. With the legacy configuration the generator is called exactly as before; with the candidate it is steered, deterministically, through the neutral seam.</summary>
public sealed class F9ConsumerTests : F9Base
{
    private static IReadOnlyList<SeqScenarioRef> Scenarios() =>
        Sequential.SeqRunner.Battery().Where(s => s.Family is "ref-grid" or "ref-extra-seed" or "ref-declared-lifts").Take(24).Select(s => new SeqScenarioRef(s.Name, s.Profile, s.Seed)).ToArray();

    private sealed record SeqScenarioRef(string Name, PlanProfile Profile, int Seed);

    private async Task<(string Hash, EngineSnapshot Candidate)> PublishedCandidateAsync()
    {
        await LegacyReadyAsync();
        var report = await PublishAsync();
        Assert.True(report.Accepted, string.Join("; ", report.Findings));
        var candidate = await WithToolsAsync((_, service, _, _) => service.VerifyConfigurationAsync(2));
        return (report.ManifestHash!, candidate);
    }

    private async Task<string> WithoutObserverAsync(PlanProfile profile, int seed)
    {
        using var db = Fixture.NewContext();
        var snapshot = await SnapshotAsync();
        var candidates = ExerciseCandidateMapper.Map(await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking(db.ExerciseCatalog)), snapshot.Context).Candidates;
        return System.Text.RegularExpressions.Regex.Replace(System.Text.Json.JsonSerializer.Serialize(MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), candidates)),
            @"catalogVersion\\u0022:\\u0022[^\\]+\\u0022", "catalogVersion\\u0022:\\u0022-\\u0022");
    }

    [Fact]
    public async Task WithTheLegacyConfigurationTheGeneratorIsCalledWithNoSteeringAndTheSerializedPlanIsIdentical()
    {
        await LegacyReadyAsync();
        var snapshot = await SnapshotAsync();
        Assert.Null(snapshot.Context.Objective);
        var checkedScenarios = 0;
        foreach (var scenario in Scenarios())
        {
            Assert.Equal(await WithoutObserverAsync(scenario.Profile, scenario.Seed), await GenerateAsync(snapshot, scenario.Profile, scenario.Seed));
            checkedScenarios++;
        }
        Assert.True(checkedScenarios >= 20);
    }

    [Fact]
    public async Task APublishedButInactiveCandidateChangesNoPlan()
    {
        await LegacyReadyAsync();
        var before = new List<string>();
        foreach (var scenario in Scenarios().Take(8)) before.Add(await GenerateAsync(await SnapshotAsync(), scenario.Profile, scenario.Seed));
        Assert.True((await PublishAsync()).Accepted);
        var after = new List<string>();
        foreach (var scenario in Scenarios().Take(8)) after.Add(await GenerateAsync(await SnapshotAsync(), scenario.Profile, scenario.Seed));
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task TheCandidateCanBeResolvedAndExercisedInIsolationWithoutBeingInForce()
    {
        var (hash, candidate) = await PublishedCandidateAsync();
        Assert.Equal((2, 1, 1), (candidate.Stamp.ConfigId, candidate.Stamp.PriorityModel, candidate.Stamp.ContributionSet));
        Assert.Equal(hash, candidate.Stamp.ManifestHash);
        Assert.Equal(nameof(ConfigSource.Shadow), candidate.Stamp.Source);
        Assert.NotNull(candidate.Context.Objective);
        Assert.Equal(1, (await SnapshotAsync()).Stamp.ConfigId);   // the one in force never changed
        Assert.Single(await LogAsync());
    }

    [Fact]
    public async Task TheCandidateIsDeterministicSteersSomePlansAndNeverBreaksAGeneration()
    {
        var (_, candidate) = await PublishedCandidateAsync();
        var legacy = await SnapshotAsync();
        var differing = 0;
        foreach (var scenario in Scenarios())
        {
            var first = await GenerateAsync(candidate, scenario.Profile, scenario.Seed);
            Assert.Equal(first, await GenerateAsync(candidate, scenario.Profile, scenario.Seed));
            Assert.DoesNotContain("\"Succeeded\":false", first);
            if (first != await GenerateAsync(legacy, scenario.Profile, scenario.Seed)) differing++;
        }
        Assert.True(differing > 0, "the rule changed no plan of the battery: it would not be consumed at all");
    }

    [Fact]
    public async Task EveryExerciseTheCandidateChoosesIsOneTheGeneratorOffered()
    {
        var (_, candidate) = await PublishedCandidateAsync();
        using var db = Fixture.NewContext();
        var catalog = ExerciseCandidateMapper.Map(await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking(db.ExerciseCatalog)), candidate.Context).Candidates;
        var byId = catalog.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        foreach (var scenario in Scenarios().Take(10))
        {
            var steering = candidate.Context.Objective!.Steering(scenario.Profile.Goal.ToString(), scenario.Seed, catalog, null, null);
            var generation = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), catalog, observer: steering);
            Assert.True(generation.Succeeded);
            // The seam gives the rule only what survived every hard filter; whatever it answered, the plan holds only exercises of the catalog the profile allows.
            var used = generation.Sessions.SelectMany(s => Regex.Matches(s.PrescriptionJson, "\"exerciseId\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase).Select(m => m.Groups[1].Value)).ToArray();
            Assert.NotEmpty(used);
            Assert.All(used, id => Assert.Contains(id, byId.Keys));
            Assert.All(steering.Outcomes.Where(o => o.Selected is not null), o => Assert.Contains(o.Selected!, byId.Keys));
        }
    }

    [Fact]
    public async Task ARuleTheEngineDoesNotKnowIsNeverAppliedAndNeverReplacedByTheLegacyOne()
    {
        await LegacyReadyAsync();
        var unknown = new SelectionRuleContent("f9-future-rule", "0.42.0", new Dictionary<string, string>());
        await ExecuteSqlAsync($"INSERT INTO engine_selection_rules (\"Version\", \"ContentJson\", \"ContentHash\", \"PublishedAt\", \"Note\") VALUES (1, {unknown.ToCanonicalJson()}, {unknown.Hash()}, '2026-12-23 00:00:00', 'forged')");
        var manifest = new EngineConfigManifest(2, 1, 1, 0, 1, "0.42.0", 1, "selection");
        await ExecuteSqlAsync($"INSERT INTO engine_configs (\"ConfigId\", \"SchemaVersion\", \"ContributionSet\", \"PriorityModel\", \"SelectionRule\", \"EngineMin\", \"ParentConfigId\", \"ChangeKind\", \"ConfigHash\", \"CreatedAt\", \"AuthorRole\", \"Note\") VALUES (2, 1, 1, 0, 1, '0.42.0', 1, 'selection', {manifest.Hash()}, '2026-12-23 00:00:00', 'owner', 'forged')");
        var failure = await Assert.ThrowsAsync<EngineConfigurationUnavailableException>(() => WithToolsAsync((_, service, _, _) => service.VerifyConfigurationAsync(2)));
        Assert.Equal(EngineConfigFailure.Incompatible, failure.Failure);
    }

    [Fact]
    public async Task AModelWithObjectivePrioritiesUnderTheLegacyRuleIsRefused()
    {
        await LegacyReadyAsync();
        Assert.True((await PublishAsync()).Accepted);
        var manifest = new EngineConfigManifest(3, 1, 1, 1, 0, "0.42.0", 1, "priorities");
        await ExecuteSqlAsync($"INSERT INTO engine_configs (\"ConfigId\", \"SchemaVersion\", \"ContributionSet\", \"PriorityModel\", \"SelectionRule\", \"EngineMin\", \"ParentConfigId\", \"ChangeKind\", \"ConfigHash\", \"CreatedAt\", \"AuthorRole\", \"Note\") VALUES (3, 1, 1, 1, 0, '0.42.0', 1, 'priorities', {manifest.Hash()}, '2026-12-23 00:00:00', 'owner', 'forged')");
        var failure = await Assert.ThrowsAsync<EngineConfigurationUnavailableException>(() => WithToolsAsync((_, service, _, _) => service.VerifyConfigurationAsync(3)));
        Assert.Equal(EngineConfigFailure.Incompatible, failure.Failure);
    }

    // ---- the seam, as source

    [Fact]
    public void EveryGeneratorCallOfThePlanServiceIsSteeredByTheSnapshotOfItsOperationOrNotAtAll()
    {
        var folder = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src", "Trazo.Infrastructure", "Planning");
        var files = Directory.GetFiles(folder, "TrainingPlanService*.cs");
        var text = string.Concat(files.Select(File.ReadAllText));
        var calls = Regex.Matches(text, @"MesocycleGenerator\.Generate\(").Count;
        var steered = Regex.Matches(text, @"observer:\s*(\(await ObjectiveSteeringAsync\(|steering\(\))").Count;
        Assert.Equal(calls, steered);
        // Nothing in the plan service names the set, the cells or the rule: it asks the snapshot for an ObjectiveSelection and nothing else.
        Assert.DoesNotContain("PriorityCandidate", text);
        Assert.DoesNotContain("EnginePriorityModels", text);
    }

    [Fact]
    public void TheGeneratorProjectKnowsNothingOfTheRuleAndTheApplicationDoesNotReachTheDatabase()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        foreach (var file in Directory.GetFiles(Path.Combine(root, "src", "Trazo.Training"), "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("PriorityCandidate", text);
            Assert.DoesNotContain("ObjectiveSteering", text);
        }
        foreach (var file in Directory.GetFiles(Path.Combine(root, "src", "Trazo.Application", "EngineConfig"), "Objective*.cs"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("DbContext", text);
            Assert.DoesNotContain("Microsoft.EntityFrameworkCore", text);
        }
    }
}
