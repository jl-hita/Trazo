using Microsoft.EntityFrameworkCore;
using Trazo.Infrastructure.Persistence;

namespace Trazo.UnitTests.EngineConfig;

internal static class EngineConfigTestSupport
{
    /// <summary>SQLite stand-ins for the five PostgreSQL tables (the real ones are created by the migration).</summary>
    /// <summary>What the application does at startup once the catalog is there: the engine configuration is captured, sealed and activated.</summary>
    public static void PublishLegacy(TrazoDbContext db) =>
        new Trazo.Infrastructure.EngineConfig.EngineConfigPublisher(db, TimeProvider.System,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Trazo.Infrastructure.EngineConfig.EngineConfigPublisher>.Instance).PublishLegacyAsync().GetAwaiter().GetResult();

    public static void CreateTables(TrazoDbContext db) => db.Database.ExecuteSqlRaw("""
        CREATE TABLE engine_contribution_sets ("Version" INTEGER PRIMARY KEY, "ContentJson" TEXT NOT NULL, "ContentHash" TEXT NOT NULL, "ParentVersion" INTEGER NULL, "Basis" TEXT NOT NULL, "PublishedAt" TEXT NOT NULL, "Note" TEXT NOT NULL, "ProvenanceJson" TEXT NULL);
        CREATE TABLE engine_priority_models ("Version" INTEGER PRIMARY KEY, "ContentJson" TEXT NOT NULL, "ContentHash" TEXT NOT NULL, "ParentVersion" INTEGER NULL, "Basis" TEXT NOT NULL, "PublishedAt" TEXT NOT NULL, "Note" TEXT NOT NULL, "ProvenanceJson" TEXT NULL);
        CREATE TABLE engine_selection_rules ("Version" INTEGER PRIMARY KEY, "ContentJson" TEXT NOT NULL, "ContentHash" TEXT NOT NULL, "PublishedAt" TEXT NOT NULL, "Note" TEXT NOT NULL);
        CREATE TABLE engine_configs ("ConfigId" INTEGER PRIMARY KEY, "SchemaVersion" INTEGER NOT NULL, "ContributionSet" INTEGER NOT NULL, "PriorityModel" INTEGER NOT NULL, "SelectionRule" INTEGER NOT NULL, "EngineMin" TEXT NOT NULL, "ParentConfigId" INTEGER NULL, "ChangeKind" TEXT NOT NULL, "ConfigHash" TEXT NOT NULL, "CreatedAt" TEXT NOT NULL, "AuthorRole" TEXT NOT NULL, "Note" TEXT NOT NULL);
        CREATE TABLE engine_activations ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "ActivationId" TEXT NOT NULL, "ConfigId" INTEGER NOT NULL, "Scope" TEXT NOT NULL, "ActivatedAt" TEXT NOT NULL, "ActorRole" TEXT NOT NULL, "Reason" TEXT NOT NULL, "Shadow" INTEGER NOT NULL);
        CREATE UNIQUE INDEX "IX_engine_activations_ActivationId" ON engine_activations ("ActivationId");
        CREATE TABLE engine_audit_events ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "EventId" TEXT NOT NULL, "OccurredAt" TEXT NOT NULL, "Operation" TEXT NOT NULL, "Component" TEXT NOT NULL, "ActorUserId" TEXT NULL, "AuditActorId" TEXT NULL, "ActorRole" TEXT NOT NULL, "ProofKind" TEXT NOT NULL, "ConfigId" INTEGER NULL, "PreviousConfigId" INTEGER NULL, "HashesJson" TEXT NOT NULL, "Outcome" TEXT NOT NULL, "RejectionReason" TEXT NOT NULL, "Reference" TEXT NOT NULL, "CorrelationId" TEXT NOT NULL);
        CREATE UNIQUE INDEX "IX_engine_audit_events_EventId" ON engine_audit_events ("EventId");
        """);

    public static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Trazo.Infrastructure", "Seeds"))) dir = dir.Parent;
        return dir!.FullName;
    }

    public static string SeedFolder() => Path.Combine(RepositoryRoot(), "src", "Trazo.Infrastructure", "Seeds");
}
