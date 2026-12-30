using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Api.Security;

public static class SessionClaims
{
    /// <summary>The account's session version when the access token was issued.</summary>
    public const string Version = "sv";
    /// <summary>Added on each request (never taken from the token) when the account has two-factor authentication on.</summary>
    public const string TwoFactorOn = "trazo:2fa";
}

public static class SessionRevocation
{
    /// <summary>Signs the account out everywhere: its refresh tokens are revoked and the access tokens already issued stop working.</summary>
    public static async Task<int> RevokeAllAsync(TrazoDbContext db, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var revoked = await db.RefreshTokens.Where(x => x.UserId == userId && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct);
        await db.Users.Where(x => x.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.SessionVersion, x => x.SessionVersion + 1), ct);
        return revoked;
    }
}

/// <summary>Whether the administration roles must have two-factor authentication on (<c>Authentication:RequireStaffTwoFactor</c>, on by default).</summary>
public sealed record StaffSecurityOptions(bool RequireTwoFactor);

public sealed class StaffTwoFactorRequirement : IAuthorizationRequirement;

public sealed class StaffTwoFactorHandler(StaffSecurityOptions options) : AuthorizationHandler<StaffTwoFactorRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, StaffTwoFactorRequirement requirement)
    {
        if (!options.RequireTwoFactor || context.User.HasClaim(c => c.Type == SessionClaims.TwoFactorOn)) context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
