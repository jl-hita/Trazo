using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Trazo.Api.Security;
using Trazo.Domain.Identity;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests;

/// <summary>Renewal of a session: what a lost answer, a reused token and the request limits do.</summary>
public sealed class SessionRenewalApiTests : IDisposable
{
    private const string Password = "CorrectHorse1Battery";
    private readonly SetupFixture _fixture = new();
    private readonly string _keys = Path.Combine(Path.GetTempPath(), $"trazo-keys-{Guid.NewGuid():N}");
    private readonly WebApplicationFactory<Program> _factory;

    public SessionRenewalApiTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Trazo", "Host=unused");
            builder.UseSetting("Authentication:Jwt:Issuer", "TRAZO");
            builder.UseSetting("Authentication:Jwt:Audience", "TRAZO-Clients");
            builder.UseSetting("Authentication:Jwt:SigningKey", new string((char)107, 48));
            builder.UseSetting("DataProtection:KeysPath", _keys);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<TrazoDbContext>>();
                services.RemoveAll(typeof(IDbContextOptionsConfiguration<TrazoDbContext>));
                services.AddDbContext<TrazoDbContext>(o => o.UseSqlite(_fixture.ConnectionString));
            });
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
        try { Directory.Delete(_keys, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private async Task<TrazoUser> AddUserAsync(string email, string role = "user", bool verified = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var now = DateTimeOffset.UtcNow;
        var user = new TrazoUser
        {
            Id = Guid.NewGuid(), Email = email, NormalizedEmail = email.ToUpperInvariant(),
            DisplayName = email.Split('@')[0], Role = role,
            EmailVerifiedAt = verified ? now : null, CreatedAt = now, UpdatedAt = now
        };
        user.PasswordHash = new PasswordHasher<TrazoUser>().HashPassword(user, Password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private const string Refresh = "/api/v1/auth/refresh";

    private async Task<(HttpClient Client, string Access, string Refresh)> SignInAsync()
    {
        var user = await AddUserAsync("user@example.com");
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var tokens = await login.Content.ReadFromJsonAsync<JsonElement>();
        return (client, tokens.GetProperty("accessToken").GetString()!, tokens.GetProperty("refreshToken").GetString()!);
    }

    private static async Task<(HttpStatusCode Status, string? Token)> RenewAsync(HttpClient client, string token)
    {
        var response = await client.PostAsJsonAsync(Refresh, new { refreshToken = token });
        if (response.StatusCode != HttpStatusCode.OK) return (response.StatusCode, null);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (response.StatusCode, body.GetProperty("refreshToken").GetString());
    }

    /// <summary>Moves every revocation into the past, as if the grace had run out.</summary>
    private async Task AgeRevocationsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var past = DateTimeOffset.UtcNow.AddMinutes(-10);
        foreach (var row in (await db.RefreshTokens.ToListAsync()).Where(x => x.RevokedAt != null)) row.RevokedAt = past;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task ALostAnswer_CanBeAskedAgain_AndTheSessionGoesOn()
    {
        var (client, _, first) = await SignInAsync();
        var lost = await RenewAsync(client, first);
        var retried = await RenewAsync(client, first);
        Assert.Equal(HttpStatusCode.OK, retried.Status);
        Assert.NotEqual(lost.Token, retried.Token);
        // Even a second lost answer.
        var again = await RenewAsync(client, first);
        Assert.Equal(HttpStatusCode.OK, again.Status);
        Assert.Equal(HttpStatusCode.OK, (await RenewAsync(client, again.Token!)).Status);
    }

    [Fact]
    public async Task AReplacedTokenWhoseSuccessorWasUsed_ClosesEverySession()
    {
        var (client, _, first) = await SignInAsync();
        var second = (await RenewAsync(client, first)).Token!;
        var third = (await RenewAsync(client, second)).Token!;
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenewAsync(client, first)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenewAsync(client, third)).Status);
    }

    [Fact]
    public async Task AfterTheGrace_AReplacedTokenClosesEverySession()
    {
        var (client, _, first) = await SignInAsync();
        var second = (await RenewAsync(client, first)).Token!;
        await AgeRevocationsAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenewAsync(client, first)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenewAsync(client, second)).Status);
    }

    [Fact]
    public async Task ASupersededToken_IsStillDetectedLater()
    {
        var (client, _, first) = await SignInAsync();
        var superseded = (await RenewAsync(client, first)).Token!;
        var current = (await RenewAsync(client, first)).Token!;
        await AgeRevocationsAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenewAsync(client, superseded)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenewAsync(client, current)).Status);
    }

    [Fact]
    public async Task ASignedOutToken_GetsNoGrace()
    {
        var (client, access, first) = await SignInAsync();
        var second = (await RenewAsync(client, first)).Token!;
        var signedIn = _factory.CreateClient();
        signedIn.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access);
        Assert.Equal(HttpStatusCode.NoContent, (await signedIn.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken = second })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenewAsync(client, second)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RenewAsync(client, first)).Status);
    }

    [Fact]
    public async Task SessionCalls_DoNotSpendTheSignInLimit()
    {
        var (client, access, token) = await SignInAsync();
        var signedIn = _factory.CreateClient();
        signedIn.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access);
        for (var i = 0; i < 15; i++)
        {
            var renewed = await RenewAsync(client, token);
            Assert.Equal(HttpStatusCode.OK, renewed.Status);
            token = renewed.Token!;
            Assert.Equal(HttpStatusCode.OK, (await signedIn.GetAsync("/api/v1/auth/me")).StatusCode);
        }
        // The sign-in keeps its own small budget: one attempt was spent above, nine are left.
        var attempt = new { email = "nobody@example.com", password = Password };
        for (var i = 0; i < 9; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/login", attempt)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/v1/auth/login", attempt)).StatusCode);
    }
}
