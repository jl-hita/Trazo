using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Push;

namespace Trazo.Infrastructure.Persistence;

public static class DeviceTokenStore
{
    // The same text is valid on PostgreSQL and on the SQLite of the tests.
    private const string Upsert = """
        INSERT INTO device_tokens ("Id", "UserId", "Token", "Platform", "CreatedAt", "LastSeenAt")
        VALUES (@Id, @UserId, @Token, @Platform, @CreatedAt, @LastSeenAt)
        ON CONFLICT ("Token") DO UPDATE SET "UserId" = excluded."UserId", "LastSeenAt" = excluded."LastSeenAt"
        """;

    /// <summary>
    /// Stores the token, or moves it to this user if it is already there, in one statement: the app can register the same new token
    /// twice at once, and reading first and then inserting made the slower request fail on the unique index.
    /// </summary>
    public static async Task UpsertAsync(TrazoDbContext db, Guid userId, string token, DateTimeOffset now, CancellationToken ct)
    {
        var entity = db.Model.FindEntityType(typeof(DeviceToken))!;
        using var command = db.Database.GetDbConnection().CreateCommand();
        // Through the model's mapping, so any value conversion is applied as in every other write.
        DbParameter Parameter(string property, object value) =>
            entity.FindProperty(property)!.GetRelationalTypeMapping().CreateParameter(command, "@" + property, value);

        await db.Database.ExecuteSqlRawAsync(Upsert,
        [
            Parameter(nameof(DeviceToken.Id), Guid.NewGuid()),
            Parameter(nameof(DeviceToken.UserId), userId),
            Parameter(nameof(DeviceToken.Token), token),
            Parameter(nameof(DeviceToken.Platform), "android"),
            Parameter(nameof(DeviceToken.CreatedAt), now),
            Parameter(nameof(DeviceToken.LastSeenAt), now)
        ], ct);
    }
}
