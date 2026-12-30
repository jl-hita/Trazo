using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Trazo.Application.EngineConfig;
using Trazo.Training;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>
/// Reads what readiness needs (the configuration in force, its sealed content, the sealed legacy set and model the expected hashes refer to)
/// and hands it to <see cref="EngineReadiness.Evaluate"/>. It only reads: it never publishes, activates or repairs anything, and a failure is
/// never answered with the catalog, the seed or another configuration.
/// The expected hashes use the keys the capture already reads (<c>EngineConfig:ExpectedLegacySetHash</c> and <c>…ModelHash</c>); the environment
/// variable form is <c>EngineConfig__ExpectedLegacySetHash</c>. <c>EngineConfig:RequireExpectedHashes=true</c> turns "not configured" into a failure.
/// </summary>
public sealed class EngineReadinessService(EngineConfigService config, EngineConfigStore store, IConfiguration configuration, ILogger<EngineReadinessService> logger)
{
    public const string RequireExpectedHashesKey = EngineConfigPublisher.RequireExpectedHashesKey;

    public async Task<EngineReadinessReport> CheckAsync(CancellationToken ct = default)
    {
        var setting = ExpectedHashesPolicy.Parse(configuration[RequireExpectedHashesKey]);
        if (setting == RequireHashesSetting.Invalid)
            return Log(new(EngineReadinessReason.ExpectedHashesSettingInvalid, null, "the setting EngineConfig:RequireExpectedHashes is neither 'true' nor 'false'."));
        var expected = new ExpectedHashes(
            configuration[EngineConfigPublisher.ExpectedSetHashKey], configuration[EngineConfigPublisher.ExpectedModelHashKey], setting == RequireHashesSetting.Required);
        try
        {
            var snapshot = await config.SnapshotAsync(ct: ct);
            var set = await store.GetContributionSetAsync(snapshot.Stamp.ContributionSet, ct);
            var model = await store.GetPriorityModelAsync(snapshot.Stamp.PriorityModel, ct);
            if (set is null || model is null)
                return Log(new(EngineReadinessReason.Missing, null, "the sealed content of the configuration in force is not there."));
            // The anchors of the expected hashes: the legacy contribution set and priority model, whichever configuration is in force.
            var legacy = EngineConfigManifest.Legacy(EngineConfigManifest.LegacyEngineVersion);
            var legacySet = await store.GetContributionSetAsync(legacy.ContributionSet, ct);
            var legacyModel = await store.GetPriorityModelAsync(legacy.PriorityModel, ct);
            return Log(EngineReadiness.Evaluate(snapshot, set, model, legacySet, legacyModel, expected));
        }
        catch (EngineConfigurationUnavailableException failure)
        {
            return Log(new(EngineReadiness.Map(failure.Failure), null, $"{failure.Failure}: {failure.Message}"));
        }
        catch (InvalidDataException exception)
        {
            return Log(new(EngineReadinessReason.Corrupt, null, exception.Message));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The engine configuration could not be read for readiness.");
            return new(EngineReadinessReason.Unavailable, null, exception.GetType().Name);
        }
    }

    private EngineReadinessReport Log(EngineReadinessReport report)
    {
        // The detail names what is wrong, never a hash value nor the expected one.
        if (!report.Ready) logger.LogError("The engine is not ready: {Code}. {Detail}", report.Code, report.Detail);
        return report;
    }
}
