using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>Changing the time per session and applying it to the weeks that have not started (docs/plan-customisation.md).</summary>
public sealed class SessionMinutesApiTests() : PlansApiBase(enforced: false)
{
    private const string Url = "/api/v1/plans/current/session-minutes";
    private const string PreviewUrl = Url + "/preview";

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

    private static int Sets(PlannedSession session) => PrescriptionJson.Read(session.PrescriptionJson).Sum(e => e.Sets);

    private static (Guid, int, string, DateOnly?) Identity(PlannedSession s) => (s.Id, s.SequenceIndex, s.Title, s.Date);

    private static (Guid, string, int) Content(PlannedSession s) => (s.Id, s.PrescriptionJson, s.EstimatedDurationMinutes);

    [Fact]
    public async Task APreviewSaysWhatWouldChangeAndStoresNothing()
    {
        var client = await GeneratedAsync("preview-minutes@example.com");
        var before = await StoredAsync();

        var preview = await OkAsync(await client.PostAsJsonAsync(PreviewUrl, new { minutes = 40 }));

        Assert.Equal(2, preview.GetProperty("fromWeek").GetInt32());
        Assert.True(preview.GetProperty("updatedSessions").GetInt32() > 0);
        Assert.True(preview.GetProperty("setsAfter").GetInt32() < preview.GetProperty("setsBefore").GetInt32());
        Assert.True(preview.GetProperty("longestAfter").GetInt32() <= 40);
        Assert.Equal(before.Select(Content), (await StoredAsync()).Select(Content));
        Assert.Equal(75, await DbAsync(db => db.TrainingPlans.Select(p => p.MaxSessionMinutes).SingleAsync()));
        Assert.Empty(await DbAsync(db => db.PlanAdaptations.ToListAsync()));
    }

    [Fact]
    public async Task TheWeeksNotStartedAreRewrittenInPlace()
    {
        var client = await GeneratedAsync("apply-minutes@example.com");
        var before = await StoredAsync();

        var plan = await OkAsync(await client.PutAsJsonAsync(Url, new { minutes = 40, applyToPendingWeeks = true }));

        Assert.Equal(40, plan.GetProperty("maxSessionMinutes").GetInt32());
        var after = await StoredAsync();
        // The same sessions: nothing duplicated, lost, moved or renamed.
        Assert.Equal(before.Select(Identity), after.Select(Identity));
        Assert.Equal(before.Where(s => s.WeekNumber == 1).Select(Content), after.Where(s => s.WeekNumber == 1).Select(Content));
        var later = after.Where(s => s.WeekNumber >= 2).ToList();
        Assert.All(later, s => Assert.True(s.EstimatedDurationMinutes <= 40, $"{s.Title} {s.EstimatedDurationMinutes}"));
        Assert.True(later.Sum(Sets) < before.Where(s => s.WeekNumber >= 2).Sum(Sets));
        // What the engine first wrote is history and stays.
        Assert.Equal(before.Select(s => s.OriginalPrescriptionJson), after.Select(s => s.OriginalPrescriptionJson));
        var record = Assert.Single(await DbAsync(db => db.PlanAdaptations.AsNoTracking().Where(a => a.Kind == "session_duration").ToListAsync()));
        Assert.Equal(PrescriptionChangeTrace.Read(record.ChangesJson!).Count, record.SessionsChanged);
        Assert.Contains("fromWeek", (await DbAsync(db => db.TrainingMesocycles.AsNoTracking().Select(m => m.RegenerationsJson).SingleAsync()))!);
    }

    [Fact]
    public async Task SendingTheSameChangeAgainChangesNothing_AndItCanBeChangedBack()
    {
        var client = await GeneratedAsync("twice-minutes@example.com");
        var original = await StoredAsync();
        await OkAsync(await client.PutAsJsonAsync(Url, new { minutes = 40, applyToPendingWeeks = true }));
        var once = await StoredAsync();

        await OkAsync(await client.PutAsJsonAsync(Url, new { minutes = 40, applyToPendingWeeks = true }));

        Assert.Equal(once.Select(Content), (await StoredAsync()).Select(Content));
        Assert.Single(await DbAsync(db => db.PlanAdaptations.Where(a => a.Kind == "session_duration").ToListAsync()));

        await OkAsync(await client.PutAsJsonAsync(Url, new { minutes = 75, applyToPendingWeeks = true }));
        var back = await StoredAsync();
        Assert.Equal(once.Select(Identity), back.Select(Identity));
        // Each block is generated again from its recorded inputs: the old time gives the old plan.
        Assert.Equal(original.Select(Content), back.Select(Content));
        Assert.True(back.Where(s => s.WeekNumber >= 2).Sum(Sets) > once.Where(s => s.WeekNumber >= 2).Sum(Sets));
    }

    [Fact]
    public async Task WithoutAskingForIt_TheWrittenSessionsStay()
    {
        var client = await GeneratedAsync("later-minutes@example.com");
        var before = await StoredAsync();

        await OkAsync(await client.PutAsJsonAsync(Url, new { minutes = 40 }));

        Assert.Equal(before.Select(Content), (await StoredAsync()).Select(Content));
        // Asked afterwards, it is applied.
        await OkAsync(await client.PutAsJsonAsync(Url, new { minutes = 40, applyToPendingWeeks = true }));
        Assert.All((await StoredAsync()).Where(s => s.WeekNumber >= 2), s => Assert.True(s.EstimatedDurationMinutes <= 40));
    }

    [Fact]
    public async Task AWeekWithSomethingLoggedOrBeingTrainedStays()
    {
        var (_, client, week) = await StartPlanAsync("started-minutes@example.com");
        var before = await StoredAsync();
        var logged = week.GetProperty("sessions").EnumerateArray().First();
        var log = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{logged.GetProperty("id").GetString()}/log",
            new { outcome = "Completed", sets = CompleteSets(logged) });
        Assert.True(log.IsSuccessStatusCode, await log.Content.ReadAsStringAsync());
        // A session of week three is being trained on the phone, ahead of time.
        var training = before.First(s => s.WeekNumber == 3).Id;
        var written = await StoredAsync();

        var preview = await OkAsync(await client.PostAsJsonAsync(PreviewUrl, new { minutes = 40, startedSessionIds = new[] { training } }));
        Assert.Equal(4, preview.GetProperty("fromWeek").GetInt32());
        await OkAsync(await client.PutAsJsonAsync(Url, new { minutes = 40, applyToPendingWeeks = true, startedSessionIds = new[] { training } }));

        var after = await StoredAsync();
        Assert.Equal(written.Where(s => s.WeekNumber <= 3).Select(Content), after.Where(s => s.WeekNumber <= 3).Select(Content));
        Assert.Equal(written.Where(s => s.WeekNumber <= 3).Select(s => s.Status), after.Where(s => s.WeekNumber <= 3).Select(s => s.Status));
        Assert.All(after.Where(s => s.WeekNumber >= 4), s => Assert.True(s.EstimatedDurationMinutes <= 40));
    }

    [Fact]
    public async Task ASessionTheUserEditedByHandIsKeptAsTheyLeftIt()
    {
        var client = await GeneratedAsync("edited-minutes@example.com");
        var edited = (await StoredAsync()).First(s => s.WeekNumber == 2);
        var exercises = PrescriptionJson.Read(edited.PrescriptionJson).Select(e => new
        {
            exerciseId = e.ExerciseId, sets = 5, minRepetitions = e.MinRepetitions, maxRepetitions = e.MaxRepetitions,
            targetRir = e.TargetRepetitionsInReserve, restSeconds = e.RestSeconds
        }).ToList();
        var response = await client.PutAsJsonAsync($"/api/v1/plans/current/sessions/{edited.Id}/exercises", new { exercises });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var mine = (await StoredAsync()).Single(s => s.Id == edited.Id);

        var preview = await OkAsync(await client.PostAsJsonAsync(PreviewUrl, new { minutes = 40 }));
        Assert.Equal(1, preview.GetProperty("keptSessions").GetInt32());
        await OkAsync(await client.PutAsJsonAsync(Url, new { minutes = 40, applyToPendingWeeks = true }));

        Assert.Equal(mine.PrescriptionJson, (await StoredAsync()).Single(s => s.Id == edited.Id).PrescriptionJson);
    }

    [Fact]
    public async Task APlanWithoutCalendarKeepsTheWeeksReached()
    {
        var (_, client, week) = await StartPlanAsync("sequence-minutes@example.com", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 8, schedulingMode = "Sequence", sessionsPerPeriod = 4,
            maxSessionMinutes = 75, availableEquipment = Array.Empty<string>(), excludedExerciseIds = Array.Empty<string>()
        });
        var before = await StoredAsync();

        // Nothing done yet: without dates no week has started by itself.
        Assert.Equal(1, (await OkAsync(await client.PostAsJsonAsync(PreviewUrl, new { minutes = 40 }))).GetProperty("fromWeek").GetInt32());

        var first = week.GetProperty("sessions").EnumerateArray().First();
        var log = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{first.GetProperty("id").GetString()}/log",
            new { outcome = "Completed", sets = CompleteSets(first) });
        Assert.True(log.IsSuccessStatusCode, await log.Content.ReadAsStringAsync());
        var written = await StoredAsync();
        await OkAsync(await client.PutAsJsonAsync(Url, new { minutes = 40, applyToPendingWeeks = true }));

        var after = await StoredAsync();
        Assert.Equal(before.Select(Identity), after.Select(Identity));
        Assert.Equal(written.Where(s => s.WeekNumber == 1).Select(Content), after.Where(s => s.WeekNumber == 1).Select(Content));
        Assert.All(after.Where(s => s.WeekNumber >= 2), s => Assert.True(s.EstimatedDurationMinutes <= 40));
    }

    [Fact]
    public async Task ABlockStoredWithoutItsInputsCanStillBeAdjusted()
    {
        var client = await GeneratedAsync("old-minutes@example.com");
        var before = await StoredAsync();
        await DbAsync(db => db.TrainingMesocycles.ExecuteUpdateAsync(set => set
            .SetProperty(m => m.GenerationSnapshotJson, (string?)null).SetProperty(m => m.SnapshotSchemaVersion, (int?)null)
            .SetProperty(m => m.EngineVersion, (string?)null).SetProperty(m => m.CatalogFingerprint, (string?)null)
            .SetProperty(m => m.GeneratedAt, (DateTimeOffset?)null)));

        await OkAsync(await client.PutAsJsonAsync(Url, new { minutes = 40, applyToPendingWeeks = true }));

        var after = await StoredAsync();
        Assert.Equal(before.Select(Identity), after.Select(Identity));
        Assert.All(after.Where(s => s.WeekNumber >= 2), s => Assert.True(s.EstimatedDurationMinutes <= 40));
    }

    [Fact]
    public async Task AManualPlanIsNeverTouched()
    {
        var client = ClientFor(await AddUserAsync("manual-minutes@example.com"));
        var manual = await client.PostAsJsonAsync("/api/v1/plans/manual", new
        {
            name = "Mío", totalWeeks = 4,
            days = new[] { new { day = "Monday", title = "A", exercises = new[] { new { exerciseId = "squat", sets = 3, minRepetitions = 5, maxRepetitions = 8, restSeconds = 120 } } } }
        });
        Assert.True(manual.IsSuccessStatusCode, await manual.Content.ReadAsStringAsync());
        var before = await StoredAsync();

        foreach (var response in new[]
                 {
                     await client.PostAsJsonAsync(PreviewUrl, new { minutes = 40 }),
                     await client.PutAsJsonAsync(Url, new { minutes = 40, applyToPendingWeeks = true })
                 })
            Assert.False(response.IsSuccessStatusCode);

        Assert.Equal(before.Select(Content), (await StoredAsync()).Select(Content));
    }
}
