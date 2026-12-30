using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Engine;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>The stored configuration: publishing, immutability, the seeder that cannot touch it, and how history finds its configuration.</summary>
public sealed class EngineConfigStoreTests : IDisposable
{
    // The sealed legacy configuration is the seed of engine 0.42.0 (seed hash 474f225e...). If the seed's coefficients, priorities or lift
    // specificity change, these change, and this test fails: that change needs a NEW configuration (never a silent edit of this one).
    private const string LegacySetHash = "caafb98f4ffe57453252cb3a29d81a2dfe8b2200de9615655e979255963c9aa7";
    private const string LegacyModelHash = "ce613643ff65d11a8c1f503a2e193a85da0659aeaca6bd401a2d745990833b09";
    private const string LegacyRuleHash = "d667a3a166a81adf82f5faaade8566f20e734e83802a9b8f33f067d2f12b6749";
    private const string LegacyManifestHash = "559d103d23cf0b13a6eb5240ba94fcbb7a036cac4915bf5e76b787d4ea8702e0";

    private readonly SetupFixture _fixture = new();
    private readonly string _seed = EngineConfigTestSupport.SeedFolder();
    private readonly FakeClock _clock = new(DateTimeOffset.Parse("2026-12-20T10:00:00Z"));

    public EngineConfigStoreTests()
    {
        using var db = _fixture.NewContext();
        ExerciseTestSchema.Create(db);
        EngineConfigTestSupport.CreateTables(db);
    }

    public void Dispose() => _fixture.Dispose();

    private sealed class FakeClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>What a first start does: the catalog is there (an installation that has been running; a new one is seeded first), then it is captured.</summary>
    private async Task<EnginePublishReport> PublishAsync(string? folder = null)
    {
        using (var probe = _fixture.NewContext())
            if (!await probe.ExerciseCatalog.AnyAsync()) await SeedCatalogAsync(folder);
        using var db = _fixture.NewContext();
        return await new EngineConfigPublisher(db, _clock, NullLogger<EngineConfigPublisher>.Instance).PublishLegacyAsync(folder ?? _seed);
    }

    /// <summary>The seeder as the application builds it: with the guard that protects what the configuration in force knows.</summary>
    private async Task SeedCatalogAsync(string? folder = null)
    {
        using var db = _fixture.NewContext();
        var guard = new EngineConfigService(new EngineConfigStore(db), _clock, NullLogger<EngineConfigService>.Instance);
        await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance, guard).SeedAsync(folder: folder ?? _seed);
    }

    /// <summary>A copy of the seed with one coefficient and one priority changed; nothing else.</summary>
    private string AlteredSeed()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"trazo-seed-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        var text = File.ReadAllText(Path.Combine(_seed, "exercise-catalog.json"));
        var entries = JsonSerializer.Deserialize<List<Dictionary<string, JsonElement>>>(text)!;
        // A secondary muscle that counted half a set now counts none (and is no longer an effective secondary): a legal seed with another coefficient.
        var first = entries.First(e => e["muscleContributions"].EnumerateObject().Any(p => p.Value.GetDecimal() == 0.5m)
            && e["muscleFunctions"].EnumerateObject().Count() == 0);
        var contributions = first["muscleContributions"].EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDecimal());
        var muscle = contributions.First(p => p.Value == 0.5m).Key;
        contributions[muscle] = 0m;
        first["effectiveSecondaryMuscles"] = JsonSerializer.SerializeToElement(
            first["effectiveSecondaryMuscles"].EnumerateArray().Select(m => m.GetString()).Where(m => m != muscle).ToArray());
        first["muscleContributions"] = JsonSerializer.SerializeToElement(contributions);
        first["selectionPriority"] = JsonSerializer.SerializeToElement(first["selectionPriority"].GetInt32() == 7 ? 8 : 7);
        File.WriteAllText(Path.Combine(folder, "exercise-catalog.json"), JsonSerializer.Serialize(entries));
        return folder;
    }

    // ---- the legacy content and the guard against drift of the seed

    [Fact]
    public async Task TheLegacyContentOfTheSeedIsValidAndMatchesTheSealedHashes()
    {
        var seed = await ExerciseSeed.LoadAsync(_seed);
        var (set, model, rule) = EngineConfigPublisher.LegacyContent(seed.Entries);
        var catalogIds = seed.Entries.Select(e => e.Id).ToHashSet();
        var activeIds = seed.Entries.Where(e => e.IsActive).Select(e => e.Id).ToHashSet();

        Assert.Empty(EngineConfigValidator.ContributionSet(set.ToCanonicalJson(), set.Hash(), catalogIds, activeIds));
        Assert.Empty(EngineConfigValidator.PriorityModel(model.ToCanonicalJson(), model.Hash(), catalogIds));
        Assert.Empty(EngineConfigValidator.Manifest(EngineConfigManifest.Legacy("0.42.0"), null, new HashSet<int> { 1 }, new HashSet<int> { 0 }, new HashSet<int> { 0 }));
        Assert.Equal(seed.Entries.Count, set.Exercises.Count);
        Assert.Equal(seed.Entries.Count, model.LegacyPriority.Count);
        Assert.Equal((155, 467, 14), (set.Exercises.Count, set.Exercises.Sum(e => e.Value.Count), model.LiftSpecificity.Count));

        Assert.Equal(LegacySetHash, set.Hash());
        Assert.Equal(LegacyModelHash, model.Hash());
        Assert.Equal(LegacyRuleHash, rule.Hash());
        Assert.Equal(LegacyManifestHash, EngineConfigManifest.Legacy("0.42.0").Hash());
    }

    [Fact]
    public void TheLegacyRuleSaysWhatTheCodeDoes()
    {
        var rule = SelectionRuleContent.Legacy("0.42.0");
        var finder = typeof(Trazo.Training.TrainingExerciseAlternativeFinder);
        Assert.Equal(rule.Parameters["poolPriorityWindow"],
            finder.GetField("PoolPriorityWindow", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetRawConstantValue()!.ToString());
        Assert.Equal(rule.Parameters["rotationPoolSize"],
            finder.GetField("RotationPoolSize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetRawConstantValue()!.ToString());
        Assert.Equal(rule.Parameters["tolerancePriorityPenalty"], Trazo.Application.Planning.ExerciseTolerance.PriorityPenalty.ToString());
        Assert.Equal("0.42.0", Trazo.Application.EngineConfig.EngineConfigManifest.LegacyEngineVersion);
    }

    // ---- publishing

    [Fact]
    public async Task PublishingWritesTheLegacyConfigurationOnceAndANewStartChangesNothing()
    {
        var first = await PublishAsync();
        Assert.Equal(["contribution set 1", "priority model 0", "selection rule 0", "configuration 1", "activation legacy-1-initial"], first.Inserted);
        Assert.False(first.HasDrift);

        _clock.Now = _clock.Now.AddDays(3);
        var second = await PublishAsync();
        Assert.Empty(second.Inserted);
        Assert.Equal(4, second.Verified.Count);

        using var db = _fixture.NewContext();
        var line = await db.EngineActivations.AsNoTracking().SingleAsync();
        Assert.Equal((1, "global", "system"), (line.ConfigId, line.Scope, line.ActorRole));
        Assert.Equal(DateTimeOffset.Parse("2026-12-20T10:00:00Z"), line.ActivatedAt);
    }

    [Fact]
    public async Task AStoredRowThatDiffersIsReportedAsDriftAndNeverRewritten()
    {
        await PublishAsync();
        using (var db = _fixture.NewContext())
            await db.Database.ExecuteSqlRawAsync("UPDATE engine_contribution_sets SET \"ContentHash\" = 'tampered' WHERE \"Version\" = 1");

        var report = await PublishAsync();
        Assert.Equal(["contribution set 1"], report.Drift);
        using var check = _fixture.NewContext();
        Assert.Equal("tampered", (await check.EngineContributionSets.AsNoTracking().SingleAsync()).ContentHash);
        await Assert.ThrowsAsync<InvalidDataException>(() => new EngineConfigStore(check).GetContributionSetAsync(1));
    }

    // ---- append-only

    [Fact]
    public async Task NothingPublishedCanBeChangedOrDeletedThroughTheApplication()
    {
        await PublishAsync();
        using var db = _fixture.NewContext();
        var set = await db.EngineContributionSets.SingleAsync();
        set.Note = "edited";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

        using var other = _fixture.NewContext();
        other.EngineActivations.Remove(await other.EngineActivations.SingleAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => other.SaveChangesAsync());

        using var again = _fixture.NewContext();
        again.EngineActivations.Add(new EngineActivation
        {
            ActivationId = "a2", ConfigId = 1, Scope = "global", ActivatedAt = DateTimeOffset.UtcNow, ActorRole = "superadmin", Reason = "test", Shadow = true
        });
        await again.SaveChangesAsync();
        Assert.Equal(2, await again.EngineActivations.CountAsync());
    }

    // ---- the seeder cannot touch the configuration

    [Fact]
    public async Task SeedingTwiceChangesNeitherTheCatalogNorTheConfiguration()
    {
        await PublishAsync();
        await SeedCatalogAsync();
        var before = await SnapshotAsync();
        await SeedCatalogAsync();
        await PublishAsync();
        Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    public async Task ASeedWithAChangedCoefficientChangesNeitherTheSealedConfigurationNorTheColumnsItCaches()
    {
        await PublishAsync();
        await SeedCatalogAsync();
        var sealedBefore = await SnapshotAsync();
        var columnsBefore = await EngineColumnsAsync();

        var altered = AlteredSeed();
        try
        {
            await SeedCatalogAsync(altered);                                  // a restart with a seed that says other numbers
            await PublishAsync(altered);
            Assert.Equal(sealedBefore, await SnapshotAsync());                // the sealed rows are exactly as they were
            Assert.Equal(columnsBefore, await EngineColumnsAsync());          // and so are the columns that cache them: the seeder held back
        }
        finally { Directory.Delete(altered, true); }
    }

    /// <summary>The three catalog columns the configuration governs, for every exercise.</summary>
    private async Task<string> EngineColumnsAsync()
    {
        using var db = _fixture.NewContext();
        return string.Join("|", (await db.ExerciseCatalog.AsNoTracking().OrderBy(e => e.Id).ToListAsync()).Select(e =>
            $"{e.Id}:{e.SelectionPriority}:{e.LiftSpecificity}:{string.Join(',', e.MuscleContributions.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value))}"));
    }

    [Fact]
    public async Task AfterSeedingTheCatalogMatchesTheSealedConfigurationExactly()
    {
        await PublishAsync();
        await SeedCatalogAsync();
        using var db = _fixture.NewContext();
        var store = new EngineConfigStore(db);
        var differences = EngineLegacyParity.Differences((await store.GetContributionSetAsync(1))!, (await store.GetPriorityModelAsync(0))!,
            (await db.ExerciseCatalog.AsNoTracking().ToListAsync()).Select(r => new CatalogEngineFields(r.Id, r.MuscleContributions, r.SelectionPriority, r.LiftSpecificity)));
        Assert.Empty(differences);
    }

    [Fact]
    public void TheSeederOnlyKnowsTheGuardAndOnlyThePublisherWritesTheLog()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var seeder = File.ReadAllText(Path.Combine(root, "src", "Trazo.Infrastructure", "Seeding", "ExerciseCatalogSeeder.cs"));
        // It may ask which rows are protected; it knows nothing of the store, the log or the publisher.
        Assert.DoesNotContain("Engine", seeder.Replace("IEngineFieldGuard", "").Replace("EngineFields", "").Replace("engineFields", "").Replace("EngineConfig;", ""));
        var writers = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}") && File.ReadAllText(f).Contains("EngineActivations.Add"))
            .Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        // F9.3: the legacy capture, and the operations a person runs from the console (validated, owner-bound, hash-bound).
        Assert.Equal(["EngineConfigOperations.cs", "EngineConfigPublisher.cs"], writers);
    }

    private async Task<string> SnapshotAsync()
    {
        using var db = _fixture.NewContext();
        return string.Join("|",
            (await db.EngineContributionSets.AsNoTracking().ToListAsync()).Select(s => $"S{s.Version}:{s.ContentHash}"),
            (await db.EnginePriorityModels.AsNoTracking().ToListAsync()).Select(s => $"M{s.Version}:{s.ContentHash}"),
            (await db.EngineSelectionRules.AsNoTracking().ToListAsync()).Select(s => $"R{s.Version}:{s.ContentHash}"),
            (await db.EngineConfigs.AsNoTracking().ToListAsync()).Select(s => $"C{s.ConfigId}:{s.ConfigHash}"),
            (await db.EngineActivations.AsNoTracking().ToListAsync()).Select(a => $"A{a.Id}:{a.ActivationId}:{a.ConfigId}"));
    }

    // ---- history resolved through the service

    [Fact]
    public async Task HistoryFindsItsConfigurationByStoredIdThenByDateAndNeverInventsOne()
    {
        await PublishAsync();                                                 // line "legacy-1-initial" at 2026-12-20T10:00Z
        using var db = _fixture.NewContext();
        var service = new EngineConfigService(new EngineConfigStore(db), _clock, NullLogger<EngineConfigService>.Instance);

        var stored = await service.ForRecordAsync(1, null);
        Assert.Equal(new ConfigResolution(1, ConfigSource.Stored), stored.Resolution);
        Assert.Equal(1, stored.Manifest!.ContributionSet);

        var before = await service.ForRecordAsync(null, DateTimeOffset.Parse("2026-11-28T00:00:00Z"));       // before the log existed
        Assert.Equal(ConfigSource.BeforeFirstActivation, before.Resolution.Source);
        Assert.Equal(1, before.Resolution.ConfigId);

        var exactlyAtTheLine = await service.ForRecordAsync(null, DateTimeOffset.Parse("2026-12-20T10:00:00Z"));
        Assert.Equal(ConfigSource.ResolvedByDate, exactlyAtTheLine.Resolution.Source);
        Assert.False(exactlyAtTheLine.Resolution.Exact);

        var lost = await service.ForRecordAsync(42, DateTimeOffset.Parse("2026-12-21T00:00:00Z"));
        Assert.Null(lost.Manifest);
        Assert.Equal(ConfigSource.NotReconstructible, lost.Resolution.Source);

        Assert.Equal(ConfigSource.NotReconstructible, (await service.ForRecordAsync(null, null)).Resolution.Source);
    }

    [Fact]
    public async Task WithAnEmptyLogTheCurrentConfigurationIsTheLegacyOneAndSaysItIsAFallback()
    {
        using var db = _fixture.NewContext();
        var service = new EngineConfigService(new EngineConfigStore(db), _clock, NullLogger<EngineConfigService>.Instance);
        var current = await service.CurrentAsync();
        Assert.Equal(ConfigSource.LegacyFallback, current.Resolution.Source);
        Assert.Equal((1, 0, 0), (current.Manifest!.ContributionSet, current.Manifest.PriorityModel, current.Manifest.SelectionRule));
    }
}
