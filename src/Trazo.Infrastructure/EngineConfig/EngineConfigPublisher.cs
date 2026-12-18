using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Engine;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;
using Trazo.Training;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>What publishing the legacy configuration found.</summary>
public sealed record EnginePublishReport(IReadOnlyList<string> Inserted, IReadOnlyList<string> Verified, IReadOnlyList<string> Drift)
{
    public bool HasDrift => Drift.Count > 0;
}

/// <summary>
/// Writes the legacy configuration (set 1, model 0, rule 0, manifest 1) from the seed, and nothing else. For each row: if it is not
/// there it is inserted; if it is there its hash is verified; it is NEVER updated. A difference is reported as drift and the stored row stays.
/// It does not activate anything except the very first line of an empty log, which says the legacy configuration is the one in force.
/// The exercise seeder and this class do not know each other: seeding the catalog cannot change a published configuration.
/// </summary>
public sealed class EngineConfigPublisher(TrazoDbContext db, TimeProvider clock, ILogger<EngineConfigPublisher> logger)
{
    public const string BootstrapActivationId = "legacy-1-initial";

    /// <summary>The content the seed gives for the legacy configuration; used to publish it and to guard the seed against drift.</summary>
    public static (ContributionSetContent Set, PriorityModelContent Model, SelectionRuleContent Rule) LegacyContent(IEnumerable<ExerciseSeedEntry> entries)
    {
        var list = entries.OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
        var set = new ContributionSetContent(list.ToDictionary(e => e.Id,
            e => (IReadOnlyDictionary<string, decimal>)(e.MuscleContributions ?? new Dictionary<string, decimal>()).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal),
            StringComparer.Ordinal));
        var model = new PriorityModelContent(list.ToDictionary(e => e.Id, e => e.SelectionPriority, StringComparer.Ordinal),
            list.Where(e => !string.IsNullOrEmpty(e.LiftSpecificity)).ToDictionary(e => e.Id, e => e.LiftSpecificity!, StringComparer.Ordinal));
        return (set, model, SelectionRuleContent.Legacy(TrainingProgramGenerator.EngineVersion));
    }

    public async Task<EnginePublishReport> PublishLegacyAsync(string? seedFolder = null, CancellationToken ct = default)
    {
        var seed = await ExerciseSeed.LoadAsync(seedFolder ?? ExerciseSeed.DefaultFolder, ct);
        var (set, model, rule) = LegacyContent(seed.Entries);
        var manifest = EngineConfigManifest.Legacy(TrainingProgramGenerator.EngineVersion);
        var inserted = new List<string>();
        var verified = new List<string>();
        var drift = new List<string>();
        var now = clock.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731904222)", ct);

        var storedSet = await db.EngineContributionSets.AsNoTracking().SingleOrDefaultAsync(s => s.Version == 1, ct);
        if (storedSet is null)
        {
            db.EngineContributionSets.Add(new EngineContributionSet
            {
                Version = 1, ContentJson = set.ToCanonicalJson(), ContentHash = set.Hash(), Basis = "inherited", PublishedAt = now,
                Note = "The coefficients of the exercise seed when versioning began (engine 0.42.0)."
            });
            inserted.Add("contribution set 1");
        }
        else Check("contribution set 1", storedSet.ContentHash, set.Hash(), verified, drift);

        var storedModel = await db.EnginePriorityModels.AsNoTracking().SingleOrDefaultAsync(s => s.Version == 0, ct);
        if (storedModel is null)
        {
            db.EnginePriorityModels.Add(new EnginePriorityModel
            {
                Version = 0, ContentJson = model.ToCanonicalJson(), ContentHash = model.Hash(), Basis = "inherited", PublishedAt = now,
                Note = "The selectionPriority of the exercise seed when versioning began (engine 0.42.0)."
            });
            inserted.Add("priority model 0");
        }
        else Check("priority model 0", storedModel.ContentHash, model.Hash(), verified, drift);

        var storedRule = await db.EngineSelectionRules.AsNoTracking().SingleOrDefaultAsync(s => s.Version == 0, ct);
        if (storedRule is null)
        {
            db.EngineSelectionRules.Add(new EngineSelectionRule
            {
                Version = 0, ContentJson = rule.ToCanonicalJson(), ContentHash = rule.Hash(), PublishedAt = now,
                Note = "The selection of engine 0.42.0, which is the code of the engine."
            });
            inserted.Add("selection rule 0");
        }
        else Check("selection rule 0", storedRule.ContentHash, rule.Hash(), verified, drift);

        var storedConfig = await db.EngineConfigs.AsNoTracking().SingleOrDefaultAsync(c => c.ConfigId == manifest.ConfigId, ct);
        if (storedConfig is null)
        {
            db.EngineConfigs.Add(new EngineConfigRow
            {
                ConfigId = manifest.ConfigId, SchemaVersion = manifest.SchemaVersion, ContributionSet = manifest.ContributionSet,
                PriorityModel = manifest.PriorityModel, SelectionRule = manifest.SelectionRule, EngineMin = manifest.EngineMin,
                ParentConfigId = manifest.ParentConfigId, ChangeKind = manifest.ChangeKind, ConfigHash = manifest.Hash(), CreatedAt = now,
                AuthorRole = "system", Note = "Parity with the engine before versioning."
            });
            inserted.Add("configuration 1");
        }
        else Check("configuration 1", storedConfig.ConfigHash, manifest.Hash(), verified, drift);

        // The only line the system ever writes: when the log is empty, the legacy configuration is the one in force, from now on.
        // A date before this line resolves to the legacy configuration too, but marked as approximate.
        if (!await db.EngineActivations.AnyAsync(ct))
        {
            db.EngineActivations.Add(new EngineActivation
            {
                ActivationId = BootstrapActivationId, ConfigId = manifest.ConfigId, Scope = EngineConfigResolver.Global, ActivatedAt = now,
                ActorRole = "system", Reason = "Parity: the configuration the engine already used before versioning.", Shadow = false
            });
            inserted.Add("activation " + BootstrapActivationId);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        if (drift.Count > 0)
            logger.LogError("The engine configuration stored differs from the seed ({Drift}). The stored rows are kept; they are never rewritten.", string.Join(", ", drift));
        else if (inserted.Count > 0)
            logger.LogInformation("Engine configuration published: {Inserted}.", string.Join(", ", inserted));
        return new(inserted, verified, drift);
    }

    private static void Check(string what, string stored, string expected, List<string> verified, List<string> drift) =>
        (stored == expected ? verified : drift).Add(what);
}
