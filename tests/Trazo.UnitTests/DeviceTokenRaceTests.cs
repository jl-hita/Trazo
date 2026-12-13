using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Trazo.Domain.Push;
using Trazo.Infrastructure.Persistence;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests;

/// <summary>
/// The app can register the same new token twice at once (on opening, and when Firebase announces the token). Both requests must
/// succeed, leave one row, and write no database error.
/// </summary>
public abstract class DeviceTokenRaceScenarios(string? postgres) : PlansApiBase(enforced: false, postgres)
{
    private const string Token = "token-race-aaaaaaaaaaaaaaaaaaaaaaaa";

    [ScenarioFact]
    public async Task TheSameTokenRegisteredByAnotherRequestJustBeforeIsUpdatedWithoutADatabaseError()
    {
        var first = await AddUserAsync("alice@example.com");
        var second = await AddUserAsync("bob@example.com");
        var earlier = Now.AddMinutes(-5);
        var errors = new DatabaseErrors();
        var competitor = new CompetingInsert(async () =>
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            db.DeviceTokens.Add(new DeviceToken { Id = Guid.NewGuid(), UserId = first.Id, Token = Token, CreatedAt = earlier, LastSeenAt = earlier });
            await db.SaveChangesAsync();
        });
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(errors));
            builder.ConfigureServices(services => services.ConfigureDbContext<TrazoDbContext>(o => o.AddInterceptors(competitor)));
        });
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = ClientFor(second).DefaultRequestHeaders.Authorization;

        var response = await client.PutAsJsonAsync("/api/v1/devices", new { token = Token, platform = "android" });

        Assert.True(competitor.Fired, "the competing row was never inserted");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var check = _factory.Services.CreateScope();
        var row = Assert.Single(await check.ServiceProvider.GetRequiredService<TrazoDbContext>().DeviceTokens.AsNoTracking().ToListAsync());
        Assert.Equal(second.Id, row.UserId);
        Assert.Equal(earlier, row.CreatedAt);
        Assert.Equal(Now, row.LastSeenAt);
        Assert.Empty(errors.Messages);
    }

    [ScenarioFact]
    public async Task SeveralSimultaneousRegistrationsOfANewTokenAllSucceed()
    {
        var user = await AddUserAsync("carol@example.com");
        var client = ClientFor(user);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
            client.PutAsJsonAsync("/api/v1/devices", new { token = Token, platform = "android" })));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        using var scope = _factory.Services.CreateScope();
        var row = Assert.Single(await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().DeviceTokens.AsNoTracking().ToListAsync());
        Assert.Equal(user.Id, row.UserId);
    }

    /// <summary>Runs the other request's insert right before this one writes its own.</summary>
    private sealed class CompetingInsert(Func<Task> insert) : DbCommandInterceptor
    {
        private int _fired;
        public bool Fired => _fired == 1;

        private async Task BeforeAsync(DbCommand command)
        {
            if (command.CommandText.Contains("INSERT INTO", StringComparison.Ordinal) &&
                command.CommandText.Contains("device_tokens", StringComparison.Ordinal) && Interlocked.Exchange(ref _fired, 1) == 0)
                await insert();
        }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            await BeforeAsync(command);
            return result;
        }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            await BeforeAsync(command);
            return result;
        }
    }

    private sealed class DatabaseErrors : ILoggerProvider, ILogger
    {
        private readonly List<string> _messages = [];
        public IReadOnlyList<string> Messages { get { lock (_messages) return [.. _messages]; } }
        public ILogger CreateLogger(string categoryName) =>
            categoryName.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            lock (_messages) _messages.Add(formatter(state, exception));
        }

        public void Dispose() { }
    }
}

public sealed class DeviceTokenRaceTests() : DeviceTokenRaceScenarios(null);

/// <summary>The same on a real PostgreSQL with the real migrations (CI job "postgres"; skipped when TRAZO_TEST_POSTGRES is not set).</summary>
[Trait("Category", "Postgres")]
public sealed class PostgresDeviceTokenRaceTests() : DeviceTokenRaceScenarios(PostgresSettings.ConnectionString);
