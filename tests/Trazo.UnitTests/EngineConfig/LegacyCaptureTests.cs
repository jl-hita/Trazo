using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>Shared setup: an installation that has been running (the seed, plus an exercise the seed does not have), before the version that captures.</summary>
public abstract class LegacyCaptureBase : IDisposable
{
    protected readonly SetupFixture Fixture = new();
    protected const string CustomId = "custom-bench";

    protected LegacyCaptureBase()
    {
        using var db = Fixture.NewContext();
        ExerciseTestSchema.Create(db);
        EngineConfigTestSupport.CreateTables(db);
    }

    public void Dispose() => Fixture.Dispose();

    /// <summary>The state of production the seed alone cannot reproduce: a row made in the panel, and a seed row whose priority is not the seed's.</summary>
    protected async Task SeedAndDivergeAsync()
    {
        using var db = Fixture.NewContext();
        await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        var template = await db.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == "bench-press");
        template.Id = CustomId;
        template.Source = "trazo";
        template.SeedVersion = 0;
        template.SelectionPriority = 100;
        template.MuscleContributions = new Dictionary<string, decimal> { ["Chest"] = 1m, ["Triceps"] = 0.5m, ["FrontDeltoid"] = 0.5m };
        db.ExerciseCatalog.Add(template);
        await db.SaveChangesAsync();
        // A seed row the seed would put back, as it stood in production when the seed said something else.
        await db.Database.ExecuteSqlRawAsync("UPDATE exercise_catalog SET \"SelectionPriority\" = 91 WHERE exercise_id = 'hack-squat'");
    }

    protected EngineConfigPublisher Publisher(TrazoDbContext db, IConfiguration? configuration = null) =>
        new(db, TimeProvider.System, NullLogger<EngineConfigPublisher>.Instance, configuration);

    protected async Task<IReadOnlyList<ExerciseCatalogItem>> RowsAsync()
    {
        using var db = Fixture.NewContext();
        return await db.ExerciseCatalog.AsNoTracking().OrderBy(e => e.Id).ToListAsync();
    }

    protected async Task<EngineContext> SealedContextAsync()
    {
        using var db = Fixture.NewContext();
        var service = new EngineConfigService(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, NullLogger<EngineConfigService>.Instance);
        return await service.CurrentContextAsync();
    }
}

/// <summary>R1: what the configuration seals is what the engine consumed, and it is taken from the catalog, not from a file.</summary>
public sealed class LegacyCaptureTests : LegacyCaptureBase
{
    // ---- A. fidelity of the capture

    [Fact]
    public async Task TheCaptureIsTheEffectiveCatalogIncludingWhatTheSeedDoesNotHaveAndSaysHowItDiffersFromTheSeed()
    {
        await SeedAndDivergeAsync();
        var rows = await RowsAsync();
        using var db = Fixture.NewContext();
        var report = await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.Equal(["contribution set 1", "priority model 0", "selection rule 0", "configuration 1", "activation legacy-1-initial"], report.Inserted);

        var store = new EngineConfigStore(db, new EngineConfigCache());
        var set = (await store.GetContributionSetAsync(1))!;
        var model = (await store.GetPriorityModelAsync(0))!;
        Assert.Equal(rows.Count, set.Exercises.Count);                           // every row, the seed's and the other
        Assert.Contains(CustomId, set.Exercises.Keys);
        foreach (var row in rows)
        {
            Assert.Equal(row.MuscleContributions.OrderBy(p => p.Key), set.Exercises[row.Id].OrderBy(p => p.Key));
            Assert.Equal(row.SelectionPriority, model.LegacyPriority[row.Id]);
            Assert.Equal(row.LiftSpecificity, model.LiftSpecificity.GetValueOrDefault(row.Id, ""));
        }
        Assert.Equal(91, model.LegacyPriority["hack-squat"]);                    // what the engine consumed, not what the seed says

        var provenance = System.Text.Json.JsonDocument.Parse((await db.EngineContributionSets.AsNoTracking().SingleAsync()).ProvenanceJson!).RootElement;
        Assert.Equal("catalog-table", provenance.GetProperty("source").GetString());
        Assert.Equal(rows.Count, provenance.GetProperty("rows").GetInt32());
        Assert.Equal(set.Hash(), provenance.GetProperty("setHash").GetString());
        Assert.Equal(model.Hash(), provenance.GetProperty("modelHash").GetString());
        Assert.Matches("^[0-9a-f]{64}$", provenance.GetProperty("seedSha256").GetString()!);
        Assert.Equal(2, provenance.GetProperty("differencesFromSeed").GetInt32());   // the panel row and the priority of hack-squat
        Assert.Contains(provenance.GetProperty("differenceSample").EnumerateArray().Select(x => x.GetString()), x => x!.StartsWith(CustomId));
    }

    [Fact]
    public async Task TheProvenanceIsOutsideTheHashSoTheSameValuesGiveTheSameHash()
    {
        await SeedAndDivergeAsync();
        using var db = Fixture.NewContext();
        var report = await Publisher(db).CaptureAsync(EngineConfigTestSupport.SeedFolder());
        await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        var stored = await db.EngineContributionSets.AsNoTracking().SingleAsync();
        Assert.Equal(report.SetHash, stored.ContentHash);
        Assert.Equal(stored.ContentHash, EngineCanonical.Sha256Hex(stored.ContentJson));
        Assert.DoesNotContain("provenance", stored.ContentJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EquivalentInputsGiveTheSameContentAndTheSameHash()
    {
        var a = new[]
        {
            new CapturedRow("squat", true, new Dictionary<string, decimal> { ["Quadriceps"] = 1m, ["Glutes"] = 0.5m }, 70, "Reference"),
            new CapturedRow("curl", true, new Dictionary<string, decimal> { ["Biceps"] = 1.0000m }, 40, "")
        };
        var b = new[]
        {
            new CapturedRow("curl", true, new Dictionary<string, decimal> { ["Biceps"] = 1m }, 40, ""),
            new CapturedRow("squat", true, new Dictionary<string, decimal> { ["Glutes"] = 0.50m, ["Quadriceps"] = 1m }, 70, "Reference")
        };
        var one = EngineLegacyCapture.From(a);
        var two = EngineLegacyCapture.From(b);
        Assert.Equal(one.Set.ToCanonicalJson(), two.Set.ToCanonicalJson());
        Assert.Equal(one.Set.Hash(), two.Set.Hash());
        Assert.Equal(one.Model.Hash(), two.Model.Hash());
        Assert.True(one.Accepted);
        Assert.Equal(new[] { "squat" }, one.Model.LiftSpecificity.Keys);             // no specificity is not written
    }

    [Fact]
    public async Task WhatTheEngineNormalisesIsKeptAsStoredAndRecordedAndTheEngineNormalisesItTheSameWay()
    {
        await SeedAndDivergeAsync();
        using (var db = Fixture.NewContext())
            await db.Database.ExecuteSqlRawAsync("UPDATE exercise_catalog SET \"SelectionPriority\" = 150 WHERE exercise_id = 'hack-squat'; UPDATE exercise_catalog SET \"LiftSpecificity\" = 'Bogus' WHERE exercise_id = 'front-squat'");
        var rows = await RowsAsync();
        var live = ExerciseCandidateMapper.Map(rows).Candidates.ToDictionary(c => c.ExerciseId);
        using (var db = Fixture.NewContext())
            await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());

        var sealedContext = await SealedContextAsync();
        var viaSealed = ExerciseCandidateMapper.Map(rows, sealedContext).Candidates.ToDictionary(c => c.ExerciseId);
        Assert.Equal(100, live["hack-squat"].SelectionPriority);                  // clamped by the engine...
        Assert.Equal(100, viaSealed["hack-squat"].SelectionPriority);             // ...in the same place, on the sealed 150
        Assert.Null(live["front-squat"].LiftSpecificity);
        Assert.Null(viaSealed["front-squat"].LiftSpecificity);
        using var check = Fixture.NewContext();
        var findings = System.Text.Json.JsonDocument.Parse((await check.EngineContributionSets.AsNoTracking().SingleAsync()).ProvenanceJson!)
            .RootElement.GetProperty("findings").EnumerateArray().Select(x => x.GetString()!).ToList();
        Assert.Contains(findings, f => f.Contains("hack-squat") && f.Contains("clamped"));
        Assert.Contains(findings, f => f.Contains("front-squat") && f.Contains("not recognised"));
        Assert.Equal(150, (await new EngineConfigStore(check).GetPriorityModelAsync(0))!.LegacyPriority["hack-squat"]);
    }

    [Fact]
    public void IncompleteAmbiguousOrIncompatibleCapturesAreRejected()
    {
        static CapturedRow Row(string id, decimal value = 1m) => new(id, true, new Dictionary<string, decimal> { ["Chest"] = value }, 50, "");
        Assert.Contains(EngineLegacyCapture.From([]).Rejections, r => r.Contains("no exercise"));
        Assert.Contains(EngineLegacyCapture.From([Row("a"), Row("a")]).Rejections, r => r.Contains("more than once"));
        Assert.Contains(EngineLegacyCapture.From([Row("")]).Rejections, r => r.Contains("no exercise id"));
        Assert.Contains(EngineLegacyCapture.From([Row("a", -0.5m)]).Rejections, r => r.Contains("negative"));
        Assert.Contains(EngineLegacyCapture.From([Row("a", 0.12345m)]).Rejections, r => r.Contains("canonical"));   // would be rounded: refused
        Assert.Contains(EngineLegacyCapture.From([new CapturedRow("a", true, null!, 50, "")]).Rejections, r => r.Contains("missing"));
        Assert.True(EngineLegacyCapture.From([Row("a", 0.1234m)]).Accepted);
    }

    [Fact]
    public async Task ARejectedCaptureWritesNothingAndAnEmptyCatalogIsDeferred()
    {
        using (var db = Fixture.NewContext())
        {
            var deferred = await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
            Assert.True(deferred.Deferred);
            Assert.Empty(deferred.Inserted);
            Assert.Equal(0, await db.EngineContributionSets.CountAsync());
        }

        await SeedAndDivergeAsync();
        using (var db = Fixture.NewContext())
            await db.Database.ExecuteSqlRawAsync("UPDATE exercise_catalog SET \"MuscleContributions\" = '{{\"Chest\":0.12345}}' WHERE exercise_id = 'hack-squat'");
        using (var db = Fixture.NewContext())
        {
            var report = await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
            Assert.True(report.Rejected);
            Assert.Empty(report.Inserted);
            Assert.Equal(0, await db.EngineContributionSets.CountAsync());
            Assert.Equal(0, await db.EngineActivations.CountAsync());
        }
    }

    [Fact]
    public async Task TheHashesTheOwnerReviewedGateThePublication()
    {
        await SeedAndDivergeAsync();
        using var db = Fixture.NewContext();
        var dryRun = await Publisher(db).CaptureAsync(EngineConfigTestSupport.SeedFolder());
        Assert.True(dryRun.Accepted);
        Assert.Equal(0, await db.EngineContributionSets.CountAsync());           // a dry run writes nothing

        var wrong = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { [EngineConfigPublisher.ExpectedSetHashKey] = new string('0', 64), [EngineConfigPublisher.ExpectedModelHashKey] = dryRun.ModelHash }).Build();
        var refused = await Publisher(db, wrong).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.True(refused.Rejected);
        Assert.Equal(0, await db.EngineContributionSets.CountAsync());

        var right = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { [EngineConfigPublisher.ExpectedSetHashKey] = dryRun.SetHash, [EngineConfigPublisher.ExpectedModelHashKey] = dryRun.ModelHash }).Build();
        var published = await Publisher(db, right).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        Assert.False(published.Rejected);
        Assert.Equal(dryRun.SetHash, (await db.EngineContributionSets.AsNoTracking().SingleAsync()).ContentHash);
    }

    [Fact]
    public async Task TheSealedContentIsTheSameFromAnInstallationThatWasSeededFromScratchAsFromOneThatHasBeenRunning()
    {
        // A new installation: nothing before the seed (deferred), then the capture of what the seed wrote.
        using (var db = Fixture.NewContext())
            Assert.True((await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder())).Deferred);
        using (var db = Fixture.NewContext())
            await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        using (var db = Fixture.NewContext())
        {
            var report = await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
            Assert.Equal(5, report.Inserted.Count);
            var seed = await ExerciseSeed.LoadAsync(EngineConfigTestSupport.SeedFolder());
            var (seedSet, seedModel, _) = EngineConfigPublisher.LegacyContent(seed.Entries);
            Assert.Equal(seedSet.Hash(), (await db.EngineContributionSets.AsNoTracking().SingleAsync()).ContentHash);   // seed == catalog here
            Assert.Equal(seedModel.Hash(), (await db.EnginePriorityModels.AsNoTracking().SingleAsync()).ContentHash);
        }
    }

    // ---- B. immutability: nothing that changes the live columns changes what the engine does

    [Fact]
    public async Task ChangingTheLiveColumnsAfterTheCaptureChangesNothingTheEngineDoes()
    {
        await SeedAndDivergeAsync();
        using (var db = Fixture.NewContext())
            await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        var context = await SealedContextAsync();
        var before = ExerciseCandidateMapper.Map(await RowsAsync(), context).Candidates;

        using (var db = Fixture.NewContext())
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE exercise_catalog SET \"SelectionPriority\" = 1, \"LiftSpecificity\" = '', \"MuscleContributions\" = '{{\"Chest\":0.5}}' WHERE exercise_id IN ('hack-squat','bench-press','custom-bench')");
        var after = ExerciseCandidateMapper.Map(await RowsAsync(), await SealedContextAsync()).Candidates;
        Assert.Equal(CatalogFingerprint.Canonicalize(before), CatalogFingerprint.Canonicalize(after));

        var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, ["barbell", "bench", "squat-rack", "dumbbell", "cable"],
            null, null, 12, 75, TrainingProgramSplit.UpperLower);
        var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
        Assert.Equal(Render(MesocycleGenerator.Generate(profile, 7, slot, before)), Render(MesocycleGenerator.Generate(profile, 7, slot, after)));
        // The live columns, read the old way, would now give another candidate set: the difference the sealing removes.
        Assert.NotEqual(CatalogFingerprint.Canonicalize(before), CatalogFingerprint.Canonicalize(ExerciseCandidateMapper.Map(await RowsAsync()).Candidates));
    }

    [Fact]
    public async Task AnExerciseTheConfigurationDoesNotKnowIsNotACandidateUntilANewConfigurationHasIt()
    {
        await SeedAndDivergeAsync();
        using (var db = Fixture.NewContext())
            await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        using (var db = Fixture.NewContext())
        {
            var template = await db.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == "bench-press");
            template.Id = "made-later"; template.SelectionPriority = 100; template.SeedVersion = 0;
            db.ExerciseCatalog.Add(template);
            await db.SaveChangesAsync();
        }
        var result = ExerciseCandidateMapper.Map(await RowsAsync(), await SealedContextAsync());
        Assert.DoesNotContain(result.Candidates, c => c.ExerciseId == "made-later");
        Assert.Contains(result.Skipped, s => s.ExerciseId == "made-later" && s.Reason.Contains("configuration"));
        Assert.Contains(result.Candidates, c => c.ExerciseId == CustomId);        // the one that existed at the capture still is
    }

    [Fact]
    public async Task TheSeederHoldsBackTheSealedColumnsAndStillWritesTheRest()
    {
        await SeedAndDivergeAsync();
        using (var db = Fixture.NewContext())
            await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        var before = await RowsAsync();

        using (var db = Fixture.NewContext())
        {
            var guard = new EngineConfigService(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, NullLogger<EngineConfigService>.Instance);
            await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance, guard).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        }
        var after = await RowsAsync();
        // The seed says hack-squat has another priority than the one sealed (91): the seeder did not put it back.
        Assert.Equal(91, after.Single(e => e.Id == "hack-squat").SelectionPriority);
        Assert.Equal(before.Select(r => r.SelectionPriority), after.Select(r => r.SelectionPriority));
        Assert.Equal(before.Count, after.Count);
    }

    [Fact]
    public async Task WhenTheSealedRowsCannotBeKnownTheSeederProtectsEveryExistingRow()
    {
        await SeedAndDivergeAsync();                                              // seeded, never captured (for instance a rejected capture)
        using var db = Fixture.NewContext();
        var guard = new EngineConfigService(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, NullLogger<EngineConfigService>.Instance);
        Assert.Null(await guard.ProtectedExerciseIdsAsync());
        await new ExerciseCatalogSeeder(db, NullLogger<ExerciseCatalogSeeder>.Instance, guard).SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        Assert.Equal(91, (await RowsAsync()).Single(e => e.Id == "hack-squat").SelectionPriority);
    }

    // ---- C. every consumer goes through the providers

    [Fact]
    public void NoConsumerOfTheThreeColumnsReadsThemOutsideTheProvidersExceptWhereDocumented()
    {
        var root = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src");
        string Read(params string[] parts) => File.ReadAllText(Path.Combine([root, .. parts]));
        var service = Read("Trazo.Infrastructure", "Planning", "TrainingPlanService.cs");
        var statistics = Read("Trazo.Infrastructure", "Planning", "TrainingPlanService.Statistics.cs");

        // The service: candidates, rolling load, statistics and the delivery of priority lifts all ask the context.
        Assert.Contains("ExerciseCandidateMapper.Map(await db.ExerciseCatalog.AsNoTracking().ToListAsync(ct), await CurrentEngineContextAsync(ct))", service);
        Assert.Contains("context.Contributions.Contributions(e.Id, e.MuscleContributions)", service);
        Assert.Contains("engine.Priorities.LiftSpecificity(e.Id, e.LiftSpecificity)", service);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(statistics, @"context\.Contributions\.Contributions\(").Count);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(statistics, @"context\.Contributions\.Covers\(").Count);
        // The mapper reads each of the three through the context, and skips what the configuration does not know.
        var mapper = Read("Trazo.Application", "Planning", "ExerciseCandidateMapper.cs");
        Assert.Contains("context.Contributions.Contributions(item.Id, item.MuscleContributions)", mapper);
        Assert.Contains("context.Priorities.LegacyPriority(item.Id, item.SelectionPriority)", mapper);
        Assert.Contains("context.Priorities.LiftSpecificity(item.Id, item.LiftSpecificity)", mapper);
        Assert.Contains("!context.Covers(item.Id)", mapper);
        // Nothing in the service reads the live LiftSpecificity or the live priority of the catalog on its own.
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(service, @"EngineContext\.Live").Count);       // the one fallback

        // The callers that ask for candidates without a configuration (the live columns): the administration previews and one repair.
        // They do not shape plans. Listing them here is what keeps a new one from appearing unnoticed; the follow-up is R4.
        var withoutContext = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}"))
            .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), @"ExerciseCandidateMapper\.Map\((?<args>[^;]*)\);")
                .Where(m => !m.Groups["args"].Value.Contains("Context") && !m.Groups["args"].Value.Contains("context"))
                .Select(_ => Path.GetFileName(f))).Order().ToList();
        Assert.Equal(["AdminOverviewService.cs", "AdminPlanningEndpoints.cs", "AdminPlanningEndpoints.cs", "ShoulderPressRepair.cs"], withoutContext);
    }

    [Fact]
    public void OnlyTheSeederTheAdministrationAndTheImporterWriteTheThreeColumnsAndEachAsksTheGuard()
    {
        var root = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src");
        var writers = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}"))
            .Where(f => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f),
                @"\.(SelectionPriority|MuscleContributions|LiftSpecificity)\s*=[^=>]|""(SelectionPriority|MuscleContributions|LiftSpecificity)"" *="))
            .ToList();
        Assert.Equal(["AdminExercisesEndpoints.cs", "ExerciseCatalogSeeder.cs", "ExerciseLibraryImportService.cs"], writers.Select(Path.GetFileName).Order().ToList());
        Assert.All(writers, f => Assert.Contains("ngineField", File.ReadAllText(f)));
    }

    // ---- E. the legacy baseline against the sealed configuration, over a grid

    [Fact]
    public async Task OverTheGridTheSealedConfigurationGivesExactlyWhatTheLiveColumnsGave()
    {
        await SeedAndDivergeAsync();                                              // includes a priority off the seed's and a row the seed lacks
        var rows = await RowsAsync();
        var baseline = ExerciseCandidateMapper.Map(rows).Candidates;               // the engine as it was: live columns
        using (var db = Fixture.NewContext())
            await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        var sealedResult = ExerciseCandidateMapper.Map(rows, await SealedContextAsync());

        Assert.Empty(sealedResult.Skipped.Where(s => s.Reason.Contains("configuration")));
        Assert.Equal(CatalogFingerprint.Canonicalize(baseline), CatalogFingerprint.Canonicalize(sealedResult.Candidates));

        var equipments = new[] { new[] { "barbell", "bench", "squat-rack", "dumbbell", "cable", "machine" }, new[] { "dumbbell", "bench" }, Array.Empty<string>() };
        var splits = new[] { TrainingProgramSplit.Automatic, TrainingProgramSplit.FullBody, TrainingProgramSplit.UpperLower, TrainingProgramSplit.PushPullLegs };
        var compared = 0;
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength, TrainingGoal.GeneralFitness })
        foreach (var experience in new[] { TrainingExperience.Beginner, TrainingExperience.Intermediate, TrainingExperience.Advanced })
        foreach (var split in splits)
        foreach (var equipment in equipments)
        foreach (var seed in new[] { 1, 7 })
        {
            var profile = PlanTestCatalog.Profile(goal, experience, 4, equipment, null, null, 12, 75, split);
            var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
            Assert.Equal(Render(MesocycleGenerator.Generate(profile, seed, slot, baseline)), Render(MesocycleGenerator.Generate(profile, seed, slot, sealedResult.Candidates)));
            compared++;
        }
        Assert.Equal(3 * 3 * 4 * 3 * 2, compared);
    }

    // ---- D. history and restarts

    [Fact]
    public async Task PublishingAgainAfterARestartOrFromTwoInstancesAtOnceChangesNothing()
    {
        await SeedAndDivergeAsync();
        using (var db = Fixture.NewContext())
            await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        string State()
        {
            using var db = Fixture.NewContext();
            return string.Join("|", db.EngineContributionSets.AsNoTracking().Select(x => x.ContentHash + x.ProvenanceJson).AsEnumerable()
                .Concat(db.EnginePriorityModels.AsNoTracking().Select(x => x.ContentHash + x.ProvenanceJson).AsEnumerable())
                .Concat(db.EngineActivations.AsNoTracking().Select(x => x.ActivationId).AsEnumerable()));
        }
        var before = State();
        // The catalog changed in the meantime (a new exercise, another priority): a second start must not re-capture.
        using (var db = Fixture.NewContext())
            await db.Database.ExecuteSqlRawAsync("UPDATE exercise_catalog SET \"SelectionPriority\" = 3");
        var reports = await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
        {
            using var db = Fixture.NewContext();
            return await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        }));
        Assert.All(reports, r => Assert.Empty(r.Inserted));
        Assert.Equal(before, State());
    }

    [Fact]
    public async Task ARecordWithoutAnIdStillResolvesToTheLegacyConfigurationByDate()
    {
        await SeedAndDivergeAsync();
        using var db = Fixture.NewContext();
        await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        var service = new EngineConfigService(new EngineConfigStore(db, new EngineConfigCache()), TimeProvider.System, NullLogger<EngineConfigService>.Instance);
        var old = await service.ForRecordAsync(null, DateTimeOffset.UtcNow.AddMinutes(5));
        Assert.Equal(1, old.Manifest!.ConfigId);
        Assert.False(old.Resolution.Exact);                                       // approximate, as it always was said to be
        var stamped = await service.ForRecordAsync(1, null);
        Assert.True(stamped.Resolution.Exact);
        Assert.Equal(EngineVersion, TrainingProgramGenerator.EngineVersion);
    }

    private const string EngineVersion = "0.42.0";

    private static string Render(MesocycleGeneration result) =>
        string.Join("\n", result.Sessions.Select(s => $"{s.WeekNumber}|{s.Date:yyyy-MM-dd}|{s.Day}|{s.Title}|{s.EstimatedDurationMinutes}|{s.PrescriptionJson}"))
        + (result.Quality is { } quality ? string.Join("||", quality.Warnings) : "");
}
