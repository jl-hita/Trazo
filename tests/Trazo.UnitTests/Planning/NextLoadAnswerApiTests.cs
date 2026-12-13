using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Planning;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The next weight somebody is asked for, through the API as it runs (nothing is declared): when it is asked, what an answer does in a
/// plan the person wrote, and that without one nothing is recommended (decision D-P14).
/// </summary>
public abstract class NextLoadAnswerScenarios(string? postgres) : LoadRecommendationBase(postgres)
{
    protected override bool DeclaresLoads => false;

    private async Task<JsonElement> LogWithAnswersAsync(Account account, int session, params object[] answers)
    {
        Clock.Advance(TimeSpan.FromMinutes(5));
        var response = await account.Client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{account.Sessions[session]}/log", new
        {
            outcome = "Completed", performedAt = Clock.GetUtcNow(),
            sets = Enumerable.Range(1, 4).Select(n => new
            {
                exerciseId = Bench, setNumber = n, weightKg = 60m, repetitions = 10, rir = 2, completed = true
            }).ToArray(),
            loadAnswers = answers
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Clock.Advance(TimeSpan.FromMinutes(5));
        return await JsonAsync(response);
    }

    private static object Answer(decimal? next, string direction = "heavier", decimal from = 60m, string? exercise = Bench) =>
        new { exerciseId = exercise, fromKg = from, direction, nextKg = next };

    /// <summary>What the card of the next session says of the last time; only the week and this view carry it.</summary>
    private async Task<JsonElement> LastTimeAsync(Account account, int session)
    {
        var next = (await JsonAsync(await account.Client.GetAsync("/api/v1/plans/current/next"))).GetProperty("session");
        Assert.Equal(account.Sessions[session], next.GetProperty("id").GetGuid());
        return next.GetProperty("exercises")[0].GetProperty("lastPerformance");
    }

    private static JsonElement? Object(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object ? v : null;

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private Task<List<string?>> StoredAnswersAsync(Account account) => InDbAsync(db =>
        db.WorkoutLogs.AsNoTracking().Where(l => l.UserId == account.User.Id).Select(l => l.LoadAnswersJson).ToListAsync());

    [ScenarioFact]
    public async Task WithoutAnAnswerAPremiumManualPlanGetsNoRecommendation_AndTheCardAsks()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);

        Assert.Empty(await RecommendationsAsync(account.Client));
        Assert.Null(await ShownTargetAsync(account.Client, account.Sessions[2]));
        var last = await LastTimeAsync(account, 2);
        Assert.Equal("next_available", Text(last, "loadGuidance"));
        Assert.Equal(60m, Kg(last, "suggestedLoadKg")); // the load lifted, never another
        var question = last.GetProperty("loadQuestion");
        Assert.Equal((60m, "heavier", 63m, 90m), (Kg(question, "fromKg"), Text(question, "direction"),
            Kg(question, "recommendableKg"), Kg(question, "plausibleKg")));
    }

    [ScenarioFact]
    public async Task AnAnswerSentWithTheWorkoutBecomesARecommendationToAccept()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);

        await LogWithAnswersAsync(account, 2, Answer(62.5m));

        var recommendation = await TheOneAsync(account);
        Assert.Equal(62.5m, Kg(recommendation, "proposedKg"));
        var last = await LastTimeAsync(account, 3);
        Assert.Null(Text(last, "loadGuidance"));
        Assert.Null(Object(last, "loadQuestion"));
        Assert.Equal(60m, Kg(last, "suggestedLoadKg")); // a change is theirs only once accepted
        Assert.True((await AcceptAsync(account.Client, recommendation)).IsSuccessStatusCode);
        Assert.Equal(62.5m, await ShownTargetAsync(account.Client, account.Sessions[3]));
    }

    [ScenarioFact]
    public async Task NotKnowingKeepsTheDirection_AndIsNotAskedAgain()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);

        await LogWithAnswersAsync(account, 2, Answer(null));

        Assert.Empty(await RecommendationsAsync(account.Client));
        var last = await LastTimeAsync(account, 3);
        Assert.Equal("next_available", Text(last, "loadGuidance"));
        Assert.Null(Object(last, "loadQuestion"));
    }

    [ScenarioFact]
    public async Task AnAnswerThatCannotBeNeverStopsTheWorkoutFromBeingSaved()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);

        await LogWithAnswersAsync(account, 2,
            Answer(55m), Answer(132m), Answer(62.5m, "up"), Answer(62.5m, exercise: "squat"), Answer(62.5m, exercise: null));

        Assert.All(await StoredAnswersAsync(account), Assert.Null);
        Assert.NotNull(Object(await LastTimeAsync(account, 3), "loadQuestion"));
    }

    /// <summary>The same press twice a week, a volume day and a heavy day, with a load of its own each (INC-090).</summary>
    [ScenarioFact]
    public async Task TheHeavyDayOfTheSameExerciseKeepsTheAnswerOfTheOther()
    {
        var user = await AddUserAsync("ana@example.com", subscribed: true, healthConsent: true);
        var client = ClientFor(user);
        var days = new[] { ("Monday", "A", 6, 10), ("Tuesday", "B", 3, 5), ("Wednesday", "C", 6, 10) };
        var created = await client.PostAsJsonAsync("/api/v1/plans/manual", new
        {
            name = "Press", totalWeeks = 6, days = days.Select(d => new
            {
                day = d.Item1, title = d.Item2,
                exercises = new[] { new { exerciseId = Bench, sets = 4, minRepetitions = d.Item3, maxRepetitions = d.Item4, targetRir = 2 } }
            }).ToArray()
        });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var planId = (await JsonAsync(await client.GetAsync("/api/v1/plans/current"))).GetProperty("id").GetGuid();
        var account = new Account(user, client, planId, await InDbAsync(db => db.PlannedSessions.AsNoTracking()
            .Where(s => s.PlanId == planId).OrderBy(s => s.SequenceIndex).Select(s => s.Id).ToListAsync()));
        await LogAsync(client, account.Sessions[0]);
        await LogAsync(client, account.Sessions[1], kg: 80m, reps: 4);
        await LogAsync(client, account.Sessions[2]);
        await LogWithAnswersAsync(account, 3, Answer(62.5m));
        Assert.Equal(62.5m, Kg(await TheOneAsync(account), "proposedKg"));

        await LogAsync(client, account.Sessions[4], kg: 80m, reps: 4);

        Assert.Equal(62.5m, Kg(await TheOneAsync(account), "proposedKg"));
        Assert.Null(Object(await LastTimeAsync(account, 5), "loadQuestion"));
    }

    [ScenarioFact]
    public async Task UndoingTheWorkoutTakesItsAnswerAway()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        await LogWithAnswersAsync(account, 2, Answer(62.5m));
        Assert.Single(await RecommendationsAsync(account.Client));

        var undone = await account.Client.DeleteAsync($"/api/v1/plans/current/sessions/{account.Sessions[2]}/log");
        Assert.True(undone.IsSuccessStatusCode, await undone.Content.ReadAsStringAsync());

        Assert.Empty(await RecommendationsAsync(account.Client));
        Assert.NotNull(Object(await LastTimeAsync(account, 2), "loadQuestion"));
    }

    [ScenarioFact]
    public async Task WithoutPremiumNothingIsAskedOfAPlanOfTheirOwn()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        await ExpireAsync(account.User.Id);

        var last = await LastTimeAsync(account, 2);

        Assert.True(last.GetProperty("adviceWithheld").GetBoolean());
        Assert.Null(Object(last, "loadQuestion"));
    }

    [ScenarioFact]
    public async Task PainLeavesNothingToAsk()
    {
        var account = await StartAsync();
        await LogAsync(account.Client, account.Sessions[0]);
        await LogAsync(account.Client, account.Sessions[1], pain: true);

        var last = await LastTimeAsync(account, 2);

        Assert.Null(Text(last, "loadGuidance"));
        Assert.Null(Object(last, "loadQuestion"));
    }

    [ScenarioFact]
    public async Task TheAnswerIsExportedWithTheAccount()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        await LogWithAnswersAsync(account, 2, Answer(62.5m));
        if (!OnPostgres) CreateTheOtherTables(); // the export reads every table of the account

        var export = await account.Client.GetAsync("/api/v1/account/export");

        Assert.True(export.IsSuccessStatusCode, await export.Content.ReadAsStringAsync());
        Assert.Contains("\"nextKg\":62.5", (await export.Content.ReadAsStringAsync()).Replace(" ", "").Replace("\r", "").Replace("\n", ""));
    }
}

public sealed class NextLoadAnswerApiTests() : NextLoadAnswerScenarios(null);

/// <summary>The same scenarios on a real PostgreSQL with the real migrations (CI job "postgres").</summary>
[Trait("Category", "Postgres")]
public sealed class PostgresNextLoadAnswerApiTests() : NextLoadAnswerScenarios(PostgresSettings.ConnectionString);
