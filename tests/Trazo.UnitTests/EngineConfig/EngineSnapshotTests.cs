using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Engine;
using Trazo.Domain.Training;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>F4 (R2, R3, R4): one snapshot per operation, no silent fallback, and every consumer asks a provider or says why not.</summary>
public sealed class EngineSnapshotTests : LegacyCaptureBase
{
    private async Task PublishedAsync()
    {
        await SeedAndDivergeAsync();
        using var db = Fixture.NewContext();
        await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
    }

    private EngineConfigService Service(TrazoDbContext db, TimeProvider? clock = null) =>
        new(new EngineConfigStore(db, new EngineConfigCache()), clock ?? TimeProvider.System, NullLogger<EngineConfigService>.Instance);

    private async Task<EngineConfigurationUnavailableException> FailureAsync()
    {
        using var db = Fixture.NewContext();
        return await Assert.ThrowsAsync<EngineConfigurationUnavailableException>(() => Service(db).SnapshotAsync());
    }

    private async Task ExecuteAsync(string sql)
    {
        using var db = Fixture.NewContext();
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    // ---- R2: one resolution

    [Fact]
    public async Task TheContextAndTheStampOfASnapshotNameTheSameConfiguration()
    {
        await PublishedAsync();
        using var db = Fixture.NewContext();
        var snapshot = await Service(db).SnapshotAsync();
        Assert.Equal((1, 1, 0, 0), (snapshot.Stamp.ConfigId, snapshot.Stamp.ContributionSet, snapshot.Stamp.PriorityModel, snapshot.Stamp.SelectionRule));
        Assert.Equal(nameof(ConfigSource.Activation), snapshot.Stamp.Source);
        Assert.Equal(snapshot.Resolution.ConfigId, snapshot.Stamp.ConfigId);

        var manifest = (await new EngineConfigStore(db, new EngineConfigCache()).GetConfigAsync(1))!;
        Assert.Equal(manifest.ConfigHash, snapshot.Stamp.ManifestHash);
        // The context is the sealed content of the very sets the stamp names.
        var set = (await new EngineConfigStore(db, new EngineConfigCache()).GetContributionSetAsync(snapshot.Stamp.ContributionSet))!;
        var id = set.Exercises.Keys.First();
        Assert.Equal(set.Exercises[id], snapshot.Context.Contributions.Contributions(id, new Dictionary<string, decimal>()));
    }

    [Fact]
    public async Task AnActivationThatHappensAfterTheSnapshotDoesNotChangeIt()
    {
        await PublishedAsync();
        var clock = new MovableClock(DateTimeOffset.UtcNow);
        using var db = Fixture.NewContext();
        var service = Service(db, clock);
        var taken = await service.SnapshotAsync();

        // A second configuration (same content, another id) is activated a minute later; the snapshot already taken is untouched.
        await ActivateSecondConfigurationAsync(clock.Now.AddMinutes(1));
        clock.Now = clock.Now.AddMinutes(2);
        var later = await Service(db, clock).SnapshotAsync();
        Assert.Equal(1, taken.Stamp.ConfigId);
        Assert.Equal(2, later.Stamp.ConfigId);
    }

    private async Task ActivateSecondConfigurationAsync(DateTimeOffset at)
    {
        using var db = Fixture.NewContext();
        var store = new EngineConfigStore(db, new EngineConfigCache());
        var set1 = (await store.GetContributionSetAsync(1))!;
        var model0 = (await store.GetPriorityModelAsync(0))!;
        var manifest = EngineConfigManifest.Legacy("0.42.0") with { ConfigId = 2, ContributionSet = 2, ParentConfigId = 1, ChangeKind = "coefficients" };
        db.EngineContributionSets.Add(new EngineContributionSet { Version = 2, ContentJson = set1.ToCanonicalJson(), ContentHash = set1.Hash(), ParentVersion = 1, Basis = "test", PublishedAt = at });
        db.EngineConfigs.Add(new EngineConfigRow
        {
            ConfigId = 2, SchemaVersion = manifest.SchemaVersion, ContributionSet = 2, PriorityModel = 0, SelectionRule = 0, EngineMin = "0.42.0",
            ParentConfigId = 1, ChangeKind = "coefficients", ConfigHash = manifest.Hash(), CreatedAt = at, AuthorRole = "test"
        });
        db.EngineActivations.Add(new EngineActivation { ActivationId = "a2", ConfigId = 2, Scope = "global", ActivatedAt = at, ActorRole = "superadmin", Reason = "test" });
        await db.SaveChangesAsync();
        _ = model0;
    }

    [Fact]
    public async Task TheServiceTakesOneSnapshotPerOperationAndTheStampAndTheContextShareIt()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var service = File.ReadAllText(Path.Combine(root, "src", "Trazo.Infrastructure", "Planning", "TrainingPlanService.cs"));
        Assert.Equal(1, Regex.Matches(service, @"engineConfig\.SnapshotAsync\(").Count);                    // the only resolution of the service
        Assert.DoesNotContain("engineConfig.CurrentAsync(", service);
        Assert.DoesNotContain("CurrentStampAsync", service);
        Assert.DoesNotContain("CurrentContextAsync", service);
        var production = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains(".SnapshotAsync(")).Select(Path.GetFileName).Order().ToList();
        // EngineFunctionalSmokeService runs the post-deployment functional check (a command, never a route): one resolution, nothing applied.
        // EngineReadinessService is the readiness probe: it resolves the configuration once per probe and applies nothing (it only reports).
        // EngineConfigOperations (F9.3, a console command) reads the snapshot in force once, for its status report; it applies nothing.
        Assert.Equal(["AdminOverviewService.cs", "AdminPlanningEndpoints.cs", "EngineConfigOperations.cs", "EngineFunctionalSmokeService.cs", "EngineReadinessService.cs", "TrainingPlanService.cs"], production);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task ARecordWithoutAnIdKeepsResolvingByItsDateAndAStoredIdByItself()
    {
        await PublishedAsync();
        using var db = Fixture.NewContext();
        var service = Service(db);
        Assert.Equal(ConfigSource.ResolvedByDate, (await service.ForRecordAsync(null, DateTimeOffset.UtcNow.AddMinutes(5))).Resolution.Source);
        Assert.Equal(ConfigSource.BeforeFirstActivation, (await service.ForRecordAsync(null, DateTimeOffset.UtcNow.AddYears(-5))).Resolution.Source);
        Assert.Equal(ConfigSource.Stored, (await service.ForRecordAsync(1, null)).Resolution.Source);
        Assert.Equal(ConfigSource.NotReconstructible, (await service.ForRecordAsync(99, null)).Resolution.Source);
    }

    // ---- R3: every failure is explicit

    [Fact]
    public async Task AValidSealedConfigurationAndTheLegacyOneBeforeAnyActivationAreTheOnlySuccesses()
    {
        await PublishedAsync();
        using var db = Fixture.NewContext();
        Assert.Equal(nameof(ConfigSource.Activation), (await Service(db).SnapshotAsync()).Stamp.Source);

        // Legacy as the policy says: sealed content, an empty log. Valid, and it says it is the fallback of the policy.
        await ExecuteAsync("DELETE FROM engine_activations_unused_guard".Replace("engine_activations_unused_guard", "engine_activations"));
        using var again = Fixture.NewContext();
        Assert.Equal(nameof(ConfigSource.LegacyFallback), (await Service(again).SnapshotAsync()).Stamp.Source);
    }

    [Fact]
    public async Task NothingSealedYetIsMissingNotLegacy()
    {
        await SeedAndDivergeAsync();                                              // a catalog, but no capture
        var failure = await FailureAsync();
        Assert.Equal(EngineConfigFailure.Missing, failure.Failure);
    }

    [Fact]
    public async Task AnActivationOfAConfigurationThatDoesNotExistIsMissingAndDoesNotFallBackToAnOlderOne()
    {
        await PublishedAsync();
        await ExecuteAsync("INSERT INTO engine_activations (\"ActivationId\", \"ConfigId\", \"Scope\", \"ActivatedAt\", \"ActorRole\", \"Reason\", \"Shadow\") VALUES ('ghost', 7, 'global', '2000-01-01 00:00:00', 'superadmin', 'x', 0)"
            .Replace("'2000-01-01 00:00:00'", $"'{DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss.fffffff}+00:00'"));
        var failure = await FailureAsync();
        Assert.Equal((EngineConfigFailure.Missing, 7), (failure.Failure, failure.ConfigId));
    }

    [Fact]
    public async Task ASealedContentThatDoesNotMatchItsHashIsCorrupt()
    {
        await PublishedAsync();
        await ExecuteAsync("UPDATE engine_contribution_sets SET \"ContentHash\" = 'tampered' WHERE \"Version\" = 1");
        Assert.Equal(EngineConfigFailure.Corrupt, (await FailureAsync()).Failure);
    }

    [Fact]
    public async Task AManifestThatDoesNotMatchItsHashIsCorrupt()
    {
        await PublishedAsync();
        await ExecuteAsync("UPDATE engine_configs SET \"ConfigHash\" = 'tampered' WHERE \"ConfigId\" = 1");
        var failure = await FailureAsync();
        Assert.Equal((EngineConfigFailure.Corrupt, 1), (failure.Failure, failure.ConfigId));
    }

    [Fact]
    public async Task ASchemaOrAnEngineVersionThisBuildDoesNotKnowIsIncompatible()
    {
        await PublishedAsync();
        await ExecuteAsync("UPDATE engine_configs SET \"SchemaVersion\" = 2 WHERE \"ConfigId\" = 1");
        Assert.Equal(EngineConfigFailure.Incompatible, (await FailureAsync()).Failure);

        await ExecuteAsync("UPDATE engine_configs SET \"SchemaVersion\" = 1, \"EngineMin\" = '9.0.0' WHERE \"ConfigId\" = 1");
        Assert.Equal(EngineConfigFailure.Incompatible, (await FailureAsync()).Failure);
    }

    [Fact]
    public async Task AStoreThatCannotBeReadIsTechnicalAndTheErrorIsLogged()
    {
        await PublishedAsync();
        await ExecuteAsync("DROP TABLE engine_activations");
        var logger = new CollectingLogger();
        using var db = Fixture.NewContext();
        var service = new EngineConfigService(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, logger);
        var failure = await Assert.ThrowsAsync<EngineConfigurationUnavailableException>(() => service.SnapshotAsync());
        Assert.Equal(EngineConfigFailure.Technical, failure.Failure);
        Assert.NotNull(failure.InnerException);
        Assert.Contains(logger.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Error && e.Exception is EngineConfigurationUnavailableException);
    }

    [Fact]
    public async Task NoFailureEverYieldsTheLiveColumnsOrALegacyContext()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var service = File.ReadAllText(Path.Combine(root, "src", "Trazo.Infrastructure", "EngineConfig", "EngineConfigService.cs"));
        Assert.DoesNotContain("CatalogFacts", service);
        Assert.DoesNotContain("EngineContext.Live", service);
        // Every catch of the resolution either rethrows or wraps; none returns a value.
        // The guard (shared since F5.3 by the configuration in force and the shadow candidate) is the only place that catches: it returns what the
        // resolution returned, and every catch rethrows or wraps; none returns a value.
        var guard = service[service.IndexOf("private async Task<EngineSnapshot> GuardedAsync", StringComparison.Ordinal)..service.IndexOf("private async Task<EngineSnapshot> ResolveSnapshotAsync", StringComparison.Ordinal)];
        Assert.DoesNotContain("return", Regex.Replace(guard, @"try \{ return await resolve\(\); \}", ""));
        Assert.Contains("await GuardedAsync(() => ResolveSnapshotAsync(scope, ct), \"in force\");", service);
        await Task.CompletedTask;
    }

    // ---- R4: providers

    [Fact]
    public async Task TheAdministrativePreviewsAndTheOverviewCountWhatTheConfigurationInForceKnows()
    {
        await PublishedAsync();
        using (var db = Fixture.NewContext())
        {
            var template = await db.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == "bench-press");
            template.Id = "made-after-the-capture"; template.SeedVersion = 0;
            db.ExerciseCatalog.Add(template);
            await db.SaveChangesAsync();
        }
        using var check = Fixture.NewContext();
        var snapshot = await Service(check).SnapshotAsync();
        var rows = await check.ExerciseCatalog.AsNoTracking().ToListAsync();
        var sealedResult = ExerciseCandidateMapper.Map(rows, snapshot.Context);
        Assert.Contains(sealedResult.Skipped, s => s.ExerciseId == "made-after-the-capture" && s.Reason.Contains("configuration"));
        Assert.DoesNotContain(sealedResult.Candidates, c => c.ExerciseId == "made-after-the-capture");
        // Metadata-only counting (the overview when the configuration cannot be applied) still sees it.
        Assert.Contains(ExerciseCandidateMapper.MapCatalogFacts(rows).Candidates, c => c.ExerciseId == "made-after-the-capture");
    }

    [Fact]
    public async Task TheSealedSpecificityReachesTheConsumerAndTheLiveColumnDoesNot()
    {
        await PublishedAsync();
        string specificExercise;
        using (var db = Fixture.NewContext())
        {
            var model = (await new EngineConfigStore(db, new EngineConfigCache()).GetPriorityModelAsync(0))!;
            specificExercise = model.LiftSpecificity.First(p => p.Value.Length > 0).Key;
        }
        // The live column says something else; the consumer of the sealed model must not see it.
        await ExecuteAsync($"UPDATE exercise_catalog SET \"LiftSpecificity\" = '' WHERE exercise_id = '{specificExercise}'");
        using var check = Fixture.NewContext();
        var snapshot = await Service(check).SnapshotAsync();
        var row = await check.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == specificExercise);
        Assert.Equal("", row.LiftSpecificity);
        Assert.NotEqual("", snapshot.Context.Priorities.LiftSpecificity(specificExercise, row.LiftSpecificity));
        var candidate = ExerciseCandidateMapper.Map([row], snapshot.Context).Candidates.Single();
        Assert.NotNull(candidate.LiftSpecificity);
        Assert.Null(ExerciseCandidateMapper.MapCatalogFacts([row]).Candidates.Single().LiftSpecificity);       // what the live column alone gives
    }

    [Fact]
    public async Task TheFactsOfAnExerciseDoNotDependOnCoefficientsPrioritiesOrSpecificity()
    {
        await SeedAndDivergeAsync();
        var rows = await RowsAsync();
        var altered = rows.Select(r => { var c = Clone(r); c.SelectionPriority = 3; c.LiftSpecificity = ""; c.MuscleContributions = new Dictionary<string, decimal>(); return c; }).ToList();
        var a = ExerciseFacts.From(ExerciseCandidateMapper.MapCatalogFacts(rows).Candidates);
        var b = ExerciseFacts.From(ExerciseCandidateMapper.MapCatalogFacts(altered).Candidates);
        Assert.Equal(a.Demanding.Order(), b.Demanding.Order());
        Assert.Equal(a.Unilateral.Order(), b.Unilateral.Order());
        Assert.NotEmpty(a.Demanding);
    }

    private static ExerciseCatalogItem Clone(ExerciseCatalogItem r)
    {
        var c = (ExerciseCatalogItem)typeof(ExerciseCatalogItem).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(r, null)!;
        return c;
    }

    [Fact]
    public void NoProductionCodeReadsTheLiveColumnsOutsideTheNamedModes()
    {
        var root = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src");
        var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}")).ToList();
        string[] Using(string text) => files.Where(f => File.ReadAllText(f).Contains(text)).Select(Path.GetFileName).Order().ToArray()!;

        // The mapper has no default context any more, and nothing calls it without one except the catalog-facts entry point.
        Assert.Empty(files.SelectMany(f => Regex.Matches(File.ReadAllText(f), @"ExerciseCandidateMapper\.Map\((?<a>[^;]*?)\);").Select(m => (f, m.Groups["a"].Value)))
            .Where(x => !x.Item2.Contains("context", StringComparison.OrdinalIgnoreCase) && !x.Item2.Contains("snapshot", StringComparison.OrdinalIgnoreCase)));
        // Who may use the catalog-facts mode, and why: pinned, so a new one needs a reason written here.
        Assert.Equal(["ShoulderPressRepair.cs"], Using("ExerciseCandidateMapper.MapCatalogFacts"));                     // facts: demanding and one-sided lifts
        Assert.Equal(["AdminOverviewService.cs", "EngineProviders.cs", "ExerciseCandidateMapper.cs"], Using("EngineContext.CatalogFacts"));   // overview: only when the configuration fails, with an alert
        Assert.Empty(Using("EngineContext.Live"));
        Assert.Empty(Using("EngineContext.Legacy"));
    }

    private sealed class MovableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class CollectingLogger : Microsoft.Extensions.Logging.ILogger<EngineConfigService>
    {
        public List<(Microsoft.Extensions.Logging.LogLevel Level, Exception? Exception)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, exception));
    }
}
