using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Seeding;

/// <summary>Where a shipped image comes from and under which licence: one entry per file in <c>provenance.json</c>.</summary>
/// <param name="Replaces">SHA-256 of stored images this file takes the place of, because they were wrong or of unknown origin.</param>
/// <param name="Download">Where the server fetches the file from, for images whose licence does not let this public repository
/// carry a copy. Null for a file shipped beside the manifest.</param>
public sealed record ExerciseImageProvenance(
    string ExerciseId, int Slot, string Source, string Author, string License, string LicenseUrl,
    string SourceUrl, string SourceRevision, string Changes, string Sha256, IReadOnlyList<string>? Replaces, string? Download = null);

/// <summary>
/// Loads the exercise illustrations declared in <c>Seeds/exercise-images/provenance.json</c>, each with its origin and licence.
/// The file is either shipped beside it (<c>{exerciseId}/{slot}.webp</c>; a file that is not declared is rejected) or fetched
/// from the address the entry gives and accepted only if it has the declared hash; a failed fetch is retried at the next start.
/// Missing images are inserted. A stored image is overwritten only when this seed created it, or when the manifest names
/// its hash as one to replace, so an image uploaded later from the administration console is never lost.
/// The seed owns the rows it wrote: when a file is removed from the seed, its row is removed from the database too.
/// </summary>
public sealed class ExerciseImageSeeder(TrazoDbContext db, ILogger<ExerciseImageSeeder> logger)
{
    /// <summary>TRAZO's own illustrations.</summary>
    public const string Source = "trazo-curated";
    public const string OriginSystem = "TRAZO";
    public const string ManifestFile = "provenance.json";

    private static readonly string[] Sources = [Source, ExerciseImageRules.RepDbSource, ExerciseImageRules.EverkineticSource];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = ExerciseImageRules.MaximumBytes };

    /// <summary>Fetches the images the seed does not carry. Replaced in tests.</summary>
    public Func<Uri, CancellationToken, Task<byte[]>> Download { get; init; } = (address, ct) => Http.GetByteArrayAsync(address, ct);

    public async Task SeedAsync(string? directory = null, CancellationToken cancellationToken = default)
    {
        var root = directory ?? Path.Combine(AppContext.BaseDirectory, "Seeds", "exercise-images");
        var shipped = new HashSet<(string ExerciseId, int Slot)>();
        if (!Directory.Exists(root))
        {
            logger.LogInformation("No exercise image seed directory; nothing to load.");
            await RemoveWithdrawnAsync(shipped, cancellationToken);
            return;
        }

        var manifest = await ReadManifestAsync(root, cancellationToken);
        var knownIds = (await db.ExerciseCatalog.AsNoTracking().Select(x => x.Id).ToListAsync(cancellationToken)).ToHashSet();
        // First everything that is shipped is checked, so a bad seed stops the start before anything is written.
        var images = new SortedDictionary<(string ExerciseId, int Slot), (ExerciseImageProvenance Origin, byte[]? Bytes)>();
        foreach (var exerciseDirectory in Directory.EnumerateDirectories(root).Order())
        {
            var exerciseId = Path.GetFileName(exerciseDirectory);
            if (!knownIds.Contains(exerciseId))
            {
                logger.LogWarning("Image seed for unknown exercise '{ExerciseId}' ignored.", exerciseId);
                continue;
            }
            foreach (var file in Directory.EnumerateFiles(exerciseDirectory).Order())
            {
                if (!int.TryParse(Path.GetFileNameWithoutExtension(file), out var slot) || slot is < 0 or > ExerciseImageRules.MaximumSlot)
                    throw new InvalidDataException($"Image seed '{file}' must be named after a slot from 0 to {ExerciseImageRules.MaximumSlot}.");
                var bytes = await File.ReadAllBytesAsync(file, cancellationToken);
                if (bytes.Length > ExerciseImageRules.MaximumBytes || !ExerciseImageRules.TryDetectContentType(bytes, out _))
                    throw new InvalidDataException($"Image seed '{file}' is not a valid image of at most {ExerciseImageRules.MaximumBytes} bytes.");
                if (!manifest.TryGetValue((exerciseId, slot), out var origin) || origin.Sha256 != ExerciseImageRules.Sha256(bytes))
                    throw new InvalidDataException($"Image seed '{file}' has no entry in {ManifestFile} with its hash; its origin and licence must be declared.");
                images[(exerciseId, slot)] = (origin, bytes);
            }
        }
        foreach (var (key, origin) in manifest)
            if (origin.Download is not null && knownIds.Contains(key.Item1))
                images.TryAdd(key, (origin, null));

        int inserted = 0, replaced = 0, skipped = 0, unavailable = 0;
        foreach (var ((exerciseId, slot), (origin, shippedBytes)) in images)
        {
            shipped.Add((exerciseId, slot));
            var stored = await db.Database
                .SqlQuery<StoredImage>($"SELECT sha256 AS \"Sha256\", source AS \"Source\", origin_system AS \"OriginSystem\" FROM exercise_catalog_images WHERE exercise_id = {exerciseId} AND slot = {slot}")
                .SingleOrDefaultAsync(cancellationToken);
            if (stored is not null)
            {
                var ownedBySeed = stored.OriginSystem == OriginSystem && Sources.Contains(stored.Source);
                var outdated = ownedBySeed && (stored.Sha256 != origin.Sha256 || stored.Source != origin.Source);
                if (!outdated && origin.Replaces?.Contains(stored.Sha256) != true)
                {
                    skipped++;
                    continue;
                }
            }

            var bytes = shippedBytes ?? await FetchAsync(origin, cancellationToken);
            if (bytes is null || !ExerciseImageRules.TryDetectContentType(bytes, out var contentType))
            {
                unavailable++;
                continue;
            }
            if (stored is null)
                inserted += await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO exercise_catalog_images (exercise_id, slot, content_type, data, sha256, source, origin_system, imported_at)
                    VALUES ({exerciseId}, {slot}, {contentType}, {bytes}, {origin.Sha256}, {origin.Source}, {OriginSystem}, {DateTimeOffset.UtcNow})
                    ON CONFLICT (exercise_id, slot) DO NOTHING
                    """, cancellationToken);
            else
                replaced += await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE exercise_catalog_images
                    SET content_type = {contentType}, data = {bytes}, sha256 = {origin.Sha256}, source = {origin.Source},
                        origin_system = {OriginSystem}, imported_at = {DateTimeOffset.UtcNow}
                    WHERE exercise_id = {exerciseId} AND slot = {slot} AND sha256 = {stored.Sha256}
                    """, cancellationToken);
        }
        var removed = await RemoveWithdrawnAsync(shipped, cancellationToken);
        logger.LogInformation("Exercise image seed processed: {Inserted} inserted, {Replaced} replaced, {Existing} already present, {Unavailable} not available, {Removed} withdrawn.",
            inserted, replaced, skipped, unavailable, removed);
    }

    /// <summary>The image at the address of the entry, or null when it cannot be fetched or is not the declared file.</summary>
    private async Task<byte[]?> FetchAsync(ExerciseImageProvenance origin, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await Download(new Uri(origin.Download!), cancellationToken);
            if (ExerciseImageRules.Sha256(bytes) == origin.Sha256) return bytes;
            logger.LogWarning("Image for '{ExerciseId}' slot {Slot} is not the declared file; ignored.", origin.ExerciseId, origin.Slot);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(e, "Image for '{ExerciseId}' slot {Slot} could not be fetched; it will be tried again at the next start.", origin.ExerciseId, origin.Slot);
        }
        return null;
    }

    private static async Task<Dictionary<(string, int), ExerciseImageProvenance>> ReadManifestAsync(string root, CancellationToken cancellationToken)
    {
        var path = Path.Combine(root, ManifestFile);
        if (!File.Exists(path)) return [];
        List<ExerciseImageProvenance> entries;
        await using (var stream = File.OpenRead(path))
            entries = await JsonSerializer.DeserializeAsync<List<ExerciseImageProvenance>>(stream, JsonOptions, cancellationToken)
                ?? throw new InvalidDataException($"{ManifestFile} is empty.");
        var result = new Dictionary<(string, int), ExerciseImageProvenance>();
        foreach (var entry in entries)
        {
            if (!Sources.Contains(entry.Source) || string.IsNullOrWhiteSpace(entry.Author) || string.IsNullOrWhiteSpace(entry.License)
                || string.IsNullOrWhiteSpace(entry.SourceUrl) || entry.Slot is < 0 or > ExerciseImageRules.MaximumSlot
                || entry.Download is { } address && !address.StartsWith("https://", StringComparison.Ordinal))
                throw new InvalidDataException($"{ManifestFile}: '{entry.ExerciseId}' slot {entry.Slot} needs a known source, an author, a licence and where it came from.");
            if (!result.TryAdd((entry.ExerciseId, entry.Slot), entry))
                throw new InvalidDataException($"{ManifestFile}: '{entry.ExerciseId}' slot {entry.Slot} is declared twice.");
        }
        return result;
    }

    /// <summary>Removes the images this seed once wrote that it no longer ships.</summary>
    private async Task<int> RemoveWithdrawnAsync(HashSet<(string ExerciseId, int Slot)> shipped, CancellationToken cancellationToken)
    {
        var seeded = await db.Database
            .SqlQuery<SeededImage>($"SELECT exercise_id AS \"ExerciseId\", CAST(slot AS INTEGER) AS \"Slot\", source AS \"Source\" FROM exercise_catalog_images WHERE origin_system = {OriginSystem}")
            .ToListAsync(cancellationToken);
        var removed = 0;
        foreach (var image in seeded.Where(x => Sources.Contains(x.Source) && !shipped.Contains((x.ExerciseId, x.Slot))))
            removed += await db.Database.ExecuteSqlInterpolatedAsync($"""
                DELETE FROM exercise_catalog_images
                WHERE exercise_id = {image.ExerciseId} AND slot = {image.Slot} AND source = {image.Source} AND origin_system = {OriginSystem}
                """, cancellationToken);
        return removed;
    }

    private sealed record StoredImage(string Sha256, string Source, string OriginSystem);
    private sealed record SeededImage(string ExerciseId, int Slot, string Source);
}
