using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Trazo.Application.Planning;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>Reading the exports of other apps and matching their exercise names.</summary>
public sealed class HistoryCsvTests
{
    public const string Strong =
        "Date,Workout Name,Duration,Exercise Name,Set Order,Weight,Reps,Distance,Seconds,Notes,Workout Notes,RPE\n" +
        "2026-03-02 18:00:00,\"Push, heavy\",1h,Bench Press (Barbell),W,40,8,0,0,,,\n" +
        "2026-03-02 18:00:00,\"Push, heavy\",1h,Bench Press (Barbell),1,80,5,0,0,\"two\nlines\",,8\n" +
        "2026-03-02 18:00:00,\"Push, heavy\",1h,Bench Press (Barbell),Rest Timer,0,0,0,120,,,\n" +
        "2026-03-02 18:00:00,\"Push, heavy\",1h,Bench Press (Barbell),2,82.5,4,0,0,,,\n" +
        "2026-03-02 18:00:00,\"Push, heavy\",1h,My Own Machine,1,30,10,0,0,,,\n" +
        "2026-03-02 18:00:00,\"Push, heavy\",1h,Plank,1,0,0,0,60,,,\n" +
        "2026-03-09 18:00:00,\"Push, heavy\",1h,Bench Press (Barbell),1,85,3,0,0,,,\n";

    private const string Hevy =
        "\"title\",\"start_time\",\"end_time\",\"description\",\"exercise_title\",\"superset_id\",\"exercise_notes\",\"set_index\",\"set_type\",\"weight_kg\",\"reps\",\"distance_km\",\"duration_seconds\",\"rpe\"\n" +
        "\"Legs\",\"28 Mar 2026, 17:29\",\"28 Mar 2026, 18:30\",\"\",\"Squat (Barbell)\",,\"\",0,\"warmup\",60,8,,,\n" +
        "\"Legs\",\"28 Mar 2026, 17:29\",\"28 Mar 2026, 18:30\",\"\",\"Squat (Barbell)\",,\"\",1,\"normal\",100,5,,,9\n" +
        "\"Legs\",\"28 Mar 2026, 17:29\",\"28 Mar 2026, 18:30\",\"\",\"Pull Up\",,\"\",0,\"normal\",,10,,,\n";

    [Fact]
    public void AStrongFileKeepsTheWorkingSets_AndCountsTheRest()
    {
        var parsed = HistoryCsv.Parse(Strong, pounds: false)!;
        Assert.Equal(("strong", 2, 2), (parsed.Source, parsed.Workouts.Count, parsed.SkippedSets));
        var first = parsed.Workouts[0];
        Assert.Equal("Push, heavy", first.Title);
        Assert.Equal([1, 2, 1], first.Sets.Select(s => s.SetNumber));
        Assert.Equal((80m, 5, 2m), (first.Sets[0].WeightKg, first.Sets[0].Repetitions, first.Sets[0].Rir));
    }

    [Fact]
    public void PoundsAreTurnedIntoKilos_AndSemicolonFilesAreRead()
    {
        var parsed = HistoryCsv.Parse("Date;Workout Name;Exercise Name;Set Order;Weight;Reps\n2026-03-02 18:00:00;A;Deadlift;1;225;5\n", pounds: true)!;
        Assert.Equal(102.06m, parsed.Workouts[0].Sets[0].WeightKg);
    }

    // Header and rows as the Android app writes them (version 6.3.1), with invented workouts.
    [Theory]
    [InlineData("kg", "20.41", 20.41)]
    [InlineData("lb", "45", 20.41)]
    public void TheCurrentStrongExportIsRead_InBothUnits(string unit, string weight, double kilos)
    {
        var text = $"Date,Timezone,Workout,Workout Duration (s),Group,Exercise,Set,Weight ({unit}),Reps,RPE,Distance (ft),Duration (s),Rest Timer (s),Workout Notes,Exercise Notes\n" +
            $"2027-01-01 16:11:48,GMT (+00:00),Afternoon Workout,242,,Bench Press (Barbell),W,{weight},10,,,,,,\"Felt good, slow\"\n" +
            $"2027-01-01 16:11:48,GMT (+00:00),Afternoon Workout,242,,Bench Press (Barbell),1,{weight},10,,,,120,,\"Felt good, slow\"\n" +
            "2027-01-01 16:11:48,GMT (+00:00),Afternoon Workout,242,,Pull Up,1,0,8,,,,120,,\n";

        var parsed = HistoryCsv.Parse(text, pounds: false)!;

        Assert.Equal(("strong", 1, 1), (parsed.Source, parsed.Workouts.Count, parsed.SkippedSets));
        Assert.Equal("Afternoon Workout", parsed.Workouts[0].Title);
        Assert.Equal(["Bench Press (Barbell)", "Pull Up"], parsed.Workouts[0].Sets.Select(s => s.Exercise));
        Assert.Equal([(decimal?)(decimal)kilos, null], parsed.Workouts[0].Sets.Select(s => s.WeightKg));
    }

    [Fact]
    public void AHevyFileIsRead()
    {
        var parsed = HistoryCsv.Parse(Hevy, pounds: true)!;
        Assert.Equal(("hevy", 1, 1), (parsed.Source, parsed.Workouts.Count, parsed.SkippedSets));
        Assert.Equal(new DateTime(2026, 3, 28, 17, 29, 0), parsed.Workouts[0].StartedAt);
        Assert.Equal([(decimal?)100m, null], parsed.Workouts[0].Sets.Select(s => s.WeightKg));
    }

    // Header and rows as the Android app writes them, with invented workouts.
    [Theory]
    [InlineData("kg", "61.46")]
    [InlineData("lbs", "135.5")]
    public void TheCurrentHevyExportIsRead_InBothUnits(string unit, string weight)
    {
        var text = $"\"title\",\"start_time\",\"end_time\",\"description\",\"exercise_title\",\"superset_id\",\"exercise_notes\",\"set_index\",\"set_type\",\"weight_{unit}\",\"reps\",\"distance_miles\",\"duration_seconds\",\"rpe\"\n" +
            $"\"Push, heavy\",\"1 Jan 2027, 16:23\",\"1 Jan 2027, 16:25\",\"\",\"Bench Press (Barbell)\",,\"Felt good\",0,\"warmup\",{weight},8,,,\n" +
            $"\"Push, heavy\",\"1 Jan 2027, 16:23\",\"1 Jan 2027, 16:25\",\"\",\"Bench Press (Barbell)\",,\"Felt good\",1,\"normal\",{weight},8,,,\n" +
            "\"Push, heavy\",\"1 Jan 2027, 16:23\",\"1 Jan 2027, 16:25\",\"\",\"Pull Up\",,\"\",0,\"normal\",,8,,,";

        var parsed = HistoryCsv.Parse(text, pounds: false)!;

        Assert.Equal(("hevy", 1, 1), (parsed.Source, parsed.Workouts.Count, parsed.SkippedSets));
        Assert.Equal(new DateTime(2027, 1, 1, 16, 23, 0), parsed.Workouts[0].StartedAt);
        Assert.Equal([(decimal?)61.46m, null], parsed.Workouts[0].Sets.Select(s => s.WeightKg));
    }

    [Fact]
    public async Task EveryOtherNameBelongsToAnExerciseOfTheCatalog()
    {
        var seed = await Trazo.Infrastructure.Seeding.ExerciseSeed.LoadAsync(Trazo.UnitTests.EngineConfig.EngineConfigTestSupport.SeedFolder());
        using var stream = typeof(ExerciseNameMatcher).Assembly.GetManifestResourceStream("Trazo.Application.Planning.import-exercise-aliases.json")!;
        var aliases = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        var ids = seed.Entries.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(aliases.Values.Where(id => !ids.Contains(id)).Distinct());
    }

    [Theory]
    [InlineData("")]
    [InlineData("a,b,c\n1,2,3\n")]
    public void AnyOtherFileIsRefused(string text) => Assert.Null(HistoryCsv.Parse(text, false));

    [Theory]
    [InlineData("Bench Press (Barbell)", "bench-press")]
    [InlineData("Bench Press (Dumbbell)", "db-bench-press")]
    [InlineData("Squat (Barbell)", "squat")]
    [InlineData("Lat Pulldown (Cable)", "lat-pulldown")]
    [InlineData("Pull Ups", "pull-up")]
    [InlineData("Leg Extension (Machine)", "leg-extension")]
    [InlineData("Press de banca", "bench-press")]
    [InlineData("My Own Machine", null)]
    // A dumbbell exercise the catalog does not hold is never taken for the barbell one.
    [InlineData("Front Squat (Dumbbell)", null)]
    public void NamesMatchOnlyWhenCertain(string name, string? expected)
    {
        var matcher = new ExerciseNameMatcher(
        [
            ("bench-press", ["Barbell Bench Press", "Press de banca"]), ("db-bench-press", ["Dumbbell Bench Press"]),
            ("squat", ["Barbell Back Squat"]), ("front-squat", ["Front Squat"]), ("lat-pulldown", ["Lat Pulldown"]),
            ("pull-up", ["Pull-Up"]), ("leg-extension", ["Leg Extension"]),
        ]);
        Assert.Equal(expected, matcher.Match(name));
    }
}

public sealed class HistoryImportApiTests() : PlansApiBase(enforced: false)
{
    private static string Packed(string text)
    {
        using var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.Fastest, leaveOpen: true)) zip.Write(Encoding.UTF8.GetBytes(text));
        return Convert.ToBase64String(packed.ToArray());
    }

    private static object File(params object[] exercises) => new { content = Packed(HistoryCsvTests.Strong), pounds = false, exercises };

    [Fact]
    public async Task ImportedHistoryShowsInTheJournalAndProgress_OnceAndUntilItIsRemoved()
    {
        var client = ClientFor(await AddUserAsync("import@example.com"));

        var preview = await JsonAsync(await client.PostAsJsonAsync("/api/v1/history-import/preview", File()));
        Assert.Equal(2, preview.GetProperty("workouts").GetInt32());
        var exercises = preview.GetProperty("exercises").EnumerateArray().ToList();
        // What could not be matched comes first, so the person sees it.
        Assert.Equal("My Own Machine", exercises[0].GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, exercises[0].GetProperty("exerciseId").ValueKind);

        var result = await JsonAsync(await client.PostAsJsonAsync("/api/v1/history-import", File()));
        Assert.Equal((2, 4), (result.GetProperty("workouts").GetInt32(), result.GetProperty("sets").GetInt32()));

        var journal = await JsonAsync(await client.GetAsync("/api/v1/plans/journal?take=10"));
        Assert.Equal(2, journal.GetProperty("items").GetArrayLength());
        // The exercises keep the order of the file.
        var latest = journal.GetProperty("items")[1].GetProperty("exercises").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Equal("My Own Machine", latest[^1]);
        var progress = await JsonAsync(await client.GetAsync("/api/v1/plans/progress"));
        Assert.Equal(2, progress.GetProperty("summary").GetProperty("totalSessions").GetInt32());

        var again = await JsonAsync(await client.PostAsJsonAsync("/api/v1/history-import", File()));
        Assert.Equal((0, 2), (again.GetProperty("workouts").GetInt32(), again.GetProperty("alreadyImported").GetInt32()));

        var export = await (await client.GetAsync("/api/v1/account/export")).Content.ReadAsStringAsync();
        Assert.Contains("My Own Machine", export);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/history-import")).StatusCode);
        var summary = await JsonAsync(await client.GetAsync("/api/v1/history-import"));
        Assert.Equal(0, summary.GetProperty("workouts").GetInt32());
    }

    [Fact]
    public async Task ThePersonsChoiceWins_AndWrongInputIsRefused()
    {
        var client = ClientFor(await AddUserAsync("import-choice@example.com"));
        var unknown = await client.PostAsJsonAsync("/api/v1/history-import", File(new { name = "My Own Machine", exerciseId = "no-such-exercise" }));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        var garbage = await client.PostAsJsonAsync("/api/v1/history-import/preview", new { content = "not base64" });
        Assert.Equal(HttpStatusCode.BadRequest, garbage.StatusCode);
    }
}
