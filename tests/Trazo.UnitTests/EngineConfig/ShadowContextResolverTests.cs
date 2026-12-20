using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Engine;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F5.3: the two snapshots of a shadow comparison, the configuration in force (A) and a published one named by the caller (B). A is what
/// <see cref="EngineConfigService.SnapshotAsync"/> answers; B goes through the same build; nothing is substituted and nothing is written.
/// </summary>
public sealed class ShadowContextResolverTests : LegacyCaptureBase
{
    private const string Exercise = "bench-press";

    private EngineConfigService Service(TrazoDbContext db) =>
        new(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, NullLogger<EngineConfigService>.Instance);

    private async Task PublishedAsync()
    {
        await SeedAndDivergeAsync();
        using var db = Fixture.NewContext();
        await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
    }

    /// <summary>Publishes configuration 2 with a different coefficient for one exercise, WITHOUT activating it (optionally with a shadow line in the log).</summary>
    private async Task PublishSecondAsync(decimal benchChest = 0.25m, bool shadowLine = false, bool addPriorityModel = false, string? hashOverride = null, int schema = -1, string engineMin = "0.42.0")
    {
        using var db = Fixture.NewContext();
        var store = new EngineConfigStore(db, new EngineConfigCache());
        var set1 = (await store.GetContributionSetAsync(1))!;
        var exercises = set1.Exercises.ToDictionary(e => e.Key, e => e.Value);
        exercises[Exercise] = new Dictionary<string, decimal> { ["Chest"] = benchChest };
        var set2 = new ContributionSetContent(exercises);
        var at = DateTimeOffset.UtcNow.AddMinutes(-1);
        db.EngineContributionSets.Add(new EngineContributionSet { Version = 2, ContentJson = set2.ToCanonicalJson(), ContentHash = set2.Hash(), ParentVersion = 1, Basis = "test", PublishedAt = at });
        var manifest = EngineConfigManifest.Legacy("0.42.0") with { ConfigId = 2, ContributionSet = 2, ParentConfigId = 1, ChangeKind = "coefficients", EngineMin = engineMin };
        if (schema >= 0) manifest = manifest with { SchemaVersion = schema };
        db.EngineConfigs.Add(new EngineConfigRow
        {
            ConfigId = 2, SchemaVersion = manifest.SchemaVersion, ContributionSet = 2, PriorityModel = 0, SelectionRule = 0, EngineMin = engineMin,
            ParentConfigId = 1, ChangeKind = "coefficients", ConfigHash = hashOverride ?? manifest.Hash(), CreatedAt = at, AuthorRole = "test"
        });
        if (shadowLine)
            db.EngineActivations.Add(new EngineActivation { ActivationId = "s2", ConfigId = 2, Scope = "global", ActivatedAt = at, ActorRole = "superadmin", Reason = "test", Shadow = true });
        await db.SaveChangesAsync();
        _ = addPriorityModel;
    }

    private async Task<ShadowSnapshotPair> PairAsync(int candidate)
    {
        using var db = Fixture.NewContext();
        return await Service(db).ShadowSnapshotsAsync(candidate);
    }

    private async Task<EngineConfigurationUnavailableException> FailureAsync(int candidate)
    {
        using var db = Fixture.NewContext();
        return await Assert.ThrowsAsync<EngineConfigurationUnavailableException>(() => Service(db).ShadowSnapshotsAsync(candidate));
    }

    private static IReadOnlyDictionary<string, decimal> Chest(EngineSnapshot s) =>
        s.Context.Contributions.Contributions(Exercise, new Dictionary<string, decimal>());

    // ---- the pair

    [Fact]
    public async Task ACandidateThatIsTheConfigurationInForceGivesTwoIdenticalContexts()
    {
        await PublishedAsync();
        var pair = await PairAsync(1);
        Assert.True(pair.SameConfiguration);
        Assert.Equal(pair.Active.Stamp.ManifestHash, pair.Candidate.Stamp.ManifestHash);
        Assert.Equal((pair.Active.Stamp.ConfigId, pair.Active.Stamp.ContributionSet, pair.Active.Stamp.PriorityModel, pair.Active.Stamp.SelectionRule),
            (pair.Candidate.Stamp.ConfigId, pair.Candidate.Stamp.ContributionSet, pair.Candidate.Stamp.PriorityModel, pair.Candidate.Stamp.SelectionRule));

        // Every exercise of the sealed content reads the same on both sides: coefficients, priority and lift specificity.
        using var db = Fixture.NewContext();
        var store = new EngineConfigStore(db, new EngineConfigCache());
        var set = (await store.GetContributionSetAsync(1))!;
        var none = new Dictionary<string, decimal>();
        foreach (var id in set.Exercises.Keys)
        {
            Assert.Equal(pair.Active.Context.Contributions.Contributions(id, none), pair.Candidate.Context.Contributions.Contributions(id, none));
            Assert.Equal(pair.Active.Context.Priorities.LegacyPriority(id, -1), pair.Candidate.Context.Priorities.LegacyPriority(id, -1));
            Assert.Equal(pair.Active.Context.Priorities.LiftSpecificity(id, "x"), pair.Candidate.Context.Priorities.LiftSpecificity(id, "x"));
        }
    }

    [Fact]
    public async Task APublishedConfigurationThatIsNotInForceKeepsItsOwnContentAndSealsItAsAShadow()
    {
        await PublishedAsync();
        await PublishSecondAsync(benchChest: 0.25m);
        var pair = await PairAsync(2);

        Assert.False(pair.SameConfiguration);
        Assert.Equal(1, pair.Active.Stamp.ConfigId);
        Assert.Equal(2, pair.Candidate.Stamp.ConfigId);
        Assert.Equal(2, pair.Candidate.Stamp.ContributionSet);
        Assert.Equal(nameof(ConfigSource.Activation), pair.Active.Stamp.Source);
        Assert.Equal(nameof(ConfigSource.Shadow), pair.Candidate.Stamp.Source);
        Assert.Equal(ConfigSource.Shadow, pair.Candidate.Resolution.Source);

        // Each side reads the content of its own sets and nothing of the other's.
        Assert.Equal(0.25m, Chest(pair.Candidate)["Chest"]);
        Assert.NotEqual(0.25m, Chest(pair.Active)["Chest"]);
        Assert.Single(Chest(pair.Candidate));
    }

    [Fact]
    public async Task TheActiveSideOfThePairIsTheSnapshotOfTheConfigurationInForce()
    {
        await PublishedAsync();
        await PublishSecondAsync();
        using var db = Fixture.NewContext();
        var service = Service(db);
        var alone = await service.SnapshotAsync();
        var pair = await service.ShadowSnapshotsAsync(2);
        Assert.Equal(alone.Stamp, pair.Active.Stamp);
        Assert.Equal(alone.Resolution, pair.Active.Resolution);
    }

    [Fact]
    public async Task ASnapshotOfTheConfigurationInForceIsNotAffectedByHavingAShadowCandidate()
    {
        await PublishedAsync();
        await PublishSecondAsync();
        using var db = Fixture.NewContext();
        var service = Service(db);
        var before = await service.SnapshotAsync();
        await service.ShadowSnapshotsAsync(2);
        var after = await service.SnapshotAsync();
        Assert.Equal(before.Stamp, after.Stamp);
        Assert.Equal(1, after.Stamp.ConfigId);
    }

    [Fact]
    public async Task AShadowLineInTheLogDoesNotMakeTheCandidateTheConfigurationInForce()
    {
        await PublishedAsync();
        await PublishSecondAsync(shadowLine: true);
        var pair = await PairAsync(2);
        Assert.Equal(1, pair.Active.Stamp.ConfigId);
        Assert.Equal(2, pair.Candidate.Stamp.ConfigId);
    }

    // ---- nothing is substituted

    [Theory]
    [InlineData(99)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ACandidateThatDoesNotExistIsAnErrorAndNeverAnotherConfiguration(int candidate)
    {
        await PublishedAsync();
        var failure = await FailureAsync(candidate);
        Assert.Equal(EngineConfigFailure.Missing, failure.Failure);
        Assert.Equal(candidate, failure.ConfigId);
    }

    [Fact]
    public async Task ACandidateWithATamperedManifestIsCorruptAndNotSubstituted()
    {
        await PublishedAsync();
        await PublishSecondAsync(hashOverride: new string('0', 64));
        var failure = await FailureAsync(2);
        Assert.Equal(EngineConfigFailure.Corrupt, failure.Failure);
        Assert.Equal(2, failure.ConfigId);
    }

    [Fact]
    public async Task ACandidateOfAnotherSchemaOrNeedingANewerEngineIsIncompatible()
    {
        await PublishedAsync();
        await PublishSecondAsync(schema: EngineConfigManifest.CurrentSchemaVersion + 1);
        Assert.Equal(EngineConfigFailure.Incompatible, (await FailureAsync(2)).Failure);
    }

    [Fact]
    public async Task ACandidateNeedingANewerEngineIsIncompatible()
    {
        await PublishedAsync();
        await PublishSecondAsync(engineMin: "99.0.0");
        Assert.Equal(EngineConfigFailure.Incompatible, (await FailureAsync(2)).Failure);
    }

    [Fact]
    public async Task ACandidateWhoseContributionSetWasNotSealedIsMissing()
    {
        await PublishedAsync();
        await PublishSecondAsync();
        await ExecuteAsync("DELETE FROM engine_contribution_sets WHERE \"Version\" = 2");
        var failure = await FailureAsync(2);
        Assert.Equal(EngineConfigFailure.Missing, failure.Failure);
        Assert.Contains("contribution set 2", failure.Message);
    }

    [Fact]
    public async Task AFailureOfTheConfigurationInForceIsAnErrorEvenWithAHealthyCandidate()
    {
        await PublishedAsync();
        await PublishSecondAsync();
        await ExecuteAsync("UPDATE engine_configs SET \"ConfigHash\" = 'tampered' WHERE \"ConfigId\" = 1");
        var failure = await FailureAsync(2);
        Assert.Equal(EngineConfigFailure.Corrupt, failure.Failure);
        Assert.Equal(1, failure.ConfigId);
    }

    // ---- nothing is written

    [Fact]
    public async Task ResolvingThePairWritesNothing()
    {
        await PublishedAsync();
        await PublishSecondAsync(shadowLine: true);
        async Task<(int, int, int, int, int)> CountsAsync()
        {
            using var db = Fixture.NewContext();
            return (await db.EngineConfigs.CountAsync(), await db.EngineActivations.CountAsync(), await db.EngineContributionSets.CountAsync(),
                await db.EnginePriorityModels.CountAsync(), await db.EngineConfigs.CountAsync(c => c.ConfigId == 2));
        }
        var before = await CountsAsync();
        await PairAsync(2);
        await PairAsync(1);
        Assert.Equal(before, await CountsAsync());
    }

    [Fact]
    public async Task ACancelledResolutionIsACancellationAndNotAConfigurationFailure()
    {
        await PublishedAsync();
        using var db = Fixture.NewContext();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service(db).ShadowSnapshotsAsync(1, ct: cancelled.Token));
    }

    // ---- the pair has no consumer yet, and the one resolution of the service is untouched

    [Fact]
    public async Task OnlyTheResolverItselfAsksForAPairAndNothingReadsTheCatalogOrTheLiveColumnsThere()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var users = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains(".ShadowSnapshotsAsync(")).Select(Path.GetFileName).ToList();
        Assert.Equal(["OfflineShadowService.cs"], users);       // F5.3 adds the resolver; its only caller is the offline adapter of F5.4

        var service = File.ReadAllText(Path.Combine(root, "src", "Trazo.Infrastructure", "EngineConfig", "EngineConfigService.cs"));
        var body = service[service.IndexOf("public async Task<ShadowSnapshotPair>", StringComparison.Ordinal)..];
        body = body[..body.IndexOf("private async Task<EngineSnapshot> GuardedAsync", StringComparison.Ordinal)];
        Assert.DoesNotContain("EngineContext.Live", body);
        Assert.DoesNotContain("CatalogFacts", body);
        Assert.DoesNotContain("LegacyFallback", body);
        Assert.DoesNotContain("SaveChanges", body);
        Assert.Equal(1, Regex.Matches(body, @"BuildSnapshotAsync\(").Count);   // the candidate is built by the same code as the one in force
        await Task.CompletedTask;
    }

    private async Task ExecuteAsync(string sql)
    {
        using var db = Fixture.NewContext();
        await db.Database.ExecuteSqlRawAsync(sql);
    }
}
