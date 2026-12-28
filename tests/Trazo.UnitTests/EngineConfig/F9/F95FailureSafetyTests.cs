using Microsoft.EntityFrameworkCore;
using Trazo.Infrastructure.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.F9;

/// <summary>
/// F9.7: a failure in the middle of an operation leaves nothing half done. The database is made to refuse the last write of each operation; everything the operation had
/// already written in the same transaction must be gone, and the configuration in force must be the one from before.
/// </summary>
public sealed class F95FailureSafetyTests : F9Base
{
    private static readonly EngineOperationActor Actor = new(Guid.NewGuid(), "aa-0123456789abcdef01234567", "superadmin", "password+totp");

    private static readonly string[] Tables = ["engine_priority_models", "engine_selection_rules", "engine_configs", "engine_activations"];

    private async Task<int[]> CountsAsync()
    {
        var counts = new List<int>();
        foreach (var table in Tables) counts.Add(await RowCountAsync(table));
        return [.. counts];
    }

    [Fact]
    public async Task APublishThatFailsOnItsLastWriteLeavesNoPartialRows()
    {
        await LegacyReadyAsync();
        var before = await CountsAsync();
        await ExecuteAsync("CREATE TRIGGER refuse_config BEFORE INSERT ON engine_configs WHEN NEW.ConfigId > 1 BEGIN SELECT RAISE(ABORT, 'simulated failure'); END;");
        await Assert.ThrowsAnyAsync<Exception>(() => WithToolsAsync((o, _, _, _) => o.PublishAsync(true, null, default, Actor)));
        Assert.Equal(before, await CountsAsync());

        // Once the fault is gone the same publication works, so the failure left no half-written model or rule in its way.
        await ExecuteAsync("DROP TRIGGER refuse_config");
        var published = await WithToolsAsync((o, _, _, _) => o.PublishAsync(true, null, default, Actor));
        Assert.True(published.Executed, string.Join("; ", published.Findings));
    }

    [Fact]
    public async Task AnActivationThatFailsOnTheLogWriteLeavesTheConfigurationInForceUntouched()
    {
        await LegacyReadyAsync();
        var published = await WithToolsAsync((o, _, _, _) => o.PublishAsync(true, null, default, Actor));
        var hash = published.ManifestHash!;
        var configId = published.Manifest!.ConfigId;
        var before = await CountsAsync();
        await ExecuteAsync("CREATE TRIGGER refuse_line BEFORE INSERT ON engine_activations WHEN NEW.ConfigId > 1 BEGIN SELECT RAISE(ABORT, 'simulated failure'); END;");
        await Assert.ThrowsAnyAsync<Exception>(() => WithToolsAsync((o, _, _, _) => o.ActivateAsync(Request(configId, hash, 1, "fail-1"), default, Actor)));
        Assert.Equal(before, await CountsAsync());
        Assert.Equal(1, (await SnapshotAsync()).Stamp.ConfigId);

        await ExecuteAsync("DROP TRIGGER refuse_line");
        Assert.True((await WithToolsAsync((o, _, _, _) => o.ActivateAsync(Request(configId, hash, 1, "fail-1"), default, Actor))).Executed);
        Assert.Equal(configId, (await SnapshotAsync()).Stamp.ConfigId);
    }

    [Fact]
    public async Task ARollbackThatFailsLeavesTheActivatedConfigurationInForce()
    {
        await LegacyReadyAsync();
        var published = await WithToolsAsync((o, _, _, _) => o.PublishAsync(true, null, default, Actor));
        var configId = published.Manifest!.ConfigId;
        Assert.True((await WithToolsAsync((o, _, _, _) => o.ActivateAsync(Request(configId, published.ManifestHash!, 1, "ok-1"), default, Actor))).Executed);
        var legacyHash = await WithToolsAsync(async (_, _, store, _) =>
        {
            var row = (await store.GetConfigAsync(1))!;
            return new Trazo.Application.EngineConfig.EngineConfigManifest(row.ConfigId, row.SchemaVersion, row.ContributionSet, row.PriorityModel, row.SelectionRule, row.EngineMin, row.ParentConfigId, row.ChangeKind).Hash();
        });
        var before = await CountsAsync();
        await ExecuteAsync("CREATE TRIGGER refuse_back BEFORE INSERT ON engine_activations WHEN NEW.ConfigId = 1 AND NEW.ActivationId = 'fail-rb' BEGIN SELECT RAISE(ABORT, 'simulated failure'); END;");
        await Assert.ThrowsAnyAsync<Exception>(() => WithToolsAsync((o, _, _, _) => o.RollbackAsync(Request(-1, legacyHash, configId, "fail-rb"), true, default, Actor)));
        Assert.Equal(before, await CountsAsync());
        Assert.Equal(configId, (await SnapshotAsync()).Stamp.ConfigId);
    }
}
