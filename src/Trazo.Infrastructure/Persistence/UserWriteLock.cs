using Microsoft.EntityFrameworkCore;

namespace Trazo.Infrastructure.Persistence;

/// <summary>
/// Puts in line the writes of one user that read the training data and then write from what they read: registering, skipping and undoing
/// a workout, editing the plan, answering a load recommendation, closing a pain hold and changing the health consent. Without it a
/// workout registered while a recommendation is being accepted would not be seen: it touches no row the acceptance writes, so the
/// session's version cannot catch it.
/// <para>
/// It is an advisory lock of PostgreSQL held until the transaction ends: it blocks only the same user, never a read. Other providers
/// (the SQLite of the tests) have no such lock and run the work as it is.
/// </para>
/// </summary>
public static class UserWriteLock
{
    private const long Seed = 4101; // keeps these keys apart from other advisory locks

    /// <summary>Runs <paramref name="work"/> in one transaction that holds the user's lock; the reads inside it see what was committed before.</summary>
    public static async Task<T> RunAsync<T>(TrazoDbContext db, Guid userId, Func<Task<T>> work, CancellationToken ct)
    {
        if (!db.Database.IsNpgsql()) return await work();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await AcquireAsync(db, userId, ct);
        var result = await work();
        await transaction.CommitAsync(ct);
        return result;
    }

    /// <summary>Takes the lock inside a transaction the caller already opened.</summary>
    public static async Task AcquireAsync(TrazoDbContext db, Guid userId, CancellationToken ct)
    {
        if (!db.Database.IsNpgsql()) return;
        var key = userId.ToString("D");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, {Seed}))", ct);
    }
}
