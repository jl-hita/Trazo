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
using Microsoft.Extensions.Logging;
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
                if (statement.StartsWith("CREATE", StringComparison.Ordinal) && new[] { "auth_recovery_codes", "email_action_tokens", "auth_challenges" }.Any(t => statement.StartsWith($"CREATE TABLE \"{t}\"", StringComparison.Ordinal) || statement.Contains($" ON \"{t}\" ", StringComparison.Ordinal)))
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

    // ------------------------------------------------------------------ governance panel: read side and audit

    private async Task<(string Set, string Model, string Manifest)> ReviewedAsync(HttpClient client)
    {
        var (set, model) = await ParentHashesAsync(client);
        var preview = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new { additionId = "d35-two-exercises", execute = false, proof = FreshProof() }));
        return (set, model, preview.GetProperty("manifestHash").GetString()!);
    }

    private async Task<int> PublishAdditionAsync(HttpClient client)
    {
        var (set, model, manifest) = await ReviewedAsync(client);
        // Only the held difference is accepted: the inactive-by-declaration exercise made active in the catalog is still refused.
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().Database.ExecuteSqlRawAsync("UPDATE exercise_catalog SET \"IsActive\" = 1 WHERE exercise_id = 'dumbbell-pullover'");
        var refused = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new
        { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = set, expectedParentModelHash = model, expectedManifestHash = manifest, proof = FreshProof() }));
        Assert.False(refused.GetProperty("executed").GetBoolean());
        Assert.Contains(refused.GetProperty("findings").EnumerateArray().Select(f => f.GetString()), f => f!.StartsWith("V-A41 dumbbell-pullover"));
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().Database.ExecuteSqlRawAsync("UPDATE exercise_catalog SET \"IsActive\" = 0 WHERE exercise_id = 'dumbbell-pullover'");
        var published = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new
        { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = set, expectedParentModelHash = model, expectedManifestHash = manifest, proof = FreshProof() }));
        Assert.True(published.GetProperty("executed").GetBoolean(), published.ToString());
        return published.GetProperty("manifest").GetProperty("configId").GetInt32();
    }

    [Fact]
    public async Task TheReadRoutesAreForTheSuperadminOnly()
    {
        var routes = new[] { "/overview", "/configs", "/configs/1", "/compare?from=1&to=1", "/proposals", "/audit", "/audit/ea-none" };
        foreach (var route in routes)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync(Base + route)).StatusCode);
            foreach (var role in new[] { "user", "admin", "accountant", "commercial" })
                Assert.Equal(HttpStatusCode.Forbidden, (await (await SignedInAsync(role)).GetAsync(Base + route)).StatusCode);
        }
        var client = await SignedInAsync();
        foreach (var route in routes.Where(r => r is not "/audit/ea-none"))
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Base + route)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Base + "/configs/99")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Base + "/audit/ea-none")).StatusCode);
        // The panel cannot edit the audit: there is no route that writes or deletes an event.
        Assert.True((await client.DeleteAsync(Base + "/audit/ea-none")).StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        Assert.True((await client.PutAsJsonAsync(Base + "/audit/ea-none", new { })).StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        Assert.True((await client.PostAsJsonAsync(Base + "/audit", new { })).StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task PublicationAndActivationAreSeparateStates_AndTheProposalFollowsTheAudit()
    {
        var client = await SignedInAsync();
        var overview = await JsonAsync(await client.GetAsync(Base + "/overview"));
        Assert.Equal(1, overview.GetProperty("activeConfigId").GetInt32());
        Assert.Equal(152, overview.GetProperty("activeCovered").GetInt32());
        Assert.Equal(1, overview.GetProperty("configCount").GetInt32());
        Assert.Equal(0, overview.GetProperty("sealedNotActivated").GetInt32());
        // The active catalog holds the new exercise that configuration 1 does not know: the very reason for the addition, visible before anything is published.
        Assert.Contains("seated-dumbbell-overhead-tricep-extension", overview.GetProperty("activeNotCovered").ToString());

        var before = (await JsonAsync(await client.GetAsync(Base + "/proposals")))[0];
        Assert.Equal("draft", before.GetProperty("state").GetString());
        await client.PostAsJsonAsync(AdditionValidate, new { additionId = "d35-two-exercises" });
        Assert.Equal("validated", (await JsonAsync(await client.GetAsync(Base + "/proposals")))[0].GetProperty("state").GetString());

        var configId = await PublishAdditionAsync(client);
        var sealedOnly = await JsonAsync(await client.GetAsync(Base + "/overview"));
        Assert.Equal(1, sealedOnly.GetProperty("activeConfigId").GetInt32());   // publishing did not activate
        Assert.Equal(1, sealedOnly.GetProperty("sealedNotActivated").GetInt32());
        var configs = await JsonAsync(await client.GetAsync(Base + "/configs"));
        Assert.Equal("active", configs[0].GetProperty("state").GetString());
        Assert.Equal("sealed", configs[1].GetProperty("state").GetString());
        var proposal = (await JsonAsync(await client.GetAsync(Base + "/proposals")))[0];
        Assert.Equal("sealed", proposal.GetProperty("state").GetString());
        Assert.Equal(configId, proposal.GetProperty("configId").GetInt32());
        Assert.Equal(2, proposal.GetProperty("entries").GetArrayLength());

        var manifest = (await JsonAsync(await client.GetAsync(Base + $"/configs/{configId}"))).GetProperty("summary").GetProperty("configHash").GetString()!;
        var activated = await JsonAsync(await client.PostAsJsonAsync(Activate, new { configId, manifestHash = manifest, expectedActiveConfigId = 1, activationId = "gov-act-1", reason = "governance test", reference = "test", execute = true, proof = FreshProof() }));
        Assert.True(activated.GetProperty("executed").GetBoolean(), activated.ToString());
        configs = await JsonAsync(await client.GetAsync(Base + "/configs"));
        Assert.Equal("historical", configs[0].GetProperty("state").GetString());
        Assert.Equal("active", configs[1].GetProperty("state").GetString());
        overview = await JsonAsync(await client.GetAsync(Base + "/overview"));
        Assert.Equal(configId, overview.GetProperty("activeConfigId").GetInt32());
        Assert.Equal(153, overview.GetProperty("activeCovered").GetInt32());
        Assert.Equal(0, overview.GetProperty("activeNotCovered").GetArrayLength());
        Assert.Equal("superadmin", overview.GetProperty("activatedByRole").GetString());
        Assert.False(string.IsNullOrEmpty(overview.GetProperty("activatedByEmail").GetString()));
    }

    [Fact]
    public async Task TheComparisonShowsExactlyWhatTheAdditionAddsAndThatNothingElseMoved()
    {
        var client = await SignedInAsync();
        var configId = await PublishAdditionAsync(client);
        var c = await JsonAsync(await client.GetAsync(Base + $"/compare?from=1&to={configId}"));
        var contributions = c.GetProperty("contributionSet");
        Assert.Equal(2, contributions.GetProperty("added").GetArrayLength());
        Assert.Equal(0, contributions.GetProperty("removed").GetArrayLength());
        Assert.Equal(0, contributions.GetProperty("changed").GetArrayLength());
        Assert.Equal(153, contributions.GetProperty("unchangedCount").GetInt32());
        Assert.False(contributions.GetProperty("identical").GetBoolean());
        Assert.Equal(ReferenceSetHash, contributions.GetProperty("fromHash").GetString());
        Assert.Equal(2, c.GetProperty("priorityModel").GetProperty("added").GetArrayLength());
        Assert.Equal(0, c.GetProperty("priorityModel").GetProperty("changed").GetArrayLength());
        Assert.Equal(0, c.GetProperty("liftSpecificity").GetProperty("changed").GetArrayLength());
        Assert.False(c.GetProperty("objectiveSectionChanged").GetBoolean());
        Assert.False(c.GetProperty("selectionRuleChanged").GetBoolean());
        Assert.True(c.GetProperty("invariants").GetArrayLength() >= 5);
        Assert.Contains("synthetic", c.GetProperty("limitations").ToString());
        // A configuration against itself is identical, and an unknown one is a 404, not an empty comparison.
        var same = await JsonAsync(await client.GetAsync(Base + "/compare?from=1&to=1"));
        Assert.True(same.GetProperty("contributionSet").GetProperty("identical").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Base + "/compare?from=1&to=42")).StatusCode);
    }

    [Fact]
    public async Task TheDetailRecomputesTheHashesAndSaysWhatIsNotStored()
    {
        var client = await SignedInAsync();
        var configId = await PublishAdditionAsync(client);
        var d = await JsonAsync(await client.GetAsync(Base + $"/configs/{configId}"));
        Assert.All(d.GetProperty("integrity").EnumerateArray(), check => Assert.True(check.GetProperty("ok").GetBoolean(), check.ToString()));
        Assert.Equal(4, d.GetProperty("integrity").GetArrayLength());
        Assert.True(d.GetProperty("resolvesInEngine").GetBoolean());
        Assert.Equal("catalog_addition", d.GetProperty("summary").GetProperty("changeKind").GetString());
        Assert.Equal(1, d.GetProperty("summary").GetProperty("parentConfigId").GetInt32());
        Assert.Equal("built on the configuration in force", d.GetProperty("relationToActive").GetString());
        Assert.Contains("declarationHash", d.GetProperty("contributionSet").GetProperty("provenance").GetString());
        Assert.Contains("not stored", d.GetProperty("limitations").ToString());
        Assert.Equal(0, d.GetProperty("activations").GetArrayLength());
    }

    [Fact]
    public async Task TheCapabilitiesSayWhyAnOperationIsNotAvailable()
    {
        var client = await SignedInAsync(twoFactor: false);
        var capabilities = (await JsonAsync(await client.GetAsync(Base + "/overview"))).GetProperty("capabilities");
        Assert.True(capabilities.GetProperty("operationsEnabled").GetBoolean());
        Assert.False(capabilities.GetProperty("twoFactorEnabled").GetBoolean());
        Assert.Contains("two-factor", capabilities.GetProperty("blockers").ToString());
        using var off = new CatalogAdditionEndpointTests(false);
        var offCapabilities = (await JsonAsync(await (await off.SignedInAsync()).GetAsync(Base + "/overview"))).GetProperty("capabilities");
        Assert.False(offCapabilities.GetProperty("operationsEnabled").GetBoolean());
        Assert.Contains("switched off", offCapabilities.GetProperty("blockers").ToString());
        var proposal = (await JsonAsync(await (await off.SignedInAsync()).GetAsync(Base + "/proposals")))[0];
        Assert.Contains("switched off", proposal.GetProperty("blockers").ToString());
    }

    [Fact]
    public async Task EveryOutcomeLeavesAnAuditEvent_WithoutAnyProofInIt_AndTheFiltersFindThem()
    {
        var secretPassword = "wrong-password-1";
        var client = await SignedInAsync(email: "audit-superadmin@example.com");
        // refused: a wrong password; validated; rehearsed; executed publish; executed activation; refused stale activation; executed rollback.
        await client.PostAsJsonAsync(AdditionPublish, new { additionId = "d35-two-exercises", execute = true, proof = Proof(password: secretPassword) });
        var (set, model, manifest) = await ReviewedAsync(client);
        var published = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new
        { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = set, expectedParentModelHash = model, expectedManifestHash = manifest, proof = FreshProof() }));
        var configId = published.GetProperty("manifest").GetProperty("configId").GetInt32();
        await client.PostAsJsonAsync(Activate, new { configId, manifestHash = manifest, expectedActiveConfigId = 7, activationId = "aud-stale", reason = "stale", reference = "ref-1", execute = true, proof = FreshProof() });
        await client.PostAsJsonAsync(Activate, new { configId, manifestHash = manifest, expectedActiveConfigId = 1, activationId = "aud-act", reason = "ok", reference = "ref-2", execute = true, proof = FreshProof() });
        var legacyManifest = (await JsonAsync(await client.GetAsync(Base + "/configs/1"))).GetProperty("summary").GetProperty("configHash").GetString();
        await client.PostAsJsonAsync(Rollback, new { toPrevious = true, manifestHash = legacyManifest, expectedActiveConfigId = configId, activationId = "aud-rb", reason = "back", reference = "ref-3", execute = true, proof = FreshProof() });

        var page = await JsonAsync(await client.GetAsync(Base + "/audit?pageSize=100"));
        var items = page.GetProperty("items").EnumerateArray().ToList();
        string Outcome(string operation, string outcome) => items.Count(i => i.GetProperty("operation").GetString() == operation && i.GetProperty("outcome").GetString() == outcome).ToString();
        Assert.Equal("1", Outcome("publish_catalog_addition", "executed"));
        Assert.Equal("1", Outcome("publish_catalog_addition", "rehearsed"));
        Assert.Equal("1", Outcome("publish_catalog_addition", "refused"));   // the wrong password
        Assert.Equal("1", Outcome("validate_catalog_addition", "validated"));
        Assert.Equal("1", Outcome("activate", "executed"));
        Assert.Equal("1", Outcome("activate", "refused"));                   // the stale request
        Assert.Equal("1", Outcome("rollback", "executed"));
        Assert.Equal(page.GetProperty("total").GetInt32(), items.Count);

        var refused = items.Single(i => i.GetProperty("operation").GetString() == "publish_catalog_addition" && i.GetProperty("outcome").GetString() == "refused");
        Assert.Equal("reauthentication_failed", refused.GetProperty("rejectionReason").GetString());
        Assert.Equal("none", refused.GetProperty("proofKind").GetString());
        var stale = items.Single(i => i.GetProperty("operation").GetString() == "activate" && i.GetProperty("outcome").GetString() == "refused");
        Assert.Contains("V-X12", stale.GetProperty("rejectionReason").GetString());
        Assert.Equal("ref-1", stale.GetProperty("reference").GetString());
        var executed = items.Single(i => i.GetProperty("operation").GetString() == "activate" && i.GetProperty("outcome").GetString() == "executed");
        Assert.Equal("password+totp", executed.GetProperty("proofKind").GetString());
        Assert.Equal("superadmin", executed.GetProperty("actorRole").GetString());
        Assert.Equal("audit-superadmin@example.com", executed.GetProperty("actorEmail").GetString());
        Assert.Equal(configId, executed.GetProperty("configId").GetInt32());
        Assert.Equal(manifest, executed.GetProperty("hashes").GetProperty("manifest").GetString());
        Assert.Equal(manifest, executed.GetProperty("hashes").GetProperty("reviewed:manifest").GetString());
        Assert.False(string.IsNullOrEmpty(executed.GetProperty("correlationId").GetString()));

        // Nothing that proves identity is ever stored: neither the password typed, nor any one-use or recovery code.
        var everything = page.ToString();
        Assert.DoesNotContain(secretPassword, everything);
        Assert.DoesNotContain(Password, everything);
        Assert.DoesNotContain("AAAA-BBB", everything);

        // Filters: by outcome, operation, configuration, actor, component and period.
        Assert.Equal(2, (await JsonAsync(await client.GetAsync(Base + "/audit?outcome=refused"))).GetProperty("total").GetInt32());
        Assert.Equal(2, (await JsonAsync(await client.GetAsync(Base + "/audit?operation=activate"))).GetProperty("total").GetInt32());
        Assert.Equal(0, (await JsonAsync(await client.GetAsync(Base + "/audit?operation=rollback&outcome=refused"))).GetProperty("total").GetInt32());
        Assert.True((await JsonAsync(await client.GetAsync(Base + $"/audit?configId={configId}"))).GetProperty("total").GetInt32() >= 4);
        var actor = executed.GetProperty("actorId").GetString();
        Assert.True((await JsonAsync(await client.GetAsync(Base + $"/audit?actor={actor}&pageSize=100"))).GetProperty("total").GetInt32() >= 6);
        Assert.Equal(0, (await JsonAsync(await client.GetAsync(Base + $"/audit?actor={Guid.NewGuid()}"))).GetProperty("total").GetInt32());
        Assert.True((await JsonAsync(await client.GetAsync(Base + "/audit?component=catalog"))).GetProperty("total").GetInt32() >= 3);
        Assert.Equal(0, (await JsonAsync(await client.GetAsync(Base + "/audit?from=2030-01-01T00:00:00Z"))).GetProperty("total").GetInt32());
        Assert.Equal(2, (await JsonAsync(await client.GetAsync(Base + "/audit?pageSize=2"))).GetProperty("items").GetArrayLength());
        var detail = await JsonAsync(await client.GetAsync(Base + "/audit/" + executed.GetProperty("eventId").GetString()));
        Assert.Equal(executed.GetProperty("correlationId").GetString(), detail.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task AnAuditEventCannotBeChangedOrRemovedByTheApplication()
    {
        var client = await SignedInAsync();
        await client.PostAsJsonAsync(AdditionValidate, new { additionId = "d35-two-exercises" });
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var audit = await db.EngineAuditEvents.SingleAsync();
        audit.Outcome = "executed";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        db.EngineAuditEvents.Remove(await db.EngineAuditEvents.SingleAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private sealed class CapturedLogs : Microsoft.Extensions.Logging.ILoggerProvider
    {
        public readonly System.Collections.Concurrent.ConcurrentQueue<string> Lines = new();
        public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName) => new Capture(Lines);
        public void Dispose() { }
        private sealed class Capture(System.Collections.Concurrent.ConcurrentQueue<string> lines) : Microsoft.Extensions.Logging.ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
            public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                lines.Enqueue(formatter(state, exception) + " " + exception);
        }
    }

    private async Task<string> EverythingTheEngineTablesHoldAsync(bool includeTheLink = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var parts = new List<string>();
        parts.AddRange((await db.EngineAuditEvents.AsNoTracking().ToListAsync()).Select(e => string.Join('|', e.ActorUserId, e.AuditActorId, e.ActorRole, e.Reference, e.RejectionReason, e.HashesJson, e.CorrelationId)));
        parts.AddRange((await db.EngineActivations.AsNoTracking().ToListAsync()).Select(a => a.Reason + "|" + a.ActorRole));
        parts.AddRange((await db.EngineConfigs.AsNoTracking().ToListAsync()).Select(c => c.Note + "|" + c.AuthorRole));
        if (includeTheLink) parts.AddRange((await db.EngineAuditActors.AsNoTracking().ToListAsync()).Select(a => $"{a.UserId}|{a.AuditActorId}"));
        return string.Join('\n', parts);
    }

    [Fact]
    public async Task TheAuditPseudonymIsIndependentOfTheAccount_AndDeletingTheAccountLeavesNoWayBackToThePerson()
    {
        var logs = new CapturedLogs();
        using var factory = _factory.WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
        var email = "former-superadmin@example.com";
        var client = await SignedInAsync(email: email);
        var other = await SignedInAsync(email: "remaining-superadmin@example.com");   // a second superadmin: the last one cannot be deleted
        var (set, model, manifest) = await ReviewedAsync(client);
        var published = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new
        { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = set, expectedParentModelHash = model, expectedManifestHash = manifest, proof = FreshProof() }));
        var configId = published.GetProperty("manifest").GetProperty("configId").GetInt32();
        var activated = await client.PostAsJsonAsync(Activate, new
        { configId, manifestHash = manifest, expectedActiveConfigId = 1, activationId = "priv-act", reason = "asked by maria.lopez@example.org", reference = "ticket from maria.lopez@example.org", execute = true, proof = FreshProof() });
        Assert.True((await JsonAsync(activated)).GetProperty("executed").GetBoolean());
        await client.PostAsJsonAsync(Activate, new { configId, manifestHash = manifest, expectedActiveConfigId = 9, activationId = "priv-stale", reason = "stale", reference = "from maria.lopez@example.org", execute = true, proof = FreshProof() });

        Guid userId;
        using (var scope = _factory.Services.CreateScope())
            userId = await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        var read = await SignedInAsync();
        var before = await JsonAsync(await read.GetAsync(Base + "/audit?pageSize=100"));
        var mine = before.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("actorEmail").GetString() == email).ToList();
        Assert.True(mine.Count >= 4);   // validate, publish, activate and the refused one
        var pseudonym = mine[0].GetProperty("actorId").GetString()!;
        Assert.All(mine, i => Assert.Equal(pseudonym, i.GetProperty("actorId").GetString()));   // stable for the same account
        Assert.StartsWith("aa-", pseudonym);
        Assert.DoesNotContain(userId.ToString("N"), pseudonym.Replace("-", ""), StringComparison.OrdinalIgnoreCase);
        // Before any deletion: not a single event, note or activation line carries the account id, in any spelling.
        var held = await EverythingTheEngineTablesHoldAsync(includeTheLink: false);
        Assert.DoesNotContain(userId.ToString(), held, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(userId.ToString("N"), held, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(pseudonym, held);   // the pseudonym is what the sealed note and the activation line carry

        using (var scope = _factory.Services.CreateScope())   // a recovery code nobody has spent yet: the deletion asks for the second factor too
        {
            var codes = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            codes.AuthRecoveryCodes.Add(new AuthRecoveryCode { Id = Guid.NewGuid(), UserId = userId, CodeHash = AuthTokenService.HashToken(TotpService.NormalizeRecoveryCode("ZZZZ-DEL1")), CreatedAt = Now });
            await codes.SaveChangesAsync();
        }
        var deleted = await client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/v1/account") { Content = JsonContent.Create(new { password = Password, code = "ZZZZ-DEL1" }) });
        Assert.True(deleted.StatusCode == HttpStatusCode.OK, await deleted.Content.ReadAsStringAsync());

        // The history is intact and readable; the role survives; the pseudonym names nobody.
        var after = await JsonAsync(await read.GetAsync(Base + "/audit?pageSize=100"));
        Assert.Equal(before.GetProperty("total").GetInt32(), after.GetProperty("total").GetInt32());
        var kept = after.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("actorId").GetString() == pseudonym).ToList();
        Assert.Equal(mine.Count, kept.Count);
        Assert.All(kept, i =>
        {
            Assert.Equal(JsonValueKind.Null, i.GetProperty("actorEmail").ValueKind);
            Assert.Equal("superadmin", i.GetProperty("actorRole").GetString());
        });
        Assert.Equal(kept.Count, (await JsonAsync(await read.GetAsync(Base + $"/audit?actor={pseudonym}&pageSize=100"))).GetProperty("total").GetInt32());   // still filterable by it
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            Assert.False(await db.Users.AnyAsync(u => u.Id == userId));
            Assert.False(await db.EngineAuditActors.AnyAsync(a => a.AuditActorId == pseudonym || a.UserId == userId));   // the only link is gone
        }
        held = await EverythingTheEngineTablesHoldAsync();
        Assert.DoesNotContain(userId.ToString(), held, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@", held);                                  // no email: not the account's, not the one an operator typed
        Assert.Contains(EngineFreeText.EmailPlaceholder, held);
        Assert.Contains("asked by", held);                                 // the operator's sentence is kept, only the address goes
        // Nothing the application logged during all of this names the account, its email, or ties the pseudonym to it.
        var logged = string.Join('\n', logs.Lines);
        Assert.DoesNotContain(userId.ToString(), logged, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(email, logged, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("maria.lopez", logged, StringComparison.OrdinalIgnoreCase);

        // Other actors are unaffected: the remaining superadmin has their own pseudonym, still resolves, and the operations keep working.
        await other.PostAsJsonAsync(AdditionValidate, new { additionId = "d35-two-exercises" });
        var latest = (await JsonAsync(await read.GetAsync(Base + "/audit?pageSize=100"))).GetProperty("items").EnumerateArray()
            .First(i => i.GetProperty("actorEmail").GetString() == "remaining-superadmin@example.com");
        Assert.NotEqual(pseudonym, latest.GetProperty("actorId").GetString());
    }

    [Fact]
    public async Task APseudonymIsCreatedOnceUnderConcurrency_AndNeverForAnAccountThatIsGone()
    {
        await SignedInAsync();
        Guid userId;
        using (var scope = _factory.Services.CreateScope())
            userId = await scope.ServiceProvider.GetRequiredService<TrazoDbContext>().Users.Select(u => u.Id).FirstAsync();
        async Task<string?> ResolveAsync()
        {
            using var scope = _factory.Services.CreateScope();
            return await EngineAuditActors.ResolveAsync(scope.ServiceProvider.GetRequiredService<TrazoDbContext>(), userId, CancellationToken.None);
        }
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => ResolveAsync()));
        Assert.Single(results.Distinct());
        Assert.NotNull(results[0]);
        Assert.Equal(1, await CountAsync("engine_audit_actors"));

        using (var scope = _factory.Services.CreateScope())   // the account disappears (any route: here, straight in the database)
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            await db.Database.ExecuteSqlRawAsync("DELETE FROM users WHERE \"Id\" = {0}", userId.ToString().ToUpperInvariant());
        }
        Assert.Equal(0, await CountAsync("engine_audit_actors"));   // the foreign key removed the link with it
        using (var scope = _factory.Services.CreateScope())
            Assert.Null(await EngineAuditActors.ResolveAsync(scope.ServiceProvider.GetRequiredService<TrazoDbContext>(), userId, CancellationToken.None));
        Assert.Equal(0, await CountAsync("engine_audit_actors"));   // and a late request cannot create one for the account that is gone
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("no address here", "no address here")]
    [InlineData("see a.b+c@sub.example.co.uk and x@y.io", "see [email removed] and [email removed]")]
    [InlineData("manifest 559d103d23cf0b13a6eb5240ba94fcbb7a036cac4915bf5e76b787d4ea8702e0 stays", "manifest 559d103d23cf0b13a6eb5240ba94fcbb7a036cac4915bf5e76b787d4ea8702e0 stays")]
    public void OnlyEmailAddressesAreRemovedFromFreeText(string text, string expected) => Assert.Equal(expected, EngineFreeText.Redact(text));

    [Fact]
    public async Task AnExecutedOperationLeavesAFingerprintOfTheActiveCatalog_AndAValidationDoesNot()
    {
        var client = await SignedInAsync();
        await client.PostAsJsonAsync(AdditionValidate, new { additionId = "d35-two-exercises" });
        var (set, model, manifest) = await ReviewedAsync(client);
        await client.PostAsJsonAsync(AdditionPublish, new
        { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = set, expectedParentModelHash = model, expectedManifestHash = manifest, proof = FreshProof() });
        var items = (await JsonAsync(await client.GetAsync(Base + "/audit?pageSize=100"))).GetProperty("items").EnumerateArray().ToList();
        var executed = items.Single(i => i.GetProperty("outcome").GetString() == "executed").GetProperty("hashes");
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var active = await db.ExerciseCatalog.Where(e => e.IsActive).Select(e => e.Id).ToListAsync();
        active.Sort(StringComparer.Ordinal);
        Assert.Equal(active.Count.ToString(), executed.GetProperty("catalog:activeCount").GetString());
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', active)))).ToLowerInvariant(), executed.GetProperty("catalog:activeIdsHash").GetString());
        Assert.All(items.Where(i => i.GetProperty("outcome").GetString() != "executed"), i => Assert.False(i.GetProperty("hashes").TryGetProperty("catalog:activeIdsHash", out _)));
    }

    private async Task<Trazo.Application.EngineConfig.FunctionalCheckReport> SmokeAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<EngineFunctionalSmokeService>().RunAsync();
    }

    private static string[] Failed(Trazo.Application.EngineConfig.FunctionalCheckReport report) => report.Results.Where(r => !r.Passed).Select(r => r.Name).Order().ToArray();

    /// <summary>
    /// The deployment smoke and the two D-35 exercises, reproduced end to end with the state production had on 20 December: configuration 1 was captured when the catalog did not
    /// have them, and the next release seeds them (one active, one inactive). The smoke is not wrong and is not relaxed: it asks that every ACTIVE exercise is read by the
    /// configuration IN FORCE, and what makes that true is activating the catalog addition (publishing alone is not enough), or the exercise being inactive.
    /// </summary>
    [Fact]
    public async Task TheDeploymentSmokeRefusesAnActiveExerciseTheConfigurationInForceDoesNotCover_AndOnlyActivatingTheAdditionResolvesIt()
    {
        var client = await SignedInAsync();
        // S1: 153 active exercises, 152 covered by configuration 1 (the inactive pullover is not asked for): exactly two checks fail, with the exact counts.
        var refused = await SmokeAsync();
        Assert.False(refused.Passed);
        Assert.Equal(["contribution-provider-covers-catalog", "priority-provider-covers-catalog"], Failed(refused));
        Assert.All(refused.Results.Where(r => !r.Passed), r => Assert.Equal("152/153 active exercises covered", r.Detail));

        // S2: publishing is not enough, because the configuration in force is still 1.
        var (set, model, manifest) = await ReviewedAsync(client);
        var published = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new
        { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = set, expectedParentModelHash = model, expectedManifestHash = manifest, proof = FreshProof() }));
        var configId = published.GetProperty("manifest").GetProperty("configId").GetInt32();
        Assert.Equal(2, Failed(await SmokeAsync()).Length);

        // S3: activating the addition makes the same catalog pass completely (153/153), the inactive exercise included in the configuration without being required.
        var activated = await JsonAsync(await client.PostAsJsonAsync(Activate, new
        { configId, manifestHash = manifest, expectedActiveConfigId = 1, activationId = "smoke-act", reason = "smoke scenario", reference = "smoke", execute = true, proof = FreshProof() }));
        Assert.True(activated.GetProperty("executed").GetBoolean());
        var accepted = await SmokeAsync();
        Assert.True(accepted.Passed, string.Join("; ", accepted.Results.Where(r => !r.Passed).Select(r => $"{r.Name}: {r.Detail}")));
        Assert.Contains(accepted.Results, r => r.Name == "contribution-provider-covers-catalog" && r.Detail == "153/153 active exercises covered");

        // S4: going back to configuration 1 brings the refusal back (the check follows the configuration in force, not what was published).
        var legacyManifest = (await JsonAsync(await client.GetAsync(Base + "/configs/1"))).GetProperty("summary").GetProperty("configHash").GetString();
        await client.PostAsJsonAsync(Rollback, new { toPrevious = true, manifestHash = legacyManifest, expectedActiveConfigId = configId, activationId = "smoke-rb", reason = "smoke scenario", reference = "smoke", execute = true, proof = FreshProof() });
        Assert.Equal(2, Failed(await SmokeAsync()).Length);

        // S5: an exercise that is inactive is not asked for: with the active one held back, configuration 1 passes (this is a data decision, shown here only to delimit the check).
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            var seated = await db.ExerciseCatalog.SingleAsync(e => e.Id == "seated-dumbbell-overhead-tricep-extension");
            seated.IsActive = false;
            await db.SaveChangesAsync();
        }
        Assert.True((await SmokeAsync()).Passed);
    }

    /// <summary>
    /// E. The way out the seeder guard leaves: while configuration 1 is in force the held exercise stays inactive across seeder runs; once the catalog addition is published and
    /// ACTIVATED by the governance procedure, the next seeder run switches the exercise on. The seeder itself never publishes or activates a configuration.
    /// </summary>
    [Fact]
    public async Task AHeldExerciseBecomesActiveOnlyAfterAConfigurationThatCoversItIsActivatedByTheProcedure()
    {
        var client = await SignedInAsync();
        const string seated = "seated-dumbbell-overhead-tricep-extension";
        async Task SeedAsync() { using var scope = _factory.Services.CreateScope(); await scope.ServiceProvider.GetRequiredService<Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder>().SeedAsync(); }
        async Task<(bool Active, int Activations)> StateAsync()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            return ((await db.ExerciseCatalog.AsNoTracking().SingleAsync(e => e.Id == seated)).IsActive, await db.EngineActivations.CountAsync());
        }
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            await db.Database.ExecuteSqlRawAsync("UPDATE exercise_catalog SET \"IsActive\" = 0 WHERE exercise_id = '" + seated + "'");
        }
        await SeedAsync();
        Assert.Equal((false, 1), await StateAsync());
        Assert.True((await SmokeAsync()).Passed);

        var (set, model, manifest) = await ReviewedAsync(client);
        var published = await JsonAsync(await client.PostAsJsonAsync(AdditionPublish, new
        { additionId = "d35-two-exercises", execute = true, expectedParentSetHash = set, expectedParentModelHash = model, expectedManifestHash = manifest, proof = FreshProof() }));
        Assert.True(published.GetProperty("executed").GetBoolean(), published.ToString());
        var configId = published.GetProperty("manifest").GetProperty("configId").GetInt32();
        await SeedAsync();
        Assert.Equal((false, 1), await StateAsync());                              // published, not in force: still held

        var activated = await JsonAsync(await client.PostAsJsonAsync(Activate, new
        { configId, manifestHash = manifest, expectedActiveConfigId = 1, activationId = "held-act", reason = "held exercise scenario", reference = "held", execute = true, proof = FreshProof() }));
        Assert.True(activated.GetProperty("executed").GetBoolean(), activated.ToString());
        Assert.Equal((false, 2), await StateAsync());                              // activating the configuration does not touch the catalog
        await SeedAsync();
        Assert.Equal((true, 2), await StateAsync());                              // the seeder only follows the seed now that it is covered; it activated no configuration
        Assert.True((await SmokeAsync()).Passed);
    }
}
