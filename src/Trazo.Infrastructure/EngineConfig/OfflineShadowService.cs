using Microsoft.EntityFrameworkCore;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>
/// What an offline shadow run answered: a report, or the reason the candidate configuration could not be resolved (never both). A failure of the
/// infrastructure (the database cannot be read) is not an answer: it is thrown.
/// </summary>
public sealed record OfflineShadowOutcome(OfflineShadowReport? Report, EngineConfigFailure? ConfigurationFailure, int CandidateConfigId, string? Detail)
{
    public bool Succeeded => Report is not null;
}

/// <summary>
/// F5.4: the first consumer of <see cref="EngineConfigService.ShadowSnapshotsAsync"/>. It resolves the configuration in force (A) and a published
/// candidate (B) TOGETHER, reads the catalog without tracking, and runs the offline grid. It writes nothing, activates nothing, takes no lock and is
/// reachable from no route and no scheduled job: it is meant to be called by a command or a test, like the engine functional check.
/// </summary>
public sealed class OfflineShadowService(TrazoDbContext db, EngineConfigService engineConfig)
{
    public async Task<OfflineShadowOutcome> RunAsync(int candidateConfigId, string runId, IReadOnlyList<ShadowScenario>? grid = null, CancellationToken ct = default)
    {
        ShadowSnapshotPair pair;
        try { pair = await engineConfig.ShadowSnapshotsAsync(candidateConfigId, ct: ct); }
        catch (EngineConfigurationUnavailableException failure)
        {
            // A configuration that cannot be applied is a result of this comparison, not a crash, and it is never answered with another configuration.
            return new OfflineShadowOutcome(null, failure.Failure, candidateConfigId, failure.ConfigId is { } id ? $"configuration {id}" : null);
        }
        var catalog = await db.ExerciseCatalog.AsNoTracking().ToListAsync(ct);
        var report = OfflineShadowEvaluator.Run(pair, catalog, grid ?? ShadowGrid.Standard(), runId, ct);
        return new OfflineShadowOutcome(report, null, candidateConfigId, null);
    }
}
