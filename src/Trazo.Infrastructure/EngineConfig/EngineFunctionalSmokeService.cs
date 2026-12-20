using Microsoft.EntityFrameworkCore;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>
/// Runs <see cref="EngineFunctionalCheck"/> with what this instance really has: the configuration in force (the one resolution of
/// <see cref="EngineConfigService.SnapshotAsync"/>) and the catalog read without tracking. It writes nothing, activates nothing and
/// applies no migration. It is launched by the command <c>--engine-functional-smoke</c>, never by an HTTP route, so the engine's
/// internals are not exposed.
/// </summary>
public sealed class EngineFunctionalSmokeService(TrazoDbContext db, EngineConfigService engineConfig)
{
    public async Task<FunctionalCheckReport> RunAsync(CancellationToken ct = default)
    {
        EngineSnapshot snapshot;
        try { snapshot = await engineConfig.SnapshotAsync(ct: ct); }
        catch (EngineConfigurationUnavailableException ex)
        {
            return new([new("configuration-resolved", false, ex.Failure.ToString())]);
        }
        var catalog = await db.ExerciseCatalog.AsNoTracking().ToListAsync(ct);
        var report = EngineFunctionalCheck.Run(catalog, snapshot.Context);
        return new([new("configuration-resolved", true, $"config {snapshot.Stamp.ConfigId}"), .. report.Results]);
    }
}
