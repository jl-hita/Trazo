using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Engine;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Seeding;
using Trazo.Training;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>What publishing the legacy configuration found.</summary>
/// <param name="Deferred">The catalog was still empty (a new installation): nothing was written and the capture has to be repeated after the seed.</param>
/// <param name="Rejections">Why a capture was not published (an incomplete or ambiguous catalog, or a hash that is not the one expected).</param>
public sealed record EnginePublishReport(
    IReadOnlyList<string> Inserted, IReadOnlyList<string> Verified, IReadOnlyList<string> Drift,
    bool Deferred = false, IReadOnlyList<string>? Rejections = null)
{
    public bool HasDrift => Drift.Count > 0;
    public bool Rejected => Rejections is { Count: > 0 };
}

/// <summary>What a capture would publish, without publishing anything.</summary>
public sealed record EngineCaptureReport(
    bool Accepted, int Rows, int ActiveRows, string SetHash, string ModelHash, string ProvenanceJson, IReadOnlyList<string> Rejections);

/// <summary>
/// Publishes the legacy configuration (set 1, model 0, rule 0, manifest 1) and activates it once. The values are those the engine
/// consumed: the exercise catalog table as it is when the configuration is first published, before the exercise seeder runs, so what is
/// sealed is the effective state and not a file that might not match it. The seed is read only to record how the two differ.
/// For each row: if it is not there it is inserted; if it is there it is verified against its own hash; it is NEVER updated.
/// </summary>
public sealed class EngineConfigPublisher(TrazoDbContext db, TimeProvider clock, ILogger<EngineConfigPublisher> logger, IConfiguration? configuration = null)
{
    public const string BootstrapActivationId = "legacy-1-initial";
    public const string ExpectedSetHashKey = "EngineConfig:ExpectedLegacySetHash";
    public const string ExpectedModelHashKey = "EngineConfig:ExpectedLegacyModelHash";
    /// <summary>When "true", the capture refuses to seal anything unless both expected hashes are set (what readiness also demands): sealing is irreversible.</summary>
    public const string RequireExpectedHashesKey = "EngineConfig:RequireExpectedHashes";

    /// <summary>The content the seed gives for the legacy configuration. Used to describe how the catalog differs from the seed, never to publish.</summary>
    public static (ContributionSetContent Set, PriorityModelContent Model, SelectionRuleContent Rule) LegacyContent(IEnumerable<ExerciseSeedEntry> entries)
    {
        var list = entries.OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
        var set = new ContributionSetContent(list.ToDictionary(e => e.Id,
            e => (IReadOnlyDictionary<string, decimal>)(e.MuscleContributions ?? new Dictionary<string, decimal>()).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal),
            StringComparer.Ordinal));
        var model = new PriorityModelContent(list.ToDictionary(e => e.Id, e => e.SelectionPriority, StringComparer.Ordinal),
            list.Where(e => !string.IsNullOrEmpty(e.LiftSpecificity)).ToDictionary(e => e.Id, e => e.LiftSpecificity!, StringComparer.Ordinal));
        return (set, model, SelectionRuleContent.Legacy(EngineConfigManifest.LegacyEngineVersion));
    }

    /// <summary>Reads the catalog and says what would be published. Writes nothing; it is what the production dry run prints.</summary>
    public async Task<EngineCaptureReport> CaptureAsync(string? seedFolder = null, CancellationToken ct = default)
    {
        var (capture, provenance, rejections) = await BuildAsync(seedFolder, ct);
        return new(rejections.Count == 0, capture.Rows, capture.ActiveRows, capture.Set.Hash(), capture.Model.Hash(), provenance.ToCanonicalJson(), rejections);
    }

    public async Task<EnginePublishReport> PublishLegacyAsync(string? seedFolder = null, CancellationToken ct = default)
    {
        var manifest = EngineConfigManifest.Legacy(EngineConfigManifest.LegacyEngineVersion);
        var rule = SelectionRuleContent.Legacy(EngineConfigManifest.LegacyEngineVersion);
        var inserted = new List<string>();
        var verified = new List<string>();
        var drift = new List<string>();
        var now = clock.GetUtcNow();

        // Before any read or write: an unreadable setting is an error of the configuration, not a reason to defer or to seal.
        if (ExpectedHashesPolicy.Parse(configuration?[RequireExpectedHashesKey]) == RequireHashesSetting.Invalid)
        {
            logger.LogError("The engine configuration was not sealed: {Rejection}", ExpectedHashesPolicy.InvalidMessage);
            return new(inserted, verified, drift, Rejections: [ExpectedHashesPolicy.InvalidMessage]);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731904222)", ct);

        var storedSet = await db.EngineContributionSets.AsNoTracking().SingleOrDefaultAsync(s => s.Version == 1, ct);
        var storedModel = await db.EnginePriorityModels.AsNoTracking().SingleOrDefaultAsync(s => s.Version == 0, ct);

        if (storedSet is null != storedModel is null)
            return new(inserted, verified, ["The contribution set and the priority model are not both published: they are sealed together or not at all."]);

        if (storedSet is null && storedModel is null)
        {
            var (capture, provenance, rejections) = await BuildAsync(seedFolder, ct);
            if (capture.Rows == 0) return new(inserted, verified, drift, Deferred: true);
            if (rejections.Count > 0)
            {
                logger.LogError("The engine configuration was not sealed: {Rejections}", string.Join(" | ", rejections.Take(10)));
                return new(inserted, verified, drift, Rejections: rejections);
            }
            var provenanceJson = provenance.ToCanonicalJson();
            db.EngineContributionSets.Add(new EngineContributionSet
            {
                Version = 1, ContentJson = capture.Set.ToCanonicalJson(), ContentHash = capture.Set.Hash(), Basis = "inherited", PublishedAt = now,
                Note = "The coefficients the engine used when versioning began (engine 0.42.0), read from the catalog.", ProvenanceJson = provenanceJson
            });
            db.EnginePriorityModels.Add(new EnginePriorityModel
            {
                Version = 0, ContentJson = capture.Model.ToCanonicalJson(), ContentHash = capture.Model.Hash(), Basis = "inherited", PublishedAt = now,
                Note = "The selectionPriority and lift specificity the engine used when versioning began (engine 0.42.0), read from the catalog.",
                ProvenanceJson = provenanceJson
            });
            inserted.Add("contribution set 1");
            inserted.Add("priority model 0");
        }
        else
        {
            Check("contribution set 1", EngineCanonical.Sha256Hex(storedSet!.ContentJson), storedSet.ContentHash, verified, drift);
            Check("priority model 0", EngineCanonical.Sha256Hex(storedModel!.ContentJson), storedModel.ContentHash, verified, drift);
        }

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
            logger.LogError("The engine configuration stored does not match its own hash ({Drift}). The stored rows are kept; they are never rewritten.", string.Join(", ", drift));
        else if (inserted.Count > 0)
            logger.LogInformation("Engine configuration published: {Inserted}.", string.Join(", ", inserted));
        return new(inserted, verified, drift);
    }

    /// <summary>The three engine columns of every catalog row as they are now. The one place besides the capture that reads them, so that a catalog addition can compare its declaration with the catalog without reading them itself.</summary>
    public static async Task<IReadOnlyList<CapturedRow>> CatalogRowsAsync(TrazoDbContext db, CancellationToken ct) =>
        (await db.ExerciseCatalog.AsNoTracking().Select(e => new { e.Id, e.IsActive, e.MuscleContributions, e.SelectionPriority, e.LiftSpecificity }).ToListAsync(ct))
        .Select(e => new CapturedRow(e.Id, e.IsActive, e.MuscleContributions, e.SelectionPriority, e.LiftSpecificity)).ToList();

    /// <summary>Reads the catalog table as it is now and the seed beside it; decides nothing and writes nothing.</summary>
    private async Task<(LegacyCapture Capture, CaptureProvenance Provenance, IReadOnlyList<string> Rejections)> BuildAsync(string? seedFolder, CancellationToken ct)
    {
        var rows = (await db.ExerciseCatalog.AsNoTracking().Select(e => new { e.Id, e.IsActive, e.MuscleContributions, e.SelectionPriority, e.LiftSpecificity }).ToListAsync(ct))
            .Select(e => new CapturedRow(e.Id, e.IsActive, e.MuscleContributions, e.SelectionPriority, e.LiftSpecificity)).ToList();
        var capture = EngineLegacyCapture.From(rows);
        var rejections = capture.Rejections.ToList();
        if (ExpectedHashesPolicy.Parse(configuration?[RequireExpectedHashesKey]) == RequireHashesSetting.Invalid)
            rejections.Add(ExpectedHashesPolicy.InvalidMessage);

        // How the effective catalog differs from the seed: recorded, never used as a source.
        string? seedSha = null; int? differences = null; var sample = new List<string>(); string? digest = null;
        try
        {
            var folder = seedFolder ?? ExerciseSeed.DefaultFolder;
            var seed = await ExerciseSeed.LoadAsync(folder, ct);
            var (seedSet, seedModel, _) = LegacyContent(seed.Entries);
            var file = Path.Combine(folder, "exercise-catalog.json");
            if (File.Exists(file)) seedSha = Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(file, ct)));
            var lines = EngineLegacyParity.Between(capture.Set, capture.Model, seedSet, seedModel, "the seed");
            differences = lines.Count;
            sample = lines.Take(20).ToList();
            digest = EngineCanonical.Sha256Hex(string.Join("\n", lines));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The seed could not be read to compare it with the catalog; the capture does not depend on it.");
        }

        if (capture.Rows > 0 && capture.Accepted)
        {
            // The controlled import: when the owner fixed the hashes they reviewed in the dry run, anything else is not published.
            var expectedSet = configuration?[ExpectedSetHashKey];
            var expectedModel = configuration?[ExpectedModelHashKey];
            if (ExpectedHashesPolicy.Parse(configuration?[RequireExpectedHashesKey]) == RequireHashesSetting.Required
                && (string.IsNullOrWhiteSpace(expectedSet) || string.IsNullOrWhiteSpace(expectedModel)))
                rejections.Add("Both expected hashes are required in this environment (EngineConfig:RequireExpectedHashes) and they are not both set: nothing is sealed.");
            if (!string.IsNullOrWhiteSpace(expectedSet) && !string.Equals(expectedSet, capture.Set.Hash(), StringComparison.OrdinalIgnoreCase))
                rejections.Add($"The captured contribution set ({capture.Set.Hash()}) is not the one expected ({expectedSet}).");
            if (!string.IsNullOrWhiteSpace(expectedModel) && !string.Equals(expectedModel, capture.Model.Hash(), StringComparison.OrdinalIgnoreCase))
                rejections.Add($"The captured priority model ({capture.Model.Hash()}) is not the one expected ({expectedModel}).");
        }

        var provenance = new CaptureProvenance(
            "catalog-table", clock.GetUtcNow(), TrainingProgramGenerator.EngineVersion, capture.Rows, capture.ActiveRows,
            capture.Set.Hash(), capture.Model.Hash(), seedSha, differences, sample, digest, capture.Findings.Take(50).ToList());
        return (capture, provenance, rejections);
    }

    private static void Check(string what, string stored, string expected, List<string> verified, List<string> drift) =>
        (stored == expected ? verified : drift).Add(what);
}
