using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.F9;

/// <summary>F9.3: validate, publish, activate, roll back. Every test runs on its own disposable database.</summary>
public sealed class F9OperationsTests : F9Base
{
    private async Task<(string Hash, EngineOperationReport Report)> PublishedAsync()
    {
        await LegacyReadyAsync();
        var report = await PublishAsync();
        Assert.True(report.Accepted, string.Join("; ", report.Findings));
        return (report.ManifestHash!, report);
    }

    // ---- validate and publish

    [Fact]
    public async Task ValidatingWritesNothingAndSaysWhatWouldBePublished()
    {
        await LegacyReadyAsync();
        var before = (await RowCountAsync("engine_priority_models"), await RowCountAsync("engine_selection_rules"), await RowCountAsync("engine_configs"), await RowCountAsync("engine_activations"));
        var report = await WithToolsAsync((o, _, _, _) => o.ValidateAsync());
        Assert.True(report.Accepted, string.Join("; ", report.Findings));
        Assert.False(report.Executed);
        Assert.Equal((2, 1, 1, "priorities"), (report.Manifest!.ConfigId, report.Manifest.PriorityModel, report.Manifest.ContributionSet, report.Manifest.ChangeKind));
        Assert.Equal(1, report.Manifest.ParentConfigId);
        Assert.Equal("e8861ce857feda3211c775c573310251a64f624d77cf50ff51ffbe986f595a2b", report.Details["candidateSetHash"]);
        Assert.Equal(before, (await RowCountAsync("engine_priority_models"), await RowCountAsync("engine_selection_rules"), await RowCountAsync("engine_configs"), await RowCountAsync("engine_activations")));
    }

    [Fact]
    public async Task PublishingWithoutExecuteWritesNothing()
    {
        await LegacyReadyAsync();
        var report = await PublishAsync(execute: false);
        Assert.True(report.Accepted);
        Assert.False(report.Executed);
        Assert.Equal(1, await RowCountAsync("engine_configs"));
        Assert.Equal(1, await RowCountAsync("engine_priority_models"));
    }

    [Fact]
    public async Task PublishingSealsThreeRowsLeavesTheLogAloneAndChangesNothingTheEngineDoes()
    {
        await LegacyReadyAsync();
        var logBefore = await LogAsync();
        var legacy = await GenerateAsync(await SnapshotAsync(), new TestProfiles().Hypertrophy, 1);

        var (hash, report) = await PublishedAsync();
        Assert.True(report.Executed);
        Assert.Equal(2, await RowCountAsync("engine_configs"));
        Assert.Equal(2, await RowCountAsync("engine_priority_models"));
        Assert.Equal(2, await RowCountAsync("engine_selection_rules"));
        Assert.Equal(1, await RowCountAsync("engine_contribution_sets"));
        Assert.Equal(logBefore, await LogAsync());

        var snapshot = await SnapshotAsync();
        Assert.Equal(1, snapshot.Stamp.ConfigId);
        Assert.Null(snapshot.Context.Objective);
        Assert.Equal(legacy, await GenerateAsync(snapshot, new TestProfiles().Hypertrophy, 1));
        Assert.Equal(report.ManifestHash, hash);
        // It resolves, as a shadow candidate would, without being in force.
        var verified = await WithToolsAsync((_, service, _, _) => service.VerifyConfigurationAsync(2));
        Assert.NotNull(verified.Context.Objective);
        Assert.Equal(hash, verified.Stamp.ManifestHash);
    }

    [Fact]
    public async Task PublishingTwiceFindsTheSameRowsAndWritesNothing()
    {
        var (hash, _) = await PublishedAsync();
        var again = await PublishAsync();
        Assert.True(again.Accepted);
        Assert.False(again.Executed);
        Assert.Contains(again.Findings, f => f.Contains("already published", StringComparison.Ordinal));
        Assert.Equal(hash, again.ManifestHash);
        Assert.Equal(2, await RowCountAsync("engine_configs"));
        Assert.Equal(2, await RowCountAsync("engine_priority_models"));
    }

    [Fact]
    public async Task PublishingNeedsARoleAndTheManifestTheOperatorExpects()
    {
        await LegacyReadyAsync();
        Assert.False((await PublishAsync(role: EngineOperatorRole.None)).Accepted);
        var wrong = await PublishAsync(expected: "0000");
        Assert.False(wrong.Accepted);
        Assert.Contains(wrong.Findings, f => f.StartsWith("V-X02", StringComparison.Ordinal));
        Assert.Equal(1, await RowCountAsync("engine_configs"));
    }

    [Fact]
    public async Task ACatalogWithAnExerciseTheCandidateDoesNotClassifyIsNotPublished()
    {
        await SeedAndDivergeAsync();   // a custom exercise made in the panel, with no cell
        using (var db = Fixture.NewContext()) await Publisher(db).PublishLegacyAsync(EngineConfigTestSupport.SeedFolder());
        var report = await PublishAsync();
        Assert.False(report.Accepted);
        Assert.Contains(report.Findings, f => f.StartsWith("V-O06", StringComparison.Ordinal) && f.Contains("custom-bench", StringComparison.Ordinal));
        Assert.Equal(1, await RowCountAsync("engine_configs"));
        Assert.Equal(1, await RowCountAsync("engine_priority_models"));
    }

    // ---- activate

    [Fact]
    public async Task ActivatingNeedsEveryPieceOfTheAuthorizationAndTheRightRole()
    {
        var (hash, _) = await PublishedAsync();
        var log = await LogAsync();
        foreach (var bad in new[]
        {
            Request(2, hash, 1, role: EngineOperatorRole.Operator),
            Request(2, hash, 1, role: EngineOperatorRole.None),
            Request(2, "", 1), Request(2, hash, 1, authorization: ""), Request(2, hash, 1, id: ""), Request(2, hash, 1, reason: " "),
            Request(2, "00" + hash[2..], 1),
            Request(2, hash, 7)    // the configuration in force is not the one the operator saw
        })
        {
            var report = await ActivateAsync(bad);
            Assert.False(report.Accepted);
            Assert.False(report.Executed);
        }
        Assert.Equal(log, await LogAsync());
        Assert.Equal(1, (await SnapshotAsync()).Stamp.ConfigId);
    }

    [Fact]
    public async Task ADryRunChecksEverythingAndWritesNothing()
    {
        var (hash, _) = await PublishedAsync();
        var report = await ActivateAsync(Request(2, hash, 1, execute: false));
        Assert.True(report.Accepted, string.Join("; ", report.Findings));
        Assert.False(report.Executed);
        Assert.Equal("True", report.Details["dryRun"]);
        Assert.Single(await LogAsync());
    }

    [Fact]
    public async Task ActivationAppendsOneLineAndTheNextSnapshotAppliesTheRuleButNotTheSnapshotAlreadyTaken()
    {
        var (hash, _) = await PublishedAsync();
        var taken = await SnapshotAsync();
        var before = await LogAsync();

        Clock.Tick();
        var report = await ActivateAsync(Request(2, hash, 1));
        Assert.True(report.Accepted, string.Join("; ", report.Findings));
        Assert.True(report.Executed);

        var log = await LogAsync();
        Assert.Equal(before.Count + 1, log.Count);
        Assert.Equal(before, log.Take(before.Count).ToList());   // append-only: nothing before changed
        Assert.Equal((2, "global", false), (log[^1].ConfigId, log[^1].Scope, log[^1].Shadow));
        Clock.Tick();
        var now = await SnapshotAsync();
        Assert.Equal(2, now.Stamp.ConfigId);
        Assert.Equal(hash, now.Stamp.ManifestHash);
        Assert.Equal(PriorityCandidateRules.RuleVersion, now.Context.Objective!.RuleVersion);
        Assert.Equal(1, taken.Stamp.ConfigId);   // a request that resolved before keeps its own configuration
        Assert.Null(taken.Context.Objective);
    }

    [Fact]
    public async Task ARepeatedRequestIsRecognisedAndAStaleOneIsRefused()
    {
        var (hash, _) = await PublishedAsync();
        Clock.Tick();
        Assert.True((await ActivateAsync(Request(2, hash, 1))).Executed);
        Clock.Tick();
        var repeated = await ActivateAsync(Request(2, hash, 1));
        Assert.False(repeated.Executed);
        Assert.Contains(repeated.Findings, f => f.StartsWith("V-X08", StringComparison.Ordinal));
        // Another operator who read the log before the first one acted: same target, another id, expecting the old configuration in force.
        var stale = await ActivateAsync(Request(2, hash, 1, id: "act-2"));
        Assert.False(stale.Accepted);
        Assert.Contains(stale.Findings, f => f.StartsWith("V-X12", StringComparison.Ordinal) || f.StartsWith("V-X13", StringComparison.Ordinal));
        Assert.Equal(2, (await LogAsync()).Count);
    }

    [Fact]
    public async Task ARepeatedIdForAnotherConfigurationIsRefused()
    {
        var (hash, _) = await PublishedAsync();
        Clock.Tick();
        Assert.True((await ActivateAsync(Request(2, hash, 1, id: "same"))).Executed);
        var other = await ActivateAsync(Request(1, "x", 2, id: "same"));
        Assert.False(other.Accepted);
        Assert.Contains(other.Findings, f => f.Contains("another configuration", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AConfigurationThatDoesNotResolveIsNeverActivated()
    {
        var (hash, _) = await PublishedAsync();
        // The tables are sealed by the database in production; here the damage is done by hand to prove that activation checks the content again, right before.
        await ExecuteAsync("UPDATE engine_priority_models SET \"ContentJson\" = replace(\"ContentJson\", 'LONG-TRI', 'LONG-HAM') WHERE \"Version\" = 1");
        var report = await ActivateAsync(Request(2, hash, 1));
        Assert.False(report.Accepted);
        Assert.Contains(report.Findings, f => f.StartsWith("V-X14", StringComparison.Ordinal));
        Assert.Single(await LogAsync());
    }

    [Fact]
    public async Task AChangedCatalogMakesThePublishedConfigurationUnactivatable()
    {
        var (hash, _) = await PublishedAsync();
        await ExecuteAsync("UPDATE exercise_catalog SET \"MovementPattern\" = 'Hinge' WHERE exercise_id = 'bench-press'");
        var report = await ActivateAsync(Request(2, hash, 1));
        Assert.False(report.Accepted);
        Assert.Contains(report.Findings, f => f.StartsWith("V-X14", StringComparison.Ordinal) && f.Contains("V-O05", StringComparison.Ordinal));
    }

    // ---- roll back

    [Fact]
    public async Task RollingBackAppendsALineThatPointsAtTheEarlierConfigurationAndEditsNothing()
    {
        var (hash, _) = await PublishedAsync();
        Clock.Tick();
        Assert.True((await ActivateAsync(Request(2, hash, 1))).Executed);
        var before = await LogAsync();
        var legacyManifest = (await SnapshotAsync()).Stamp;
        Clock.Tick();
        var legacyHash = (await WithToolsAsync((_, service, _, _) => service.VerifyConfigurationAsync(1))).Stamp.ManifestHash;

        var report = await RollbackAsync(Request(-1, legacyHash, 2, id: "rb-1", reason: "rollback rehearsal"), toPrevious: true);
        Assert.True(report.Accepted, string.Join("; ", report.Findings));
        Assert.True(report.Executed);
        var log = await LogAsync();
        Assert.Equal(before.Count + 1, log.Count);
        Assert.Equal(before, log.Take(before.Count).ToList());
        Assert.Equal(1, log[^1].ConfigId);
        Clock.Tick();
        var snapshot = await SnapshotAsync();
        Assert.Equal(1, snapshot.Stamp.ConfigId);
        Assert.Null(snapshot.Context.Objective);
        // The candidate stays published: a configuration is never deleted by going back, and the past still resolves to it.
        Assert.Equal(2, await RowCountAsync("engine_configs"));
        var past = await WithToolsAsync((_, service, _, _) => service.ForRecordAsync(2, null));
        Assert.Equal((2, ConfigSource.Stored), (past.Resolution.ConfigId, past.Resolution.Source));
        _ = legacyManifest;
    }

    [Fact]
    public async Task ARollbackToAConfigurationThatWasNeverInForceIsRefusedAndSoIsOneWithAnotherHash()
    {
        var (hash, _) = await PublishedAsync();
        var never = await RollbackAsync(Request(2, hash, 1, id: "rb-x"));
        Assert.False(never.Accepted);
        Assert.Contains(never.Findings, f => f.StartsWith("V-X10", StringComparison.Ordinal));
        Clock.Tick();
        Assert.True((await ActivateAsync(Request(2, hash, 1))).Executed);
        var wrong = await RollbackAsync(Request(1, "deadbeef", 2, id: "rb-y"));
        Assert.False(wrong.Accepted);
        Assert.Contains(wrong.Findings, f => f.StartsWith("V-X11", StringComparison.Ordinal));
        Assert.Equal(2, (await LogAsync()).Count);
    }

    // ---- the muscle model never moves

    [Fact]
    public async Task ActivatingAndRollingBackKeepTheSameContributionSetByteForByte()
    {
        var (hash, _) = await PublishedAsync();
        var setBefore = await WithToolsAsync(async (_, _, store, _) => (await store.GetContributionSetAsync(1))!.Hash());
        var rows = await RowCountAsync("engine_contribution_sets");
        Clock.Tick();
        Assert.True((await ActivateAsync(Request(2, hash, 1))).Executed);
        var inForce = await SnapshotAsync();
        Assert.Equal(1, inForce.Stamp.ContributionSet);
        Clock.Tick();
        var legacyHash = (await WithToolsAsync((_, service, _, _) => service.VerifyConfigurationAsync(1))).Stamp.ManifestHash;
        Assert.True((await RollbackAsync(Request(1, legacyHash, 2, id: "rb"))).Executed);
        Assert.Equal(setBefore, await WithToolsAsync(async (_, _, store, _) => (await store.GetContributionSetAsync(1))!.Hash()));
        Assert.Equal(rows, await RowCountAsync("engine_contribution_sets"));
        var status = await WithToolsAsync((o, _, _, _) => o.StatusAsync());
        Assert.True(status.Accepted, string.Join("; ", status.Findings));
    }

    [Fact]
    public async Task AConfigurationThatAlsoChangesTheContributionSetCannotBeActivatedWhateverItsKindSays()
    {
        var (_, _) = await PublishedAsync();
        // A forged manifest: another contribution set under the "priorities" kind. The sealed set 2 is a copy of set 1 with one coefficient moved.
        var set1 = await WithToolsAsync(async (_, _, store, _) => (await store.GetContributionSetAsync(1))!);
        var moved = new ContributionSetContent(set1.Exercises.ToDictionary(e => e.Key, e => e.Key == "bench-press"
            ? (IReadOnlyDictionary<string, decimal>)e.Value.ToDictionary(v => v.Key, v => v.Key == "Triceps" ? 1m : v.Value) : e.Value));
        var forged = new EngineConfigManifest(3, 1, 2, 1, 1, "0.42.0", 2, "priorities");
        await ExecuteSqlAsync($"INSERT INTO engine_contribution_sets (\"Version\", \"ContentJson\", \"ContentHash\", \"ParentVersion\", \"Basis\", \"PublishedAt\", \"Note\") VALUES (2, {moved.ToCanonicalJson()}, {moved.Hash()}, 1, 'proposal', '2026-12-23 00:00:00', 'forged')");
        await ExecuteSqlAsync($"INSERT INTO engine_configs (\"ConfigId\", \"SchemaVersion\", \"ContributionSet\", \"PriorityModel\", \"SelectionRule\", \"EngineMin\", \"ParentConfigId\", \"ChangeKind\", \"ConfigHash\", \"CreatedAt\", \"AuthorRole\", \"Note\") VALUES (3, 1, 2, 1, 1, '0.42.0', 2, 'priorities', {forged.Hash()}, '2026-12-23 00:00:00', 'owner', 'forged')");
        var report = await ActivateAsync(Request(3, forged.Hash(), 1, id: "forged"));
        Assert.False(report.Accepted);
        Assert.Contains(report.Findings, f => f.StartsWith("V-E12", StringComparison.Ordinal) || f.StartsWith("V-X14", StringComparison.Ordinal));
        Assert.Single(await LogAsync());
    }

    [Fact]
    public async Task ACoefficientsConfigurationIsOutsideThePolicyOfTheStage()
    {
        await LegacyReadyAsync();
        var forged = new EngineConfigManifest(2, 1, 1, 0, 0, "0.42.0", 1, "coefficients");
        await ExecuteSqlAsync($"INSERT INTO engine_configs (\"ConfigId\", \"SchemaVersion\", \"ContributionSet\", \"PriorityModel\", \"SelectionRule\", \"EngineMin\", \"ParentConfigId\", \"ChangeKind\", \"ConfigHash\", \"CreatedAt\", \"AuthorRole\", \"Note\") VALUES (2, 1, 1, 0, 0, '0.42.0', 1, 'coefficients', {forged.Hash()}, '2026-12-23 00:00:00', 'owner', 'forged')");
        var report = await ActivateAsync(Request(2, forged.Hash(), 1));
        Assert.False(report.Accepted);
        Assert.Contains(report.Findings, f => f.StartsWith("V-E11", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ThePlanOfAnEarlierConfigurationKeepsItsIdAfterTheActivation()
    {
        var (hash, _) = await PublishedAsync();
        var stamp = (await SnapshotAsync()).Stamp;
        Clock.Tick();
        Assert.True((await ActivateAsync(Request(2, hash, 1))).Executed);
        var record = await WithToolsAsync((_, service, _, _) => service.ForRecordAsync(stamp.ConfigId, Clock.Now));
        Assert.Equal((1, ConfigSource.Stored), (record.Resolution.ConfigId, record.Resolution.Source));
    }

    [Fact]
    public void OnlyTheOperationsAndTheLegacyCaptureEverAppendToTheActivationLogAndNoHttpSurfaceReachesThem()
    {
        var src = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src");
        var writers = Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .Where(f => File.ReadAllText(f).Contains("EngineActivations.Add", StringComparison.Ordinal)).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["EngineConfigOperations.cs", "EngineConfigPublisher.cs"], writers);
        var users = Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar))
            .Where(f => File.ReadAllText(f).Contains("EngineConfigOperations", StringComparison.Ordinal)).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["DependencyInjection.cs", "EngineConfigOperations.cs", "Program.cs"], users);
    }
}
