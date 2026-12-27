using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Trazo.Domain.Engine;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>What the caller knows about one governance request; the writer turns it plus the report into an audit event.</summary>
public sealed record EngineAuditRequest(
    string Operation, string Component, Guid? ActorUserId, string ActorRole, string ProofKind, string CorrelationId,
    int? ConfigId = null, int? PreviousConfigId = null, string Reference = "", IReadOnlyDictionary<string, string?>? ReviewedHashes = null);

/// <summary>
/// Writes the governance audit of the engine. Two decisions are not obvious:
/// the event is written through its OWN context in a new scope, so a request whose operation failed half-way and left the request's context in an error
/// state still leaves its trace (a rejected attempt is exactly what has to be recorded); and a failure to write is logged, never thrown, because an
/// operation that already happened must not be reported as if it had not. Nothing here accepts a password, a code or a token: the only thing it keeps of
/// the proof is its kind.
/// </summary>
public sealed class EngineAuditWriter(IServiceScopeFactory scopes, TimeProvider clock, ILogger<EngineAuditWriter> logger)
{
    public const int MaxReasonLength = 300;

    public async Task RecordAsync(EngineAuditRequest request, string outcome, string rejectionReason, EngineOperationReport? report, CancellationToken ct = default)
    {
        try
        {
            var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
            if (report?.ManifestHash is { Length: > 0 } manifestHash) hashes["manifest"] = manifestHash;
            if (report is not null)
                foreach (var key in new[] { "parentSetHash", "parentModelHash", "setHash", "modelHash", "declarationHash" })
                    if (report.Details.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value)) hashes[key] = value;
            if (request.ReviewedHashes is not null)
                foreach (var (key, value) in request.ReviewedHashes)
                    if (!string.IsNullOrWhiteSpace(value)) hashes["reviewed:" + key] = Clip(value.Trim(), 80);

            var previous = request.PreviousConfigId;
            if (previous is null && report is not null && report.Details.TryGetValue("parentConfigId", out var parent) && int.TryParse(parent, out var parentId)) previous = parentId;
            var configId = request.ConfigId ?? report?.Manifest?.ConfigId;

            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            db.EngineAuditEvents.Add(new EngineAuditEvent
            {
                EventId = "ea-" + Guid.NewGuid().ToString("N")[..24], OccurredAt = clock.GetUtcNow(), Operation = request.Operation, Component = request.Component,
                ActorUserId = request.ActorUserId, ActorRole = request.ActorRole, ProofKind = request.ProofKind, ConfigId = configId, PreviousConfigId = previous,
                HashesJson = JsonSerializer.Serialize(hashes), Outcome = outcome, RejectionReason = Clip(rejectionReason, MaxReasonLength), Reference = Clip(request.Reference, 500),
                CorrelationId = Clip(request.CorrelationId, 64)
            });
            await db.SaveChangesAsync(ct);
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            logger.LogError(failure, "The engine audit event for {Operation} could not be written (correlation {Correlation}).", request.Operation, request.CorrelationId);
        }
    }

    /// <summary>The outcome words: executed (written), rehearsed (accepted, execute=false), validated (a read-only validation that passed), not_valid (it did not), refused (rejected).</summary>
    public static string OutcomeOf(EngineOperationReport report, bool readOnly) =>
        readOnly ? (report.Accepted ? "validated" : "not_valid") : report.Executed ? "executed" : report.Accepted ? "rehearsed" : "refused";

    private static string Clip(string text, int length) => text.Length <= length ? text : text[..length];
}
