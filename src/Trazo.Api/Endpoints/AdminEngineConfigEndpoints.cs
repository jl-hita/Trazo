using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Trazo.Api.Security;
using Trazo.Api.Support;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Api.Endpoints;

/// <summary>
/// F9.5: the only authenticated route to publish, activate or roll back an engine configuration (docs/f9-5-authorization-design.md, alternative A).
///
/// Who may do it: a superadmin, whose account is enabled and has two-factor authentication ON, and who proves it again for THIS request (password or a fresh Google
/// token, plus a one-use code). The proof is consumed by the request: it cannot be replayed, and failures count towards the sign-in lockout. The request carries the
/// hash of the manifest that was reviewed, the configuration expected in force and an activation id, and the operations re-check all of it under the database lock.
/// The command line never reaches this path and still refuses everything outside a disposable rehearsal database.
///
/// Off by default: until <c>EngineConfig:AuthenticatedOperations</c> is switched on at deployment the three writing routes answer 403 and write nothing. Validation and
/// status only read and are always available to a superadmin. A body that names a role, an actor or anything not listed is refused, never ignored.
/// </summary>
public static class AdminEngineConfigEndpoints
{
    public const string EnabledSetting = "EngineConfig:AuthenticatedOperations";

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record ProofBody(string? Password, string? IdToken, string? Code);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record PublishBody(string? ExpectedManifestHash, bool Execute, ProofBody? Proof);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record ActivateBody(
        int ConfigId, string? ManifestHash, int ExpectedActiveConfigId, string? ActivationId, string? Reason, string? Reference, bool Execute, ProofBody? Proof);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record RollbackBody(
        int? ConfigId, bool ToPrevious, string? ManifestHash, int ExpectedActiveConfigId, string? ActivationId, string? Reason, string? Reference, bool Execute, ProofBody? Proof);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record CatalogAdditionBody(string? AdditionId, string? ExpectedParentSetHash, string? ExpectedParentModelHash, string? ExpectedManifestHash, bool Execute, ProofBody? Proof);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public sealed record CatalogAdditionValidateBody(string? AdditionId);

    public static IEndpointRouteBuilder MapAdminEngineConfigEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/admin/engine-config")
            .WithTags("Admin engine configuration")
            .RequireAuthorization(SetupEndpoints.SuperadminPolicy);
        group.MapGet("/status", async (EngineConfigOperations operations, CancellationToken ct) => Results.Ok(await operations.StatusAsync(ct)));
        group.MapPost("/validate", async (ClaimsPrincipal principal, HttpContext http, EngineConfigOperations operations, EngineAuditWriter audit, CancellationToken ct) =>
        {
            var report = await operations.ValidateAsync(ct);
            await audit.RecordAsync(Request("validate", "configuration", principal, http, null), EngineAuditWriter.OutcomeOf(report, readOnly: true), report.Accepted ? "" : report.Findings.FirstOrDefault() ?? "not valid", report, ct);
            return Results.Ok(report);
        });
        group.MapPost("/catalog-addition/validate", async (CatalogAdditionValidateBody? body, ClaimsPrincipal principal, HttpContext http, EngineConfigOperations operations, EngineAuditWriter audit, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body?.AdditionId)) return ApiErrors.BadRequest(new { code = "invalid_request", error = "Name the catalog addition." });
            var report = await operations.ValidateCatalogAdditionAsync(body.AdditionId, ct);
            await audit.RecordAsync(Request("validate_catalog_addition", "catalog", principal, http, null, reviewed: Reviewed(("addition", body.AdditionId))),
                EngineAuditWriter.OutcomeOf(report, readOnly: true), report.Accepted ? "" : report.Findings.FirstOrDefault() ?? "not valid", report, ct);
            return Results.Ok(report);
        });
        group.MapPost("/catalog-addition/publish", PublishCatalogAdditionAsync).RequireRateLimiting(SetupEndpoints.SetupTestPolicy);
        group.MapPost("/publish", PublishAsync).RequireRateLimiting(SetupEndpoints.SetupTestPolicy);
        group.MapPost("/activate", ActivateAsync).RequireRateLimiting(SetupEndpoints.SetupTestPolicy);
        group.MapPost("/rollback", RollbackAsync).RequireRateLimiting(SetupEndpoints.SetupTestPolicy);
        return endpoints;
    }

    private static async Task<IResult> PublishAsync(
        PublishBody? body, ClaimsPrincipal principal, HttpContext http, TrazoDbContext db, Reauthenticator reauth, IConfiguration configuration, EngineConfigOperations operations,
        EngineAuditWriter audit, ILoggerFactory loggers, CancellationToken ct)
    {
        var (actor, refusal, code) = await AuthenticateAsync(body?.Proof, principal, db, reauth, configuration, ct);
        var request = Request("publish", "configuration", principal, http, actor, reviewed: Reviewed(("manifest", body?.ExpectedManifestHash)));
        if (actor is null) return await RefusedAsync(audit, request, code, refusal!, ct);
        var report = await operations.PublishAsync(body!.Execute, body.ExpectedManifestHash, ct, actor);
        Log(loggers, "publish", actor, report);
        return await ReportedAsync(audit, request, report, ct);
    }

    private static async Task<IResult> PublishCatalogAdditionAsync(
        CatalogAdditionBody? body, ClaimsPrincipal principal, HttpContext http, TrazoDbContext db, Reauthenticator reauth, IConfiguration configuration, EngineConfigOperations operations,
        EngineAuditWriter audit, ILoggerFactory loggers, CancellationToken ct)
    {
        var (actor, refusal, code) = await AuthenticateAsync(body?.Proof, principal, db, reauth, configuration, ct);
        var request = Request("publish_catalog_addition", "catalog", principal, http, actor,
            reviewed: Reviewed(("parentSet", body?.ExpectedParentSetHash), ("parentModel", body?.ExpectedParentModelHash), ("manifest", body?.ExpectedManifestHash), ("addition", body?.AdditionId)));
        if (actor is null) return await RefusedAsync(audit, request, code, refusal!, ct);
        if (string.IsNullOrWhiteSpace(body!.AdditionId)) return ApiErrors.BadRequest(new { code = "invalid_request", error = "Name the catalog addition." });
        var report = await operations.PublishCatalogAdditionAsync(new CatalogAdditionRequest(body.AdditionId, body.ExpectedParentSetHash, body.ExpectedParentModelHash, body.ExpectedManifestHash), body.Execute, ct, actor);
        Log(loggers, "publish-catalog-addition", actor, report);
        return await ReportedAsync(audit, request, report, ct);
    }

    private static async Task<IResult> ActivateAsync(
        ActivateBody? body, ClaimsPrincipal principal, HttpContext http, TrazoDbContext db, Reauthenticator reauth, IConfiguration configuration, EngineConfigOperations operations,
        EngineAuditWriter audit, ILoggerFactory loggers, CancellationToken ct)
    {
        var (actor, refusal, code) = await AuthenticateAsync(body?.Proof, principal, db, reauth, configuration, ct);
        var request = Request("activate", "configuration", principal, http, actor, body?.ConfigId, body?.ExpectedActiveConfigId, body?.Reference, Reviewed(("manifest", body?.ManifestHash)));
        if (actor is null) return await RefusedAsync(audit, request, code, refusal!, ct);
        var activation = new EngineActivationRequest(body!.ConfigId, body.ManifestHash ?? "", body.Reference ?? "", body.ActivationId ?? "", body.ExpectedActiveConfigId, body.Reason ?? "", body.Execute);
        var report = await operations.ActivateAsync(activation, ct, actor);
        Log(loggers, "activate", actor, report);
        return await ReportedAsync(audit, request, report, ct);
    }

    private static async Task<IResult> RollbackAsync(
        RollbackBody? body, ClaimsPrincipal principal, HttpContext http, TrazoDbContext db, Reauthenticator reauth, IConfiguration configuration, EngineConfigOperations operations,
        EngineAuditWriter audit, ILoggerFactory loggers, CancellationToken ct)
    {
        var (actor, refusal, code) = await AuthenticateAsync(body?.Proof, principal, db, reauth, configuration, ct);
        var request = Request("rollback", "configuration", principal, http, actor, body?.ConfigId, body?.ExpectedActiveConfigId, body?.Reference, Reviewed(("manifest", body?.ManifestHash)));
        if (actor is null) return await RefusedAsync(audit, request, code, refusal!, ct);
        if (!body!.ToPrevious && body.ConfigId is null)
            return ApiErrors.BadRequest(new { code = "invalid_request", error = "Name the configuration to return to, or ask for the previous one." });
        var activation = new EngineActivationRequest(body.ConfigId ?? 0, body.ManifestHash ?? "", body.Reference ?? "", body.ActivationId ?? "", body.ExpectedActiveConfigId, body.Reason ?? "", body.Execute);
        var report = await operations.RollbackAsync(activation, body.ToPrevious, ct, actor);
        Log(loggers, "rollback", actor, report);
        return await ReportedAsync(audit, request, report, ct);
    }

    internal static EngineAuditRequest Request(
        string operation, string component, ClaimsPrincipal principal, HttpContext http, EngineOperationActor? actor, int? configId = null, int? previousConfigId = null, string? reference = null,
        IReadOnlyDictionary<string, string?>? reviewed = null) =>
        new(operation, component, actor?.UserId ?? UserIdOf(principal), actor?.Role ?? "superadmin", actor?.Proof ?? "none", http.TraceIdentifier, configId, previousConfigId, reference ?? "", reviewed);

    internal static IReadOnlyDictionary<string, string?> Reviewed(params (string Key, string? Value)[] pairs) => pairs.ToDictionary(p => p.Key, p => p.Value);

    internal static Guid? UserIdOf(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue("sub") ?? principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>A refused request leaves its trace too: who, what and why (an authentication code, never the proof).</summary>
    private static async Task<IResult> RefusedAsync(EngineAuditWriter audit, EngineAuditRequest request, string? code, IResult refusal, CancellationToken ct)
    {
        await audit.RecordAsync(request, "refused", code ?? "refused", null, ct);
        return refusal;
    }

    private static async Task<IResult> ReportedAsync(EngineAuditWriter audit, EngineAuditRequest request, EngineOperationReport report, CancellationToken ct)
    {
        await audit.RecordAsync(request, EngineAuditWriter.OutcomeOf(report, readOnly: false), report.Accepted ? "" : report.Findings.FirstOrDefault() ?? "not accepted", report, ct);
        return Results.Ok(report);
    }

    /// <summary>
    /// The one place that turns a signed-in session into an <see cref="EngineOperationActor"/>. Every refusal here happens before anything is read or written about the
    /// configurations. The order: the switch, the proof is present, the account (enabled, superadmin, two-factor on), then the proof itself (consumed here).
    /// </summary>
    private static async Task<(EngineOperationActor? Actor, IResult? Refusal, string? Code)> AuthenticateAsync(
        ProofBody? proof, ClaimsPrincipal principal, TrazoDbContext db, Reauthenticator reauth, IConfiguration configuration, CancellationToken ct)
    {
        if (!configuration.GetValue<bool>(EnabledSetting))
            return (null, ApiErrors.Json(new { code = "engine_operations_disabled", error = "Authenticated engine operations are not enabled on this deployment." }, statusCode: StatusCodes.Status403Forbidden), "engine_operations_disabled");
        if (proof is null)
            return (null, ApiErrors.BadRequest(new { code = "invalid_request", error = "A request body with a proof is required." }), "invalid_request");
        if (!Guid.TryParse(principal.FindFirstValue("sub") ?? principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return (null, Forbidden("reauthentication_failed"), "reauthentication_failed");
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (user is null || user.DisabledAt is not null || user.Role != "superadmin")
            return (null, Forbidden("reauthentication_failed"), "reauthentication_failed");
        if (!user.TwoFactorEnabled)
            return (null, ApiErrors.Json(new { code = "two_factor_required", error = "Enable two-factor authentication on this account before operating engine configurations." }, statusCode: StatusCodes.Status403Forbidden), "two_factor_required");
        if (string.IsNullOrWhiteSpace(proof.Code) || (string.IsNullOrEmpty(proof.Password) && string.IsNullOrEmpty(proof.IdToken)))
            return (null, Forbidden("reauthentication_failed"), "reauthentication_failed");
        if (!await reauth.VerifyAsync(user, new ReauthRequest(proof.Password, proof.IdToken, proof.Code), ct))
            return (null, Forbidden("reauthentication_failed"), "reauthentication_failed");
        var auditActor = await EngineAuditActors.ResolveAsync(db, user.Id, ct);
        if (auditActor is null) return (null, Forbidden("reauthentication_failed"), "reauthentication_failed");
        return (new EngineOperationActor(user.Id, auditActor, "superadmin", string.IsNullOrEmpty(proof.Password) ? "google+totp" : "password+totp"), null, null);
    }

    private static IResult Forbidden(string code) =>
        ApiErrors.Json(new { code, error = "The proof was not accepted." }, statusCode: StatusCodes.Status403Forbidden);

    private static void Log(ILoggerFactory loggers, string operation, EngineOperationActor actor, EngineOperationReport report) =>
        loggers.CreateLogger("Trazo.Admin").LogWarning(
            "Audit actor {Actor} asked to {Operation} an engine configuration. Accepted: {Accepted}. Executed: {Executed}. Manifest {Hash}.",
            actor.AuditActorId, operation, report.Accepted, report.Executed, report.ManifestHash);
}
