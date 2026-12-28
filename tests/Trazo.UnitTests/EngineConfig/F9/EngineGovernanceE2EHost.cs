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
using Trazo.Infrastructure.Persistence;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.F9;

/// <summary>Runs only when <c>TRAZO_E2E_HOST_DIR</c> is set: a development tool, not a check (see <see cref="EngineGovernanceE2EHost"/>).</summary>
public sealed class E2EHostFactAttribute : FactAttribute
{
    public E2EHostFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(EngineGovernanceE2EHost.DirectoryVariable)))
            Skip = $"Development tool: set {EngineGovernanceE2EHost.DirectoryVariable} to start the isolated host the browser checks use (docs/engine-governance.md).";
    }
}

/// <summary>
/// An isolated, throw-away installation for checking the engine administration panel in a real browser: the real API on Kestrel, an SQLite database that lives in a
/// temporary folder, the catalog and configuration 1 captured the way production lived through it, accounts of every role, and the authenticated operations switched
/// ON. It never reads a production setting and has no connection string of its own that could point anywhere else.
///
/// Start it with <c>TRAZO_E2E_HOST_DIR=&lt;folder&gt;</c> (and optionally <c>TRAZO_E2E_HOST_PORT</c>, default 5001). It writes <c>host.json</c> (accounts, their password
/// and one-use recovery codes) to that folder and runs until the file <c>stop</c> appears there. Recovery codes stand in for the authenticator app and each works once.
/// </summary>
public sealed class EngineGovernanceE2EHost
{
    public const string DirectoryVariable = "TRAZO_E2E_HOST_DIR";
    private const string Password = "CorrectHorse1Battery";

    [E2EHostFact]
    public async Task RunUntilStopped()
    {
        var directory = Environment.GetEnvironmentVariable(DirectoryVariable)!;
        var port = int.TryParse(Environment.GetEnvironmentVariable("TRAZO_E2E_HOST_PORT"), out var p) ? p : 5001;
        Directory.CreateDirectory(directory);
        var stop = Path.Combine(directory, "stop");
        File.Delete(stop);
        var keys = Path.Combine(directory, "keys");
        using var fixture = new SetupFixture();
        using (var db = fixture.NewContext())
        {
            ExerciseTestSchema.Create(db);
            var seeder = new Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder(db, Microsoft.Extensions.Logging.Abstractions.NullLogger<Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder>.Instance);
            await seeder.SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
            db.ExerciseCatalog.RemoveRange(db.ExerciseCatalog.Where(e => e.Id == "dumbbell-pullover" || e.Id == "seated-dumbbell-overhead-tricep-extension"));
            await db.SaveChangesAsync();
        }
        PlanTestSchema.Create(fixture);
        using (var db = fixture.NewContext()) EngineConfigTestSupport.PublishLegacy(db);
        using (var db = fixture.NewContext())
            await new Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder(db, Microsoft.Extensions.Logging.Abstractions.NullLogger<Trazo.Infrastructure.Seeding.ExerciseCatalogSeeder>.Instance)
                .SeedAsync(folder: EngineConfigTestSupport.SeedFolder());
        var options = new DbContextOptionsBuilder<TrazoDbContext>().UseSqlite(fixture.ConnectionString).ReplaceService<IModelCustomizer, PlanSqliteCustomizer>().Options;
        using (var db = new TrazoDbContext(options))
        {
            var script = db.GetService<IRelationalDatabaseCreator>().GenerateCreateScript();
            foreach (var statement in script.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (statement.StartsWith("CREATE", StringComparison.Ordinal) && new[] { "auth_recovery_codes", "auth_challenges" }.Any(t => statement.StartsWith($"CREATE TABLE \"{t}\"", StringComparison.Ordinal) || statement.Contains($" ON \"{t}\" ", StringComparison.Ordinal)))
                    db.Database.ExecuteSqlRaw(statement);
        }

        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Trazo", "Host=unused");
            builder.UseSetting("Authentication:Jwt:Issuer", "TRAZO");
            builder.UseSetting("Authentication:Jwt:Audience", "TRAZO-Clients");
            builder.UseSetting("Authentication:Jwt:SigningKey", new string((char)107, 48));
            builder.UseSetting("DataProtection:KeysPath", keys);
            builder.UseSetting("RateLimits:SetupTest:PerMinute", "60");
            builder.UseSetting(Trazo.Api.Endpoints.AdminEngineConfigEndpoints.EnabledSetting, "true");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<TrazoDbContext>>();
                services.RemoveAll(typeof(IDbContextOptionsConfiguration<TrazoDbContext>));
                services.AddDbContext<TrazoDbContext>(o => o.UseSqlite(fixture.ConnectionString).ReplaceService<IModelCustomizer, PlanSqliteCustomizer>());
            });
        });
        factory.UseKestrel(port);
        factory.StartServer();

        var accounts = new List<object>();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            var now = DateTimeOffset.UtcNow;
            foreach (var (role, twoFactor) in new[] { ("superadmin", true), ("admin", false), ("user", false), ("superadmin", false) })
            {
                var email = $"e2e-{role}{(role == "superadmin" && !twoFactor ? "-no2fa" : "")}@example.test";
                var user = new TrazoUser { Id = Guid.NewGuid(), Email = email, NormalizedEmail = email.ToUpperInvariant(), DisplayName = $"E2E {role}", Role = role, EmailVerifiedAt = now, CreatedAt = now, UpdatedAt = now, TwoFactorEnabled = twoFactor };
                user.PasswordHash = new PasswordHasher<TrazoUser>().HashPassword(user, Password);
                var codes = new List<string>();
                if (twoFactor)
                {
                    user.ProtectedAuthenticatorKey = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector("TRAZO.Authenticator.v1").Protect(TotpService.GenerateSecret());
                    for (var i = 0; i < 40; i++)
                    {
                        var code = $"AAAA-BB{i:00}";
                        codes.Add(code);
                        db.AuthRecoveryCodes.Add(new AuthRecoveryCode { Id = Guid.NewGuid(), UserId = user.Id, CodeHash = AuthTokenService.HashToken(TotpService.NormalizeRecoveryCode(code)), CreatedAt = now });
                    }
                }
                db.Users.Add(user);
                accounts.Add(new { email, role, twoFactor, password = Password, userId = user.Id, recoveryCodes = codes });
            }
            await db.SaveChangesAsync();
        }
        await File.WriteAllTextAsync(Path.Combine(directory, "host.json"), JsonSerializer.Serialize(new { url = string.Join(" ", factory.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses), accounts }, new JsonSerializerOptions { WriteIndented = true }));
        var deadline = DateTime.UtcNow.AddHours(3);
        while (!File.Exists(stop) && DateTime.UtcNow < deadline) await Task.Delay(500);
        Directory.Delete(keys, true);
    }
}
