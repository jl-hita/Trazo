using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Trazo.Infrastructure.Seeding;
using Xunit;

namespace Trazo.UnitTests.Planning;

public sealed class ExerciseImageSeederTests : IDisposable
{
    private readonly SetupFixture _fixture = new();
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"trazo-images-{Guid.NewGuid():N}");

    public ExerciseImageSeederTests()
    {
        using var db = _fixture.NewContext();
        ExerciseTestSchema.Create(db);
        db.ExerciseCatalog.Add(ExerciseCandidateMapperTests.Item("seeded-press"));
        db.SaveChanges();
    }

    public void Dispose()
    {
        _fixture.Dispose();
        try { Directory.Delete(_directory, true); } catch (IOException) { }
    }

    private static byte[] Webp(byte fill)
    {
        var bytes = new byte[40];
        "RIFF"u8.CopyTo(bytes); "WEBP"u8.CopyTo(bytes.AsSpan(8));
        Array.Fill(bytes, fill, 12, 28);
        return bytes;
    }

    private readonly Dictionary<(string, int), ExerciseImageProvenance> _manifest = [];

    /// <summary>Puts a file in the seed, declaring its origin when its name is a slot.</summary>
    private void Put(string exerciseId, string file, byte[] data, string source = ExerciseImageSeeder.Source, params string[] replaces)
    {
        var folder = Path.Combine(_directory, exerciseId);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, file), data);
        if (!int.TryParse(Path.GetFileNameWithoutExtension(file), out var slot)) return;
        _manifest[(exerciseId, slot)] = new(exerciseId, slot, source, "author", "licence", "https://example.test/licence",
            "https://example.test/image", "1", "None", ExerciseImageRules.Sha256(data), replaces);
        WriteManifest();
    }

    private void WriteManifest() => File.WriteAllText(Path.Combine(_directory, ExerciseImageSeeder.ManifestFile),
        System.Text.Json.JsonSerializer.Serialize(_manifest.Values, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));

    private async Task<(string Sha256, string Source, string OriginSystem)> RowAsync(int slot)
    {
        await using var db = _fixture.NewContext();
        var row = await db.Database.SqlQuery<string>($"SELECT sha256 || '|' || source || '|' || origin_system AS \"Value\" FROM exercise_catalog_images WHERE slot = {slot}").SingleAsync();
        var parts = row.Split('|');
        return (parts[0], parts[1], parts[2]);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var db = _fixture.NewContext();
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    [Fact]
    public async Task ReplacesTheImagesTheManifestNames_AndNothingUploadedSince()
    {
        Put("seeded-press", "0.webp", Webp(1));
        Put("seeded-press", "1.webp", Webp(2));
        await SeedAsync();
        // Two images that came from elsewhere: one known to be bad, one the manifest does not mention.
        await ExecuteAsync("UPDATE exercise_catalog_images SET source = 'trazo-upload', sha256 = 'known-bad' WHERE slot = 0");
        await ExecuteAsync("UPDATE exercise_catalog_images SET source = 'trazo-upload', sha256 = 'newer-upload' WHERE slot = 1");

        Put("seeded-press", "0.webp", Webp(5), ExerciseImageRules.EverkineticSource, "known-bad");
        Put("seeded-press", "1.webp", Webp(6), ExerciseImageRules.RepDbSource, "known-bad");
        await SeedAsync();

        Assert.Equal((ExerciseImageRules.Sha256(Webp(5)), ExerciseImageRules.EverkineticSource, ExerciseImageSeeder.OriginSystem), await RowAsync(0));
        Assert.Equal("newer-upload", (await RowAsync(1)).Sha256);
    }

    [Fact]
    public async Task UpdatesTheImagesItWrote_AndWithdrawsThemWhateverTheirSource()
    {
        Put("seeded-press", "0.webp", Webp(1), ExerciseImageRules.RepDbSource);
        await SeedAsync();
        Put("seeded-press", "0.webp", Webp(9), ExerciseImageRules.RepDbSource);
        await SeedAsync();
        Assert.Equal(ExerciseImageRules.Sha256(Webp(9)), (await RowAsync(0)).Sha256);

        Directory.Delete(_directory, true);
        await SeedAsync();
        Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task RejectsAnImageWhoseOriginIsNotDeclared()
    {
        Put("seeded-press", "0.webp", Webp(1));
        File.WriteAllBytes(Path.Combine(_directory, "seeded-press", "1.webp"), Webp(2));
        await Assert.ThrowsAsync<InvalidDataException>(SeedAsync);

        File.Delete(Path.Combine(_directory, "seeded-press", "1.webp"));
        File.WriteAllBytes(Path.Combine(_directory, "seeded-press", "0.webp"), Webp(3)); // not the declared file
        await Assert.ThrowsAsync<InvalidDataException>(SeedAsync);
    }

    [Fact]
    public async Task FetchesTheImagesItDoesNotCarry_AcceptsOnlyTheDeclaredFile_AndAsksOnce()
    {
        var entry = new ExerciseImageProvenance("seeded-press", 0, ExerciseImageRules.RepDbSource, "author", "licence", "https://example.test/licence",
            "https://example.test/image", "1", "None", ExerciseImageRules.Sha256(Webp(4)), ["known-bad"], "https://example.test/image.webp");
        Directory.CreateDirectory(_directory);
        _manifest[("seeded-press", 0)] = entry;
        WriteManifest();
        var calls = 0;
        async Task RunAsync(Func<byte[]> answer)
        {
            await using var db = _fixture.NewContext();
            await new ExerciseImageSeeder(db, NullLogger<ExerciseImageSeeder>.Instance)
                { Download = (_, _) => { calls++; return Task.FromResult(answer()); } }.SeedAsync(_directory);
        }

        await RunAsync(() => throw new HttpRequestException("no network")); // the start goes on without it
        await RunAsync(() => Webp(5)); // something else than the declared file
        Assert.Equal(0, await CountAsync());

        await RunAsync(() => Webp(4));
        await RunAsync(() => Webp(4));
        Assert.Equal(entry.Sha256, (await RowAsync(0)).Sha256);
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task EveryShippedImageLoadsAndCarriesItsCredit()
    {
        var shipped = Path.Combine(AppContext.BaseDirectory, "Seeds", "exercise-images");
        var catalog = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Seeds", "exercise-catalog.json")))
            .RootElement.EnumerateArray().Select(x => x.GetProperty("id").GetString()!).ToHashSet();
        var files = Directory.EnumerateFiles(shipped, "*.webp", SearchOption.AllDirectories).ToList();
        Assert.Equal(4, files.Count);
        var manifest = System.Text.Json.JsonSerializer.Deserialize<List<ExerciseImageProvenance>>(
            File.ReadAllText(Path.Combine(shipped, ExerciseImageSeeder.ManifestFile)),
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
        var fetched = manifest.Where(x => x.Download is not null).ToList();
        Assert.Equal(4, fetched.Count);
        // A fetched image comes from a fixed revision, never from whatever a branch holds today.
        Assert.All(fetched, x => Assert.Matches("/[0-9a-f]{40}/", x.Download!));
        Assert.Equal(manifest.Count, files.Count + fetched.Count);

        await using (var db = _fixture.NewContext())
        {
            foreach (var id in files.Select(x => Path.GetFileName(Path.GetDirectoryName(x))!).Distinct())
            {
                Assert.Contains(id, catalog);
                db.ExerciseCatalog.Add(ExerciseCandidateMapperTests.Item(id));
            }
            db.SaveChanges();
            await new ExerciseImageSeeder(db, NullLogger<ExerciseImageSeeder>.Instance)
                { Download = (_, _) => throw new HttpRequestException("no network in tests") }.SeedAsync(shipped);
        }

        await using var check = _fixture.NewContext();
        var sources = await check.Database.SqlQuery<string>($"SELECT source AS \"Value\" FROM exercise_catalog_images").ToListAsync();
        Assert.Equal(4, sources.Count);
        Assert.All(sources, x => Assert.NotNull(ExerciseImageRules.Attribution(x)));
    }

    private async Task SeedAsync()
    {
        await using var db = _fixture.NewContext();
        await new ExerciseImageSeeder(db, NullLogger<ExerciseImageSeeder>.Instance).SeedAsync(_directory);
    }

    private async Task<int> CountAsync()
    {
        await using var db = _fixture.NewContext();
        return await db.Database.SqlQuery<int>($"SELECT CAST(COUNT(*) AS INTEGER) AS \"Value\" FROM exercise_catalog_images").SingleAsync();
    }

    [Fact]
    public async Task InsertsMissingImages_AndNeverOverwritesExistingOnes()
    {
        Put("seeded-press", "0.webp", Webp(1));
        Put("seeded-press", "1.webp", Webp(2));
        await SeedAsync();
        Assert.Equal(2, await CountAsync());

        await using (var db = _fixture.NewContext())
            await db.Database.ExecuteSqlRawAsync("UPDATE exercise_catalog_images SET source = 'trazo-upload', sha256 = 'edited' WHERE slot = 0");
        Put("seeded-press", "0.webp", Webp(7)); // a changed seed must not replace the edited image
        await SeedAsync();

        await using var check = _fixture.NewContext();
        Assert.Equal(2, await CountAsync());
        Assert.Equal("edited", await check.Database.SqlQuery<string>($"SELECT sha256 AS \"Value\" FROM exercise_catalog_images WHERE slot = 0").SingleAsync());
    }

    [Fact]
    public async Task IgnoresUnknownExercises_AndRejectsInvalidFiles()
    {
        Put("not-in-catalog", "0.webp", Webp(1));
        await SeedAsync();
        Assert.Equal(0, await CountAsync());

        Put("seeded-press", "front.webp", Webp(1));
        await Assert.ThrowsAsync<InvalidDataException>(SeedAsync);

        File.Delete(Path.Combine(_directory, "seeded-press", "front.webp"));
        Put("seeded-press", "2.webp", "definitely not an image"u8.ToArray());
        await Assert.ThrowsAsync<InvalidDataException>(SeedAsync);
    }

    [Fact]
    public async Task RemovesImagesTheSeedNoLongerShips_ButNeverUploadsOrImports()
    {
        Put("seeded-press", "0.webp", Webp(1));
        Put("seeded-press", "1.webp", Webp(2));
        Put("seeded-press", "2.webp", Webp(3));
        await SeedAsync();
        Assert.Equal(3, await CountAsync());

        await using (var db = _fixture.NewContext())
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE exercise_catalog_images SET source = 'trazo-upload' WHERE slot = 0");
            await db.Database.ExecuteSqlRawAsync("UPDATE exercise_catalog_images SET source = 'DietoExpress', origin_system = 'DietoExpress' WHERE slot = 1");
        }
        File.Delete(Path.Combine(_directory, "seeded-press", "2.webp"));
        await SeedAsync();

        await using var check = _fixture.NewContext();
        var slots = await check.Database.SqlQuery<int>($"SELECT CAST(slot AS INTEGER) AS \"Value\" FROM exercise_catalog_images ORDER BY slot").ToListAsync();
        Assert.Equal(new List<int> { 0, 1 }, slots); // the seeded slot 2 is gone, the upload and the import stay
    }

    [Fact]
    public async Task WithdrawingTheWholeSeedRemovesItsImages()
    {
        Put("seeded-press", "0.webp", Webp(1));
        await SeedAsync();
        Assert.Equal(1, await CountAsync());

        Directory.Delete(_directory, true);
        await SeedAsync();

        Assert.Equal(0, await CountAsync());
    }
}
