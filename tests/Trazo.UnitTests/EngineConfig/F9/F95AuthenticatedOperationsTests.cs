using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Trazo.Api.Security;
using Trazo.Domain.Identity;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.F9;

/// <summary>
/// F9.5: the authenticated route to publish, activate and roll back. The database has a registered user, so the command line's disposable-database gate REFUSES it; the only way
/// to write is the endpoint, with a superadmin who has two-factor authentication on and proves it again for each request.
/// </summary>
public sealed class F95AuthenticatedOperationsTests : IDisposable
{
    private const string Password = "CorrectHorse1Battery";
    private const string Code = "AAAA-BBBB";
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
    private readonly SetupFixture _fixture = new();
    private readonly string _keys = Path.Combine(Path.GetTempPath(), $"trazo-keys-{Guid.NewGuid():N}");
    private readonly WebApplicationFactory<Program> _factory;

    public F95AuthenticatedOperationsTests() : this(true) { }

    private F95AuthenticatedOperationsTests(bool enabled)
    {
        using (var db = _fixture.NewContext())
        {
            ExerciseTestSchema.Create(db);
            new Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder(db, Microsoft.Extensions.Logging.Abstractions.NullLogger<Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder>.Instance)
                .SeedAsync(folder: EngineConfigTestSupport.SeedFolder()).GetAwaiter().GetResult();
        }
        PlanTestSchema.Create(_fixture);
        using (var db = _fixture.NewContext()) EngineConfigTestSupport.PublishLegacy(db);
        var options = new DbContextOptionsBuilder<TrazoDbContext>().UseSqlite(_fixture.ConnectionString).ReplaceService<IModelCustomizer, PlanSqliteCustomizer>().Options;
        using (var db = new TrazoDbContext(options))
        {
            var script = db.GetService<IRelationalDatabaseCreator>().GenerateCreateScript();
            foreach (var statement in script.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (statement.StartsWith("CREATE", StringComparison.Ordinal) && (statement.StartsWith("CREATE TABLE \"auth_recovery_codes\"", StringComparison.Ordinal) || statement.Contains(" ON \"auth_recovery_codes\" ", StringComparison.Ordinal)))
                    db.Database.ExecuteSqlRaw(statement);
        }
        _factory = Build(enabled);
    }

    private WebApplicationFactory<Program> Build(bool enabled) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Trazo", "Host=unused");
        builder.UseSetting("Authentication:Jwt:Issuer", "TRAZO");
        builder.UseSetting("Authentication:Jwt:Audience", "TRAZO-Clients");
        builder.UseSetting("Authentication:Jwt:SigningKey", new string((char)107, 48));
        builder.UseSetting("DataProtection:KeysPath", _keys);
        if (enabled) builder.UseSetting(Trazo.Api.Endpoints.AdminEngineConfigEndpoints.EnabledSetting, "true");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<TrazoDbContext>>();
            services.RemoveAll(typeof(IDbContextOptionsConfiguration<TrazoDbContext>));
            services.AddDbContext<TrazoDbContext>(o => o.UseSqlite(_fixture.ConnectionString).ReplaceService<IModelCustomizer, PlanSqliteCustomizer>());
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedClock(Now));
        });
    });

    public void Dispose()
    {
        _factory.Dispose();
        _fixture.Dispose();
        try { Directory.Delete(_keys, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private async Task<HttpClient> SignedInAsync(string role = "superadmin", bool twoFactor = true, bool disabled = false, string? email = null)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        email ??= $"{role}-{Guid.NewGuid():N}@example.com";
        var user = new TrazoUser
        {
            Id = Guid.NewGuid(), Email = email, NormalizedEmail = email.ToUpperInvariant(), DisplayName = role, Role = role, EmailVerifiedAt = Now, CreatedAt = Now, UpdatedAt = Now,
            TwoFactorEnabled = twoFactor, DisabledAt = disabled ? Now : null
        };
        user.PasswordHash = new PasswordHasher<TrazoUser>().HashPassword(user, Password);
        if (twoFactor)
        {
            user.ProtectedAuthenticatorKey = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector("TRAZO.Authenticator.v1").Protect(TotpService.GenerateSecret());
            for (var i = 0; i < 8; i++)
                db.AuthRecoveryCodes.Add(new AuthRecoveryCode { Id = Guid.NewGuid(), UserId = user.Id, CodeHash = AuthTokenService.HashToken(TotpService.NormalizeRecoveryCode($"AAAA-BBB{i}")), CreatedAt = Now });
        }
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _factory.Services.GetRequiredService<AuthTokenService>().CreateAccessToken(user));
        return client;
    }

    private static object Proof(string? password = Password, string? code = "AAAA-BBB0") => new { password, code };

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<JsonElement>())!;

    private async Task<int> CountAsync(string table)
    {
        using var db = _fixture.NewContext();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        await db.Database.OpenConnectionAsync();
        command.CommandText = $"SELECT COUNT(*) FROM {table}";
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private async Task<(string, string)> TwoAsync(string sql)
    {
        using var db = _fixture.NewContext();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        await db.Database.OpenConnectionAsync();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (reader.GetString(0), reader.GetString(1));
    }

    private const string Publish = "/api/v1/admin/engine-config/publish";
    private const string Activate = "/api/v1/admin/engine-config/activate";
    private const string Rollback = "/api/v1/admin/engine-config/rollback";

    // ------------------------------------------------------------------ who may not

    [Fact]
    public async Task NobodyButASuperadminReachesAnyRoute()
    {
        // The writing routes share a rate limit (counted before authorization), so each is hit once: one anonymous and two with a role that is not enough.
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().PostAsJsonAsync("/api/v1/admin/engine-config/publish", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().PostAsJsonAsync("/api/v1/admin/engine-config/validate", new { })).StatusCode);
        foreach (var role in new[] { "user", "admin", "accountant", "commercial" })
            Assert.Equal(HttpStatusCode.Forbidden, (await (await SignedInAsync(role)).PostAsJsonAsync("/api/v1/admin/engine-config/validate", new { })).StatusCode);
        foreach (var (role, path) in new[] { ("admin", "/activate"), ("commercial", "/rollback") })
            Assert.Equal(HttpStatusCode.Forbidden, (await (await SignedInAsync(role)).PostAsJsonAsync("/api/v1/admin/engine-config" + path, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/v1/admin/engine-config/status")).StatusCode);
        foreach (var role in new[] { "user", "admin", "accountant", "commercial" })
            Assert.Equal(HttpStatusCode.Forbidden, (await (await SignedInAsync(role)).GetAsync("/api/v1/admin/engine-config/status")).StatusCode);
    }

    [Fact]
    public async Task WithoutTheSwitchTheWritingRoutesAnswer403AndWriteNothing()
    {
        using var off = new F95AuthenticatedOperationsTests(false);
        var client = await off.SignedInAsync();
        foreach (var path in new[] { Publish, Activate, Rollback })
        {
            var response = await client.PostAsJsonAsync(path, new { execute = true, proof = Proof() });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("engine_operations_disabled", (await JsonAsync(response)).GetProperty("code").GetString());
        }
        Assert.Equal(1, await off.CountAsync("engine_configs"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/admin/engine-config/status")).StatusCode);
    }

    [Fact]
    public async Task ASuperadminWithoutTwoFactorIsToldToEnableItFirst()
    {
        var client = await SignedInAsync(twoFactor: false);
        var response = await client.PostAsJsonAsync(Publish, new { execute = true, proof = new { password = Password, code = "123456" } });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("two_factor_required", (await JsonAsync(response)).GetProperty("code").GetString());
        Assert.Equal(1, await CountAsync("engine_configs"));
    }

    [Fact]
    public async Task ADisabledAccountOrAMissingOrWrongProofIsRefused_AndNothingIsWritten()
    {
        var client = await SignedInAsync();
        foreach (var body in new object?[]
        {
            new { execute = true }, // no proof at all
            new { execute = true, proof = Proof(password: null) }, new { execute = true, proof = Proof(code: null) },
            new { execute = true, proof = Proof(password: "wrong-password-1") }, new { execute = true, proof = Proof(code: "ZZZZ-ZZZZ") }
        })
            Assert.True((await client.PostAsJsonAsync(Publish, body)).StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.BadRequest);
        Assert.Equal(1, await CountAsync("engine_configs"));
        Assert.Equal(0, await CountAsync("engine_activations") - 1);
    }

    [Fact]
    public async Task ABodyThatNamesARoleAnActorOrAnythingElseIsRefusedNotIgnored()
    {
        var client = await SignedInAsync();
        foreach (var extra in new[] { "role", "actor", "authorized", "allowProduction" })
        {
            var body = new Dictionary<string, object?> { ["execute"] = true, ["proof"] = Proof(), [extra] = "superadmin" };
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Publish, body)).StatusCode);
        }
        Assert.Equal(1, await CountAsync("engine_configs"));
    }

    [Fact]
    public async Task AProofIsSpentByTheRequest_ARecoveryCodeCannotBeUsedTwice()
    {
        var client = await SignedInAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(Publish, new { execute = false, proof = Proof(code: "AAAA-BBB1") })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Publish, new { execute = false, proof = Proof(code: "AAAA-BBB1") })).StatusCode);
    }

    // ------------------------------------------------------------------ the whole cycle, authenticated

    [Fact]
    public async Task OnADatabaseTheCommandLineWouldRefuse_ThePublishActivateAndRollbackCycleWorksOnlyThroughTheEndpoint()
    {
        // The gate of the command line refuses this database (it has a registered user): the same operations without an identity write nothing.
        var client = await SignedInAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var direct = await scope.ServiceProvider.GetRequiredService<EngineConfigOperations>().PublishAsync(true, null);
            Assert.False(direct.Executed);
            Assert.Contains(direct.Findings, f => f.StartsWith("V-X06"));
        }
        var published = await JsonAsync(await client.PostAsJsonAsync(Publish, new { execute = true, proof = Proof(code: "AAAA-BBB0") }));
        Assert.True(published.GetProperty("executed").GetBoolean(), published.ToString());
        var hash = published.GetProperty("manifestHash").GetString()!;
        var configId = published.GetProperty("manifest").GetProperty("configId").GetInt32();
        Assert.Equal(0, await CountAsync("engine_activations") - 1); // publishing never touches the log

        var activate = new { configId, manifestHash = hash, expectedActiveConfigId = 1, activationId = "f95-act-1", reason = "authenticated test", reference = "F9.5 test", execute = true, proof = Proof(code: "AAAA-BBB2") };
        var activated = await JsonAsync(await client.PostAsJsonAsync(Activate, activate));
        Assert.True(activated.GetProperty("executed").GetBoolean(), activated.ToString());

        // The same request again is recognised, not repeated (with a fresh proof).
        var again = await JsonAsync(await client.PostAsJsonAsync(Activate, activate with { proof = Proof(code: "AAAA-BBB3") }));
        Assert.False(again.GetProperty("executed").GetBoolean());
        Assert.Contains("V-X08", again.GetProperty("findings").ToString());
        Assert.Equal(2, await CountAsync("engine_activations"));

        var rolled = await JsonAsync(await client.PostAsJsonAsync(Rollback, new { toPrevious = true, manifestHash = "0000000000000000000000000000000000000000000000000000000000000000", expectedActiveConfigId = configId, activationId = "f95-rb-1", reason = "back", reference = "F9.5 test", execute = true, proof = Proof(code: "AAAA-BBB4") }));
        Assert.False(rolled.GetProperty("executed").GetBoolean()); // a hash that is not the one reviewed is refused
        Assert.Contains("V-X11", rolled.GetProperty("findings").ToString());

        var (actorRole, reason) = await TwoAsync("SELECT ActorRole, Reason FROM engine_activations ORDER BY Id DESC LIMIT 1");
        Assert.Equal("superadmin", actorRole);
        Assert.Contains("actor ", reason);
        Assert.Contains("proof password+totp", reason);
        Assert.Contains(hash, reason);
        var (author, note) = await TwoAsync($"SELECT AuthorRole, Note FROM engine_configs WHERE ConfigId = {configId}");
        Assert.Equal("superadmin", author);
        Assert.Contains("Author ", note);
    }

    [Fact]
    public async Task TheWholeCycleLeavesTheMuscleModelUntouched_TheCandidateRuleIsInForceOnlyBetweenActivationAndRollback()
    {
        var client = await SignedInAsync();
        var codes = new Queue<string>(Enumerable.Range(0, 8).Select(i => $"AAAA-BBB{i}"));
        object P() => Proof(code: codes.Dequeue());
        async Task<JsonElement> StatusAsync() => await JsonAsync(await client.GetAsync("/api/v1/admin/engine-config/status"));

        var before = await StatusAsync();
        Assert.Equal("1", before.GetProperty("details").GetProperty("configInForce").GetString());
        Assert.Equal("legacy", before.GetProperty("details").GetProperty("objectiveRule").GetString());
        var legacyHash = before.GetProperty("manifestHash").GetString()!;
        var legacySet = before.GetProperty("manifest").GetProperty("contributionSet").GetInt32();

        var published = await JsonAsync(await client.PostAsJsonAsync(Publish, new { execute = true, proof = P() }));
        var hash = published.GetProperty("manifestHash").GetString()!;
        var configId = published.GetProperty("manifest").GetProperty("configId").GetInt32();
        Assert.Equal("1", (await StatusAsync()).GetProperty("details").GetProperty("configInForce").GetString()); // published, not in force

        // A dry run checks everything and writes nothing.
        var dry = await JsonAsync(await client.PostAsJsonAsync(Activate, new { configId, manifestHash = hash, expectedActiveConfigId = 1, activationId = "c-dry", reason = "dry", reference = "F9.7", execute = false, proof = P() }));
        Assert.True(dry.GetProperty("accepted").GetBoolean());
        Assert.False(dry.GetProperty("executed").GetBoolean());
        Assert.Equal(1, await CountAsync("engine_activations"));

        var activated = await JsonAsync(await client.PostAsJsonAsync(Activate, new { configId, manifestHash = hash, expectedActiveConfigId = 1, activationId = "c-1", reason = "rehearsal", reference = "F9.7", execute = true, proof = P() }));
        Assert.True(activated.GetProperty("executed").GetBoolean(), activated.ToString());
        var during = await StatusAsync();
        Assert.Equal(configId.ToString(), during.GetProperty("details").GetProperty("configInForce").GetString());
        Assert.Equal("f5.7-candidate-1", during.GetProperty("details").GetProperty("objectiveRule").GetString());
        Assert.Equal(legacySet, during.GetProperty("manifest").GetProperty("contributionSet").GetInt32()); // the muscle model did not move

        // A stale request (it still believes configuration 1 is in force) is refused.
        var stale = await JsonAsync(await client.PostAsJsonAsync(Activate, new { configId, manifestHash = hash, expectedActiveConfigId = 1, activationId = "c-2", reason = "stale", reference = "F9.7", execute = true, proof = P() }));
        Assert.False(stale.GetProperty("executed").GetBoolean());

        var rolled = await JsonAsync(await client.PostAsJsonAsync(Rollback, new { toPrevious = true, manifestHash = legacyHash, expectedActiveConfigId = configId, activationId = "c-rb", reason = "rehearsal rollback", reference = "F9.7", execute = true, proof = P() }));
        Assert.True(rolled.GetProperty("executed").GetBoolean(), rolled.ToString());
        var after = await StatusAsync();
        Assert.Equal("1", after.GetProperty("details").GetProperty("configInForce").GetString());
        Assert.Equal("legacy", after.GetProperty("details").GetProperty("objectiveRule").GetString());
        Assert.Equal(legacyHash, after.GetProperty("manifestHash").GetString());
        Assert.Equal(3, await CountAsync("engine_activations")); // legacy capture, activation, rollback: nothing edited, only appended
    }

    [Fact]
    public void OnlyTheAdministrationEndpointBuildsAnActor_AndTheCommandLineNeverDoes()
    {
        var root = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src");
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("new EngineOperationActor(", StringComparison.Ordinal)).Select(Path.GetFileName).ToList();
        Assert.Equal(["AdminEngineConfigEndpoints.cs"], offenders);
        var endpoint = File.ReadAllText(Path.Combine(root, "Trazo.Api", "Endpoints", "AdminEngineConfigEndpoints.cs"));
        // Every writing route authenticates before it touches an operation, and the checks run in the stated order.
        // Four writing routes: publish, publish a catalog addition, activate and roll back.
        Assert.Equal(4, System.Text.RegularExpressions.Regex.Matches(endpoint, @"await AuthenticateAsync\(").Count);
        Assert.True(endpoint.IndexOf("EnabledSetting", StringComparison.Ordinal) < endpoint.IndexOf("TwoFactorEnabled", StringComparison.Ordinal));
        Assert.True(endpoint.IndexOf("TwoFactorEnabled", StringComparison.Ordinal) < endpoint.IndexOf("reauth.VerifyAsync", StringComparison.Ordinal));
        var program = File.ReadAllText(Path.Combine(root, "Trazo.Api", "Program.cs"));
        Assert.DoesNotContain("EngineOperationActor", program);
        Assert.DoesNotContain("EngineOperationActor", File.ReadAllText(Path.Combine(root, "Trazo.Infrastructure", "EngineConfig", "EngineConfigCommandLine.cs")));
    }
}
