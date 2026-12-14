using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Localization;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>Changing the training days and split of a generated plan: from next week on, with what was done left as it was.</summary>
public sealed class TrainingDaysApiTests() : PlansApiBase(enforced: false)
{
    private const string Url = "/api/v1/plans/current/training-days";
    private const string PreviewUrl = Url + "/preview";
    private static readonly string[] ThreeDays = ["Monday", "Wednesday", "Saturday"];

    private async Task<HttpClient> GeneratedAsync(string email)
    {
        var client = ClientFor(await AddUserAsync(email));
        var created = await client.PostAsJsonAsync("/api/v1/plans", Profile());
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return client;
    }

    private async Task<T> DbAsync<T>(Func<TrazoDbContext, Task<T>> read)
    {
        using var scope = _factory.Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    private Task<List<PlannedSession>> StoredAsync() =>
        DbAsync(db => db.PlannedSessions.AsNoTracking().OrderBy(s => s.SequenceIndex).ToListAsync());

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await JsonAsync(response);
    }

    private static string[] Strings(JsonElement element, string name) =>
        element.GetProperty(name).EnumerateArray().Select(x => x.GetString()!).ToArray();

    private static readonly string[] SixDays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    // Without anything to pull with a new plan holds three days at most, however many are asked for.
    [Fact]
    public async Task WithNothingToPullWithAPlanHoldsThreeDaysAtMost()
    {
        var client = ClientFor(await AddUserAsync("no-pull-days@example.com"));
        var created = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 12, trainingDays = SixDays, maxSessionMinutes = 60,
            availableEquipment = new[] { "none" }, excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>(),
            split = "PushPullLegs"
        });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var plan = await DbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync());
        Assert.Equal(["Monday", "Wednesday", "Friday"], plan.TrainingDays);
        Assert.Equal("Automatic", plan.Split);
        Assert.Equal(3, (await StoredAsync()).Count(s => s.WeekNumber == 1 && s.PrescriptionJson.Length > 0));

        // Asking for five again gives three of them, never five.
        var preview = await OkAsync(await client.PostAsJsonAsync(PreviewUrl, new { days = SixDays[..5], split = "Hybrid" }));
        Assert.Equal(3, Strings(preview, "days").Length);
        Assert.Equal("Automatic", preview.GetProperty("split").GetString());
        await OkAsync(await client.PutAsJsonAsync(Url, new { days = SixDays[..5], split = "Hybrid" }));
        Assert.Equal(3, (await DbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync())).TrainingDays.Length);
    }

    // What the generation could not do is recorded with the block and told to the person, in their language.
    [Fact]
    public async Task APlanSaysWhatItsGenerationCouldNotDo()
    {
        var client = ClientFor(await AddUserAsync("notices@example.com"));
        var created = await OkAsync(await client.PostAsJsonAsync("/api/v1/plans", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 12, trainingDays = ThreeDays, maxSessionMinutes = 60,
            availableEquipment = Array.Empty<string>(), limitations = Array.Empty<string>(), split = "Automatic",
            excludedExerciseIds = new[] { "ohp", "db-shoulder-press", "machine-shoulder-press" }
        }));
        var snapshot = (await DbAsync(db => db.TrainingMesocycles.AsNoTracking().OrderBy(m => m.Sequence).FirstAsync())).GenerationSnapshotJson!;
        Assert.Contains(TrainingPlanNotices.MovementMissing, snapshot);
        var missing = TrainingPlanNotices.Text(TrainingPlanNotices.MovementMissing)!;
        Assert.Contains(missing, Strings(created, "notices"));

        client.DefaultRequestHeaders.Add("Accept-Language", "en");
        var english = await OkAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.Contains(Localizer.Translate(missing, AppLanguage.En), Strings(english, "notices"));
        Assert.DoesNotContain(missing, Strings(english, "notices"));
    }

    [Fact]
    public async Task APlanWithNothingLeftOutCarriesNoNotices()
    {
        var client = await GeneratedAsync("no-notices@example.com");
        var plan = await OkAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.True(!plan.TryGetProperty("notices", out var notices) || notices.ValueKind == System.Text.Json.JsonValueKind.Null);
    }

    [Fact]
    public async Task APreviewShowsWhatChangesAndStoresNothing()
    {
        var client = await GeneratedAsync("preview-days@example.com");
        var before = await StoredAsync();

        var preview = await OkAsync(await client.PostAsJsonAsync(PreviewUrl, new { days = ThreeDays }));

        Assert.True(preview.GetProperty("changes").GetBoolean());
        Assert.Equal(2, preview.GetProperty("fromWeek").GetInt32());
        Assert.Equal(ThreeDays, Strings(preview, "days"));
        Assert.Contains("FullBody", Strings(preview, "splits"));
        Assert.DoesNotContain("UpperLower", Strings(preview, "splits"));
        var comparison = preview.GetProperty("comparison");
        Assert.Equal(3, comparison.GetProperty("proposedSessionsPerWeek").GetInt32());
        Assert.NotEmpty(comparison.GetProperty("muscles").EnumerateArray());
        Assert.Equal(before.Count(s => s.WeekNumber >= 2), preview.GetProperty("replacedSessions").GetInt32());

        var after = await StoredAsync();
        Assert.Equal(before.Select(s => (s.Id, s.PrescriptionJson)), after.Select(s => (s.Id, s.PrescriptionJson)));
        Assert.Null(await DbAsync(db => db.TrainingMesocycles.AsNoTracking().Select(m => m.RegenerationsJson).SingleAsync()));
    }

    [Fact]
    public async Task TheWeekInProgressStaysAndTheNextOnesUseTheNewDays()
    {
        var client = await GeneratedAsync("change-days@example.com");
        var before = await StoredAsync();
        var original = await DbAsync(db => db.TrainingMesocycles.AsNoTracking().SingleAsync());

        var plan = await OkAsync(await client.PutAsJsonAsync(Url, new { days = ThreeDays, split = "FullBody" }));

        Assert.Equal(ThreeDays, Strings(plan, "trainingDays"));
        Assert.Equal("FullBody", plan.GetProperty("split").GetString());
        Assert.True(plan.GetProperty("canChangeTrainingDays").GetBoolean());
        var after = await StoredAsync();
        Assert.Equal(
            before.Where(s => s.WeekNumber == 1).Select(s => (s.Id, s.SequenceIndex, s.PrescriptionJson)),
            after.Where(s => s.WeekNumber == 1).Select(s => (s.Id, s.SequenceIndex, s.PrescriptionJson)));
        var weeks = before.Where(s => s.WeekNumber >= 2).Select(s => s.WeekNumber).Distinct().Order().ToList();
        Assert.Equal(weeks, after.Where(s => s.WeekNumber >= 2).Select(s => s.WeekNumber).Distinct().Order().ToList());
        Assert.All(after.Where(s => s.WeekNumber >= 2).GroupBy(s => s.WeekNumber), week =>
            Assert.Equal(ThreeDays.Order(), week.Select(s => s.Date!.Value.DayOfWeek.ToString()).Order()));
        Assert.Equal(Enumerable.Range(1, after.Count), after.Select(s => s.SequenceIndex));
        Assert.DoesNotContain(after.Where(s => s.WeekNumber >= 2), s => before.Any(b => b.Id == s.Id));

        var block = await DbAsync(db => db.TrainingMesocycles.AsNoTracking().SingleAsync());
        Assert.Equal(original.GenerationSnapshotJson, block.GenerationSnapshotJson);
        var regeneration = Assert.Single(JsonDocument.Parse(block.RegenerationsJson!).RootElement.EnumerateArray().ToList());
        Assert.Equal(2, regeneration.GetProperty("fromWeek").GetInt32());
        Assert.Single(await DbAsync(db => db.PlanAdaptations.Where(a => a.Kind == "training_days").ToListAsync()));
        var record = await DbAsync(db => db.FrequencyProposals.AsNoTracking().SingleAsync());
        Assert.Equal(("user", FrequencyProposal.Accepted), (record.Kind, record.Status));
    }

    /// <summary>Leaves the stored block as engine 0.31.0 would have: no roles, and its version.</summary>
    private Task AsGeneratedByAnEngineWithoutRolesAsync() => DbAsync(async db =>
    {
        foreach (var session in await db.PlannedSessions.ToListAsync())
            session.PrescriptionJson = System.Text.RegularExpressions.Regex.Replace(session.PrescriptionJson, ",\"role\":\"[A-Za-z]+\"", "");
        // The version of a stored block cannot be edited through the model; the test writes the row directly.
        await db.TrainingMesocycles.ExecuteUpdateAsync(set => set.SetProperty(m => m.EngineVersion, "0.31.0"));
        return await db.SaveChangesAsync();
    });

    [Fact]
    public async Task ABlockStartedWithoutRolesKeepsThoseRulesWhenTheDaysChange()
    {
        var client = await GeneratedAsync("days-before-roles@example.com");
        await AsGeneratedByAnEngineWithoutRolesAsync();
        var before = await StoredAsync();

        await OkAsync(await client.PostAsJsonAsync(PreviewUrl, new { days = ThreeDays }));
        await OkAsync(await client.PutAsJsonAsync(Url, new { days = ThreeDays, split = "FullBody" }));

        var after = await StoredAsync();
        // What had started is untouched, and what is generated again says no role, as the block it belongs to.
        Assert.Equal(
            before.Where(s => s.WeekNumber == 1).Select(s => (s.Id, s.PrescriptionJson)),
            after.Where(s => s.WeekNumber == 1).Select(s => (s.Id, s.PrescriptionJson)));
        Assert.All(after, s => Assert.DoesNotContain("\"role\"", s.PrescriptionJson));
        var block = await DbAsync(db => db.TrainingMesocycles.AsNoTracking().SingleAsync());
        Assert.Equal("0.31.0", block.EngineVersion);
        var regeneration = Assert.Single(JsonDocument.Parse(block.RegenerationsJson!).RootElement.EnumerateArray().ToList());
        Assert.True(regeneration.GetProperty("rulesBeforeRoles").GetBoolean());
    }

    [Fact]
    public async Task ABlockWithRolesKeepsThemWhenTheDaysChange()
    {
        var client = await GeneratedAsync("days-with-roles@example.com");

        await OkAsync(await client.PutAsJsonAsync(Url, new { days = ThreeDays, split = "FullBody" }));

        Assert.All((await StoredAsync()).SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)), e => Assert.NotNull(e.Role));
        var block = await DbAsync(db => db.TrainingMesocycles.AsNoTracking().SingleAsync());
        var regeneration = Assert.Single(JsonDocument.Parse(block.RegenerationsJson!).RootElement.EnumerateArray().ToList());
        Assert.False(regeneration.TryGetProperty("rulesBeforeRoles", out _));
    }

    [Fact]
    public async Task SendingTheSameDaysAgainChangesNothing()
    {
        var client = await GeneratedAsync("same-days@example.com");
        await OkAsync(await client.PutAsJsonAsync(Url, new { days = ThreeDays }));
        var first = await StoredAsync();

        await OkAsync(await client.PutAsJsonAsync(Url, new { days = ThreeDays }));

        Assert.Equal(first.Select(s => s.Id), (await StoredAsync()).Select(s => s.Id));
        Assert.Single(await DbAsync(db => db.PlanAdaptations.Where(a => a.Kind == "training_days").ToListAsync()));
    }

    [Theory]
    [InlineData(5, "Hybrid")]
    [InlineData(6, "PushPullLegs")]
    public async Task AutomaticIsTranslatedForFiveAndSixDays(int count, string split)
    {
        var client = await GeneratedAsync($"auto-{count}@example.com");
        var days = new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" }.Take(count).ToArray();

        var plan = await OkAsync(await client.PutAsJsonAsync(Url, new { days, split = "Automatic" }));

        Assert.Equal(split, plan.GetProperty("split").GetString());
    }

    [Theory]
    [InlineData("Monday", null)]
    [InlineData("Monday,Monday", null)]
    [InlineData("Monday,Funday", null)]
    [InlineData("Monday,1", null)]
    [InlineData("Monday,Tuesday,Thursday", "UpperLower")]
    [InlineData("Monday,Thursday", "Nonsense")]
    public async Task WrongDaysOrAnImpossibleSplitAreRefused(string days, string? split)
    {
        var client = await GeneratedAsync($"refused-{Guid.NewGuid():N}@example.com");
        var before = await StoredAsync();

        var response = await client.PutAsJsonAsync(Url, new { days = days.Split(','), split });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before.Select(s => s.Id), (await StoredAsync()).Select(s => s.Id));
    }

    [Fact]
    public async Task AWeekWithSomethingRegisteredIsNeverReplaced()
    {
        var client = await GeneratedAsync("resolved@example.com");
        var later = (await StoredAsync()).First(s => s.WeekNumber == 2);
        await DbAsync(async db =>
        {
            (await db.PlannedSessions.SingleAsync(s => s.Id == later.Id)).Status = PlannedSessionStatus.Skipped;
            return await db.SaveChangesAsync();
        });

        var preview = await OkAsync(await client.PostAsJsonAsync(PreviewUrl, new { days = ThreeDays }));

        Assert.Equal(3, preview.GetProperty("fromWeek").GetInt32());
    }

    [Fact]
    public async Task AManualPlanIsNotChangedHere()
    {
        var client = await GeneratedAsync("manual-days@example.com");
        await DbAsync(async db =>
        {
            (await db.TrainingPlans.SingleAsync()).Origin = TrainingPlanOrigin.Manual;
            return await db.SaveChangesAsync();
        });

        var response = await client.PutAsJsonAsync(Url, new { days = ThreeDays });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var plan = await OkAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.False(plan.GetProperty("canChangeTrainingDays").GetBoolean());
    }
}
