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
using Trazo.Domain.Planning;
using Trazo.UnitTests.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests;

/// <summary>Closing sessions, two-factor setup and the two-factor rule for the administration roles.</summary>
public sealed class SessionSecurityApiTests : IDisposable
{
    private const string Password = "CorrectHorse1Battery";
    private readonly SetupFixture _fixture = new();
    private readonly string _keys = Path.Combine(Path.GetTempPath(), $"trazo-keys-{Guid.NewGuid():N}");
    private readonly WebApplicationFactory<Program> _factory;

    public SessionSecurityApiTests()
    {
        // This fixture normally creates only the identity schema. The reset test also needs
        // the SQLite planning schema used by the planning API integration tests.
        PlanTestSchema.Create(_fixture);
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
                services.RemoveAll<StaffSecurityOptions>();
                services.AddSingleton(new StaffSecurityOptions(true));
                services.RemoveAll<DbContextOptions<TrazoDbContext>>();
                services.RemoveAll(typeof(IDbContextOptionsConfiguration<TrazoDbContext>));
                services.AddDbContext<TrazoDbContext>(o => o.UseSqlite(_fixture.ConnectionString)
                    .ReplaceService<IModelCustomizer, PlanSqliteCustomizer>());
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

    private HttpClient ClientFor(TrazoUser? user)
    {
        var client = _factory.CreateClient();
        if (user is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer", _factory.Services.GetRequiredService<AuthTokenService>().CreateAccessToken(user));
        return client;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>())!;

    [Fact]
    public async Task ClosingEverySession_AlsoStopsTheAccessTokensAlreadyIssued()
    {
        var user = await AddUserAsync("user@example.com");
        var client = ClientFor(user);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/auth/logout-all", null)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
        var signIn = await JsonAsync(await ClientFor(null).PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = Password }));
        var fresh = ClientFor(null);
        fresh.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", signIn.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task SettingUpTwoFactor_AsksForThePassword()
    {
        var user = await AddUserAsync("user@example.com");
        var client = ClientFor(user);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/v1/auth/2fa/setup", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/auth/2fa/setup", new { password = "Wrong1Password!" })).StatusCode);
        var ok = await client.PostAsJsonAsync("/api/v1/auth/2fa/setup", new { password = Password });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task AdministrationRoutes_NeedTwoFactorTurnedOn()
    {
        var admin = await AddUserAsync("root@example.com", "superadmin");
        var client = ClientFor(admin);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/admin/users")).StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            await db.Users.Where(x => x.Id == admin.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.TwoFactorEnabled, true));
        }

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/users")).StatusCode);
    }

    [Fact]
    public async Task ErasingAnAccount_AsksForAFreshCode()
    {
        var admin = await AddUserAsync("root@example.com", "superadmin");
        var victim = await AddUserAsync("user@example.com");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            await db.Users.Where(x => x.Id == admin.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.TwoFactorEnabled, true));
        }
        var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/admin/users/{victim.Id}")
        {
            Content = JsonContent.Create(new { confirmEmail = victim.Email })
        };

        Assert.Equal(HttpStatusCode.BadRequest, (await ClientFor(admin).SendAsync(request)).StatusCode);
    }
}
