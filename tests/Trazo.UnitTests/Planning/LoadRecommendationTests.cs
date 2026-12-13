using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Domain.Billing;
using Trazo.Domain.Identity;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>A clock the scenario moves, so that what happened after an acceptance really is later than it.</summary>
public sealed class SteppedClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>Plans, workouts and requests the load recommendation scenarios share.</summary>
public abstract class LoadRecommendationBase : PlansApiBase
{
    protected const string Bench = "bench-press";
    protected readonly SteppedClock Clock;

    protected LoadRecommendationBase(string? postgres) : this(postgres, new SteppedClock(Now)) { }

    private LoadRecommendationBase(string? postgres, SteppedClock clock) : base(enforced: true, postgres, clock) => Clock = clock;

    protected sealed record Account(TrazoUser User, HttpClient Client, Guid PlanId, List<Guid> Sessions);

    private static object Exercise(string id = Bench, int min = 6, int max = 10) =>
        new { exerciseId = id, sets = 4, minRepetitions = min, maxRepetitions = max, targetRir = 2 };

    /// <summary>Three days of the same press, so the next time of it is always the next session.</summary>
    protected static object ThreeDays(string? mode = null, string exercise = Bench, int min = 6, int max = 10, string name = "Press") => new
    {
        name, totalWeeks = 6, schedulingMode = mode, days = new[] { ("Monday", "A"), ("Tuesday", "B"), ("Wednesday", "C") }
            .Select(d => new { day = mode == "Sequence" ? null : d.Item1, title = d.Item2, exercises = new[] { Exercise(exercise, min, max) } })
            .ToArray()
    };

    protected async Task<Account> StartAsync(string email = "ana@example.com", string? mode = null, bool healthConsent = true)
    {
        var user = await AddUserAsync(email, subscribed: true, healthConsent: healthConsent);
        var client = ClientFor(user);
        var created = await client.PostAsJsonAsync("/api/v1/plans/manual", ThreeDays(mode));
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var planId = (await JsonAsync(await client.GetAsync("/api/v1/plans/current"))).GetProperty("id").GetGuid();
        return new(user, client, planId, await InDbAsync(db => db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == planId)
            .OrderBy(s => s.SequenceIndex).Select(s => s.Id).ToListAsync()));
    }

    protected async Task<T> InDbAsync<T>(Func<TrazoDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    protected async Task<HttpResponseMessage> SendLogAsync(
        HttpClient client, Guid session, decimal kg = 60m, int reps = 10, bool pain = false, string exercise = Bench)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session}/log", new
        {
            outcome = "Completed", performedAt = Clock.GetUtcNow(),
            sets = Enumerable.Range(1, 4).Select(n => new
            {
                exerciseId = exercise, setNumber = n, weightKg = kg, repetitions = reps, rir = 2, completed = true, painReported = pain && n == 1
            }).ToArray()
        });
        return response;
    }

    protected async Task<JsonElement> LogAsync(
        HttpClient client, Guid session, decimal kg = 60m, int reps = 10, bool pain = false, string exercise = Bench)
    {
        Clock.Advance(TimeSpan.FromMinutes(5));
        var response = await SendLogAsync(client, session, kg, reps, pain, exercise);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Clock.Advance(TimeSpan.FromMinutes(5));
        return await JsonAsync(response);
    }

    /// <summary>Two sessions at the top of the range: the progression proposes more for the third.</summary>
    protected async Task EarnAnIncreaseAsync(Account account)
    {
        await LogAsync(account.Client, account.Sessions[0]);
        await LogAsync(account.Client, account.Sessions[1]);
    }

    protected static async Task<List<JsonElement>> RecommendationsAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/plans/current/load-recommendations");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await JsonAsync(response)).GetProperty("items").EnumerateArray().ToList();
    }

    protected async Task<JsonElement> TheOneAsync(Account account) => Assert.Single(await RecommendationsAsync(account.Client));

    protected static decimal Kg(JsonElement element, string name) => element.GetProperty(name).GetDecimal();

    protected static Task<HttpResponseMessage> AcceptAsync(
        HttpClient client, JsonElement recommendation, decimal? kg = null, Guid? requestId = null) =>
        client.PostAsJsonAsync($"/api/v1/plans/current/load-recommendations/{recommendation.GetProperty("id").GetString()}/accept", new
        {
            clientRequestId = requestId ?? Guid.NewGuid(), sessionId = recommendation.GetProperty("sessionId").GetGuid(),
            exerciseId = recommendation.GetProperty("exerciseId").GetString(), loadKg = kg ?? Kg(recommendation, "proposedKg")
        });

    protected static Task<HttpResponseMessage> DismissAsync(HttpClient client, JsonElement recommendation) =>
        client.PostAsJsonAsync($"/api/v1/plans/current/load-recommendations/{recommendation.GetProperty("id").GetString()}/dismiss", new
        {
            sessionId = recommendation.GetProperty("sessionId").GetGuid(), exerciseId = recommendation.GetProperty("exerciseId").GetString()
        });

    protected static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"{(int)response.StatusCode}: {body}");
        Assert.Contains($"\"{code}\"", body);
    }

    protected Task<Dictionary<Guid, (string Json, int Version, PlannedSessionStatus Status)>> StoredAsync(Guid planId) => InDbAsync(async db =>
        (await db.PlannedSessions.AsNoTracking().Where(s => s.PlanId == planId).ToListAsync())
        .ToDictionary(s => s.Id, s => (s.PrescriptionJson, s.Version, s.Status)));

    protected Task<List<PlanAdaptation>> RowsAsync(Guid planId, string kind) =>
        InDbAsync(db => db.PlanAdaptations.AsNoTracking().Where(a => a.PlanId == planId && a.Kind == kind).ToListAsync());

    protected async Task<JsonElement> ExerciseOfAsync(HttpClient client, Guid session)
    {
        var view = await JsonAsync(await client.GetAsync($"/api/v1/plans/sessions/{session}"));
        return view.GetProperty("exercises")[0];
    }

    /// <summary>The target load the app is shown for a session; null when none.</summary>
    protected async Task<decimal?> ShownTargetAsync(HttpClient client, Guid session) =>
        (await ExerciseOfAsync(client, session)).GetProperty("targetLoadKg") is { ValueKind: JsonValueKind.Number } load ? load.GetDecimal() : null;

    protected Task ExpireAsync(Guid userId) => InDbAsync(async db =>
    {
        var subscription = await db.Subscriptions.SingleAsync(x => x.UserId == userId);
        subscription.Status = SubscriptionStatus.Expired;
        subscription.ExpiresAt = Clock.GetUtcNow().AddSeconds(-1);
        return await db.SaveChangesAsync();
    });

    protected void CreateTheOtherTables()
    {
        var options = new DbContextOptionsBuilder<TrazoDbContext>().UseSqlite(_fixture.ConnectionString)
            .ReplaceService<IModelCustomizer, PlanSqliteCustomizer>().Options;
        using var db = new TrazoDbContext(options);
        var script = db.GetService<IRelationalDatabaseCreator>().GenerateCreateScript();
        foreach (var statement in script.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                     .Where(s => s.StartsWith("CREATE", StringComparison.Ordinal)))
            try { db.Database.ExecuteSqlRaw(statement.Replace("{", "{{").Replace("}", "}}")); }
            catch (Microsoft.Data.Sqlite.SqliteException) { } // already there
    }
}

/// <summary>Offering, accepting, dismissing and protecting load recommendations of a plan the user wrote.</summary>
public abstract class LoadRecommendationScenarios(string? postgres) : LoadRecommendationBase(postgres)
{

    /// <summary>
    /// A session done ahead of another one: nothing is offered for the one left behind, although it is still pending (and is the
    /// next one the app shows). The program order, not the date, says what is still ahead (docs/load-recommendations.md, C-4).
    /// </summary>
    [ScenarioTheory]
    [InlineData(null)]
    [InlineData("Sequence")]
    public async Task ASessionLeftBehindGetsNoRecommendation_TheOneAfterTheFurthestDoneDoes(string? mode)
    {
        var account = await StartAsync(mode: mode);
        await LogAsync(account.Client, account.Sessions[0]);
        await LogAsync(account.Client, account.Sessions[2]);

        var recommendation = await TheOneAsync(account);
        Assert.Equal(account.Sessions[3], recommendation.GetProperty("sessionId").GetGuid());

        // Done afterwards, the one left behind is the latest evidence, and what follows still starts after the furthest one.
        await LogAsync(account.Client, account.Sessions[1]);
        Assert.Equal(account.Sessions[3], (await TheOneAsync(account)).GetProperty("sessionId").GetGuid());
    }

    [ScenarioTheory]
    [InlineData(null)]
    [InlineData("Sequence")]
    public async Task AcceptingWritesTheLoadIntoTheNextSessionOnly_WithItsTrace(string? mode)
    {
        var account = await StartAsync(mode: mode);
        await EarnAnIncreaseAsync(account);
        var recommendation = await TheOneAsync(account);
        Assert.Equal("increase", recommendation.GetProperty("action").GetString());
        Assert.Equal(account.Sessions[2], recommendation.GetProperty("sessionId").GetGuid());
        Assert.Equal(60m, Kg(recommendation, "lastUsedKg"));
        Assert.True(Kg(recommendation, "proposedKg") > 60m);
        Assert.Equal(JsonValueKind.Null, recommendation.GetProperty("currentTargetKg").ValueKind);
        var before = await StoredAsync(account.PlanId);

        var response = await AcceptAsync(account.Client, recommendation);

        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var accepted = await JsonAsync(response);
        Assert.Equal(Kg(recommendation, "proposedKg"), Kg(accepted, "appliedKg"));
        Assert.Equal(1, accepted.GetProperty("sessionsChanged").GetInt32());
        var after = await StoredAsync(account.PlanId);
        // Only the next session changed; the registered ones and the later ones are the same text and version.
        Assert.Equal([account.Sessions[2]], after.Keys.Where(id => after[id] != before[id]).ToArray());
        Assert.Equal(Kg(recommendation, "proposedKg"), await ShownTargetAsync(account.Client, account.Sessions[2]));
        Assert.Null(await ShownTargetAsync(account.Client, account.Sessions[3]));
        var row = Assert.Single(await RowsAsync(account.PlanId, "user_accepted_load"));
        Assert.Equal(PrescriptionSources.User, row.Source);
        Assert.Null(row.EngineVersion);
        Assert.Null(row.WorkoutLogId);
        Assert.Contains("\"before\"", row.ChangesJson);
        Assert.Contains("\"proposedKg\"", row.ChangesJson);
        Assert.Equal("Manual", (await JsonAsync(await account.Client.GetAsync("/api/v1/plans/current"))).GetProperty("origin").GetString());
        Assert.Empty(await RecommendationsAsync(account.Client)); // answered
    }

    [ScenarioFact]
    public async Task AnEditedValueIsTheOneSaved_AndTheProposalIsKeptBesideIt()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var recommendation = await TheOneAsync(account);

        Assert.True((await AcceptAsync(account.Client, recommendation, kg: 61m)).IsSuccessStatusCode);

        Assert.Equal(61m, await ShownTargetAsync(account.Client, account.Sessions[2]));
        var row = Assert.Single(await RowsAsync(account.PlanId, "user_accepted_load"));
        var stored = JsonDocument.Parse(row.ChangesJson!).RootElement.GetProperty("recommendation");
        Assert.Equal(61m, Kg(stored, "acceptedKg"));
        Assert.Equal(Kg(recommendation, "proposedKg"), Kg(stored, "proposedKg"));
        Assert.Empty(await RecommendationsAsync(account.Client)); // the edited value is the answer: the proposal is not repeated
    }

    [ScenarioTheory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1000.5)]
    [InlineData(62.555)]
    public async Task AnImpossibleLoadIsRefused(double kg)
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var before = await StoredAsync(account.PlanId);

        await AssertProblemAsync(await AcceptAsync(account.Client, await TheOneAsync(account), kg: (decimal)kg), HttpStatusCode.BadRequest, "invalid_request");

        Assert.Equal(before, await StoredAsync(account.PlanId));
    }

    [ScenarioFact]
    public async Task WithoutPremiumNothingIsOfferedNorAccepted_AlsoWhenItLapsesWithTheSheetOpen()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        await ExpireAsync(account.User.Id);
        var before = await StoredAsync(account.PlanId);

        var view = await JsonAsync(await account.Client.GetAsync("/api/v1/plans/current/load-recommendations"));
        Assert.True(view.GetProperty("locked").GetBoolean());
        Assert.Empty(view.GetProperty("items").EnumerateArray());
        await AssertProblemAsync(await AcceptAsync(account.Client, seen), HttpStatusCode.PaymentRequired, "premium_required");
        await AssertProblemAsync(await DismissAsync(account.Client, seen), HttpStatusCode.PaymentRequired, "premium_required");
        Assert.Equal(before, await StoredAsync(account.PlanId));
    }

    [ScenarioFact]
    public async Task AnotherWorkoutMakesTheRecommendationOutdated()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        await LogAsync(account.Client, account.Sessions[2]);
        var before = await StoredAsync(account.PlanId);

        await AssertProblemAsync(await AcceptAsync(account.Client, seen), HttpStatusCode.Conflict, "recommendation_outdated");

        Assert.Equal(before, await StoredAsync(account.PlanId));
        Assert.Empty(await RowsAsync(account.PlanId, "user_accepted_load"));
    }

    [ScenarioFact]
    public async Task AChangeOfThePlanFromAnotherDeviceMakesItOutdated_AndIsNotOverwritten()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        Assert.True((await account.Client.PutAsJsonAsync("/api/v1/plans/current/manual", ThreeDays(min: 5, max: 8))).IsSuccessStatusCode);
        var before = await StoredAsync(account.PlanId);

        var response = await AcceptAsync(account.Client, seen);

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.Conflict });
        Assert.Equal(before, await StoredAsync(account.PlanId));
    }

    [ScenarioFact]
    public async Task TheSameRequestAgainReturnsTheFirstResult_AndTheSameIdWithOtherContentIsAConflict()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var recommendation = await TheOneAsync(account);
        var request = Guid.NewGuid();
        var first = await JsonAsync(await AcceptAsync(account.Client, recommendation, requestId: request));
        var stored = await StoredAsync(account.PlanId);

        // The answer was lost: the app sends it again, even after Premium lapsed.
        await ExpireAsync(account.User.Id);
        var again = await AcceptAsync(account.Client, recommendation, requestId: request);

        Assert.True(again.IsSuccessStatusCode, await again.Content.ReadAsStringAsync());
        var repeated = await JsonAsync(again);
        Assert.True(repeated.GetProperty("replayed").GetBoolean());
        Assert.Equal(Kg(first, "appliedKg"), Kg(repeated, "appliedKg"));
        Assert.Equal(stored, await StoredAsync(account.PlanId));
        Assert.Single(await RowsAsync(account.PlanId, "user_accepted_load"));
        await AssertProblemAsync(await AcceptAsync(account.Client, recommendation, kg: 61m, requestId: request), HttpStatusCode.Conflict, "request_id_reused");
    }

    [ScenarioFact]
    public async Task NobodyAnswersForAnotherUser_ForAnotherSession_OrForAnotherExercise()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        var other = await StartAsync("bob@example.com");
        var request = Guid.NewGuid();
        var before = await StoredAsync(account.PlanId);

        await AssertProblemAsync(await AcceptAsync(other.Client, seen), HttpStatusCode.NotFound, "session_not_found");
        await AssertProblemAsync(await account.Client.PostAsJsonAsync(
            $"/api/v1/plans/current/load-recommendations/{seen.GetProperty("id").GetString()}/accept",
            new { clientRequestId = Guid.NewGuid(), sessionId = account.Sessions[3], exerciseId = Bench, loadKg = 62.5m }),
            HttpStatusCode.Conflict, "recommendation_outdated");
        await AssertProblemAsync(await account.Client.PostAsJsonAsync(
            $"/api/v1/plans/current/load-recommendations/{seen.GetProperty("id").GetString()}/accept",
            new { clientRequestId = Guid.NewGuid(), sessionId = account.Sessions[2], exerciseId = "squat", loadKg = 62.5m }),
            HttpStatusCode.Conflict, "recommendation_outdated");
        Assert.Equal(before, await StoredAsync(account.PlanId));

        // Somebody else's request identifier tells them nothing.
        Assert.True((await AcceptAsync(account.Client, seen, requestId: request)).IsSuccessStatusCode);
        await AssertProblemAsync(await AcceptAsync(other.Client, seen, requestId: request), HttpStatusCode.Conflict, "request_id_reused");
        Assert.Equal(HttpStatusCode.Unauthorized, (await AcceptAsync(ClientFor(null), seen)).StatusCode);
    }

    [ScenarioFact]
    public async Task AGeneratedPlanHasNoRecommendationsToAccept()
    {
        var user = await AddUserAsync("gen@example.com", subscribed: true);
        var client = ClientFor(user);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/plans", Profile())).StatusCode);

        Assert.Empty(await RecommendationsAsync(client));
        await AssertProblemAsync(await client.PostAsJsonAsync("/api/v1/plans/current/load-recommendations/x/accept",
            new { clientRequestId = Guid.NewGuid(), sessionId = Guid.NewGuid(), exerciseId = Bench, loadKg = 60m }),
            HttpStatusCode.BadRequest, "not_allowed");
    }

    [ScenarioFact]
    public async Task NotNowIsRemembered_UntilTheDataBehindItChange()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        var before = await StoredAsync(account.PlanId);

        Assert.Equal(HttpStatusCode.NoContent, (await DismissAsync(account.Client, seen)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await DismissAsync(account.Client, seen)).StatusCode); // repeated: harmless

        Assert.Empty(await RecommendationsAsync(account.Client));
        Assert.Equal(before, await StoredAsync(account.PlanId));
        Assert.Single(await RowsAsync(account.PlanId, "user_dismissed_load"));
        // A new workout is new data: what it earns is offered again.
        await LogAsync(account.Client, account.Sessions[2]);
        Assert.NotEqual(seen.GetProperty("id").GetString(), (await TheOneAsync(account)).GetProperty("id").GetString());
    }

    [ScenarioFact]
    public async Task TheFinishScreenTheCardAndTheRecommendationSayTheSameLoad()
    {
        var account = await StartAsync();
        await LogAsync(account.Client, account.Sessions[0]);
        var report = (await LogAsync(account.Client, account.Sessions[1])).GetProperty("adaptation");
        var proposed = Kg(await TheOneAsync(account), "proposedKg");

        Assert.Equal(proposed, Kg(Assert.Single(report.GetProperty("exercises").EnumerateArray()), "nextLoadKg"));
        var week = await JsonAsync(await account.Client.GetAsync("/api/v1/plans/current/week"));
        var card = week.GetProperty("sessions")[2].GetProperty("exercises")[0].GetProperty("lastPerformance");
        // The app fills the fields from the card: it carries what was lifted, never the proposal nobody has accepted yet.
        Assert.True(proposed > 60m);
        Assert.Equal(60m, Kg(card, "suggestedLoadKg"));
        Assert.Equal("repeat", card.GetProperty("suggestionBasis").GetString());
    }

    [ScenarioFact]
    public async Task WithoutTheHealthConsentNothingHeavierIsProposed()
    {
        var account = await StartAsync(healthConsent: false);
        await LogAsync(account.Client, account.Sessions[0]);
        var report = (await LogAsync(account.Client, account.Sessions[1])).GetProperty("adaptation");

        Assert.Empty(await RecommendationsAsync(account.Client));
        var advice = Assert.Single(report.GetProperty("exercises").EnumerateArray());
        Assert.True(advice.GetProperty("nextLoadKg").ValueKind == JsonValueKind.Null || Kg(advice, "nextLoadKg") <= 60m);

        // Given now, what was registered before still says nothing about pain.
        Assert.True((await account.Client.PutAsJsonAsync("/api/v1/account/health-consent", new { consent = true })).IsSuccessStatusCode);
        Assert.Empty(await RecommendationsAsync(account.Client));
    }

    [ScenarioFact]
    public async Task WithdrawingTheConsentTakesTheIncreaseAway_AndHidesTheOneAccepted()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);

        Assert.True((await account.Client.PutAsJsonAsync("/api/v1/account/health-consent", new { consent = false })).IsSuccessStatusCode);

        Assert.Empty(await RecommendationsAsync(account.Client));
        Assert.Null(await ShownTargetAsync(account.Client, account.Sessions[2]));
        Assert.Contains("acceptedLoad", (await StoredAsync(account.PlanId))[account.Sessions[2]].Json); // hidden, not deleted
    }

    [ScenarioFact]
    public async Task ALongBreakLeavesNothingToRecommend()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        Assert.Single(await RecommendationsAsync(account.Client));
        Clock.Advance(TimeSpan.FromDays(120));
        await InDbAsync(async db =>
        {
            var subscription = await db.Subscriptions.SingleAsync(x => x.UserId == account.User.Id);
            subscription.ExpiresAt = Clock.GetUtcNow().AddDays(30);
            return await db.SaveChangesAsync();
        });
        var client = ClientFor(account.User);

        Assert.Empty(await RecommendationsAsync(client));
    }

    [ScenarioFact]
    public async Task PainTakesTheIncreaseAway_AndAnEditedValueAboveWhatWasFineIsRefused()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        await LogAsync(account.Client, account.Sessions[2], pain: true);

        Assert.DoesNotContain(await RecommendationsAsync(account.Client), r => r.GetProperty("action").GetString() == "increase");
        await AssertProblemAsync(await AcceptAsync(account.Client, seen), HttpStatusCode.Conflict, "recommendation_outdated");
    }

    [ScenarioFact]
    public async Task AnAcceptedIncreaseIsHiddenAfterPain_AndComesBackOnlyOnceItIsSafeAgain()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);
        var accepted = Kg(seen, "proposedKg");
        Assert.Equal(accepted, await ShownTargetAsync(account.Client, account.Sessions[2]));

        // A later session hurts: the one that holds the accepted load is still pending.
        await LogAsync(account.Client, account.Sessions[3], pain: true);

        Assert.Null(await ShownTargetAsync(account.Client, account.Sessions[2]));
        Assert.Contains("acceptedLoad", (await StoredAsync(account.PlanId))[account.Sessions[2]].Json);

        // Saying it is gone is not enough on its own: the data are read again, and nothing clean was done since.
        var hold = (await JsonAsync(await account.Client.GetAsync("/api/v1/plans/pain-holds"))).EnumerateArray().ToList();
        foreach (var item in hold)
            Assert.True((await account.Client.PostAsync($"/api/v1/plans/pain-holds/{item.GetProperty("id").GetGuid()}/resolve", null)).IsSuccessStatusCode);
        Assert.Null(await ShownTargetAsync(account.Client, account.Sessions[2]));
    }

    [ScenarioFact]
    public async Task APauseHidesAnAcceptedIncrease_WithoutDeletingIt()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        Assert.True((await AcceptAsync(account.Client, await TheOneAsync(account))).IsSuccessStatusCode);
        // A pause of the progression, as the engine records it.
        await InDbAsync(async db =>
        {
            db.PlanAdaptations.Add(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = account.PlanId, Kind = "hold_progression", Explanation = "Pausa.",
                AppliedAt = Clock.GetUtcNow(), EvidenceAt = Clock.GetUtcNow()
            });
            return await db.SaveChangesAsync();
        });

        Assert.Null(await ShownTargetAsync(account.Client, account.Sessions[2]));
        Assert.Contains("acceptedLoad", (await StoredAsync(account.PlanId))[account.Sessions[2]].Json);
    }

    [ScenarioTheory]
    [InlineData(null)]
    [InlineData("Sequence")]
    public async Task SavingTheEditorKeepsTheAcceptedLoad_WhileTheExerciseThePlaceAndTheRangeStay(string? mode)
    {
        var account = await StartAsync(mode: mode);
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);
        var accepted = Kg(seen, "proposedKg");
        async Task<List<decimal?>> Targets() => (await StoredAsync(account.PlanId)).Values.Where(s => s.Status == PlannedSessionStatus.Planned)
            .SelectMany(s => Trazo.Application.Planning.PrescriptionJson.Read(s.Json)).Select(e => e.TargetLoadKg).Where(l => l != null).ToList();

        // Saved as it was.
        var saved = await account.Client.PutAsJsonAsync("/api/v1/plans/current/manual", ThreeDays(mode));
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        Assert.Equal([accepted], await Targets());
        var edits = (await RowsAsync(account.PlanId, "user_manual_plan_edit")).Count;
        Assert.True((await account.Client.PutAsJsonAsync("/api/v1/plans/current/manual", ThreeDays(mode))).IsSuccessStatusCode);
        Assert.Equal(edits, (await RowsAsync(account.PlanId, "user_manual_plan_edit")).Count); // nothing changed, nothing recorded
        // A new name of the plan is not a new context either.
        Assert.True((await account.Client.PutAsJsonAsync("/api/v1/plans/current/manual", ThreeDays(mode, name: "Otro"))).IsSuccessStatusCode);
        Assert.Equal([accepted], await Targets());

        // Another range: the load no longer says anything.
        Assert.True((await account.Client.PutAsJsonAsync("/api/v1/plans/current/manual", ThreeDays(mode, min: 3, max: 5))).IsSuccessStatusCode);
        Assert.Empty(await Targets());
    }

    [ScenarioFact]
    public async Task ReplacingTheExerciseLeavesTheAcceptedLoadBehind()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        Assert.True((await AcceptAsync(account.Client, await TheOneAsync(account))).IsSuccessStatusCode);

        Assert.True((await account.Client.PutAsJsonAsync("/api/v1/plans/current/manual", ThreeDays(exercise: "ohp"))).IsSuccessStatusCode);

        Assert.DoesNotContain((await StoredAsync(account.PlanId)).Values.Where(s => s.Status == PlannedSessionStatus.Planned),
            s => s.Json.Contains("acceptedLoad"));
    }

    [ScenarioFact]
    public async Task UndoingTheWorkoutBehindItKeepsWhatTheUserAccepted()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);

        var undone = await account.Client.DeleteAsync($"/api/v1/plans/current/sessions/{account.Sessions[1]}/log");

        Assert.True(undone.IsSuccessStatusCode, await undone.Content.ReadAsStringAsync());
        Assert.Contains("acceptedLoad", (await StoredAsync(account.PlanId))[account.Sessions[2]].Json);
        Assert.Single(await RowsAsync(account.PlanId, "user_accepted_load"));
    }

    [ScenarioFact]
    public async Task TheHistoryShowsItAsTheUsersOwn_NotAsAnAdjustmentOfTrazo()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        var before = await JsonAsync(await account.Client.GetAsync("/api/v1/plans/current/adaptations"));
        Assert.True((await AcceptAsync(account.Client, seen, kg: 61m)).IsSuccessStatusCode);

        var history = await JsonAsync(await account.Client.GetAsync("/api/v1/plans/current/adaptations"));

        Assert.Equal(1, history.GetProperty("acceptedByUser").GetInt32());
        foreach (var counter in new[] { "changes", "sessionsAdjusted", "reviews", "planChanges" })
            Assert.Equal(before.GetProperty(counter).GetInt32(), history.GetProperty(counter).GetInt32());
        var entry = history.GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("kind").GetString() == "user_accepted_load");
        Assert.Equal("Guardaste 61 kg en Press banca (antes no había carga fijada).".Replace("Press banca", entry.GetProperty("exercises")[0].GetProperty("name").GetString()),
            entry.GetProperty("summary").GetString());
        Assert.Contains("TRAZO propuso", entry.GetProperty("explanation").GetString());
    }

    [ScenarioFact]
    public async Task TheSessionsAnOlderAppReadsKeepTheirShape_AndShowTheAcceptedLoadAsATarget()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);
        var older = ClientFor(account.User); // no capability header, no new endpoint

        var exercise = await ExerciseOfAsync(older, account.Sessions[2]);

        Assert.Equal(Kg(seen, "proposedKg"), Kg(exercise, "targetLoadKg"));
        Assert.False(exercise.TryGetProperty("acceptedLoad", out _));
        Assert.True((await older.PutAsJsonAsync("/api/v1/plans/current/manual", ThreeDays())).IsSuccessStatusCode);
        Assert.Contains((await StoredAsync(account.PlanId)).Values, s => s.Json.Contains("acceptedLoad"));
    }

    [ScenarioFact]
    public async Task TheAnswersAreExportedWithTheAccount_AndDeletedWithIt()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        Assert.True((await AcceptAsync(account.Client, await TheOneAsync(account))).IsSuccessStatusCode);
        if (!OnPostgres) CreateTheOtherTables(); // the export reads every table of the account

        var export = await account.Client.GetAsync("/api/v1/account/export");
        Assert.True(export.IsSuccessStatusCode, await export.Content.ReadAsStringAsync());
        Assert.Contains("user_accepted_load", await export.Content.ReadAsStringAsync());

        var deleted = await account.Client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/v1/account")
        {
            Content = JsonContent.Create(new { password = "CorrectHorse1Battery" })
        });
        Assert.True(deleted.IsSuccessStatusCode, await deleted.Content.ReadAsStringAsync());
        Assert.Empty(await RowsAsync(account.PlanId, "user_accepted_load"));
    }

    private Task SetLoadModeAsync(string mode) => InDbAsync(db =>
        db.ExerciseCatalog.Where(e => e.Id == Bench).ExecuteUpdateAsync(u => u.SetProperty(e => e.LoadMode, mode)));

    [ScenarioFact]
    public async Task WithAssistance_ProgressIsLessHelp_AndTheProtectionsReadItThatWayRound()
    {
        await SetLoadModeAsync("Assisted");
        var account = await StartAsync();
        await LogAsync(account.Client, account.Sessions[0], kg: 30m);
        await LogAsync(account.Client, account.Sessions[1], kg: 30m);
        var seen = await TheOneAsync(account);
        Assert.Equal("decrease", seen.GetProperty("action").GetString());
        Assert.Equal("Assisted", seen.GetProperty("loadMode").GetString());
        Assert.True(Kg(seen, "proposedKg") < 30m);
        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);
        Assert.Equal(Kg(seen, "proposedKg"), await ShownTargetAsync(account.Client, account.Sessions[2]));

        await LogAsync(account.Client, account.Sessions[3], kg: 30m, pain: true);

        // Less help than what was last fine is not asked for, and nothing offers less help.
        Assert.Null(await ShownTargetAsync(account.Client, account.Sessions[2]));
        Assert.DoesNotContain(await RecommendationsAsync(account.Client), r => r.GetProperty("action").GetString() == "decrease");
    }

    [ScenarioFact]
    public async Task ABodyweightExerciseHasNoLoadToRecommend_AndAnAddedLoadDoes()
    {
        await SetLoadModeAsync("Bodyweight");
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        Assert.Empty(await RecommendationsAsync(account.Client));

        await SetLoadModeAsync("BodyweightLoadable");
        var other = await StartAsync("bob@example.com");
        await LogAsync(other.Client, other.Sessions[0], kg: 10m);
        await LogAsync(other.Client, other.Sessions[1], kg: 10m);
        var seen = await TheOneAsync(other);
        Assert.Equal("increase", seen.GetProperty("action").GetString());
        Assert.True(Kg(seen, "proposedKg") > 10m);
    }

    [ScenarioFact]
    public async Task AnAcceptedLoadStaysWhenPremiumEnds_AndNothingNewIsProposed()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);

        await ExpireAsync(account.User.Id);

        Assert.Equal(Kg(seen, "proposedKg"), await ShownTargetAsync(account.Client, account.Sessions[2]));
        var week = await JsonAsync(await account.Client.GetAsync("/api/v1/plans/current/week"));
        var card = week.GetProperty("sessions")[2].GetProperty("exercises")[0].GetProperty("lastPerformance");
        Assert.True(card.GetProperty("adviceWithheld").GetBoolean());
        Assert.Equal(JsonValueKind.Null, card.GetProperty("suggestedLoadKg").ValueKind);
        var history = await JsonAsync(await account.Client.GetAsync("/api/v1/plans/current/adaptations"));
        var entry = history.GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("kind").GetString() == "user_accepted_load");
        Assert.DoesNotContain("propuso", entry.GetProperty("explanation").GetString());
    }

    [ScenarioFact]
    public async Task WhileProgressionIsHeld_ALowerLoadIsOffered_AndAValueAboveWhatWasFineIsRefused()
    {
        // Without the health consent nothing may go up; the progression can still call for less.
        var account = await StartAsync(healthConsent: false);
        await LogAsync(account.Client, account.Sessions[0], kg: 60m, reps: 3);
        await LogAsync(account.Client, account.Sessions[1], kg: 60m, reps: 3);
        var seen = await TheOneAsync(account);
        Assert.Equal("decrease", seen.GetProperty("action").GetString());
        Assert.Equal(60m, Kg(seen, "limitKg"));
        var before = await StoredAsync(account.PlanId);

        await AssertProblemAsync(await AcceptAsync(account.Client, seen, kg: 62.5m), HttpStatusCode.BadRequest, "invalid_request");
        Assert.Equal(before, await StoredAsync(account.PlanId));

        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);
        Assert.Equal(Kg(seen, "proposedKg"), await ShownTargetAsync(account.Client, account.Sessions[2]));
    }

    [ScenarioFact]
    public async Task SwappingTheExerciseOfTheSessionDropsTheAcceptedLoad()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        Assert.True((await AcceptAsync(account.Client, await TheOneAsync(account))).IsSuccessStatusCode);
        var url = $"/api/v1/plans/current/sessions/{account.Sessions[2]}/exercises/{Bench}";
        var options = (await JsonAsync(await account.Client.GetAsync($"{url}/alternatives"))).GetProperty("alternatives");
        var replacement = options[0].GetProperty("exerciseId").GetString();

        var swapped = await account.Client.PostAsJsonAsync($"{url}/swap", new { replacementExerciseId = replacement });

        Assert.True(swapped.IsSuccessStatusCode, await swapped.Content.ReadAsStringAsync());
        Assert.Null(await ShownTargetAsync(account.Client, account.Sessions[2]));
    }

    // ------------------------------------------------------------------ what the answers carry, with and without Premium

    /// <summary>Anything in an answer that says what to do next: a proposed load or repetitions, or a basis that is advice.</summary>
    private static List<string> Proposals(JsonElement element, string path = "")
    {
        var found = new List<string>();
        if (element.ValueKind == JsonValueKind.Array)
            foreach (var (item, index) in element.EnumerateArray().Select((x, i) => (x, i)))
                found.AddRange(Proposals(item, $"{path}[{index}]"));
        if (element.ValueKind != JsonValueKind.Object) return found;
        foreach (var property in element.EnumerateObject())
        {
            var at = $"{path}.{property.Name}";
            var value = property.Value;
            if (value.ValueKind != JsonValueKind.Null && property.Name is "suggestedLoadKg" or "nextLoadKg" or "suggestedRepetitions"
                || property.Name == "suggestionBasis" && value.ValueKind == JsonValueKind.String && value.GetString() is not ("recalibrate" or "reference")
                || property.Name == "loadBasis" && value.ValueKind == JsonValueKind.String && !value.GetString()!.StartsWith("Carga que aceptaste"))
                found.Add($"{at}={value}");
            else found.AddRange(Proposals(value, at));
        }
        return found;
    }

    /// <summary>A load the engine wrote into a manual plan before it stopped doing so, with its reason.</summary>
    private Task WriteOldAdviceAsync(Guid session, decimal kg = 61m) => InDbAsync(async db =>
    {
        var row = await db.PlannedSessions.SingleAsync(s => s.Id == session);
        Assert.True(Trazo.Training.TrainingAdaptationPrescriptionAdjuster.TrySetLoad(
            row.PrescriptionJson, Bench, kg, "Según tu último registro: sube la carga.", out var updated, out _));
        row.PrescriptionJson = updated;
        return await db.SaveChangesAsync();
    });

    /// <summary>A load the user had accepted in the session: the only kind of target a plan of theirs asks for.</summary>
    private Task WriteAcceptedAsync(Guid session, decimal kg) => InDbAsync(async db =>
    {
        var row = await db.PlannedSessions.SingleAsync(s => s.Id == session);
        row.PrescriptionJson = Trazo.Application.Planning.AcceptedLoad.Write(
            row.PrescriptionJson, new(Bench, kg, Clock.GetUtcNow(), "earlier"))!;
        return await db.SaveChangesAsync();
    });

    private async Task<Dictionary<string, JsonElement>> EveryReadAsync(Account account)
    {
        var answers = new Dictionary<string, JsonElement>();
        foreach (var url in new[]
                 {
                     "/api/v1/plans/current/week", "/api/v1/plans/current/block", "/api/v1/plans/current/next",
                     $"/api/v1/plans/sessions/{account.Sessions[0]}", $"/api/v1/plans/sessions/{account.Sessions[1]}",
                     $"/api/v1/plans/sessions/{account.Sessions[2]}", "/api/v1/plans/current/adaptations",
                     "/api/v1/plans/current/load-recommendations", "/api/v1/plans/current/recommendations", "/api/v1/plans/current/history"
                 })
        {
            var response = await account.Client.GetAsync(url);
            Assert.True(response.IsSuccessStatusCode, $"{url}: {await response.Content.ReadAsStringAsync()}");
            answers[url] = await JsonAsync(response);
        }
        return answers;
    }

    private object LogBody(Guid requestId) => new
    {
        clientRequestId = requestId, outcome = "Completed", performedAt = Clock.GetUtcNow(),
        sets = Enumerable.Range(1, 4).Select(n => new { exerciseId = Bench, setNumber = n, weightKg = 60m, repetitions = 10, rir = 2, completed = true }).ToArray()
    };

    [ScenarioTheory]
    [InlineData(null)]
    [InlineData("Sequence")]
    public async Task WithoutPremiumNoAnswerCarriesAProposal_PendingOrDone(string? mode)
    {
        var account = await StartAsync(mode: mode);
        await EarnAnIncreaseAsync(account);
        await WriteOldAdviceAsync(account.Sessions[0]); // done
        await WriteOldAdviceAsync(account.Sessions[2]); // pending

        // With Premium they are there, for a done session as for a pending one.
        var premium = await EveryReadAsync(account);
        var week = premium["/api/v1/plans/current/week"].GetProperty("sessions");
        Assert.NotEmpty(Proposals(week[0]));
        Assert.NotEmpty(Proposals(premium[$"/api/v1/plans/sessions/{account.Sessions[0]}"]));
        Assert.NotEmpty(premium["/api/v1/plans/current/load-recommendations"].GetProperty("items").EnumerateArray());

        await ExpireAsync(account.User.Id);
        foreach (var (url, answer) in await EveryReadAsync(account))
            Assert.True(Proposals(answer).Count == 0, $"{url}: {string.Join(", ", Proposals(answer))}");

        // What a write answers with is held to the same: the workout, its retry, a skip and its retry.
        var request = Guid.NewGuid();
        Clock.Advance(TimeSpan.FromMinutes(5));
        var body = LogBody(request);
        var skip = new { reason = "Time" };
        foreach (var url in new[] { "log", "log", "skip", "skip" })
        {
            var session = url == "log" ? account.Sessions[2] : account.Sessions[3];
            var response = await account.Client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session}/{url}", url == "log" ? body : skip);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            var answer = await JsonAsync(response);
            Assert.True(Proposals(answer).Count == 0, $"{url}: {string.Join(", ", Proposals(answer))}");
        }
        // What was done is still told.
        var done = await JsonAsync(await account.Client.GetAsync($"/api/v1/plans/sessions/{account.Sessions[0]}"));
        Assert.Equal(4, done.GetProperty("log").GetProperty("sets").GetArrayLength());
        Assert.True(done.GetProperty("adviceWithheld").GetBoolean());
    }

    [ScenarioFact]
    public async Task AGeneratedPlanWithPremiumKeepsItsProposals_AlsoOnDoneSessions()
    {
        var user = await AddUserAsync("gen2@example.com", subscribed: true);
        var client = ClientFor(user);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/plans", Profile())).StatusCode);
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        var first = week.GetProperty("sessions")[0];
        Clock.Advance(TimeSpan.FromMinutes(5));
        var logged = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{first.GetProperty("id").GetGuid()}/log",
            new { outcome = "Completed", performedAt = Clock.GetUtcNow(), sets = CompleteSets(first) });
        Assert.True(logged.IsSuccessStatusCode, await logged.Content.ReadAsStringAsync());

        var done = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"))).GetProperty("sessions")[0];

        Assert.Contains(Proposals(done), p => p.Contains("suggestedLoadKg"));
        Assert.False(done.GetProperty("adviceWithheld").GetBoolean());
    }

    // ------------------------------------------------------------------ with assistance, in both directions

    private async Task<(Account Account, decimal Accepted)> AcceptLessHelpAsync()
    {
        await SetLoadModeAsync("Assisted");
        var account = await StartAsync();
        await LogAsync(account.Client, account.Sessions[0], kg: 30m);
        await LogAsync(account.Client, account.Sessions[1], kg: 30m);
        var seen = await TheOneAsync(account);
        Assert.Equal("decrease", seen.GetProperty("action").GetString()); // less help is progress
        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);
        Assert.Equal(Kg(seen, "proposedKg"), await ShownTargetAsync(account.Client, account.Sessions[2]));
        return (account, Kg(seen, "proposedKg"));
    }

    private async Task AssertHiddenButKeptAsync(Account account)
    {
        Assert.Null(await ShownTargetAsync(account.Client, account.Sessions[2]));
        Assert.Contains("acceptedLoad", (await StoredAsync(account.PlanId))[account.Sessions[2]].Json);
    }

    [ScenarioFact]
    public async Task MissingTheRangeTimeAfterTimeAsksForMoreHelp_AndALaterGoodTimeBringsTheLoadBack()
    {
        var (account, accepted) = await AcceptLessHelpAsync();

        await LogAsync(account.Client, account.Sessions[3], kg: 30m, reps: 3);
        await LogAsync(account.Client, account.Sessions[4], kg: 30m, reps: 3);
        await AssertHiddenButKeptAsync(account);

        await LogAsync(account.Client, account.Sessions[5], kg: 30m);
        Assert.Equal(accepted, await ShownTargetAsync(account.Client, account.Sessions[2]));
    }

    [ScenarioFact]
    public async Task NeedingMoreHelpThanTheTimeBeforeHidesTheLoad_UntilTheHelpComesDownAgain()
    {
        var (account, accepted) = await AcceptLessHelpAsync();

        await LogAsync(account.Client, account.Sessions[3], kg: 35m);
        await AssertHiddenButKeptAsync(account);

        await LogAsync(account.Client, account.Sessions[4], kg: 30m);
        Assert.Equal(accepted, await ShownTargetAsync(account.Client, account.Sessions[2]));
    }

    [ScenarioTheory]
    [InlineData("External")]
    [InlineData("Assisted")]
    public async Task AfterPainTheLoadComesBack_OnceItIsConfirmedGoneAndSomethingCleanWasDone(string loadMode)
    {
        await SetLoadModeAsync(loadMode);
        var account = await StartAsync();
        var kg = loadMode == "Assisted" ? 30m : 60m;
        await LogAsync(account.Client, account.Sessions[0], kg: kg);
        await LogAsync(account.Client, account.Sessions[1], kg: kg);
        var seen = await TheOneAsync(account);
        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);
        await LogAsync(account.Client, account.Sessions[3], kg: kg, pain: true);
        await AssertHiddenButKeptAsync(account);

        foreach (var hold in (await JsonAsync(await account.Client.GetAsync("/api/v1/plans/pain-holds"))).EnumerateArray())
            Assert.True((await account.Client.PostAsync($"/api/v1/plans/pain-holds/{hold.GetProperty("id").GetGuid()}/resolve", null)).IsSuccessStatusCode);
        await LogAsync(account.Client, account.Sessions[4], kg: kg);

        Assert.Equal(Kg(seen, "proposedKg"), await ShownTargetAsync(account.Client, account.Sessions[2]));
    }

    [ScenarioFact]
    public async Task WhenThePauseEndsTheLoadIsShownAgain()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);
        await InDbAsync(async db =>
        {
            db.PlanAdaptations.Add(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = account.PlanId, Kind = "hold_progression", Explanation = "Pausa.",
                AppliedAt = Clock.GetUtcNow(), EvidenceAt = Clock.GetUtcNow()
            });
            return await db.SaveChangesAsync();
        });
        await AssertHiddenButKeptAsync(account);

        Clock.Advance(TimeSpan.FromDays(8));

        Assert.Equal(Kg(seen, "proposedKg"), await ShownTargetAsync(ClientFor(account.User), account.Sessions[2]));
    }

    // ------------------------------------------------------------------ an accepted load belongs to its session only

    /// <summary>Five sessions of the same press in the first week or cycle, so the week shows the others beside the accepted one.</summary>
    private async Task<Account> StartFiveAsync(string? mode, decimal lifted = 60m)
    {
        var user = await AddUserAsync("five@example.com", subscribed: true);
        var client = ClientFor(user);
        var created = await client.PostAsJsonAsync("/api/v1/plans/manual", new
        {
            name = "Cinco", totalWeeks = 6, schedulingMode = mode,
            days = new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" }.Select(day => new
            {
                day = mode == "Sequence" ? null : day, title = day,
                exercises = new[] { new { exerciseId = Bench, sets = 4, minRepetitions = 6, maxRepetitions = 10, targetRir = 2 } }
            }).ToArray()
        });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var planId = (await JsonAsync(await client.GetAsync("/api/v1/plans/current"))).GetProperty("id").GetGuid();
        var account = new Account(user, client, planId, await InDbAsync(db => db.PlannedSessions.AsNoTracking()
            .Where(s => s.PlanId == planId).OrderBy(s => s.SequenceIndex).Select(s => s.Id).ToListAsync()));
        await LogAsync(client, account.Sessions[0], kg: lifted);
        await LogAsync(client, account.Sessions[1], kg: lifted);
        return account;
    }

    /// <summary>What the card of each session of the week says: its written target and the load it proposes.</summary>
    private static async Task<Dictionary<Guid, (decimal? Target, decimal? Proposed, string? Basis)>> CardsAsync(HttpClient client)
    {
        static decimal? Number(JsonElement element, string name) =>
            element.GetProperty(name) is { ValueKind: JsonValueKind.Number } value ? value.GetDecimal() : null;
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        return week.GetProperty("sessions").EnumerateArray().ToDictionary(s => s.GetProperty("id").GetGuid(), s =>
        {
            var exercise = s.GetProperty("exercises")[0];
            var last = exercise.GetProperty("lastPerformance");
            return last.ValueKind == JsonValueKind.Object
                ? (Number(exercise, "targetLoadKg"), Number(last, "suggestedLoadKg"), last.GetProperty("suggestionBasis").GetString())
                : (Number(exercise, "targetLoadKg"), (decimal?)null, (string?)null);
        });
    }

    [ScenarioTheory]
    [InlineData(null, null)]
    [InlineData(null, 63.0)]
    [InlineData(null, 61.0)]
    [InlineData("Sequence", null)]
    [InlineData("Sequence", 63.0)]
    public async Task UntilTheAcceptedSessionIsDone_TheOthersKeepTheLoadReallyLifted(string? mode, double? edited)
    {
        var account = await StartFiveAsync(mode);
        var seen = await TheOneAsync(account);
        var accepted = edited is { } value ? (decimal)value : Kg(seen, "proposedKg");
        var stored = await StoredAsync(account.PlanId);

        Assert.True((await AcceptAsync(account.Client, seen, kg: accepted)).IsSuccessStatusCode);

        var cards = await CardsAsync(account.Client);
        Assert.Equal((accepted, null, null), cards[account.Sessions[2]]);
        foreach (var other in account.Sessions.Skip(3).Take(2))
        {
            Assert.Equal((null, 60m, "repeat"), cards[other]);
            Assert.Equal(stored[other], (await StoredAsync(account.PlanId))[other]); // and nothing was written in it
        }
        foreach (var done in account.Sessions.Take(2))
            Assert.Equal(60m, cards[done].Proposed);

        // Really lifted now: from here on it is the reference.
        await LogAsync(account.Client, account.Sessions[2], kg: accepted, reps: 8);
        var after = await CardsAsync(account.Client);
        Assert.Equal((null, accepted, "repeat"), after[account.Sessions[3]]);
    }

    [ScenarioFact]
    public async Task AnAcceptedLoadThatIsHiddenIsNotProposedByItsOwnCardEither()
    {
        var account = await StartFiveAsync(null);
        Assert.True((await AcceptAsync(account.Client, await TheOneAsync(account))).IsSuccessStatusCode);
        await InDbAsync(async db =>
        {
            db.PlanAdaptations.Add(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = account.PlanId, Kind = "hold_progression", Explanation = "Pausa.",
                AppliedAt = Clock.GetUtcNow(), EvidenceAt = Clock.GetUtcNow()
            });
            return await db.SaveChangesAsync();
        });

        var cards = await CardsAsync(account.Client);

        foreach (var pending in account.Sessions.Skip(2).Take(3))
            Assert.Equal((null, 60m, "repeat"), cards[pending]);
    }

    [ScenarioFact]
    public async Task WithAssistanceTheOtherSessionsKeepTheHelpReallyUsed()
    {
        await SetLoadModeAsync("Assisted");
        var account = await StartFiveAsync(null, lifted: 30m);
        var seen = await TheOneAsync(account);

        Assert.True((await AcceptAsync(account.Client, seen)).IsSuccessStatusCode);

        var cards = await CardsAsync(account.Client);
        Assert.Equal(Kg(seen, "proposedKg"), cards[account.Sessions[2]].Target);
        Assert.Equal((null, 30m, "repeat"), cards[account.Sessions[3]]);
    }

    // ------------------------------------------------------------------ weights of the history in the language of the request

    [ScenarioTheory]
    [InlineData("es", "61,25", "57,5", "62,5")]
    [InlineData("de", "61,25", "57,5", "62,5")]
    [InlineData("en", "61.25", "57.5", "62.5")]
    public async Task TheHistoryWritesWeightsAsTheLanguageDoes(string language, string saved, string previous, string proposed)
    {
        var account = await StartFiveAsync(null);
        await WriteAcceptedAsync(account.Sessions[2], 57.5m);
        var seen = await TheOneAsync(account);
        Assert.Equal(62.5m, Kg(seen, "proposedKg"));
        Assert.True((await AcceptAsync(account.Client, seen, kg: 61.25m)).IsSuccessStatusCode);
        var client = ClientFor(account.User);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        var history = await JsonAsync(await client.GetAsync("/api/v1/plans/current/adaptations"));
        var entry = history.GetProperty("entries").EnumerateArray().Single(e => e.GetProperty("kind").GetString() == "user_accepted_load");

        var summary = entry.GetProperty("summary").GetString()!;
        Assert.Contains($"{saved} kg", summary);
        Assert.Contains($"{previous} kg", summary);
        Assert.Contains($"{proposed} kg", entry.GetProperty("explanation").GetString());
    }
}

public sealed class LoadRecommendationTests() : LoadRecommendationScenarios(null);

/// <summary>The same scenarios on a real PostgreSQL with the real migrations (CI job "postgres"; needs TRAZO_TEST_POSTGRES).</summary>
[Trait("Category", "Postgres")]
public sealed class PostgresLoadRecommendationTests() : LoadRecommendationScenarios(PostgresSettings.ConnectionString);

/// <summary>
/// Real races, on PostgreSQL only: while one request has read its data and is about to save, another arrives. The test lets the first
/// go on once the database says the second is waiting for the user's lock, so the interleaving is the same every run. Without the lock
/// the second would not wait, and the test would fail.
/// </summary>
[Trait("Category", "Postgres")]
public sealed class PostgresLoadRecommendationRaceTests : LoadRecommendationBase
{
    public PostgresLoadRecommendationRaceTests() : base(PostgresSettings.Configured ? PostgresSettings.ConnectionString : null) { }

    /// <summary>Sends <paramref name="first"/>; when it is about to save, sends <paramref name="second"/> and waits until it is held back.</summary>
    private async Task<(HttpResponseMessage First, HttpResponseMessage Second)> RaceAsync(
        Func<Task<HttpResponseMessage>> first, Func<Task<HttpResponseMessage>> second)
    {
        Task<HttpResponseMessage>? competing = null;
        Race.Arm(async () =>
        {
            competing = Task.Run(second);
            for (var i = 0; i < 200; i++)
            {
                var waiting = await InDbAsync(db => db.Database.SqlQueryRaw<int>(
                    "SELECT count(*)::int AS \"Value\" FROM pg_locks WHERE locktype = 'advisory' AND NOT granted " +
                    "AND database = (SELECT oid FROM pg_database WHERE datname = current_database())").SingleAsync());
                if (waiting > 0) return;
                Assert.False(competing.IsCompleted, "The competing request did not wait for the user's lock.");
                await Task.Delay(50);
            }
            Assert.Fail("The competing request was never seen waiting.");
        });
        var one = await first();
        Assert.NotNull(competing);
        return (one, await competing!);
    }

    [ScenarioFact]
    public async Task AWorkoutRegisteredWhileAcceptingWaits_AndTheAcceptanceHoldsForWhatItRead()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);

        var (accept, log) = await RaceAsync(
            () => AcceptAsync(account.Client, seen),
            () => SendLogAsync(account.Client, account.Sessions[3], kg: 50m));

        Assert.True(accept.IsSuccessStatusCode, await accept.Content.ReadAsStringAsync());
        Assert.True(log.IsSuccessStatusCode, await log.Content.ReadAsStringAsync());
        var stored = await StoredAsync(account.PlanId);
        Assert.Contains("acceptedLoad", stored[account.Sessions[2]].Json);
        Assert.Equal(PlannedSessionStatus.Completed, stored[account.Sessions[3]].Status);
    }

    [ScenarioFact]
    public async Task AcceptingWhileAWorkoutIsBeingSavedWaits_AndFindsTheRecommendationOutdated()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        var before = (await StoredAsync(account.PlanId))[account.Sessions[2]];

        // Another session than the one the load would go to: no row is shared, only the lock can stop it.
        var (log, accept) = await RaceAsync(
            () => SendLogAsync(account.Client, account.Sessions[3], kg: 60m),
            () => AcceptAsync(account.Client, seen));

        Assert.True(log.IsSuccessStatusCode, await log.Content.ReadAsStringAsync());
        await AssertProblemAsync(accept, HttpStatusCode.Conflict, "recommendation_outdated");
        Assert.Equal(before, (await StoredAsync(account.PlanId))[account.Sessions[2]]);
    }

    [ScenarioFact]
    public async Task AnEditOfThePlanWhileAcceptingWaits_AndKeepsWhatWasAccepted()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);

        var (accept, edit) = await RaceAsync(
            () => AcceptAsync(account.Client, seen),
            () => account.Client.PutAsJsonAsync("/api/v1/plans/current/manual", ThreeDays(name: "Otro")));

        Assert.True(accept.IsSuccessStatusCode, await accept.Content.ReadAsStringAsync());
        Assert.True(edit.IsSuccessStatusCode, await edit.Content.ReadAsStringAsync());
        Assert.Single((await StoredAsync(account.PlanId)).Values, s => s.Json.Contains("acceptedLoad"));
    }

    [ScenarioFact]
    public async Task AcceptingWhileThePlanIsBeingEditedWaits_AndNeverOverwritesTheEdit()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);

        var (edit, accept) = await RaceAsync(
            () => account.Client.PutAsJsonAsync("/api/v1/plans/current/manual", ThreeDays(min: 3, max: 5)),
            () => AcceptAsync(account.Client, seen));

        Assert.True(edit.IsSuccessStatusCode, await edit.Content.ReadAsStringAsync());
        Assert.Contains(accept.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.Conflict });
        Assert.DoesNotContain((await StoredAsync(account.PlanId)).Values, s => s.Json.Contains("acceptedLoad"));
    }

    [ScenarioTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TwoAcceptancesAtOnceWriteOnce(bool sameRequest)
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        var seen = await TheOneAsync(account);
        var request = Guid.NewGuid();

        var (first, second) = await RaceAsync(
            () => AcceptAsync(account.Client, seen, requestId: request),
            () => AcceptAsync(account.Client, seen, requestId: sameRequest ? request : Guid.NewGuid()));

        Assert.True(first.IsSuccessStatusCode, await first.Content.ReadAsStringAsync());
        if (sameRequest) Assert.True((await JsonAsync(second)).GetProperty("replayed").GetBoolean());
        else await AssertProblemAsync(second, HttpStatusCode.Conflict, "recommendation_outdated");
        Assert.Single(await RowsAsync(account.PlanId, "user_accepted_load"));
    }
}
