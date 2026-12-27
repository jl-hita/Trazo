using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.F9;

/// <summary>
/// Who may publish, activate or roll back. The command line cannot authenticate anyone, so nothing typed on it is believed: the writes are refused unless the target is PROVEN
/// to be a disposable rehearsal database, from properties of the database itself. These tests try to get around that on purpose: declaring a role, naming an actor, quoting an
/// authorization, calling the services directly, pointing at a database that looks almost right, and at one that cannot be read.
/// </summary>
public sealed class F9SecurityTests : F9Base
{
    private const string Marker = EngineOperationTarget.RehearsalMarker;
    private static readonly string Hex = new('a', 32);

    // ---------------------------------------------------------------------------------------------------------------------- the verdict, from facts

    private static TargetFacts Pg(string host = "localhost", string? database = null, string? comment = Marker, long? accounts = 0) =>
        new("Npgsql.EntityFrameworkCore.PostgreSQL", host, database ?? $"trazo_test_{Hex}", null, comment, accounts);

    [Fact]
    public void ADisposableLocalPostgresDatabaseWithTheMarkerAndNoAccountsIsAccepted()
    {
        foreach (var host in new[] { "localhost", "127.0.0.1", "::1", "LOCALHOST" })
            Assert.True(EngineOperationTarget.Judge(Pg(host: host)).Allowed);
        Assert.True(EngineOperationTarget.Judge(Pg(database: $"trazo_rehearsal_{Hex}")).Allowed);
    }

    [Fact]
    public void EveryMissingConditionRefusesOnPostgres()
    {
        var refused = new[]
        {
            Pg(host: "db.example.com"), Pg(host: "localhost,prod.example.com"), Pg(host: "10.0.0.5"), Pg(host: "localhost.evil.com"),
            Pg(database: "trazo"), Pg(database: "trazo_test_"), Pg(database: "trazo_test_xyz"), Pg(database: $"trazo_test_{Hex}x"), Pg(database: $"production_{Hex}"),
            Pg(database: $"trazo_prod_{Hex}"), Pg(database: $"TRAZO_TEST_{Hex}"),
            Pg(comment: null), Pg(comment: ""), Pg(comment: "production"), Pg(comment: Marker + " "), Pg(comment: Marker.ToUpperInvariant()),
            Pg(accounts: 1), Pg(accounts: 4821), Pg(accounts: null),
            Pg(host: null!)
        };
        foreach (var facts in refused)
        {
            var verdict = EngineOperationTarget.Judge(facts);
            Assert.False(verdict.Allowed, $"{facts.Host}/{facts.Database}/{facts.DatabaseComment}/{facts.UserAccounts} was accepted");
            Assert.False(string.IsNullOrWhiteSpace(verdict.Reason));
        }
    }

    [Fact]
    public void SqliteIsAcceptedOnlyInMemoryOrAsADisposableFileInTheTemporaryFolder()
    {
        var temp = Path.GetTempPath();
        TargetVerdict Judge(string? source, long? accounts = 0) => EngineOperationTarget.Judge(new("Microsoft.EntityFrameworkCore.Sqlite", null, null, source, null, accounts), temp);
        Assert.True(Judge(":memory:").Allowed);
        Assert.True(Judge(Path.Combine(temp, $"trazo-test-{Hex}.db")).Allowed);
        Assert.False(Judge(Path.Combine(temp, "trazo.db")).Allowed);
        Assert.False(Judge(Path.Combine(temp, $"trazo-test-{Hex}.db.bak")).Allowed);
        Assert.False(Judge(Path.Combine(temp, "sub", $"trazo-test-{Hex}.db")).Allowed);
        Assert.False(Judge(Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(temp))!, $"trazo-test-{Hex}.db")).Allowed);
        Assert.False(Judge($"trazo-test-{Hex}.db").Allowed);       // relative: not the temporary folder
        Assert.False(Judge("").Allowed);
        Assert.False(Judge(null).Allowed);
        Assert.False(Judge(Path.Combine(temp, $"trazo-test-{Hex}.db"), accounts: 3).Allowed);
        Assert.False(Judge(":memory:", accounts: null).Allowed);
    }

    [Fact]
    public void AnotherProviderIsNeverProvenToBeARehearsalDatabase()
    {
        Assert.False(EngineOperationTarget.Judge(new("Microsoft.EntityFrameworkCore.SqlServer", "localhost", $"trazo_test_{Hex}", null, Marker, 0)).Allowed);
        Assert.False(EngineOperationTarget.Judge(new("", null, null, null, null, 0)).Allowed);
    }

    // ---------------------------------------------------------------------------------------------------------------------- the command line believes nothing it is told

    [Theory]
    [InlineData("--role", "owner")]
    [InlineData("--role", "operator")]
    [InlineData("--role", "Owner")]
    [InlineData("--actor", "the-owner")]
    [InlineData("--authorization", "owner-2026-12-24#1")]
    [InlineData("--authorization-reference", "OWNER-AUTHORIZED")]
    [InlineData("--owner", "true")]
    [InlineData("--operator", "true")]
    [InlineData("--allow-production", "true")]
    [InlineData("--force", "true")]
    public void DeclaringARoleAnActorOrAnAuthorizationIsRefusedByNameForEveryOperation(string option, string value)
    {
        foreach (var command in new[] { "publish", "activate", "rollback", "status", "validate" })
        {
            var parsed = EngineConfigCommandLine.Parse(["--engine-config", command, option, value, "--config", "2", "--manifest-hash", "ab", "--expected-active", "1", "--reference", "n",
                "--activation-id", "i", "--reason", "r", "--execute"]);
            Assert.Contains(parsed.Errors, e => e.StartsWith("V-X06", StringComparison.Ordinal) && e.Contains(option, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void TheOptionsThatRemainDoNotCarryAnIdentity()
    {
        var parsed = EngineConfigCommandLine.Parse(["--engine-config", "activate", "--config", "2", "--manifest-hash", "ab", "--expected-active", "1", "--reference", "ticket-1",
            "--activation-id", "i", "--reason", "r", "--execute"]);
        Assert.Empty(parsed.Errors);
        Assert.Equal(("activate", true, "2", "ticket-1"), (parsed.Command, parsed.Execute, parsed.Option("--config"), parsed.Option("--reference")));
        Assert.NotEmpty(EngineConfigCommandLine.Parse(["--engine-config", "publish", "--no-such-option"]).Errors);
        Assert.NotEmpty(EngineConfigCommandLine.Parse(["--engine-config", "activate", "--config"]).Errors);

        // And the request the services take has no field a person could fill in to claim an identity or a permission.
        var forbidden = new Regex("role|actor|owner|operator|permission|authoriz|admin|claim|principal|token", RegexOptions.IgnoreCase);
        Assert.DoesNotContain(typeof(EngineActivationRequest).GetProperties(), p => forbidden.IsMatch(p.Name));
        foreach (var method in typeof(EngineConfigOperations).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            // F9.5: the one identity a method may take is the EngineOperationActor that the web application built after authenticating a superadmin; nothing typed.
            Assert.DoesNotContain(method.GetParameters().Where(p => p.ParameterType != typeof(EngineOperationActor)), p => forbidden.IsMatch(p.Name ?? ""));
        Assert.Null(typeof(EngineConfigOperations).Assembly.GetType("Trazo.Infrastructure.EngineConfig.EngineOperatorRole"));
    }

    // ---------------------------------------------------------------------------------------------------------------------- a database that is not provably a rehearsal one

    private string OtherFolder() => Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "trazo-notes-" + Guid.NewGuid().ToString("N"))).FullName;

    /// <summary>A copy of the prepared rehearsal database (legacy sealed, candidate published) at another path.</summary>
    private async Task<TrazoDbContext> CopyAtAsync(string path, Func<TrazoDbContext, Task>? prepare = null)
    {
        File.Copy(Fixture.ConnectionString.Split(';')[0]["Data Source=".Length..], path);
        var db = new TrazoDbContext(new DbContextOptionsBuilder<TrazoDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options);
        if (prepare is not null) await prepare(db);
        return db;
    }

    private EngineConfigOperations OperationsOver(TrazoDbContext db)
    {
        var store = new EngineConfigStore(db, new EngineConfigCache());
        return new(db, store, new EngineConfigService(store, Clock, NullLogger<EngineConfigService>.Instance), Clock, NullLogger<EngineConfigOperations>.Instance);
    }

    private async Task<string> PublishedHashAsync()
    {
        await LegacyReadyAsync();
        var published = await PublishAsync();
        Assert.True(published.Accepted);
        return published.ManifestHash!;
    }

    private static async Task<(int Configs, int Log)> CountsAsync(TrazoDbContext db) => (await db.EngineConfigs.CountAsync(), await db.EngineActivations.CountAsync());

    private async Task AssertEveryWriteIsRefusedAsync(TrazoDbContext db, string hash, string expectedReasonPart)
    {
        var operations = OperationsOver(db);
        var before = await CountsAsync(db);
        var request = Request(2, hash, 1, id: "attack-1");
        foreach (var report in new[]
        {
            await operations.PublishAsync(true, null), await operations.PublishAsync(false, null),
            await operations.ActivateAsync(request), await operations.ActivateAsync(request with { Execute = false }),
            await operations.RollbackAsync(Request(1, "x", 2, id: "attack-2"), false), await operations.RollbackAsync(Request(1, "x", 2, id: "attack-3"), true)
        })
        {
            Assert.False(report.Accepted);
            Assert.False(report.Executed);
            Assert.Contains(report.Findings, f => f.StartsWith("V-X06", StringComparison.Ordinal) && f.Contains(expectedReasonPart, StringComparison.Ordinal));
        }
        Assert.Equal(before, await CountsAsync(db));
    }

    [Fact]
    public async Task ADatabaseThatIsNotInTheTemporaryFolderOrNotNamedAsADisposableOneRefusesEveryWrite()
    {
        var hash = await PublishedHashAsync();
        foreach (var path in new[]
        {
            Path.Combine(OtherFolder(), $"trazo-test-{Hex}.db"),            // right name, wrong folder
            Path.Combine(Path.GetTempPath(), $"trazo-prod-{Guid.NewGuid():N}.db")   // right folder, wrong name
        })
        {
            await using var db = await CopyAtAsync(path);
            await AssertEveryWriteIsRefusedAsync(db, hash, "not a disposable file");
        }
    }

    [Fact]
    public async Task ADisposableLookingDatabaseThatHoldsUserAccountsRefusesEveryWrite()
    {
        var hash = await PublishedHashAsync();
        var path = Path.Combine(Path.GetTempPath(), $"trazo-test-{Guid.NewGuid():N}.db");
        await using var db = await CopyAtAsync(path, async d => await d.Database.ExecuteSqlRawAsync(
            "INSERT INTO users (\"Id\",\"Email\",\"NormalizedEmail\",\"DisplayName\",\"Role\",\"TwoFactorEnabled\",\"FailedLoginAttempts\",\"CreatedAt\",\"UpdatedAt\") VALUES " +
            "('1','a@b.c','A@B.C','A','superadmin',0,0,'2026-01-01','2026-01-01')"));
        await AssertEveryWriteIsRefusedAsync(db, hash, "user account");
    }

    [Fact]
    public async Task ADatabaseWhoseAccountsCannotBeCountedIsRefusedBecauseTheTargetCannotBeVerified()
    {
        var hash = await PublishedHashAsync();
        var path = Path.Combine(Path.GetTempPath(), $"trazo-test-{Guid.NewGuid():N}.db");
        await using var db = await CopyAtAsync(path, async d => await d.Database.ExecuteSqlRawAsync("DROP TABLE users"));
        await AssertEveryWriteIsRefusedAsync(db, hash, "could not be read");
    }

    [Fact]
    public async Task AConnectionThatCannotBeOpenedIsRefusedWithoutAnException()
    {
        await PublishedHashAsync();
        var path = Path.Combine(OtherFolder(), "missing", $"trazo-test-{Guid.NewGuid():N}.db");
        await using var db = new TrazoDbContext(new DbContextOptionsBuilder<TrazoDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options);
        var verdict = await EngineOperationTarget.InspectAsync(db);
        Assert.False(verdict.Allowed);
        var report = await OperationsOver(db).PublishAsync(true, null);
        Assert.False(report.Accepted);
        Assert.Contains(report.Findings, f => f.StartsWith("V-X06", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReadingStaysAvailableOnATargetThatRefusesWrites()
    {
        await PublishedHashAsync();
        await using var db = await CopyAtAsync(Path.Combine(OtherFolder(), "copy.db"));
        var operations = OperationsOver(db);
        var status = await operations.StatusAsync();
        var validation = await operations.ValidateAsync();
        Assert.True(status.Accepted, string.Join("; ", status.Findings));
        Assert.Equal("False", status.Details["writesAllowed"]);
        Assert.Equal("1", status.Details["configInForce"]);
        Assert.NotNull(validation.ManifestHash);     // the plan is shown; nothing is written
    }

    // ---------------------------------------------------------------------------------------------------------------------- nothing typed changes the outcome; nothing goes around the check

    [Fact]
    public async Task AnyAuthorizationTextIsOnlyANoteAndNeverWidensWhatIsAllowed()
    {
        var hash = await PublishedHashAsync();
        await using var db = await CopyAtAsync(Path.Combine(OtherFolder(), "x.db"));
        var before = await CountsAsync(db);
        foreach (var note in new[] { "OWNER-AUTHORIZED", "owner-2026-12-24#1", "I am the owner", "role=owner", "authorized by the owner on 2026-12-24" })
        {
            var report = await OperationsOver(db).ActivateAsync(Request(2, hash, 1, id: "n-" + note.Length, reference: note));
            Assert.False(report.Accepted);
            Assert.Contains(report.Findings, f => f.StartsWith("V-X06", StringComparison.Ordinal));
        }
        Assert.Equal(before, await CountsAsync(db));
        Assert.Equal(1, before.Log);
    }

    [Fact]
    public async Task OnARehearsalDatabaseTheLogNamesNoPersonAndKeepsTheReferenceAsANote()
    {
        var hash = await PublishedHashAsync();
        var report = await ActivateAsync(Request(2, hash, 1, reference: "OWNER-AUTHORIZED-2026-12-24"));
        Assert.True(report.Accepted, string.Join("; ", report.Findings));
        Assert.Equal("True", report.Details["targetAllowed"]);
        using var db = Fixture.NewContext();
        var line = await db.EngineActivations.AsNoTracking().OrderByDescending(a => a.Id).FirstAsync();
        Assert.Equal(EngineConfigOperations.RehearsalActor, line.ActorRole);
        Assert.Contains("reference (a note, not checked) OWNER-AUTHORIZED-2026-12-24", line.Reason, StringComparison.Ordinal);
        Assert.Equal(EngineConfigOperations.RehearsalActor, (await db.EngineConfigs.AsNoTracking().SingleAsync(c => c.ConfigId == 2)).AuthorRole);
    }

    [Fact]
    public void EveryMethodThatWritesChecksTheTargetBeforeItDoesAnythingElse()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Trazo.Infrastructure", "EngineConfig", "EngineConfigOperations.cs"));
        foreach (var signature in new[] { "public async Task<EngineOperationReport> PublishAsync(", "public async Task<EngineOperationReport> RollbackAsync(", "private async Task<EngineOperationReport> ApplyAsync(" })
        {
            var start = source.IndexOf(signature, StringComparison.Ordinal);
            Assert.True(start >= 0, signature);
            var body = source[start..];
            var firstBrace = body.IndexOf('{');
            var firstLines = body[firstBrace..Math.Min(body.Length, firstBrace + 220)];
            Assert.Contains("await TargetAsync(actor, ct)", firstLines, StringComparison.Ordinal);
            Assert.Contains("Blocked(", firstLines, StringComparison.Ordinal);
        }
        // The two writers that exist are the only ones; the check is a member of the same class, so there is no overload or helper that skips it.
        Assert.DoesNotContain("SaveChanges", source[..source.IndexOf("public async Task<EngineOperationReport> PublishAsync(", StringComparison.Ordinal)], StringComparison.Ordinal);
    }

    [Fact]
    public void NoProductionCodeKnowsARoleOrAnActorOfTheEngineOperations()
    {
        var root = Path.Combine(RepositoryRoot(), "src");
        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f).Contains("EngineOperatorRole", StringComparison.Ordinal))
            .Select(Path.GetFileName).ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public async Task ARehearsalDatabaseStillRunsTheWholeRouteAndEveryExistingValidationStillApplies()
    {
        var hash = await PublishedHashAsync();
        // A configuration that breaks a validation is still refused on a database where writes are allowed.
        var stale = await ActivateAsync(Request(2, hash, 9, id: "v-1"));
        Assert.Contains(stale.Findings, f => f.StartsWith("V-X12", StringComparison.Ordinal));
        var wrongHash = await ActivateAsync(Request(2, "00" + hash[2..], 1, id: "v-2"));
        Assert.Contains(wrongHash.Findings, f => f.StartsWith("V-X11", StringComparison.Ordinal));
        Assert.True((await ActivateAsync(Request(2, hash, 1, id: "v-3"))).Accepted);
        Assert.True((await RollbackAsync(Request(-1, (await LogManifestAsync(1)), 2, id: "v-4"), toPrevious: true)).Accepted);
        Assert.Equal(3, (await LogAsync()).Count);
    }

    private async Task<string> LogManifestAsync(int configId) => await WithToolsAsync(async (_, _, store, _) =>
    {
        var row = (await store.GetConfigAsync(configId))!;
        return new EngineConfigManifest(row.ConfigId, row.SchemaVersion, row.ContributionSet, row.PriorityModel, row.SelectionRule, row.EngineMin, row.ParentConfigId, row.ChangeKind).Hash();
    });

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Trazo.sln")) && !Directory.Exists(Path.Combine(directory.FullName, "src", "Trazo.Infrastructure")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
