using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Trazo.Api.Support;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Api.Endpoints;

/// <summary>
/// The read side of the engine governance panel: what is in force, every sealed configuration, the proposals waiting, the differences between two versions
/// and the audit. Superadmin only, like the operations, and it only reads: nothing here can validate, seal, publish or activate. The operations stay in
/// <see cref="AdminEngineConfigEndpoints"/>, each behind its own proof.
/// </summary>
public static class AdminEngineGovernanceEndpoints
{
    public static IEndpointRouteBuilder MapAdminEngineGovernanceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/admin/engine-config")
            .WithTags("Admin engine governance")
            .RequireAuthorization(SetupEndpoints.SuperadminPolicy);
        group.MapGet("/overview", async (ClaimsPrincipal principal, TrazoDbContext db, IConfiguration configuration, EngineGovernanceReader reader, CancellationToken ct) =>
            Results.Ok(await reader.OverviewAsync(await CapabilitiesAsync(principal, db, configuration, ct), ct)));
        group.MapGet("/configs", async (EngineGovernanceReader reader, CancellationToken ct) => Results.Ok(await reader.ConfigsAsync(ct)));
        group.MapGet("/configs/{id:int}", async (int id, EngineGovernanceReader reader, CancellationToken ct) =>
            await reader.DetailAsync(id, ct) is { } detail ? Results.Ok(detail) : ApiErrors.Json(new { code = "not_found", error = "That configuration has not been published." }, statusCode: StatusCodes.Status404NotFound));
        group.MapGet("/compare", async (int from, int to, EngineGovernanceReader reader, CancellationToken ct) =>
            await reader.CompareAsync(from, to, ct) is { } comparison ? Results.Ok(comparison) : ApiErrors.Json(new { code = "not_found", error = "One of the configurations has not been published." }, statusCode: StatusCodes.Status404NotFound));
        group.MapGet("/proposals", async (ClaimsPrincipal principal, TrazoDbContext db, IConfiguration configuration, EngineGovernanceReader reader, CancellationToken ct) =>
            Results.Ok(await reader.ProposalsAsync(await CapabilitiesAsync(principal, db, configuration, ct), ct)));
        group.MapGet("/audit", async (string? actor, DateTimeOffset? from, DateTimeOffset? to, string? operation, string? component, int? configId, string? outcome, int? page, int? pageSize,
            EngineGovernanceReader reader, CancellationToken ct) =>
            Results.Ok(await reader.AuditAsync(new AuditFilter(actor, from, to, operation, component, configId, outcome, page ?? 1, pageSize ?? 25), ct)));
        group.MapGet("/audit/{eventId}", async (string eventId, EngineGovernanceReader reader, CancellationToken ct) =>
            await reader.AuditEventAsync(eventId, ct) is { } found ? Results.Ok(found) : ApiErrors.Json(new { code = "not_found", error = "No such audit event." }, statusCode: StatusCodes.Status404NotFound));
        return endpoints;
    }

    /// <summary>
    /// What the signed-in superadmin could do right now and what blocks it. It is only the screen's advice: publish, activate and roll back repeat every one of
    /// these checks, plus the proof, on the server.
    /// </summary>
    private static async Task<OperatorCapabilities> CapabilitiesAsync(ClaimsPrincipal principal, TrazoDbContext db, IConfiguration configuration, CancellationToken ct)
    {
        var enabled = configuration.GetValue<bool>(AdminEngineConfigEndpoints.EnabledSetting);
        var blockers = new List<string>();
        if (!enabled) blockers.Add("The authenticated engine operations are switched off on this deployment (EngineConfig:AuthenticatedOperations).");
        var id = AdminEngineConfigEndpoints.UserIdOf(principal);
        var user = id is null ? null : await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct);
        var twoFactor = user?.TwoFactorEnabled == true;
        if (user is null || user.DisabledAt is not null || user.Role != "superadmin") blockers.Add("Only an enabled superadmin account can operate engine configurations.");
        else if (!twoFactor) blockers.Add("Turn on two-factor authentication on this account: engine operations need it.");
        return new(enabled, twoFactor, blockers);
    }
}
