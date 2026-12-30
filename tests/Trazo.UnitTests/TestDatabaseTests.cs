using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Settings;
using Xunit;

namespace Trazo.UnitTests;

public sealed class TestDatabaseTests
{
    /// <summary>
    /// Background work of the test host reads while requests write. PostgreSQL never refuses a write for that; SQLite's rollback
    /// journal does, when a save commits as its statement closes, and does not retry: a request answered 500 "database is locked"
    /// now and then. Without the write-ahead log some thirty of these saves fail.
    /// </summary>
    [Fact]
    public async Task SavingWhileAnotherConnectionKeepsReadingNeverFails()
    {
        using var fixture = new SetupFixture();
        await using var db = fixture.NewContext();
        var row = new AppSetting { Key = "k", Value = "0", UpdatedAt = DateTimeOffset.UnixEpoch };
        db.Set<AppSetting>().Add(row);
        await db.SaveChangesAsync();

        using var stop = new CancellationTokenSource();
        var reader = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    await using var other = fixture.NewContext();
                    await other.Set<AppSetting>().AsNoTracking().ToListAsync();
                }
                catch (SqliteException) { /* only the writer is under test */ }
            }
        });
        try
        {
            for (var i = 1; i <= 1000; i++)
            {
                row.Value = i.ToString();
                await db.SaveChangesAsync();
            }
        }
        finally
        {
            await stop.CancelAsync();
            await reader;
        }
    }
}
