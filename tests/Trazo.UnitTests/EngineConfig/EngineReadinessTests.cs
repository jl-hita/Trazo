using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// Readiness of the engine over SYNTHETIC data (the repository seed on SQLite; never production data, never a person). It proves what
/// the code decides for each state of the configuration; it says nothing about how production behaves.
/// </summary>
public sealed class EngineReadinessTests : LegacyCaptureBase
{
    private const string ContributionsOfTheSeed = "60b27c64714571bff49ce0619361234c60773bb0fbc58c5047425e6508697424";
    private const string PrioritiesOfTheSeed = "8947d3031a4251edb38ae2e167fd96edf957481faf84b6a982a28d178f028772";

    private async Task PublishedAsync(bool diverge = true)
    {
        if (diverge) await SeedAndDivergeAsync();
        else
        {
            using var seedDb = Fixture.NewContext();
            await new ExerciseCatalogSeeder(seedDb, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        }
        using var db = Fixture.NewContext();
        await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
    }

    private async Task<EngineReadinessReport> CheckAsync(params (string Key, string Value)[] settings)
    {
        using var db = Fixture.NewContext();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value))).Build();
        var store = new EngineConfigStore(db, new EngineConfigCache());
        var service = new EngineConfigService(store, TimeProvider.System, NullLogger<EngineConfigService>.Instance);
        return await new EngineReadinessService(service, store, configuration, NullLogger<EngineReadinessService>.Instance).CheckAsync();
    }

    private async Task ExecuteAsync(string sql)
    {
        using var db = Fixture.NewContext();
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private async Task<(string Set, string Model)> LegacyHashesAsync()
    {
        using var db = Fixture.NewContext();
        var store = new EngineConfigStore(db, new EngineConfigCache());
        return ((await store.GetContributionSetAsync(1))!.Hash(), (await store.GetPriorityModelAsync(0))!.Hash());
    }

    private const string SetKey = EngineConfigPublisher.ExpectedSetHashKey;
    private const string ModelKey = EngineConfigPublisher.ExpectedModelHashKey;

    // ---- the valid configuration

    [Fact]
    public async Task AValidConfigurationIsReadyAndSaysWhatIsInForce()
    {
        await PublishedAsync();
        var report = await CheckAsync();
        Assert.True(report.Ready);
        Assert.Equal((1, 1, 0, 0), (report.Engine!.ConfigId, report.Engine.ContributionSet, report.Engine.PriorityModel, report.Engine.SelectionRule));
    }

    // ---- the policy for the expected hashes: absence is not verification

    [Fact]
    public async Task WithoutExpectedHashesTheEngineIsReadyButTheHashesAreReportedAsNotCheckedNeverAsMatched()
    {
        await PublishedAsync();
        Assert.Equal(ExpectedHashesState.NotConfigured, (await CheckAsync()).Engine!.ExpectedHashes);
        Assert.Equal(ExpectedHashesState.NotConfigured, (await CheckAsync((SetKey, " "), (ModelKey, ""))).Engine!.ExpectedHashes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("1")]
    [InlineData("yes")]
    [InlineData("on")]
    [InlineData("tru")]
    public async Task AnInvalidRequireSettingMakesReadinessFailEvenWithTheHashesConfigured(string value)
    {
        await PublishedAsync();
        var (set, model) = await LegacyHashesAsync();
        var report = await CheckAsync((EngineReadinessService.RequireExpectedHashesKey, value), (SetKey, set), (ModelKey, model));
        Assert.Equal(EngineReadinessReason.ExpectedHashesSettingInvalid, report.Reason);
        Assert.Equal("engine-configuration-expected-hashes-setting-invalid", report.Code);
        Assert.False(report.Ready);
    }

    [Theory]
    [InlineData("true", EngineReadinessReason.ExpectedHashesRequired)]
    [InlineData("TRUE", EngineReadinessReason.ExpectedHashesRequired)]
    [InlineData("True", EngineReadinessReason.ExpectedHashesRequired)]
    [InlineData("false", EngineReadinessReason.Ready)]
    [InlineData("FALSE", EngineReadinessReason.Ready)]
    public async Task EveryValidSpellingIsReadTheSameWay(string spelling, EngineReadinessReason expected)
    {
        await PublishedAsync();
        Assert.Equal(expected, (await CheckAsync((EngineReadinessService.RequireExpectedHashesKey, spelling))).Reason);
    }

    [Fact]
    public async Task AnEnvironmentThatRequiresTheHashesDoesNotAcceptTheirAbsenceNorHalfOfThem()
    {
        await PublishedAsync();
        var (set, model) = await LegacyHashesAsync();
        var none = await CheckAsync((EngineReadinessService.RequireExpectedHashesKey, "true"));
        Assert.Equal(EngineReadinessReason.ExpectedHashesRequired, none.Reason);
        var half = await CheckAsync((EngineReadinessService.RequireExpectedHashesKey, "true"), (SetKey, set));
        Assert.Equal(EngineReadinessReason.ExpectedHashesRequired, half.Reason);
        Assert.Equal(ExpectedHashesState.Partial, half.Engine!.ExpectedHashes);
        var both = await CheckAsync((EngineReadinessService.RequireExpectedHashesKey, "true"), (SetKey, set), (ModelKey, model));
        Assert.True(both.Ready);
        Assert.Equal(ExpectedHashesState.Matched, both.Engine!.ExpectedHashes);
    }

    [Fact]
    public async Task OnlyOneConfiguredHashIsCheckedAndIsPartialNotMatched()
    {
        await PublishedAsync();
        var (set, _) = await LegacyHashesAsync();
        var report = await CheckAsync((SetKey, set));
        Assert.True(report.Ready);
        Assert.Equal(ExpectedHashesState.Partial, report.Engine!.ExpectedHashes);
    }

    [Fact]
    public async Task MatchingHashesAreMatchedWhateverTheirCase()
    {
        await PublishedAsync();
        var (set, model) = await LegacyHashesAsync();
        var report = await CheckAsync((SetKey, set.ToUpperInvariant()), (ModelKey, $" {model} "));
        Assert.True(report.Ready);
        Assert.Equal(ExpectedHashesState.Matched, report.Engine!.ExpectedHashes);
    }

    [Fact]
    public async Task TheHashesOfTheRepositorySeedAreTheOnesReviewedInTheCaptureRehearsal()
    {
        // Synthetic: the seed alone, sealed here. It shows the two known values are the ones the code computes for the seed content; it does not show that production holds that content.
        await PublishedAsync(diverge: false);
        var report = await CheckAsync((SetKey, ContributionsOfTheSeed), (ModelKey, PrioritiesOfTheSeed));
        Assert.True(report.Ready);
        Assert.Equal(ExpectedHashesState.Matched, report.Engine!.ExpectedHashes);
    }

    [Fact]
    public async Task AWrongContributionHashIsNotReadyAndTheReportRevealsNeitherHash()
    {
        await PublishedAsync();
        var (_, model) = await LegacyHashesAsync();
        var report = await CheckAsync((SetKey, new string('a', 64)), (ModelKey, model));
        Assert.Equal(EngineReadinessReason.ContributionHashMismatch, report.Reason);
        Assert.False(report.Ready);
        Assert.DoesNotContain(new string('a', 64), report.Detail);
        Assert.DoesNotMatch("[0-9a-f]{64}", report.Detail!);
    }

    [Fact]
    public async Task AWrongPriorityHashIsNotReady()
    {
        await PublishedAsync();
        var (set, _) = await LegacyHashesAsync();
        var report = await CheckAsync((SetKey, set), (ModelKey, new string('b', 64)));
        Assert.Equal(EngineReadinessReason.PriorityHashMismatch, report.Reason);
        Assert.DoesNotMatch("[0-9a-f]{64}", report.Detail!);
    }

    // ---- what is wrong with the configuration

    [Fact]
    public async Task NothingSealedIsMissingNeverTheLiveCatalog()
    {
        await SeedAndDivergeAsync(); // a catalog exists, but nothing was sealed
        var report = await CheckAsync();
        Assert.Equal(EngineReadinessReason.Missing, report.Reason);
        Assert.Null(report.Engine);
    }

    [Fact]
    public async Task AnActivationOfAConfigurationThatDoesNotExistIsMissing()
    {
        await PublishedAsync();
        await ExecuteAsync($"INSERT INTO engine_activations (\"ActivationId\", \"ConfigId\", \"Scope\", \"ActivatedAt\", \"ActorRole\", \"Reason\", \"Shadow\") VALUES ('ghost', 7, 'global', '{DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss.fffffff}+00:00', 'superadmin', 'test', 0)");
        Assert.Equal(EngineReadinessReason.Missing, (await CheckAsync()).Reason);
    }

    [Fact]
    public async Task ASealedModelThatWasNeverPublishedIsMissing()
    {
        await PublishedAsync();
        await ExecuteAsync("DELETE FROM engine_priority_models");
        Assert.Equal(EngineReadinessReason.Missing, (await CheckAsync()).Reason);
    }

    [Fact]
    public async Task SealedContentThatDoesNotMatchItsHashIsCorrupt()
    {
        await PublishedAsync();
        await ExecuteAsync("UPDATE engine_contribution_sets SET \"ContentHash\" = 'tampered' WHERE \"Version\" = 1");
        Assert.Equal(EngineReadinessReason.Corrupt, (await CheckAsync()).Reason);
    }

    [Fact]
    public async Task AManifestThatDoesNotMatchItsHashIsCorrupt()
    {
        await PublishedAsync();
        await ExecuteAsync("UPDATE engine_configs SET \"ConfigHash\" = 'tampered' WHERE \"ConfigId\" = 1");
        Assert.Equal(EngineReadinessReason.Corrupt, (await CheckAsync()).Reason);
    }

    [Fact]
    public async Task ASchemaOrAnEngineVersionThisBuildDoesNotKnowIsIncompatible()
    {
        await PublishedAsync();
        await ExecuteAsync("UPDATE engine_configs SET \"SchemaVersion\" = 2 WHERE \"ConfigId\" = 1");
        Assert.Equal(EngineReadinessReason.Incompatible, (await CheckAsync()).Reason);
        await ExecuteAsync("UPDATE engine_configs SET \"SchemaVersion\" = 1, \"EngineMin\" = '9.0.0' WHERE \"ConfigId\" = 1");
        Assert.Equal(EngineReadinessReason.Incompatible, (await CheckAsync()).Reason);
    }

    [Fact]
    public async Task AStoreThatCannotBeReadIsUnavailable()
    {
        await PublishedAsync();
        await ExecuteAsync("DROP TABLE engine_activations");
        Assert.Equal(EngineReadinessReason.Unavailable, (await CheckAsync()).Reason);
    }

    [Fact]
    public async Task NoFailureIsEverReadyAndEveryCodeIsStable()
    {
        foreach (var reason in Enum.GetValues<EngineReadinessReason>())
        {
            var report = new EngineReadinessReport(reason, null);
            if (reason == EngineReadinessReason.Ready) { Assert.Equal("ready", report.Code); continue; }
            Assert.StartsWith("engine-configuration-", report.Code);
            Assert.False(report.Ready);
        }
        Assert.Equal(Enum.GetValues<EngineReadinessReason>().Length, Enum.GetValues<EngineReadinessReason>().Select(r => new EngineReadinessReport(r, null).Code).Distinct().Count());
        await Task.CompletedTask;
    }

    // ---- the pure decision over synthetic content (what a database cannot be made to hold)

    private static EngineSnapshot Snapshot(ContributionSetContent set, PriorityModelContent model, IMuscleContributionProvider? contributions = null, IExercisePriorityProvider? priorities = null) =>
        new(new EngineContext(contributions ?? new SealedContributionProvider(set), priorities ?? new SealedPriorityProvider(model)),
            new EngineConfigStamp(1, 1, 0, 0, "manifest", "Activation"),
            new ConfigResolution(1, ConfigSource.Activation));

    private static ContributionSetContent Set(params string[] ids) =>
        new(ids.ToDictionary(id => id, id => (IReadOnlyDictionary<string, decimal>)new Dictionary<string, decimal> { ["Chest"] = 1m }, StringComparer.Ordinal));

    private static PriorityModelContent Model(params string[] ids) =>
        new(ids.ToDictionary(id => id, _ => 50, StringComparer.Ordinal), new Dictionary<string, string>());

    private static readonly ExpectedHashes NoExpectation = new(null, null, false);

    [Fact]
    public void EmptyOrAsymmetricSealedDataIsIncomplete()
    {
        EngineReadinessReason Reason(ContributionSetContent set, PriorityModelContent model) =>
            EngineReadiness.Evaluate(Snapshot(set, model), set, model, set, model, NoExpectation).Reason;
        Assert.Equal(EngineReadinessReason.Incomplete, Reason(Set(), Model("a")));
        Assert.Equal(EngineReadinessReason.Incomplete, Reason(Set("a"), Model()));
        Assert.Equal(EngineReadinessReason.Incomplete, Reason(Set("a", "b"), Model("a")));
        Assert.Equal(EngineReadinessReason.Incomplete, Reason(Set("a"), Model("a", "b")));
        Assert.Equal(EngineReadinessReason.Ready, Reason(Set("a", "b"), Model("a", "b")));
    }

    private sealed class ThrowingProvider : IMuscleContributionProvider
    {
        public bool Covers(string exerciseId) => true;
        public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue) => throw new InvalidOperationException("boom");
    }

    private sealed class NotCoveringProvider : IMuscleContributionProvider
    {
        public bool Covers(string exerciseId) => false;
        public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue) => throw new NotSupportedException();
    }

    [Fact]
    public void AProviderThatCannotAnswerForAnExerciseOfTheConfigurationIsNotResolvable()
    {
        var set = Set("a"); var model = Model("a");
        Assert.Equal(EngineReadinessReason.ProviderUnresolvable,
            EngineReadiness.Evaluate(Snapshot(set, model, new ThrowingProvider()), set, model, set, model, NoExpectation).Reason);
        Assert.Equal(EngineReadinessReason.ProviderUnresolvable,
            EngineReadiness.Evaluate(Snapshot(set, model, new NotCoveringProvider()), set, model, set, model, NoExpectation).Reason);
    }

    [Fact]
    public void ExpectedHashesNeedTheSealedLegacyContentToCompareWith()
    {
        var set = Set("a"); var model = Model("a");
        var report = EngineReadiness.Evaluate(Snapshot(set, model), set, model, null, null, new(set.Hash(), model.Hash(), false));
        Assert.Equal(EngineReadinessReason.Missing, report.Reason);
    }

    [Fact]
    public void TheHashesAreCheckedAgainstTheSealedLegacyContentNotAgainstWhateverIsInForce()
    {
        var legacySet = Set("a"); var legacyModel = Model("a");
        var inForceSet = Set("a", "b"); var inForceModel = Model("a", "b");
        var report = EngineReadiness.Evaluate(Snapshot(inForceSet, inForceModel), inForceSet, inForceModel, legacySet, legacyModel,
            new(legacySet.Hash(), legacyModel.Hash(), true));
        Assert.True(report.Ready);
        Assert.Equal(ExpectedHashesState.Matched, report.Engine!.ExpectedHashes);
    }

    // ---- the endpoints: liveness is not readiness

    private sealed class HealthHost : IDisposable
    {
        private readonly SetupFixture fixture = new();
        private readonly string keys = Path.Combine(Path.GetTempPath(), $"trazo-keys-{Guid.NewGuid():N}");
        public WebApplicationFactory<Program> Factory { get; }

        public HealthHost(Action<TrazoDbContext>? beforeStart = null, params (string Key, string Value)[] settings)
        {
            using (var db = fixture.NewContext())
            {
                ExerciseTestSchema.Create(db);
                EngineConfigTestSupport.CreateTables(db);
                new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: EngineConfigTestSupport.SeedFolder()).GetAwaiter().GetResult();
                EngineConfigTestSupport.PublishLegacy(db);
                beforeStart?.Invoke(db);
            }
            Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:Trazo", "Host=unused");
                builder.UseSetting("Authentication:Jwt:Issuer", "TRAZO");
                builder.UseSetting("Authentication:Jwt:Audience", "TRAZO-Clients");
                builder.UseSetting("Authentication:Jwt:SigningKey", new string((char)107, 48));
                builder.UseSetting("DataProtection:KeysPath", keys);
                foreach (var (key, value) in settings) builder.UseSetting(key, value);
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<DbContextOptions<TrazoDbContext>>();
                    services.RemoveAll(typeof(Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<TrazoDbContext>));
                    services.AddDbContext<TrazoDbContext>(o => o.UseSqlite(fixture.ConnectionString));
                });
            });
        }

        public async Task<(HttpStatusCode Code, string Body)> GetAsync(string path)
        {
            using var response = await Factory.CreateClient().GetAsync(path);
            return (response.StatusCode, await response.Content.ReadAsStringAsync());
        }

        public void Dispose()
        {
            Factory.Dispose();
            fixture.Dispose();
            try { Directory.Delete(keys, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static string Hash(Func<EngineConfigStore, Task<string>> read)
    {
        using var fixture = new SetupFixture();
        using var db = fixture.NewContext();
        ExerciseTestSchema.Create(db);
        EngineConfigTestSupport.CreateTables(db);
        new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: EngineConfigTestSupport.SeedFolder()).GetAwaiter().GetResult();
        EngineConfigTestSupport.PublishLegacy(db);
        return read(new EngineConfigStore(db, new EngineConfigCache())).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task AValidConfigurationAnswers200WithTheIdentityOfTheConfigurationAndNoHashes()
    {
        using var host = new HealthHost();
        var (code, body) = await host.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, code);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("ready", json.RootElement.GetProperty("status").GetString());
        var engine = json.RootElement.GetProperty("engine");
        Assert.Equal("valid", engine.GetProperty("status").GetString());
        Assert.Equal(1, engine.GetProperty("configId").GetInt32());
        Assert.Equal("notconfigured", engine.GetProperty("expectedHashes").GetString());
        Assert.DoesNotMatch("[0-9a-f]{64}", body);
        // The shapes the deploy smoke and the uptime monitor look for, in the compact form the API writes.
        Assert.Contains("\"status\":\"ready\"", body);
        Assert.Contains("\"engine\":{\"status\":\"valid\"", body);
    }

    [Fact]
    public async Task ReadinessFailsWith503WhileLivenessStillAnswers200()
    {
        using var host = new HealthHost(db => db.Database.ExecuteSqlRaw($"INSERT INTO engine_activations (\"ActivationId\", \"ConfigId\", \"Scope\", \"ActivatedAt\", \"ActorRole\", \"Reason\", \"Shadow\") VALUES ('ghost', 7, 'global', '{DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss.fffffff}+00:00', 'superadmin', 'test', 0)"));
        var live = await host.GetAsync("/health");
        var ready = await host.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.Code);
        Assert.Contains("healthy", live.Body);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.Code);
        using var json = JsonDocument.Parse(ready.Body);
        Assert.Equal("unavailable", json.RootElement.GetProperty("status").GetString());
        Assert.Equal("engine-configuration-missing", json.RootElement.GetProperty("reason").GetString());
        // The monitor and the smoke look for "ready" with its quotes; a failure never contains it.
        Assert.DoesNotContain("\"ready\"", ready.Body);
        Assert.DoesNotContain("ghost", ready.Body);
    }

    [Fact]
    public async Task ExpectedHashesFromTheEnvironmentAreMatchedOrRefusedByTheEndpoint()
    {
        var set = Hash(async s => (await s.GetContributionSetAsync(1))!.Hash());
        var model = Hash(async s => (await s.GetPriorityModelAsync(0))!.Hash());
        using (var good = new HealthHost(null, (SetKey, set), (ModelKey, model), (EngineReadinessService.RequireExpectedHashesKey, "true")))
        {
            var (code, body) = await good.GetAsync("/health/ready");
            Assert.Equal(HttpStatusCode.OK, code);
            Assert.Contains("\"expectedHashes\":\"matched\"", body);
        }
        using (var bad = new HealthHost(null, (SetKey, new string('c', 64)), (ModelKey, model)))
        {
            var (code, body) = await bad.GetAsync("/health/ready");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, code);
            Assert.Contains("engine-configuration-contribution-hash-mismatch", body);
            Assert.DoesNotContain(new string('c', 64), body);
        }
        using (var required = new HealthHost(null, (EngineReadinessService.RequireExpectedHashesKey, "true")))
        {
            var (code, body) = await required.GetAsync("/health/ready");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, code);
            Assert.Contains("engine-configuration-expected-hashes-required", body);
        }
    }
}

/// <summary>Integration audit: the capture and readiness read the same three settings, and an environment that requires the hashes never seals without them.</summary>
public sealed class ExpectedHashesCaptureTests : LegacyCaptureBase
{
    [Fact]
    public async Task TheCaptureAndReadinessShareTheNamesOfTheThreeSettings()
    {
        Assert.Equal("EngineConfig:ExpectedLegacySetHash", EngineConfigPublisher.ExpectedSetHashKey);
        Assert.Equal("EngineConfig:ExpectedLegacyModelHash", EngineConfigPublisher.ExpectedModelHashKey);
        Assert.Equal("EngineConfig:RequireExpectedHashes", EngineConfigPublisher.RequireExpectedHashesKey);
        Assert.Equal(EngineConfigPublisher.RequireExpectedHashesKey, EngineReadinessService.RequireExpectedHashesKey);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task WhenTheEnvironmentRequiresTheHashesNothingIsSealedWithoutThemAndNothingIsActivated()
    {
        await SeedAndDivergeAsync();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [EngineConfigPublisher.RequireExpectedHashesKey] = "true" }).Build();
        using var db = Fixture.NewContext();
        var report = await Publisher(db, configuration).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.True(report.Rejected);
        Assert.Empty(report.Inserted);
        Assert.Equal(0, await db.EngineActivations.CountAsync());
        Assert.Equal(0, await db.EngineContributionSets.CountAsync());
    }

    [Fact]
    public async Task WhenTheEnvironmentRequiresTheHashesAndTheyAreSetTheCaptureSealsAsBefore()
    {
        await SeedAndDivergeAsync();
        var dry = await Publisher(Fixture.NewContext()).CaptureAsync(EngineConfigTestSupport.SeedFolder());
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [EngineConfigPublisher.RequireExpectedHashesKey] = "true",
            [EngineConfigPublisher.ExpectedSetHashKey] = dry.SetHash,
            [EngineConfigPublisher.ExpectedModelHashKey] = dry.ModelHash
        }).Build();
        using var db = Fixture.NewContext();
        var report = await Publisher(db, configuration).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.False(report.Rejected);
        Assert.Equal(1, await db.EngineActivations.CountAsync());
    }

    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(v => v.Key, v => v.Value)).Build();

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task WhenEitherHashIsMissingNothingIsSealedAndNothingIsLeftBehind(bool setHash, bool modelHash)
    {
        await SeedAndDivergeAsync();
        var dry = await Publisher(Fixture.NewContext()).CaptureAsync(EngineConfigTestSupport.SeedFolder());
        var configuration = Config((EngineConfigPublisher.RequireExpectedHashesKey, "true"),
            (EngineConfigPublisher.ExpectedSetHashKey, setHash ? dry.SetHash : null), (EngineConfigPublisher.ExpectedModelHashKey, modelHash ? dry.ModelHash : "  "));
        using var db = Fixture.NewContext();
        var report = await Publisher(db, configuration).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.True(report.Rejected);
        Assert.Empty(report.Inserted);
        Assert.Equal(0, await db.EngineActivations.CountAsync());
        Assert.Equal(0, await db.EngineContributionSets.CountAsync());
        Assert.Equal(0, await db.EnginePriorityModels.CountAsync());
        Assert.Equal(0, await db.EngineConfigs.CountAsync());
    }

    [Fact]
    public async Task ARejectedCaptureCanBeRepeatedOnceTheHashesAreCorrected()
    {
        await SeedAndDivergeAsync();
        var dry = await Publisher(Fixture.NewContext()).CaptureAsync(EngineConfigTestSupport.SeedFolder());
        var without = Config((EngineConfigPublisher.RequireExpectedHashesKey, "true"));
        using (var first = Fixture.NewContext())
            Assert.True((await Publisher(first, without).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder())).Rejected);
        var corrected = Config((EngineConfigPublisher.RequireExpectedHashesKey, "true"),
            (EngineConfigPublisher.ExpectedSetHashKey, dry.SetHash), (EngineConfigPublisher.ExpectedModelHashKey, dry.ModelHash));
        using var second = Fixture.NewContext();
        var report = await Publisher(second, corrected).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.False(report.Rejected);
        Assert.Equal(1, await second.EngineActivations.CountAsync());
    }

    [Fact]
    public async Task AWrongHashIsRejectedAlsoWhenTheEnvironmentRequiresThem()
    {
        await SeedAndDivergeAsync();
        var wrong = new string('a', 64);
        var configuration = Config((EngineConfigPublisher.RequireExpectedHashesKey, "true"),
            (EngineConfigPublisher.ExpectedSetHashKey, wrong), (EngineConfigPublisher.ExpectedModelHashKey, wrong));
        using var db = Fixture.NewContext();
        var report = await Publisher(db, configuration).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.True(report.Rejected);
        Assert.Equal(0, await db.EngineActivations.CountAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    [InlineData("FALSE")]
    [InlineData("False")]
    public async Task WhenTheSettingIsAbsentOrFalseTheCaptureSealsAsItAlwaysDid(string? value)
    {
        // A missing setting is "not required" (the policy before the setting existed); the protection is turning it on.
        await SeedAndDivergeAsync();
        using var db = Fixture.NewContext();
        var report = await Publisher(db, Config((EngineConfigPublisher.RequireExpectedHashesKey, value))).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.False(report.Rejected);
        Assert.Equal(1, await db.EngineActivations.CountAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" true")]
    [InlineData("true ")]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("yes")]
    [InlineData("no")]
    [InlineData("on")]
    [InlineData("off")]
    [InlineData("tru")]
    [InlineData("verdadero")]
    public async Task AnInvalidSettingStopsTheCaptureBeforeAnythingIsSealedAndIsNeverReadAsFalse(string value)
    {
        await SeedAndDivergeAsync();
        using var db = Fixture.NewContext();
        var configuration = Config((EngineConfigPublisher.RequireExpectedHashesKey, value));
        var report = await Publisher(db, configuration).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.True(report.Rejected);
        Assert.False(report.Deferred);
        Assert.Contains(ExpectedHashesPolicy.InvalidMessage, report.Rejections!);
        Assert.Equal(0, await db.EngineActivations.CountAsync());
        Assert.Equal(0, await db.EngineContributionSets.CountAsync());
        Assert.Equal(0, await db.EngineConfigs.CountAsync());
        // The dry run says it too, and nothing in the message repeats the value.
        var dry = await Publisher(Fixture.NewContext(), configuration).CaptureAsync(EngineConfigTestSupport.SeedFolder());
        Assert.False(dry.Accepted);
        Assert.Contains(ExpectedHashesPolicy.InvalidMessage, dry.Rejections);
    }

    [Fact]
    public async Task AnInvalidSettingIsNotADeferralEitherWhenTheCatalogIsStillEmpty()
    {
        using var db = Fixture.NewContext();      // nothing seeded: a new installation
        var report = await Publisher(db, Config((EngineConfigPublisher.RequireExpectedHashesKey, "yes"))).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.True(report.Rejected);
        Assert.False(report.Deferred);
    }

    [Fact]
    public async Task ACorrectedSettingLetsTheCaptureComplete()
    {
        await SeedAndDivergeAsync();
        using (var first = Fixture.NewContext())
            Assert.True((await Publisher(first, Config((EngineConfigPublisher.RequireExpectedHashesKey, "1"))).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder())).Rejected);
        using var second = Fixture.NewContext();
        var report = await Publisher(second, Config((EngineConfigPublisher.RequireExpectedHashesKey, "false"))).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.False(report.Rejected);
        Assert.Equal(1, await second.EngineActivations.CountAsync());
    }

    [Fact]
    public async Task TrueIsReadWithoutRegardToCase()
    {
        await SeedAndDivergeAsync();
        using var db = Fixture.NewContext();
        var report = await Publisher(db, Config((EngineConfigPublisher.RequireExpectedHashesKey, "TRUE"))).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.True(report.Rejected);
    }
}
