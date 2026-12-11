using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Trazo.Application.Planning;
using Trazo.Training;

namespace Trazo.UnitTests.Planning.Baseline;

internal sealed record BaselineExercise(
    string Id, int Sets, int Min, int Max, decimal? Rir, int Rest, int Warmup, bool Ramp, decimal? Load, string? Technique, string? Superset,
    // Null in snapshots of engines before 0.32.0.
    string? Role = null);

/// <summary>A stored session. <c>Minutes</c> is what the person would see; <c>ModelMinutes</c> is the same model applied again.</summary>
internal sealed record BaselineSession(int Week, int Index, string Title, int Minutes, decimal ModelMinutes, List<BaselineExercise> Exercises);

/// <summary>One generated block, or the sessions an editing route leaves. <c>Key</c> pairs it across versions.</summary>
internal sealed record BaselineRun(
    string Key, string Kind, string Profile, string Phase, int Seed, bool Ok, List<string> Errors, List<string> Warnings,
    List<BaselineSession> Sessions);

/// <summary>What the indicators need to know of an exercise, copied into the snapshot so old ones can be read after the catalog changes.</summary>
internal sealed record BaselineCatalogEntry(
    string Id, string Name, string Pattern, string[] Equipment, bool Unilateral, string[] Primary, bool LateralDelt,
    string[] LimitationAreas, SortedDictionary<string, decimal> Contributions);

internal sealed record BaselineManifest(
    int MatrixVersion, string EngineVersion, string Commit, bool CommitHasLocalChanges, string CatalogSha256, int Profiles, int[] Seeds,
    string[] Phases, int Runs, SortedDictionary<string, string> Files);

internal sealed record BaselineSnapshot(
    BaselineManifest? Manifest, List<BaselineProfile> Profiles, Dictionary<string, BaselineCatalogEntry> Catalog, List<BaselineRun> Runs)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private const string RunsFile = "runs.jsonl.gz";
    private const string ProfilesFile = "profiles.json";
    private const string CatalogFile = "catalog.json";
    private const string SeedFile = "exercise-catalog.seed.json";
    private const string ManifestFile = "manifest.json";

    public static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Trazo.sln"))) dir = dir.Parent;
        return dir!.FullName;
    }

    private static string SeedPath() => Path.Combine(RepositoryRoot(), "src", "Trazo.Infrastructure", "Seeds", "exercise-catalog.json");

    /// <summary>Line endings are normalised so the same catalog has the same hash on any machine.</summary>
    private static byte[] SeedBytes() => Encoding.UTF8.GetBytes(File.ReadAllText(SeedPath()).Replace("\r\n", "\n"));

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static Dictionary<string, BaselineCatalogEntry> CatalogOf(IEnumerable<TrainingExerciseCandidate> candidates)
    {
        using var seed = JsonDocument.Parse(SeedBytes());
        var unilateral = seed.RootElement.EnumerateArray()
            .Where(x => x.TryGetProperty("isUnilateral", out var u) && u.GetBoolean())
            .Select(x => x.GetProperty("id").GetString()!).ToHashSet();
        return candidates.OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ToDictionary(c => c.ExerciseId, c => new BaselineCatalogEntry(
            c.ExerciseId, c.Name, c.MovementPattern.ToString(), c.RequiredEquipment.ToArray(), unilateral.Contains(c.ExerciseId),
            c.PrimaryMuscleGroups.Select(m => m.ToString()).ToArray(),
            c.Emphasis?.Contains(TrainingExerciseEmphasis.LateralDeltoid) ?? false, (c.LimitationAreas ?? []).ToArray(),
            new SortedDictionary<string, decimal>(c.Contributions().ToDictionary(p => p.Key.ToString(), p => p.Value), StringComparer.Ordinal)));
    }

    // ---------------------------------------------------------------- capture

    /// <summary>The whole sample, or only the given profiles and seeds.</summary>
    public static BaselineSnapshot Capture(
        IReadOnlyList<BaselineProfile>? profiles = null, IReadOnlyList<int>? seeds = null,
        IReadOnlyCollection<TrainingExerciseCandidate>? catalog = null)
    {
        var all = BaselineMatrix.Profiles;
        profiles ??= all;
        seeds ??= BaselineMatrix.Seeds;
        var candidates = (catalog ?? RealCatalog.Candidates()).ToList();
        var subset = BaselineMatrix.Subset.Select(p => p.Id).ToHashSet();
        var runs = new List<BaselineRun>();
        foreach (var profile in profiles)
        foreach (var seed in seeds)
        {
            foreach (var phase in BaselineMatrix.Phases)
            {
                var run = Generate(profile, phase, seed, candidates, sequence: false);
                runs.Add(run);
                if (phase == "accumulation" && subset.Contains(profile.Id))
                    runs.AddRange(BaselineRoutes.Of(profile, seed, candidates));
            }
            if (subset.Contains(profile.Id)) runs.Add(Generate(profile, "accumulation", seed, candidates, sequence: true));
        }
        runs.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        return new(null, profiles.ToList(), CatalogOf(candidates), runs);
    }

    private static BaselineRun Generate(
        BaselineProfile profile, string phase, int seed, IReadOnlyCollection<TrainingExerciseCandidate> catalog, bool sequence)
    {
        var kind = sequence ? "sequence" : "plan";
        var key = $"{kind}#{profile.Id}#{phase}#{seed}";
        var slot = BaselineMatrix.SlotOf(phase).Slot;
        var plan = BaselineMatrix.PlanProfileOf(profile, sequence, phase == "preparation");
        var generation = MesocycleGenerator.Generate(plan, seed, slot, catalog);
        if (!generation.Succeeded)
            return new(key, kind, profile.Id, phase, seed, false, generation.Errors.ToList(), [], []);
        var sessions = new List<BaselineSession>();
        foreach (var week in generation.Sessions.GroupBy(s => s.WeekNumber))
        {
            var index = 0;
            foreach (var session in week)
                sessions.Add(SessionOf(session.WeekNumber - slot.StartWeek + 1, ++index, session.Title,
                    session.EstimatedDurationMinutes, session.PrescriptionJson));
        }
        var warnings = (generation.Quality?.Warnings ?? []).Distinct().Order(StringComparer.Ordinal).ToList();
        return new(key, kind, profile.Id, phase, seed, true, [], warnings, sessions);
    }

    public static BaselineSession SessionOf(int week, int index, string title, int minutes, string prescriptionJson)
    {
        var exercises = PrescriptionJson.Read(prescriptionJson).OrderBy(e => e.Order).ToList();
        var model = exercises.Count == 0 ? 0m : TrainingProgramVolumeAllocator.EstimateDurationSeconds(
            new TrainingSessionPrescription(1, DayOfWeek.Monday, title, 5, exercises)) / 60m;
        return new(week, index, title, minutes, Math.Round(model, 2), exercises.Select(e => new BaselineExercise(
            e.ExerciseId, e.Sets, e.MinRepetitions, e.MaxRepetitions, e.TargetRepetitionsInReserve, e.RestSeconds, e.WarmupSets ?? 0,
            // The percentage ramp of a heavy lift, as opposed to the easy approach sets.
            e.WarmupNote?.Contains("porcentaje", StringComparison.Ordinal) ?? false, e.TargetLoadKg,
            e.Technique?.Type.ToString(), PrescriptionJson.SupersetGroup(prescriptionJson, e.ExerciseId), e.Role?.ToString())).ToList());
    }

    // ---------------------------------------------------------------- files

    /// <summary>Writes the snapshot. It never overwrites one: an archived baseline stays as it was.</summary>
    public void Write(string folder)
    {
        if (File.Exists(Path.Combine(folder, ManifestFile)))
            throw new InvalidOperationException($"There is already a snapshot in '{folder}'. Choose another folder.");
        Directory.CreateDirectory(folder);
        using (var file = File.Create(Path.Combine(folder, RunsFile)))
        using (var gzip = new GZipStream(file, CompressionLevel.SmallestSize))
        using (var writer = new StreamWriter(gzip, new UTF8Encoding(false)) { NewLine = "\n" })
            foreach (var run in Runs) writer.WriteLine(JsonSerializer.Serialize(run, Json));
        File.WriteAllText(Path.Combine(folder, ProfilesFile), JsonSerializer.Serialize(Profiles, Json));
        File.WriteAllText(Path.Combine(folder, CatalogFile),
            JsonSerializer.Serialize(Catalog.Values.OrderBy(c => c.Id, StringComparer.Ordinal), Json));
        File.WriteAllBytes(Path.Combine(folder, SeedFile), SeedBytes());
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in new[] { RunsFile, ProfilesFile, CatalogFile, SeedFile })
            files[name] = Sha(File.ReadAllBytes(Path.Combine(folder, name)));
        var manifest = new BaselineManifest(
            BaselineMatrix.Version, TrainingProgramGenerator.EngineVersion, Git("rev-parse HEAD"), Git("status --porcelain").Length > 0,
            Sha(SeedBytes()), Profiles.Count, BaselineMatrix.Seeds, BaselineMatrix.Phases, Runs.Count, files);
        File.WriteAllText(Path.Combine(folder, ManifestFile),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions(Json) { WriteIndented = true }));
    }

    /// <summary>Reads a snapshot and refuses one whose files are not the ones it was written with.</summary>
    public static BaselineSnapshot Read(string folder)
    {
        var manifest = JsonSerializer.Deserialize<BaselineManifest>(File.ReadAllText(Path.Combine(folder, ManifestFile)), Json)!;
        foreach (var (name, hash) in manifest.Files)
            if (Sha(File.ReadAllBytes(Path.Combine(folder, name))) != hash)
                throw new InvalidDataException($"'{name}' in '{folder}' has changed since the snapshot was taken.");
        var runs = new List<BaselineRun>();
        using (var file = File.OpenRead(Path.Combine(folder, RunsFile)))
        using (var gzip = new GZipStream(file, CompressionMode.Decompress))
        using (var reader = new StreamReader(gzip))
            while (reader.ReadLine() is { } line)
                runs.Add(JsonSerializer.Deserialize<BaselineRun>(line, Json)!);
        return new(manifest,
            JsonSerializer.Deserialize<List<BaselineProfile>>(File.ReadAllText(Path.Combine(folder, ProfilesFile)), Json)!,
            JsonSerializer.Deserialize<List<BaselineCatalogEntry>>(File.ReadAllText(Path.Combine(folder, CatalogFile)), Json)!
                .ToDictionary(c => c.Id),
            runs);
    }

    private static string Git(string arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("git", arguments)
            {
                WorkingDirectory = RepositoryRoot(), RedirectStandardOutput = true, UseShellExecute = false
            })!;
            var output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            return process.ExitCode == 0 ? output : "unknown";
        }
        catch (System.ComponentModel.Win32Exception) { return "unknown"; }
    }
}
