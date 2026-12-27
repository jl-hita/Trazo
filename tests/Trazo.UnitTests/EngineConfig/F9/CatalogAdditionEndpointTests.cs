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
/// The catalog addition through the authenticated route, on the sequence production lived through: configuration 1 captured from a catalog WITHOUT the two D-35 exercises,
/// then the seeder adds them. Nothing here touches anything but a disposable database.
/// </summary>
public sealed class CatalogAdditionEndpointTests : IDisposable
{
    private const string Password = "CorrectHorse1Battery";
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);
    private const string ReferenceSetHash = "60b27c64714571bff49ce0619361234c60773bb0fbc58c5047425e6508697424";
    private const string ReferenceModelHash = "8947d3031a4251edb38ae2e167fd96edf957481faf84b6a982a28d178f028772";
    private readonly SetupFixture _fixture = new();
    private readonly string _keys = Path.Combine(Path.GetTempPath(), $"trazo-keys-{Guid.NewGuid():N}");
    private readonly WebApplicationFactory<Program> _factory;

    public CatalogAdditionEndpointTests() : this(true) { }

    private CatalogAdditionEndpointTests(bool enabled)
    {
        using (var db = _fixture.NewContext())
        {
            ExerciseTestSchema.Create(db);
            var seeder = new Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder(db, Microsoft.Extensions.Logging.Abstractions.NullLogger<Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder>.Instance);
            seeder.SeedAsync(folder: EngineConfigTestSupport.SeedFolder()).GetAwaiter().GetResult();
            // The state of production on 20 December: the two exercises are not in the catalog when configuration 1 is captured.
            db.ExerciseCatalog.RemoveRange(db.ExerciseCatalog.Where(e => e.Id == "dumbbell-pullover" || e.Id == "seated-dumbbell-overhead-tricep-extension"));
            db.SaveChanges();
        }
        PlanTestSchema.Create(_fixture);
        using (var db = _fixture.NewContext()) EngineConfigTestSupport.PublishLegacy(db);
        using (var db = _fixture.NewContext())
            new Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder(db, Microsoft.Extensions.Logging.Abstractions.NullLogger<Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder>.Instance)
                .SeedAsync(folder: EngineConfigTestSupport.SeedFolder()).GetAwaiter().GetResult(); // the new release's seeder inserts them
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
        builder.UseSetting("RateLimits:SetupTest:PerMinute", "60"); // the limit that protects production is not what is under test here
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

    private const string Base = "/api/v1/admin/engine-config";
    private const string AdditionValidate = Base + "/catalog-addition/validate";
    private const string AdditionPublish = Base + "/catalog-addition/publish";
    private const string Activate = Base + "/activate";
    private const string Rollback = Base + "/rollback";

    private static int _code;
    private static object FreshProof() => Proof(code: $"AAAA-BBB{_code++ % 8}");

    private async Task<JsonElement> StatusAsync(HttpClient client) => await JsonAsync(await client.GetAsync(Base + "/status"));

    private async Task<(string Set, string Model)> ParentHashesAsync(HttpClient client)
    {
        var v = await JsonAsync(await client.PostAsJsonAsync(AdditionValidate, new { additionId = "d35-two-exercises" }));
        return (v.GetProperty("details").GetProperty("parentSetHash").GetString()!, v.GetProperty("details").GetProperty("parentModelHash").GetString()!);
    }

    // ------------------------------------------------------------------ who may not

    [Fact]
    public async Task OnlyAnAuthenticatedSuperadminWithTwoFactorAndAFreshProofCanPublish()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().PostAsJsonAsync(AdditionValidate, new { additionId = "d35-two-exercises" })).StatusCode);
        foreach (var role in new[] { "user", "admin", "accountant", "commercial" })
            Assert.Equal(HttpStatusCode.Forbidden, (await (await SignedInAsync(role)).PostAsJsonAsync(AdditionValidate, new { additionId = "d35-two-exercises" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().PostAsJsonAsync(AdditionPublish, new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await SignedInAsync("admin")).PostAsJsonAsync(AdditionPublish, new { })).StatusCode);

        var noSecondFactor = await (await SignedInAsync(twoFactor: false)).PostAsJsonAsync(AdditionPublish, new { additionId = "d35-two-exercises", execute = true, proof = new { password = Password, code = "123456" } });
        Assert.Equal("two_factor_required", (await JsonAsync(noSecondFactor)).GetProperty("code").GetString());
        var disabled = await (await SignedInAsync(disabled: true)).PostAsJsonAsync(AdditionPublish, new { additionId = "d35-two-exercises", execute = true, proof = FreshProof() });
        Assert.True(disabled.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized);
        var client = await SignedInAsync();
        foreach (var body in new object[]
        {
            new { additionId = "d35-two-exercises", execute = true },
            new { additionId = "d35-two-exercises", execute = true, proof = Proof(password: "wrong-password-1") },
            new { additionId = "d35-two-exercises", execute = true, proof = Proof(code: "ZZZZ-ZZZZ") }
        })
            Assert.True((await client.PostAsJsonAsync(AdditionPublish, body)).StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.BadRequest);
        Assert.Equal(1, await CountAsync("engine_configs"));
        Assert.Equal(1, await CountAsync("engine_contribution_sets"));
    }

    [Fact]
    public async Task WithoutTheSwitchNothingIsWritten()
    {
        using var off = new CatalogAdditionEndpointTests(false);
        var response = await (await off.SignedInAsync()).PostAsJsonAsync(AdditionPublish, new { additionId = "d35-two-exercises", execute = true, proof = Proof() });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("engine_operations_disabled", (await JsonAsync(response)).GetProperty("code").GetString());
        Assert.Equal(1, await off.CountAsync("engine_configs"));
    }

    [Fact]
    public async Task ABodyThatNamesAnActorOrAPathIsRefusedNotIgnored()
    {
        var client = await SignedInAsync();
        foreach (var extra in new[] { "role", "actor", "path", "declaration" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(AdditionPublish, new Dictionary<string, object?> { ["additionId"] = "d35-two-exercises", ["execute"] = true, ["proof"] = FreshProof(), [extra] = "x" })).StatusCode);
        var (set, model) = await ParentHashesAsync(client);
        foreach (var id in new[] { "../exercise-catalog", "d35-two-exercises/../x", "D35", "does-not-exist" })
        {
            var r = await JsonAsync(await client.PostAsJsonAsync(AdditionValidate, new { additionId = id }));
            Assert.False(r.GetProperty("accepted").GetBoolean(), id);
            Assert.Contains("V-A00", r.GetProperty("findings").ToString());
        }
        Assert.Equal(1, await CountAsync("engine_configs"));
        Assert.False(string.IsNullOrEmpty(set + model));
    }

    // ------------------------------------------------------------------ the proposal is what the documents say

    [Fact]
    public async Task ValidationShowsTheConfigurationInForceIsTheReferenceAndTheAdditionIsExactlyTheTwoExercises()
    {
        var client = await SignedInAsync();
        var v = await JsonAsync(await client.PostAsJsonAsync(AdditionValidate, new { additionId = "d35-two-exercises" }));
        Assert.True(v.GetProperty("accepted").GetBoolean(), v.ToString());
        var d = v.GetProperty("details");
        Assert.Equal(ReferenceSetHash, d.GetProperty("parentSetHash").GetString());
        Assert.Equal(ReferenceModelHash, d.GetProperty("parentModelHash").GetString());
        Assert.Equal("caafb98f4ffe57453252cb3a29d81a2dfe8b2200de9615655e979255963c9aa7", d.GetProperty("setHash").GetString());
        Assert.Equal("ce613643ff65d11a8c1f503a2e193a85da0659aeaca6bd401a2d745990833b09", d.GetProperty("modelHash").GetString());
        Assert.Equal("dumbbell-pullover,seated-dumbbell-overhead-tricep-extension", d.GetProperty("added").GetString());
        Assert.Equal("catalog_addition", v.GetProperty("manifest").GetProperty("changeKind").GetString());
        Assert.Equal(1, await CountAsync("engine_configs")); // validation writes nothing
    }

    // ------------------------------------------------------------------ publish, activate, recover

    [Fact]
    public async Task PublishNeedsTheReviewedHashes_IsAtomic_Idempotent_AndNeverActivates()
    {
        var client = await SignedInAsync();
        var (setHash, modelHash) = await ParentHashesAsync(client);
        var preview = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new { additionId = "d35-two-exercises", execute = false, proof = FreshProof() }));
        var manifestHash = preview.GetProperty("manifestHash").GetString()!;
        Assert.False(preview.GetProperty("executed").GetBoolean());
        Assert.Equal(1, await CountAsync("engine_configs"));

        // Executing without the evidence the person reviewed is refused.
        var missing = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new { additionId = "d35-two-exercises", execute = true, expectedManifestHash = manifestHash, proof = FreshProof() }));
        Assert.False(missing.GetProperty("executed").GetBoolean());
        Assert.Contains("V-X07", missing.GetProperty("findings").ToString());
        // A parent that is not the one reviewed (the real capture differing from the reference) stops it.
        var wrongParent = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new
        { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = new string('0', 64), expectedParentModelHash = modelHash, expectedManifestHash = manifestHash, proof = FreshProof() }));
        Assert.False(wrongParent.GetProperty("executed").GetBoolean());
        Assert.Contains("V-X15", wrongParent.GetProperty("findings").ToString());
        var wrongManifest = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new
        { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = setHash, expectedParentModelHash = modelHash, expectedManifestHash = new string('0', 64), proof = FreshProof() }));
        Assert.Contains("V-X02", wrongManifest.GetProperty("findings").ToString());
        Assert.Equal(1, await CountAsync("engine_configs"));
        Assert.Equal(1, await CountAsync("engine_contribution_sets"));

        var request = new { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = setHash, expectedParentModelHash = modelHash, expectedManifestHash = manifestHash };
        var published = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new { request.additionId, request.execute, request.expectedParentSetHash, request.expectedParentModelHash, request.expectedManifestHash, proof = FreshProof() }));
        Assert.True(published.GetProperty("executed").GetBoolean(), published.ToString());
        Assert.Equal(2, await CountAsync("engine_configs"));
        Assert.Equal(2, await CountAsync("engine_contribution_sets"));
        Assert.Equal(2, await CountAsync("engine_priority_models"));
        Assert.Equal(1, await CountAsync("engine_selection_rules"));
        Assert.Equal(1, await CountAsync("engine_activations")); // publishing never touches the log
        var (author, note) = await TwoAsync("SELECT AuthorRole, Note FROM engine_configs WHERE ConfigId = 2");
        Assert.Equal("superadmin", author);
        Assert.Contains("Author ", note);

        var again = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new { request.additionId, request.execute, request.expectedParentSetHash, request.expectedParentModelHash, request.expectedManifestHash, proof = FreshProof() }));
        Assert.False(again.GetProperty("executed").GetBoolean());
        Assert.Contains("already published", again.GetProperty("findings").ToString());
        Assert.Equal(2, await CountAsync("engine_contribution_sets"));
        var status = await StatusAsync(client);
        Assert.Equal("1", status.GetProperty("details").GetProperty("configInForce").GetString());
    }

    [Fact]
    public async Task TheWholeCycle_ActivationCoversTheCatalogAndTheConfigurationBeforeIsUntouched_AndRollbackRestoresIt()
    {
        var client = await SignedInAsync();
        var (setHash, modelHash) = await ParentHashesAsync(client);
        var preview = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new { additionId = "d35-two-exercises", execute = false, proof = FreshProof() }));
        var manifestHash = preview.GetProperty("manifestHash").GetString()!;
        var published = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new
        { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = setHash, expectedParentModelHash = modelHash, expectedManifestHash = manifestHash, proof = FreshProof() }));
        var configId = published.GetProperty("manifest").GetProperty("configId").GetInt32();
        var legacyBefore = await StatusAsync(client);
        var legacyManifest = legacyBefore.GetProperty("manifestHash").GetString();
        var (_, parentSetRow) = await TwoAsync("SELECT ContentHash, ContentHash FROM engine_contribution_sets WHERE Version = 1");
        var (_, parentModelRow) = await TwoAsync("SELECT ContentHash, ContentHash FROM engine_priority_models WHERE Version = 0");

        object Act(string id, int expected, string hash, string reason = "catalog addition test") => new { configId, manifestHash = hash, expectedActiveConfigId = expected, activationId = id, reason, reference = "catalog addition", execute = true, proof = FreshProof() };

        // A stale request, a wrong hash and a repeated request do nothing.
        Assert.Contains("V-X12", (await JsonAsync(await client.PostAsJsonAsync(Activate, Act("add-stale", 7, manifestHash)))).GetProperty("findings").ToString());
        Assert.Contains("V-X11", (await JsonAsync(await client.PostAsJsonAsync(Activate, Act("add-wronghash", 1, new string('0', 64))))).GetProperty("findings").ToString());
        Assert.Equal(1, await CountAsync("engine_activations"));

        var activated = await JsonAsync(await client.PostAsJsonAsync(Activate, Act("add-act-1", 1, manifestHash)));
        Assert.True(activated.GetProperty("executed").GetBoolean(), activated.ToString());
        var repeated = await JsonAsync(await client.PostAsJsonAsync(Activate, Act("add-act-1", 1, manifestHash)));
        Assert.False(repeated.GetProperty("executed").GetBoolean());
        Assert.Contains("V-X08", repeated.GetProperty("findings").ToString());
        Assert.Equal(2, await CountAsync("engine_activations"));

        var now = await StatusAsync(client);
        Assert.Equal(configId.ToString(), now.GetProperty("details").GetProperty("configInForce").GetString());
        Assert.Equal(manifestHash, now.GetProperty("manifestHash").GetString());
        Assert.True(now.GetProperty("accepted").GetBoolean(), now.ToString());

        // The engine now covers the whole active catalog: the smoke that stopped the deployment passes.
        using (var scope = _factory.Services.CreateScope())
        {
            var snapshot = await scope.ServiceProvider.GetRequiredService<EngineConfigService>().SnapshotAsync();
            var report = Trazo.Application.EngineConfig.EngineFunctionalCheck.Run(RealCatalog.Items(), snapshot.Context);
            Assert.True(report.Passed, string.Join("; ", report.Results.Where(r => !r.Passed).Select(r => $"{r.Name}: {r.Detail}")));
            Assert.Contains(report.Results, r => r.Name == "contribution-provider-covers-catalog" && r.Detail.StartsWith("153/153"));
        }

        // Recovery: the rollback is a new line pointing at configuration 1; every row of configuration 1 is exactly as it was.
        var rolled = await JsonAsync(await client.PostAsJsonAsync(Rollback, new { toPrevious = true, manifestHash = legacyManifest, expectedActiveConfigId = configId, activationId = "add-rb-1", reason = "back", reference = "catalog addition", execute = true, proof = FreshProof() }));
        Assert.True(rolled.GetProperty("executed").GetBoolean(), rolled.ToString());
        Assert.Equal("1", (await StatusAsync(client)).GetProperty("details").GetProperty("configInForce").GetString());
        Assert.Equal(3, await CountAsync("engine_activations"));
        Assert.Equal(ReferenceSetHash, (await TwoAsync("SELECT ContentHash, ContentHash FROM engine_contribution_sets WHERE Version = 1")).Item1);
        Assert.Equal(ReferenceModelHash, (await TwoAsync("SELECT ContentHash, ContentHash FROM engine_priority_models WHERE Version = 0")).Item1);
        Assert.Equal(parentSetRow, ReferenceSetHash);
        Assert.Equal(parentModelRow, ReferenceModelHash);
        var (actorRole, reason) = await TwoAsync("SELECT ActorRole, Reason FROM engine_activations WHERE ActivationId = 'add-act-1'");
        Assert.Equal("superadmin", actorRole);
        Assert.Contains("actor ", reason);
        Assert.Contains(manifestHash, reason);
    }
}
