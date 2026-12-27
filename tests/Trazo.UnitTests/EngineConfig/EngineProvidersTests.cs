using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Engine;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// The providers change nothing while the legacy configuration is in force: the same candidates, the same plans, byte for byte. And a
/// configuration other than the legacy one reads only its sealed content, whatever the catalog columns say.
/// </summary>
public sealed class EngineProvidersTests : IDisposable
{
    private readonly SetupFixture _fixture = new();

    public EngineProvidersTests()
    {
        using var db = _fixture.NewContext();
        ExerciseTestSchema.Create(db);
        EngineConfigTestSupport.CreateTables(db);
    }

    public void Dispose() => _fixture.Dispose();

    private static async Task<(ContributionSetContent Set, PriorityModelContent Model)> SealedLegacyAsync()
    {
        var seed = await ExerciseSeed.LoadAsync(EngineConfigTestSupport.SeedFolder());
        var (set, model, _) = EngineConfigPublisher.LegacyContent(seed.Entries);
        return (set, model);
    }

    // ---- the providers

    [Fact]
    public void TheLegacyProviderReturnsTheCatalogValueItself()
    {
        var value = new Dictionary<string, decimal> { ["Chest"] = 1m };
        Assert.Same(value, CatalogFactsProvider.Instance.Contributions("bench", value));
        Assert.Equal(37, CatalogFactsProvider.Instance.LegacyPriority("bench", 37));
        Assert.Same(CatalogFactsProvider.Instance, EngineContext.CatalogFacts.Contributions);
    }

    [Fact]
    public void ASealedProviderIgnoresTheCatalogAndNeverReadsAnUnknownExerciseAsZero()
    {
        var set = new ContributionSetContent(new Dictionary<string, IReadOnlyDictionary<string, decimal>> { ["bench"] = new Dictionary<string, decimal> { ["Chest"] = 0.5m } });
        var provider = new SealedContributionProvider(set);
        Assert.Equal(0.5m, provider.Contributions("bench", new Dictionary<string, decimal> { ["Chest"] = 1m })["Chest"]);
        Assert.Throws<UnknownExerciseInConfigurationException>(() => provider.Contributions("ghost", new Dictionary<string, decimal>()));
        var priorities = new SealedPriorityProvider(new PriorityModelContent(new Dictionary<string, int> { ["bench"] = 80 }, new Dictionary<string, string>()));
        Assert.Equal(80, priorities.LegacyPriority("bench", 10));
        Assert.Throws<UnknownExerciseInConfigurationException>(() => priorities.LegacyPriority("ghost", 10));
    }

    // ---- parity of the mapper and of the plans

    private static string Fingerprint(IEnumerable<TrainingExerciseCandidate> candidates) => CatalogFingerprint.Canonicalize(candidates);

    [Fact]
    public async Task TheCandidatesAreTheSameWhateverWayTheLegacyConfigurationIsExpressed()
    {
        var items = RealCatalog.Items();
        var (set, model) = await SealedLegacyAsync();
        var implicitLegacy = Fingerprint(ExerciseCandidateMapper.MapCatalogFacts(items).Candidates);
        var explicitLegacy = Fingerprint(ExerciseCandidateMapper.Map(items, EngineContext.CatalogFacts).Candidates);
        var sealedLegacy = Fingerprint(ExerciseCandidateMapper.Map(items, new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(model))).Candidates);

        Assert.Equal(implicitLegacy, explicitLegacy);
        Assert.Equal(implicitLegacy, sealedLegacy);     // the sealed content, read as a configuration, is the engine of 0.42.0
        Assert.True(items.Count > 100);
    }

    [Fact]
    public async Task EveryPlanOfAGridIsIdenticalWithTheLegacyProvidersAndWithTheSealedLegacyContent()
    {
        var items = RealCatalog.Items();
        var (set, model) = await SealedLegacyAsync();
        var plain = ExerciseCandidateMapper.MapCatalogFacts(items).Candidates;
        var viaSealed = ExerciseCandidateMapper.Map(items, new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(model))).Candidates;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;

        var compared = 0;
        foreach (var goal in Enum.GetValues<TrainingGoal>())
        foreach (var experience in Enum.GetValues<TrainingExperience>())
        foreach (var (split, days) in new[] { (TrainingProgramSplit.Automatic, 3), (TrainingProgramSplit.UpperLower, 4), (TrainingProgramSplit.PushPullLegs, 6) })
        foreach (var equipment in new[] { Array.Empty<string>(), new[] { "barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar" } })
        {
            var profile = PlanTestCatalog.Profile(goal, experience, days, equipment, null, null, 12, 75, split);
            var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
            var a = Render(MesocycleGenerator.Generate(profile, 7, slot, plain));
            var b = Render(MesocycleGenerator.Generate(profile, 7, slot, viaSealed));
            Assert.Equal(a, b);
            compared++;
        }
        Assert.True(compared >= 36);
    }

    private static string Render(MesocycleGeneration result)
    {
        var text = new StringBuilder();
        if (!result.Succeeded) text.Append(string.Join("||", result.Errors));
        foreach (var session in result.Sessions)
            text.Append($"{session.WeekNumber}|{session.Date:yyyy-MM-dd}|{session.Day}|{session.Title}|{session.EstimatedDurationMinutes}|{session.PrescriptionJson}\n");
        if (result.Quality is { } quality) text.Append(string.Join("||", quality.Warnings));
        return text.ToString();
    }

    // ---- the service

    private sealed class FakeClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task WithTheLegacyConfigurationInForceTheContextIsItsSealedContent()
    {
        using var db = _fixture.NewContext();
        await SeedCatalogAsync(db);
        await new EngineConfigPublisher(db, TimeProvider.System, NullLogger<EngineConfigPublisher>.Instance).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        var service = new EngineConfigService(new EngineConfigStore(db), TimeProvider.System, NullLogger<EngineConfigService>.Instance);
        var context = (await service.SnapshotAsync()).Context;
        Assert.IsType<SealedContributionProvider>(context.Contributions);
        Assert.IsType<SealedPriorityProvider>(context.Priorities);
    }

    private static Task SeedCatalogAsync(TrazoDbContext db) =>
        new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());

    [Fact]
    public async Task IfTheConfigurationCannotBeReadTheOperationFailsAndNeverUsesTheLiveColumns()
    {
        using var db = _fixture.NewContext();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE engine_activations");     // as in a database that has not been migrated yet
        var service = new EngineConfigService(new EngineConfigStore(db), TimeProvider.System, NullLogger<EngineConfigService>.Instance);
        var failure = await Assert.ThrowsAsync<EngineConfigurationUnavailableException>(() => service.SnapshotAsync());
        Assert.Equal(EngineConfigFailure.Technical, failure.Failure);
    }

    [Fact]
    public async Task AnActiveConfigurationOtherThanTheLegacyOneIsNotAffectedByTheSeederRewritingTheCatalog()
    {
        var seedFolder = EngineConfigTestSupport.SeedFolder();
        using (var db = _fixture.NewContext())
            await SeedCatalogAsync(db);
        using (var db = _fixture.NewContext())
            await new EngineConfigPublisher(db, TimeProvider.System, NullLogger<EngineConfigPublisher>.Instance).PublishLegacyAsync(seedFolder);
        var (set1, model0) = await SealedLegacyAsync();

        // A different set (bench press counts nothing for the chest), published and activated as a later stage would do.
        var exercise = set1.Exercises.First(e => e.Value.ContainsKey("Chest") && e.Value["Chest"] == 1m).Key;
        var changed = set1.Exercises.ToDictionary(e => e.Key, e => e.Value);
        changed[exercise] = changed[exercise].ToDictionary(v => v.Key, v => v.Key == "Chest" ? 0.5m : v.Value);
        var set2 = new ContributionSetContent(changed);
        var manifest = EngineConfigManifest.Legacy("0.42.0") with { ConfigId = 2, ContributionSet = 2, ParentConfigId = 1, ChangeKind = "coefficients" };
        using (var db = _fixture.NewContext())
        {
            db.EngineContributionSets.Add(new EngineContributionSet { Version = 2, ContentJson = set2.ToCanonicalJson(), ContentHash = set2.Hash(), ParentVersion = 1, Basis = "test", PublishedAt = DateTimeOffset.UtcNow });
            db.EngineConfigs.Add(new EngineConfigRow
            {
                ConfigId = 2, SchemaVersion = manifest.SchemaVersion, ContributionSet = 2, PriorityModel = 0, SelectionRule = 0, EngineMin = "0.42.0",
                ParentConfigId = 1, ChangeKind = "coefficients", ConfigHash = manifest.Hash(), CreatedAt = DateTimeOffset.UtcNow, AuthorRole = "test"
            });
            db.EngineActivations.Add(new EngineActivation { ActivationId = "a2", ConfigId = 2, Scope = "global", ActivatedAt = DateTimeOffset.UtcNow.AddMinutes(1), ActorRole = "superadmin", Reason = "test" });
            await db.SaveChangesAsync();
        }

        // A restart: the seeder writes the catalog again with the original coefficients.
        using (var db = _fixture.NewContext())
            await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: seedFolder);

        using var check = _fixture.NewContext();
        var service = new EngineConfigService(new EngineConfigStore(check), new FakeClock(DateTimeOffset.UtcNow.AddMinutes(5)), NullLogger<EngineConfigService>.Instance);
        var context = (await service.SnapshotAsync()).Context;
        var row = await check.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == exercise);
        Assert.Equal(1m, row.MuscleContributions["Chest"]);                                          // the catalog says what the seed says...
        Assert.Equal(0.5m, context.Contributions.Contributions(exercise, row.MuscleContributions)["Chest"]);   // ...and the engine in force says what was activated
        Assert.Equal(model0.LegacyPriority[exercise], context.Priorities.LegacyPriority(exercise, row.SelectionPriority));
    }

    // ---- who may read the coefficients and the priority

    private static readonly string[] MayReadContributions =
    [
        "Trazo.Api/Endpoints/AdminExercisesEndpoints.cs", "Trazo.Api/Endpoints/ExerciseCatalogEndpoints.cs", "Trazo.Application/Catalog/ExerciseMetadataValidator.cs",
        // EngineFunctionalCheck only reads the coefficients the mapper already took from the provider (those of the candidates), never the catalog's.
        "Trazo.Application/EngineConfig/EngineFunctionalCheck.cs",
        "Trazo.Application/Planning/ExerciseCandidateMapper.cs", "Trazo.Application/Planning/LoadMetrics.cs", "Trazo.Application/Planning/ProgressCalculator.cs",
        "Trazo.Application/Planning/RecoveryAdvisor.cs", "Trazo.Application/Planning/UserAdjustments.cs", "Trazo.Infrastructure/DatabaseInitialization.cs",
        "Trazo.Infrastructure/EngineConfig/EngineConfigPublisher.cs", "Trazo.Infrastructure/Persistence/Configurations/ExerciseCatalogItemConfiguration.cs",
        "Trazo.Infrastructure/Planning/TrainingPlanService.Statistics.cs", "Trazo.Infrastructure/Planning/TrainingPlanService.cs",
        "Trazo.Infrastructure/Seeding/ExerciseCatalogArtifactExporter.cs", "Trazo.Infrastructure/Seeding/ExerciseCatalogSeeder.cs", "Trazo.Infrastructure/Seeding/ExerciseSeed.cs",
        "Trazo.Infrastructure/Seeding/ExerciseSeedReportService.cs", "Trazo.Training/Engine/TrainingAdaptationPrescriptionAdjuster.cs",
        "Trazo.Training/Engine/TrainingPrescription.cs", "Trazo.Training/Engine/TrainingProgramGenerator.NeedSlots.cs", "Trazo.Training/Engine/TrainingProgramGenerator.cs",
        "Trazo.Training/Engine/TrainingProgramQualityAnalyzer.cs",
        // The trace fingerprint hashes the coefficients as input data (to tell whether two runs had the same inputs); it calculates nothing with them.
        "Trazo.Training/Engine/TrainingSelectionFingerprint.cs",
        // The catalog column's editing rule (what an editor that states no coefficients keeps of the stored ones); it writes the column, which is the origin of a set (D-1), and ranks nothing.
        "Trazo.Application/Catalog/ExerciseContributionKeeper.cs"
    ];

    private static readonly string[] MayReadPriority =
    [
        "Trazo.Api/Endpoints/AdminExercisesEndpoints.cs", "Trazo.Api/Endpoints/ExerciseCatalogEndpoints.cs", "Trazo.Application/Catalog/ExerciseMetadataValidator.cs",
        "Trazo.Application/EngineConfig/EngineLegacyCapture.cs", "Trazo.Application/EngineConfig/EngineLegacyParity.cs", "Trazo.Application/Planning/ExerciseCandidateMapper.cs", "Trazo.Application/Planning/ExerciseTolerance.cs",
        "Trazo.Application/Planning/MesocycleGenerationTrace.cs", "Trazo.Infrastructure/DatabaseInitialization.cs", "Trazo.Infrastructure/EngineConfig/EngineConfigPublisher.cs",
        "Trazo.Infrastructure/Seeding/ExerciseCatalogArtifactExporter.cs", "Trazo.Infrastructure/Seeding/ExerciseCatalogSeeder.cs", "Trazo.Infrastructure/Seeding/ExerciseLibraryExporter.cs",
        "Trazo.Infrastructure/Seeding/ExerciseLibraryImportService.cs", "Trazo.Infrastructure/Seeding/ExerciseSeedReportService.cs",
        "Trazo.Training/Engine/TrainingExerciseAlternativeFinder.cs", "Trazo.Training/Engine/TrainingExerciseSelection.cs",
        "Trazo.Training/Engine/TrainingProgramGenerator.NeedSlots.cs", "Trazo.Training/Engine/TrainingProgramGenerator.cs",
        // The trace declarations compare the priorities before and after the tolerance step to say what it changed (and the fingerprint hashes them as input data); neither ranks anything with them.
        "Trazo.Application/Planning/InheritedConstraintDeclaration.cs",
        // (see TrainingSelectionFingerprint.cs)
        "Trazo.Training/Engine/TrainingSelectionFingerprint.cs"
    ];

    private static IEnumerable<string> FilesReading(string property) =>
        Directory.EnumerateFiles(Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), $@"\.{property}\b"))
            .Select(f => Path.GetRelativePath(Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src"), f).Replace('\\', '/')).Order();

    [Fact]
    public void NoFileOutsideTheAllowedListReadsTheCoefficientsOfTheCatalog()
    {
        // The list can only shrink. A new reader goes through IMuscleContributionProvider, not into this list.
        var unexpected = FilesReading("MuscleContributions").Except(MayReadContributions).ToList();
        Assert.True(unexpected.Count == 0, "These files read MuscleContributions without the provider: " + string.Join(", ", unexpected));
    }

    [Fact]
    public void NoFileOutsideTheAllowedListReadsTheSelectionPriority()
    {
        var unexpected = FilesReading("SelectionPriority").Except(MayReadPriority).ToList();
        Assert.True(unexpected.Count == 0, "These files read SelectionPriority outside the allowed list: " + string.Join(", ", unexpected));
    }

    [Fact]
    public void EveryPlaceThatReadsTheCatalogCoefficientsToCalculateAsksTheProvider()
    {
        var src = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src", "Trazo.Infrastructure", "Planning");
        var statistics = File.ReadAllText(Path.Combine(src, "TrainingPlanService.Statistics.cs"));
        var service = File.ReadAllText(Path.Combine(src, "TrainingPlanService.cs"));
        // F10: the progress tab keeps one read through the configuration in force (the exercise list); the muscle volumes of each workout and each block ask the provider of
        // the configuration of that record (ContributionsForRecordAsync), never the one in force now.
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(statistics, @"context\.Contributions\.Contributions\(").Count);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(statistics, @"provider!?\.Contributions\(").Count);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(statistics, @"ContributionsForRecordAsync\(").Count);
        Assert.Contains("context.Contributions.Contributions(e.Id, e.MuscleContributions)", service);
        Assert.Contains("ExerciseCandidateMapper.Map(await db.ExerciseCatalog.AsNoTracking().ToListAsync(ct), await CurrentEngineContextAsync(ct))", service);
        Assert.Contains("context.Contributions.Contributions(item.Id, item.MuscleContributions)", File.ReadAllText(Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src", "Trazo.Application", "Planning", "ExerciseCandidateMapper.cs")));
    }
}
