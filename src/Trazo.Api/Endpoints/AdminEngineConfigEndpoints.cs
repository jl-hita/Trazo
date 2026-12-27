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
        group.MapPost("/validate", async (EngineConfigOperations operations, CancellationToken ct) => Results.Ok(await operations.ValidateAsync(ct)));
        group.MapPost("/catalog-addition/validate", async (CatalogAdditionValidateBody? body, EngineConfigOperations operations, CancellationToken ct) =>
            string.IsNullOrWhiteSpace(body?.AdditionId)
                ? ApiErrors.BadRequest(new { code = "invalid_request", error = "Name the catalog addition." })
                : Results.Ok(await operations.ValidateCatalogAdditionAsync(body.AdditionId, ct)));
        group.MapPost("/catalog-addition/publish", PublishCatalogAdditionAsync).RequireRateLimiting(SetupEndpoints.SetupTestPolicy);
        group.MapPost("/publish", PublishAsync).RequireRateLimiting(SetupEndpoints.SetupTestPolicy);
        group.MapPost("/activate", ActivateAsync).RequireRateLimiting(SetupEndpoints.SetupTestPolicy);
        group.MapPost("/rollback", RollbackAsync).RequireRateLimiting(SetupEndpoints.SetupTestPolicy);
        return endpoints;
    }

    private static async Task<IResult> PublishAsync(
        PublishBody? body, ClaimsPrincipal principal, TrazoDbContext db, Reauthenticator reauth, IConfiguration configuration, EngineConfigOperations operations,
        ILoggerFactory loggers, CancellationToken ct)
    {
        var (actor, refusal) = await AuthenticateAsync(body?.Proof, principal, db, reauth, configuration, ct);
        if (actor is null) return refusal!;
        var report = await operations.PublishAsync(body!.Execute, body.ExpectedManifestHash, ct, actor);
        Log(loggers, "publish", actor, report);
        return Results.Ok(report);
    }

    private static async Task<IResult> PublishCatalogAdditionAsync(
        CatalogAdditionBody? body, ClaimsPrincipal principal, TrazoDbContext db, Reauthenticator reauth, IConfiguration configuration, EngineConfigOperations operations,
        ILoggerFactory loggers, CancellationToken ct)
    {
        var (actor, refusal) = await AuthenticateAsync(body?.Proof, principal, db, reauth, configuration, ct);
        if (actor is null) return refusal!;
        if (string.IsNullOrWhiteSpace(body!.AdditionId)) return ApiErrors.BadRequest(new { code = "invalid_request", error = "Name the catalog addition." });
        var report = await operations.PublishCatalogAdditionAsync(new CatalogAdditionRequest(body.AdditionId, body.ExpectedParentSetHash, body.ExpectedParentModelHash, body.ExpectedManifestHash), body.Execute, ct, actor);
        Log(loggers, "publish-catalog-addition", actor, report);
        return Results.Ok(report);
    }

    private static async Task<IResult> ActivateAsync(
        ActivateBody? body, ClaimsPrincipal principal, TrazoDbContext db, Reauthenticator reauth, IConfiguration configuration, EngineConfigOperations operations,
        ILoggerFactory loggers, CancellationToken ct)
    {
        var (actor, refusal) = await AuthenticateAsync(body?.Proof, principal, db, reauth, configuration, ct);
        if (actor is null) return refusal!;
        var request = new EngineActivationRequest(body!.ConfigId, body.ManifestHash ?? "", body.Reference ?? "", body.ActivationId ?? "", body.ExpectedActiveConfigId, body.Reason ?? "", body.Execute);
        var report = await operations.ActivateAsync(request, ct, actor);
        Log(loggers, "activate", actor, report);
        return Results.Ok(report);
    }

    private static async Task<IResult> RollbackAsync(
        RollbackBody? body, ClaimsPrincipal principal, TrazoDbContext db, Reauthenticator reauth, IConfiguration configuration, EngineConfigOperations operations,
        ILoggerFactory loggers, CancellationToken ct)
    {
        var (actor, refusal) = await AuthenticateAsync(body?.Proof, principal, db, reauth, configuration, ct);
        if (actor is null) return refusal!;
        if (!body!.ToPrevious && body.ConfigId is null)
            return ApiErrors.BadRequest(new { code = "invalid_request", error = "Name the configuration to return to, or ask for the previous one." });
        var request = new EngineActivationRequest(body.ConfigId ?? 0, body.ManifestHash ?? "", body.Reference ?? "", body.ActivationId ?? "", body.ExpectedActiveConfigId, body.Reason ?? "", body.Execute);
        var report = await operations.RollbackAsync(request, body.ToPrevious, ct, actor);
        Log(loggers, "rollback", actor, report);
        return Results.Ok(report);
    }

    /// <summary>
    /// The one place that turns a signed-in session into an <see cref="EngineOperationActor"/>. Every refusal here happens before anything is read or written about the
    /// configurations. The order: the switch, the proof is present, the account (enabled, superadmin, two-factor on), then the proof itself (consumed here).
    /// </summary>
    private static async Task<(EngineOperationActor? Actor, IResult? Refusal)> AuthenticateAsync(
        ProofBody? proof, ClaimsPrincipal principal, TrazoDbContext db, Reauthenticator reauth, IConfiguration configuration, CancellationToken ct)
    {
        if (!configuration.GetValue<bool>(EnabledSetting))
            return (null, ApiErrors.Json(new { code = "engine_operations_disabled", error = "Authenticated engine operations are not enabled on this deployment." }, statusCode: StatusCodes.Status403Forbidden));
        if (proof is null)
            return (null, ApiErrors.BadRequest(new { code = "invalid_request", error = "A request body with a proof is required." }));
        if (!Guid.TryParse(principal.FindFirstValue("sub") ?? principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return (null, Forbidden("reauthentication_failed"));
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (user is null || user.DisabledAt is not null || user.Role != "superadmin")
            return (null, Forbidden("reauthentication_failed"));
        if (!user.TwoFactorEnabled)
            return (null, ApiErrors.Json(new { code = "two_factor_required", error = "Enable two-factor authentication on this account before operating engine configurations." }, statusCode: StatusCodes.Status403Forbidden));
        if (string.IsNullOrWhiteSpace(proof.Code) || (string.IsNullOrEmpty(proof.Password) && string.IsNullOrEmpty(proof.IdToken)))
            return (null, Forbidden("reauthentication_failed"));
        if (!await reauth.VerifyAsync(user, new ReauthRequest(proof.Password, proof.IdToken, proof.Code), ct))
            return (null, Forbidden("reauthentication_failed"));
        return (new EngineOperationActor(user.Id, "superadmin", string.IsNullOrEmpty(proof.Password) ? "google+totp" : "password+totp"), null);
    }

    private static IResult Forbidden(string code) =>
        ApiErrors.Json(new { code, error = "The proof was not accepted." }, statusCode: StatusCodes.Status403Forbidden);

    private static void Log(ILoggerFactory loggers, string operation, EngineOperationActor actor, EngineOperationReport report) =>
        loggers.CreateLogger("Trazo.Admin").LogWarning(
            "Superadmin {Actor} asked to {Operation} an engine configuration. Accepted: {Accepted}. Executed: {Executed}. Manifest {Hash}.",
            actor.UserId, operation, report.Accepted, report.Executed, report.ManifestHash);
}
