using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Engine;
using Trazo.Domain.Training;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F5.4: the offline execution of the shadow comparison over the synthetic grid. A is the configuration in force and B a published candidate, both
/// resolved by <see cref="EngineConfigService.ShadowSnapshotsAsync"/>; the generator is the real one; nothing is written, activated or deployed.
/// </summary>
public sealed class OfflineShadowTests : LegacyCaptureBase
{
    private EngineConfigService Service(TrazoDbContext db) =>
        new(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, NullLogger<EngineConfigService>.Instance);

    private async Task PublishedAsync()
    {
        await SeedAndDivergeAsync();
        using var db = Fixture.NewContext();
        await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
    }

    /// <summary>Publishes configuration 2 (never activated). With <paramref name="invertPriorities"/> its priority model reverses the legacy order, which changes real selections.</summary>
    private async Task PublishCandidateAsync(bool invertPriorities = true, string? hashOverride = null, int schema = -1, string engineMin = "0.42.0")
    {
        using var db = Fixture.NewContext();
        var store = new EngineConfigStore(db, new EngineConfigCache());
        var at = DateTimeOffset.UtcNow.AddMinutes(-1);
        var model = 0;
        if (invertPriorities)
        {
            var model0 = (await store.GetPriorityModelAsync(0))!;
            var inverted = new PriorityModelContent(model0.LegacyPriority.ToDictionary(p => p.Key, p => 100 - p.Value, StringComparer.Ordinal), model0.LiftSpecificity);
            db.EnginePriorityModels.Add(new EnginePriorityModel { Version = 1, ContentJson = inverted.ToCanonicalJson(), ContentHash = inverted.Hash(), ParentVersion = 0, Basis = "test", PublishedAt = at });
            model = 1;
        }
        var manifest = EngineConfigManifest.Legacy("0.42.0") with { ConfigId = 2, PriorityModel = model, ParentConfigId = 1, ChangeKind = invertPriorities ? "priorities" : "legacy", EngineMin = engineMin };
        if (schema >= 0) manifest = manifest with { SchemaVersion = schema };
        db.EngineConfigs.Add(new EngineConfigRow
        {
            ConfigId = 2, SchemaVersion = manifest.SchemaVersion, ContributionSet = 1, PriorityModel = model, SelectionRule = 0, EngineMin = engineMin,
            ParentConfigId = 1, ChangeKind = manifest.ChangeKind, ConfigHash = hashOverride ?? manifest.Hash(), CreatedAt = at, AuthorRole = "test"
        });
        await db.SaveChangesAsync();
    }

    private async Task<OfflineShadowOutcome> RunAsync(int candidate, IReadOnlyList<ShadowScenario>? grid = null, CancellationToken ct = default)
    {
        using var db = Fixture.NewContext();
        return await new OfflineShadowService(db, Service(db)).RunAsync(candidate, "test-run", grid, ct);
    }

    /// <summary>A small, stable slice of the grid for the tests that do not need all of it.</summary>
    private static IReadOnlyList<ShadowScenario> Slice() => ShadowGrid.Standard().Where(s => s.Name.Contains("-gym-")).Take(6).ToList();

    // ---- the grid

    [Fact]
    public void TheGridIsFixedUniqueAndDeterministic()
    {
        var a = ShadowGrid.Standard();
        var b = ShadowGrid.Standard();
        Assert.Equal(72, a.Count);
        Assert.Equal(a.Select(s => s.Name), b.Select(s => s.Name));
        Assert.Equal(a.Count, a.Select(s => s.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(a.Select(s => (s.Seed, s.Profile.Goal, s.Profile.Experience, s.Profile.MaxSessionMinutes)), b.Select(s => (s.Seed, s.Profile.Goal, s.Profile.Experience, s.Profile.MaxSessionMinutes)));
        Assert.Equal("hypertrophy-beginner-3d-gym-s1", a[0].Name);
        Assert.Equal("strength-advanced-4d-none-s2", a[^1].Name);
        // Every dimension is present: nothing is left out of the grid by accident.
        Assert.Equal(2, a.Select(s => s.Profile.Goal).Distinct().Count());
        Assert.Equal(3, a.Select(s => s.Profile.Experience).Distinct().Count());
        Assert.Equal(2, a.Select(s => s.Profile.TrainingDays.Count).Distinct().Count());
        Assert.Equal(3, a.Select(s => s.Profile.AvailableEquipment.Count).Distinct().Count());
        Assert.Equal(2, a.Select(s => s.Seed).Distinct().Count());
    }

    // ---- the service consumes the F5.3 pair

    [Fact]
    public async Task ItConsumesTheShadowPairAndNamesBothConfigurationsAndTheEngine()
    {
        await PublishedAsync();
        await PublishCandidateAsync();
        var outcome = await RunAsync(2, Slice());
        Assert.True(outcome.Succeeded);
        var report = outcome.Report!;
        Assert.Equal(1, report.Current.ConfigId);
        Assert.Equal(2, report.Alternative.ConfigId);
        Assert.Equal(nameof(ConfigSource.Activation), report.Current.Source);
        Assert.Equal(nameof(ConfigSource.Shadow), report.Alternative.Source);
        Assert.Equal(1, report.Alternative.PriorityModel);
        Assert.False(report.SelfComparison);
        Assert.Equal(TrainingProgramGenerator.EngineVersion, report.EngineVersion);
        Assert.Contains($"engine={TrainingProgramGenerator.EngineVersion}", report.ToText());
        Assert.StartsWith("offline execution", OfflineShadowReport.Evidence);
    }

    [Fact]
    public async Task ACandidateThatIsTheConfigurationInForceComparesWithItselfAndFindsNoDifference()
    {
        await PublishedAsync();
        var outcome = await RunAsync(1);
        var report = outcome.Report!;
        Assert.True(report.SelfComparison);
        Assert.Equal(72, report.ScenarioCount);
        Assert.Equal(72, report.ComparedScenarios);
        Assert.True(report.Run!.Valid);
        Assert.Empty(report.Run.Issues);
        Assert.Equal(0, report.Run.Comparison.Summary.Changed);
        Assert.Equal(0, report.Run.Comparison.Summary.Unexplained);
        Assert.All(report.Scenarios, s => Assert.Equal((0, 0), (s.ExercisesOnlyInCurrent, s.ExercisesOnlyInAlternative)));
        Assert.Equal(report.CurrentCandidates, report.AlternativeCandidates);
    }

    [Fact]
    public async Task ACandidateWithOtherPrioritiesProducesDifferencesThatAreCountedAndExplained()
    {
        await PublishedAsync();
        await PublishCandidateAsync();
        var report = (await RunAsync(2)).Report!;
        Assert.False(report.SelfComparison);
        Assert.True(report.Run!.Valid);
        Assert.True(report.Run.Comparison.Summary.Changed > 0, "inverting the priorities must change some selection");
        Assert.True(report.Scenarios.Any(s => s.ExercisesOnlyInCurrent > 0 || s.ExercisesOnlyInAlternative > 0));
        Assert.Equal(report.Run.Comparison.Summary.Gaps, report.Run.Identity.Gaps);
        Assert.Equal(report.Run.Comparison.Differences.Count, report.Run.Comparison.Summary.Gaps);
    }

    [Fact]
    public async Task NoScenarioIsDroppedWithoutAReason()
    {
        await PublishedAsync();
        await PublishCandidateAsync();
        var grid = ShadowGrid.Standard();
        var report = (await RunAsync(2, grid)).Report!;
        Assert.Equal(grid.Count, report.ScenarioCount);
        Assert.Equal(grid.Select(s => s.Name).OrderBy(n => n, StringComparer.Ordinal), report.Scenarios.Select(s => s.Name));
        Assert.Equal(report.ScenarioCount, report.ComparedScenarios + report.OneSidedScenarios + report.NotGeneratedOnEitherSide);
        foreach (var s in report.Scenarios.Where(s => !s.CurrentBlock1.Generated || !s.AlternativeBlock1.Generated))
            Assert.True(s.CurrentBlock1.Failure is not null || s.AlternativeBlock1.Failure is not null);
        // Every scenario either generated or says why; the text lists all of them.
        Assert.All(grid, scenario => Assert.Contains($"scenario {scenario.Name} |", report.ToText()));
    }

    // ---- isolation

    [Fact]
    public async Task EachSideIsEvaluatedUnderItsOwnContextAndNeverContaminatesTheOther()
    {
        await PublishedAsync();
        await PublishCandidateAsync();
        using var db = Fixture.NewContext();
        var pair = await Service(db).ShadowSnapshotsAsync(2);
        using var catalogDb = Fixture.NewContext();
        var catalog = await catalogDb.ExerciseCatalog.AsNoTracking().ToListAsync();
        var grid = Slice();

        var mixed = OfflineShadowEvaluator.Run(pair, catalog, grid, "iso");
        var aOnly = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(pair.Active, pair.Active), catalog, grid, "iso");
        var bOnly = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(pair.Candidate, pair.Candidate), catalog, grid, "iso");

        // What A did next to B is exactly what A does next to itself, and the same for B.
        Assert.Equal(aOnly.Scenarios.Select(s => s.CurrentMetrics), mixed.Scenarios.Select(s => s.CurrentMetrics));
        Assert.Equal(bOnly.Scenarios.Select(s => s.AlternativeMetrics), mixed.Scenarios.Select(s => s.AlternativeMetrics));
        Assert.Equal(aOnly.Scenarios.Select(s => (s.CurrentBlock1, s.CurrentBlock2)), mixed.Scenarios.Select(s => (s.CurrentBlock1, s.CurrentBlock2)));
        Assert.NotEqual(mixed.Scenarios.Select(s => s.CurrentMetrics), mixed.Scenarios.Select(s => s.AlternativeMetrics));
    }

    [Fact]
    public async Task ReversingTheOrderOfTheGridChangesNothing()
    {
        await PublishedAsync();
        await PublishCandidateAsync();
        var grid = Slice();
        var forward = (await RunAsync(2, grid)).Report!;
        var backward = (await RunAsync(2, [.. grid.Reverse()])).Report!;
        Assert.Equal(forward.ToText(), backward.ToText());
        Assert.Equal(forward.Hash(), backward.Hash());
    }

    // ---- reproducibility

    [Fact]
    public async Task TwoRunsGiveTheSameBytesAndAnotherCandidateGivesAnotherHash()
    {
        await PublishedAsync();
        await PublishCandidateAsync();
        var first = (await RunAsync(2, Slice())).Report!;
        var second = (await RunAsync(2, Slice())).Report!;
        var self = (await RunAsync(1, Slice())).Report!;
        Assert.Equal(first.ToText(), second.ToText());
        Assert.Equal(first.Hash(), second.Hash());
        Assert.NotEqual(first.Hash(), self.Hash());
    }

    [Fact]
    public async Task TheReportCarriesNoPersonalDataDateOrPath()
    {
        await PublishedAsync();
        await PublishCandidateAsync();
        var text = (await RunAsync(2, Slice())).Report!.ToText();
        Assert.DoesNotContain("@", System.Text.RegularExpressions.Regex.Replace(text, "[a-z0-9-]+@cfg:", ""));
        Assert.DoesNotContain(":\\", text);
        // A date, not any number that happens to contain 202 (a count of positions can reach 2029 when the catalog grows).
        Assert.DoesNotMatch(@"20\d\d[-/.]\d\d|\d\d[-/.]\d\d[-/.]20\d\d", text.Replace("engine=0.", ""));
        Assert.DoesNotContain(Environment.UserName, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\r", text);
        Assert.Contains("limitation:", text);
        Assert.Contains("evidence=offline execution", text);
    }

    // ---- invalid candidates are reported as such, never replaced by A

    [Fact]
    public async Task ANonexistentCandidateIsMissingAndProducesNoReport()
    {
        await PublishedAsync();
        var outcome = await RunAsync(99, Slice());
        Assert.False(outcome.Succeeded);
        Assert.Null(outcome.Report);
        Assert.Equal(EngineConfigFailure.Missing, outcome.ConfigurationFailure);
        Assert.Equal(99, outcome.CandidateConfigId);
    }

    [Fact]
    public async Task ATamperedCandidateIsCorrupt()
    {
        await PublishedAsync();
        await PublishCandidateAsync(hashOverride: new string('0', 64));
        var outcome = await RunAsync(2, Slice());
        Assert.Null(outcome.Report);
        Assert.Equal(EngineConfigFailure.Corrupt, outcome.ConfigurationFailure);
    }

    [Fact]
    public async Task ACandidateOfAnotherSchemaIsIncompatible()
    {
        await PublishedAsync();
        await PublishCandidateAsync(schema: 99);
        var outcome = await RunAsync(2, Slice());
        Assert.Null(outcome.Report);
        Assert.Equal(EngineConfigFailure.Incompatible, outcome.ConfigurationFailure);
    }

    [Fact]
    public async Task ACandidateForALaterEngineIsIncompatible()
    {
        await PublishedAsync();
        await PublishCandidateAsync(engineMin: "9.0.0");
        var outcome = await RunAsync(2, Slice());
        Assert.Null(outcome.Report);
        Assert.Equal(EngineConfigFailure.Incompatible, outcome.ConfigurationFailure);
    }

    [Fact]
    public async Task ACandidateWhoseSealedContentIsMissingIsNotAnsweredWithAnotherConfiguration()
    {
        await PublishedAsync();
        await PublishCandidateAsync();
        using (var db = Fixture.NewContext())
        {
            // A published manifest that names a priority model nobody sealed: the manifest is sound, its content is not there.
            var manifest = EngineConfigManifest.Legacy("0.42.0") with { ConfigId = 3, PriorityModel = 7, ParentConfigId = 1, ChangeKind = "priorities" };
            db.EngineConfigs.Add(new EngineConfigRow
            {
                ConfigId = 3, SchemaVersion = manifest.SchemaVersion, ContributionSet = 1, PriorityModel = 7, SelectionRule = 0, EngineMin = "0.42.0",
                ParentConfigId = 1, ChangeKind = "priorities", ConfigHash = manifest.Hash(), CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-1), AuthorRole = "test"
            });
            await db.SaveChangesAsync();
        }
        var outcome = await RunAsync(3, Slice());
        Assert.Null(outcome.Report);
        Assert.Equal(EngineConfigFailure.Missing, outcome.ConfigurationFailure);
    }

    // ---- cancellation and no side effects

    [Fact]
    public async Task ACancelledRunThrowsAndLeavesNoPartialReport()
    {
        await PublishedAsync();
        await PublishCandidateAsync();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(2, Slice(), cts.Token));

        using var db = Fixture.NewContext();
        var pair = await Service(db).ShadowSnapshotsAsync(2);
        var catalog = await db.ExerciseCatalog.AsNoTracking().ToListAsync();
        Assert.Throws<OperationCanceledException>(() => OfflineShadowEvaluator.Run(pair, catalog, Slice(), "c", cts.Token));
    }

    [Fact]
    public async Task ItWritesNothingAndActivatesNothing()
    {
        await PublishedAsync();
        await PublishCandidateAsync();
        async Task<string> FingerprintAsync()
        {
            using var db = Fixture.NewContext();
            return string.Join('|',
                await db.EngineActivations.CountAsync(), await db.EngineConfigs.CountAsync(), await db.EngineContributionSets.CountAsync(),
                await db.EnginePriorityModels.CountAsync(), await db.ExerciseCatalog.CountAsync(),
                string.Join(',', (await db.EngineActivations.AsNoTracking().ToListAsync()).Select(a => $"{a.ActivationId}:{a.ConfigId}:{a.Shadow}")));
        }
        var before = await FingerprintAsync();
        using (var db = Fixture.NewContext())
        {
            await new OfflineShadowService(db, Service(db)).RunAsync(2, "w", Slice());
            Assert.False(db.ChangeTracker.HasChanges());
            Assert.Empty(db.ChangeTracker.Entries());
        }
        Assert.Equal(before, await FingerprintAsync());
        var active = await Service(Fixture.NewContext()).SnapshotAsync();
        Assert.Equal(1, active.Stamp.ConfigId);
    }

    // ---- error classification

    private static EngineSnapshot Snapshot(EngineContext context, int configId = 1) =>
        new(context, new EngineConfigStamp(configId, 1, 0, 0, new string('a', 64), nameof(ConfigSource.Activation)), new ConfigResolution(configId, ConfigSource.Activation));

    [Fact]
    public async Task AConfigurationThatCoversNothingIsAConfigurationFailureOfThatSideOnly()
    {
        await PublishedAsync();
        using var db = Fixture.NewContext();
        var real = await Service(db).SnapshotAsync();
        var catalog = await db.ExerciseCatalog.AsNoTracking().ToListAsync();
        var empty = Snapshot(new EngineContext(new SealedContributionProvider(new ContributionSetContent(new Dictionary<string, IReadOnlyDictionary<string, decimal>>())), real.Context.Priorities), 2);
        var report = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(real, empty), catalog, Slice(), "cfg");

        Assert.True(report.AlternativeCandidates == 0 || report.AlternativeSkipped > 0);
        Assert.Equal(0, report.AlternativeCandidates);
        Assert.Equal(0, report.ComparedScenarios);
        Assert.Equal(Slice().Count, report.OneSidedScenarios);
        Assert.All(report.Scenarios, s =>
        {
            Assert.True(s.CurrentBlock1.Generated);
            Assert.Equal(ShadowFailureClass.Configuration, s.AlternativeBlock1.Failure);
            Assert.Equal("no-candidates", s.AlternativeBlock1.Code);
        });
        Assert.Contains("Configuration:no-candidates", report.ToText());
    }

    [Fact]
    public async Task AProviderThatThrowsWhileMappingIsAConfigurationFailureNotACrash()
    {
        await PublishedAsync();
        using var db = Fixture.NewContext();
        var real = await Service(db).SnapshotAsync();
        var catalog = await db.ExerciseCatalog.AsNoTracking().ToListAsync();
        var broken = Snapshot(new EngineContext(new ThrowingContributions(), real.Context.Priorities), 2);
        var report = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(real, broken), catalog, Slice(), "cfg");
        Assert.All(report.Scenarios, s =>
        {
            Assert.Equal(ShadowFailureClass.Configuration, s.AlternativeBlock1.Failure);
            Assert.StartsWith("mapping-failed:", s.AlternativeBlock1.Code);
        });
    }

    [Fact]
    public async Task ARequestTheGeneratorRefusesIsAnEvaluationFailureAndAnUnexpectedThrowIsInfrastructure()
    {
        await PublishedAsync();
        using var db = Fixture.NewContext();
        var real = await Service(db).SnapshotAsync();
        var catalog = await db.ExerciseCatalog.AsNoTracking().ToListAsync();
        var good = Slice()[0];
        var refused = new ShadowScenario("refused", good.Profile with { TrainingDays = [] }, 1);
        var thrown = new ShadowScenario("thrown", good.Profile with { TrainingDays = null! }, 1);
        var report = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(real, real), catalog, [good, refused, thrown], "cls");

        var byName = report.Scenarios.ToDictionary(s => s.Name);
        Assert.True(byName[good.Name].Compared);
        Assert.Equal(ShadowFailureClass.Evaluation, byName["refused"].CurrentBlock1.Failure);
        Assert.Equal(ShadowFailureClass.Infrastructure, byName["thrown"].CurrentBlock1.Failure);
        Assert.StartsWith("exception:", byName["thrown"].CurrentBlock1.Code);
        // The second block is not attempted after a failed first one, and says so.
        Assert.Equal("not-attempted-block-1-failed", byName["refused"].CurrentBlock2.Code);
        // The failures of two scenarios do not stop the third nor leave the run without a comparison.
        Assert.Equal(1, report.ComparedScenarios);
        Assert.Equal(2, report.NotGeneratedOnEitherSide);
        Assert.True(report.Run!.Valid);
    }

    [Fact]
    public async Task DuplicatedScenarioNamesAreRejectedAndAnEmptyGridHasNoComparison()
    {
        await PublishedAsync();
        using var db = Fixture.NewContext();
        var real = await Service(db).SnapshotAsync();
        var catalog = await db.ExerciseCatalog.AsNoTracking().ToListAsync();
        var one = Slice()[0];
        var duplicated = Assert.Throws<ArgumentException>(() => OfflineShadowEvaluator.Run(new ShadowSnapshotPair(real, real), catalog, [one, one], "dup"));
        Assert.Equal("grid", duplicated.ParamName);
        var empty = OfflineShadowEvaluator.Run(new ShadowSnapshotPair(real, real), catalog, [], "empty");
        Assert.Null(empty.Run);
        Assert.Contains("comparison=none", empty.ToText());
    }

    // ---- the normal generation is untouched

    [Fact]
    public void ObservingAGenerationDoesNotChangeIt()
    {
        var scenario = Slice()[0];
        var candidates = RealCatalog();
        var plain = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), candidates);
        var recorder = new RecordingObserverForTest();
        var watched = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), candidates, observer: recorder);
        Assert.True(plain.Succeeded);
        Assert.Equal(plain.Sessions.Select(s => s.PrescriptionJson), watched.Sessions.Select(s => s.PrescriptionJson));
        Assert.NotEmpty(recorder.Events);
    }

    [Fact]
    public void NoProductionCodeOutsideTheOfflineAdapterCallsTheOfflineEvaluator()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var callers = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("OfflineShadowEvaluator", StringComparison.Ordinal) || File.ReadAllText(f).Contains("OfflineShadowService", StringComparison.Ordinal))
            .Select(Path.GetFileName).Order().ToArray();
        Assert.Equal(["OfflineShadow.cs", "OfflineShadowService.cs"], callers);
    }

    [Fact]
    public void TheOfflineEvaluatorIsPure()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var source = File.ReadAllText(Path.Combine(root, "src", "Trazo.Application", "EngineConfig", "OfflineShadow.cs"));
        foreach (var forbidden in new[] { "DateTime.", "DateTimeOffset.", "Random", "File.", "Directory.", "HttpClient", "Environment.", "SaveChanges", "Task.Run", "Guid.NewGuid" })
            Assert.DoesNotContain(forbidden, source);
    }

    // ---- the program report: the same offline execution over the REAL seed catalog and the sealed legacy content

    private static async Task<(ShadowSnapshotPair Pair, IReadOnlyList<ExerciseCatalogItem> Catalog)> SeedPairAsync(bool invertedCandidate)
    {
        var seed = await Trazo.Infrastructure.Seeding.ExerciseSeed.LoadAsync(EngineConfigTestSupport.SeedFolder());
        var (set, model, _) = EngineConfigPublisher.LegacyContent(seed.Entries);
        EngineSnapshot Make(PriorityModelContent m, int id, string source) => new(
            new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(m)),
            new EngineConfigStamp(id, 1, id == 1 ? 0 : 1, 0, new string(id == 1 ? 'a' : 'b', 64), source), new ConfigResolution(id, source == nameof(ConfigSource.Shadow) ? ConfigSource.Shadow : ConfigSource.Activation));
        var inverted = new PriorityModelContent(model.LegacyPriority.ToDictionary(p => p.Key, p => 100 - p.Value, StringComparer.Ordinal), model.LiftSpecificity);
        var active = Make(model, 1, nameof(ConfigSource.Activation));
        var candidate = invertedCandidate ? Make(inverted, 2, nameof(ConfigSource.Shadow)) : Make(model, 1, nameof(ConfigSource.Shadow));
        return (new ShadowSnapshotPair(active, candidate), Trazo.UnitTests.Planning.RealCatalog.Items());
    }

    [Fact]
    public async Task TheLegacyConfigurationAgainstItselfOverTheRealCatalogHasNoDifferenceInTheWholeGrid()
    {
        var (pair, catalog) = await SeedPairAsync(invertedCandidate: false);
        var report = OfflineShadowEvaluator.Run(pair, catalog, ShadowGrid.Standard(), "legacy-vs-legacy");
        Assert.True(report.SelfComparison);
        Assert.Equal(72, report.ComparedScenarios);
        Assert.Equal(0, report.Run!.Comparison.Summary.Changed);
        Assert.Empty(report.Run.Issues);
        Assert.Equal(report.ToText(), OfflineShadowEvaluator.Run(pair, catalog, ShadowGrid.Standard(), "legacy-vs-legacy").ToText());
        // What the mapping leaves out is counted, never silent.
        Assert.Equal(report.CatalogItems, report.CurrentCandidates + report.CurrentSkipped);
        Assert.True(report.CurrentSkipped > 0);
        Assert.Contains($"skipped-current={report.CurrentSkipped}", report.ToText());
    }

    [Fact]
    public async Task TheSecondBlockIsGeneratedAfterTheFirstAndTheContinuityIsMeasuredAgainstIt()
    {
        var (pair, catalog) = await SeedPairAsync(invertedCandidate: false);
        var scenario = ShadowGrid.Standard().First(s => s.Name == "hypertrophy-intermediate-3d-gym-s1");
        var report = OfflineShadowEvaluator.Run(pair, catalog, [scenario], "continuity");

        var candidates = Trazo.UnitTests.Planning.RealCatalog.Candidates();
        var b1 = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), candidates);
        var first = b1.Sessions.SelectMany(x => PrescriptionJson.Read(x.PrescriptionJson)).Select(e => e.ExerciseId).ToArray();
        var b2 = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, new MesocycleSlot(2, 2, "accumulation", 5, 4), candidates, previousBlockExerciseIds: first);
        var second = b2.Sessions.SelectMany(x => PrescriptionJson.Read(x.PrescriptionJson)).Select(e => e.ExerciseId).Distinct().ToArray();

        var metrics = report.Scenarios.Single().CurrentMetrics!;
        Assert.Equal(second.Length, metrics.NextBlockDistinctExercises);
        Assert.Equal(second.Count(first.Contains), metrics.KeptInNextBlock);
        Assert.Equal(first.Length, metrics.Slots);
        Assert.Equal(b1.Sessions.Count, metrics.Sessions);
    }

    [Fact]
    public async Task WritesTheProgramReportsWhenAskedTo()
    {
        var folder = Environment.GetEnvironmentVariable("TRAZO_F54_REPORT_DIR");
        if (string.IsNullOrWhiteSpace(folder)) return;
        Directory.CreateDirectory(folder);
        foreach (var (name, inverted) in new[] { ("legacy-vs-legacy", false), ("legacy-vs-inverted-priorities", true) })
        {
            var (pair, catalog) = await SeedPairAsync(inverted);
            var report = OfflineShadowEvaluator.Run(pair, catalog, ShadowGrid.Standard(), name);
            await File.WriteAllTextAsync(Path.Combine(folder, $"informe-{name}.txt"), report.ToText() + $"hash={report.Hash()}\n");
        }
    }

    private static IReadOnlyCollection<TrainingExerciseCandidate> RealCatalog() => Trazo.UnitTests.Planning.RealCatalog.Candidates();

    private sealed class RecordingObserverForTest : ISelectionObserver
    {
        public List<SelectionEvent> Events { get; } = [];
        public void Observe(SelectionEvent selectionEvent) => Events.Add(selectionEvent);
    }

    private sealed class ThrowingContributions : IMuscleContributionProvider
    {
        public bool Covers(string exerciseId) => throw new InvalidOperationException("provider fault");
        public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue) => throw new InvalidOperationException("provider fault");
    }
}
