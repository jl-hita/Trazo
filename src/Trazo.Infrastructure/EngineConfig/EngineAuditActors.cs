using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Engine;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>
/// The audit pseudonym of an account: a random identifier, independent of the account id, that is what every audit event, configuration note and activation line
/// carries. The only record that ties it to the account is a row of <c>engine_audit_actors</c>, which is deleted with the account; from then on the identifier
/// names nobody. The pseudonym is created the first time an account takes part in a governance operation and is stable afterwards.
/// </summary>
public static class EngineAuditActors
{
    public const string Prefix = "aa-";

    public static string NewId() => Prefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();

    /// <summary>
    /// The pseudonym of the account, created if it has none. Returns null when the account does not exist (any more): the foreign key refuses the row, which is
    /// also what makes a race with the deletion of the account harmless, because a pseudonym can never be linked to an account that is already gone.
    /// </summary>
    public static async Task<string?> ResolveAsync(TrazoDbContext db, Guid userId, CancellationToken ct)
    {
        var existing = await db.EngineAuditActors.AsNoTracking().Where(a => a.UserId == userId).Select(a => a.AuditActorId).SingleOrDefaultAsync(ct);
        if (existing is not null) return existing;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var created = new EngineAuditActor { UserId = userId, AuditActorId = NewId(), CreatedAt = DateTimeOffset.UtcNow };
            db.EngineAuditActors.Add(created);
            try
            {
                await db.SaveChangesAsync(ct);
                db.Entry(created).State = EntityState.Detached;
                return created.AuditActorId;
            }
            catch (DbUpdateException)
            {
                db.Entry(created).State = EntityState.Detached;
                // Either another request created the pseudonym first (use it), or the account is gone (nothing to link).
                existing = await db.EngineAuditActors.AsNoTracking().Where(a => a.UserId == userId).Select(a => a.AuditActorId).SingleOrDefaultAsync(ct);
                if (existing is not null) return existing;
                if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId, ct)) return null;
            }
        }
        return null;
    }

    /// <summary>The email of the account behind each pseudonym that still has one (superadmin panel only); a deleted account has no row, so no entry.</summary>
    public static async Task<Dictionary<string, string>> EmailsAsync(TrazoDbContext db, IReadOnlyCollection<string> auditIds, CancellationToken ct) =>
        auditIds.Count == 0
            ? []
            : await db.EngineAuditActors.AsNoTracking().Where(a => auditIds.Contains(a.AuditActorId))
                .Join(db.Users.AsNoTracking(), a => a.UserId, u => u.Id, (a, u) => new { a.AuditActorId, u.Email })
                .ToDictionaryAsync(x => x.AuditActorId, x => x.Email, ct);
}
