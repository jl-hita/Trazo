using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Domain.Billing;
using Trazo.Domain.Identity;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// F13.4: the real road. Decisions are written by the real operations, stored with the real schema, read back by the explanation route under the real access rules. Runs on SQLite everywhere and on
/// PostgreSQL (the real migrations) in the pipeline.
/// </summary>
public abstract class DecisionPersistenceScenarios(string? postgres) : PlansApiBase(enforced: true, postgres)
{
    private const string Base = "/api/v1/plans/current/sessions";

    private async Task<(TrazoUser User, HttpClient Client)> PremiumPlanAsync(string email)
    {
        var user = await AddUserAsync(email, subscribed: true);
        var client = ClientFor(user);
        var created = await client.PostAsJsonAsync("/api/v1/plans", Profile());
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return (user, client);
    }

    private async Task<(Guid SessionId, string ExerciseId)> FirstSwappableAsync(HttpClient client)
    {
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        foreach (var session in week.GetProperty("sessions").EnumerateArray())
            foreach (var exercise in session.GetProperty("exercises").EnumerateArray())
            {
                var id = exercise.GetProperty("exerciseId").GetString()!; var sessionId = Guid.Parse(session.GetProperty("id").GetString()!);
                var alternatives = await JsonAsync(await client.GetAsync($"{Base}/{sessionId}/exercises/{id}/alternatives?limit=10"));
                if (alternatives.GetProperty("alternatives").GetArrayLength() > 1) return (sessionId, id);
            }
        throw new InvalidOperationException("no swappable exercise");
    }

    private async Task<string> SwapAsync(HttpClient client, Guid sessionId, string from, string? to = null, bool block = false)
    {
        var alternatives = (await JsonAsync(await client.GetAsync($"{Base}/{sessionId}/exercises/{from}/alternatives?limit=10"))).GetProperty("alternatives").EnumerateArray()
            .Select(a => a.GetProperty("exerciseId").GetString()!).ToList();
        var replacement = to ?? alternatives.First();
        Assert.Contains(replacement, alternatives);
        var swapped = await client.PostAsJsonAsync($"{Base}/{sessionId}/exercises/{from}/swap", new { replacementExerciseId = replacement, applyToRemainingBlock = block });
        Assert.True(swapped.StatusCode == HttpStatusCode.OK, await swapped.Content.ReadAsStringAsync());
        return replacement;
    }

    private async Task<T> DbAsync<T>(Func<TrazoDbContext, Task<T>> read)
    {
        using var scope = _factory.Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    private Task<List<PlanAdaptation>> RowsAsync() => DbAsync(db => db.PlanAdaptations.AsNoTracking().Where(a => a.ChangesJson != null).OrderBy(a => a.AppliedAt).ToListAsync());

    private async Task<JsonElement> ExplainAsync(HttpClient client, Guid sessionId, string exerciseId, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await client.GetAsync($"{Base}/{sessionId}/exercises/{exerciseId}/explanation");
        Assert.Equal(expected, response.StatusCode);
        return await JsonAsync(response);
    }

    private static JsonElement Section(JsonElement explanation, string aspect) =>
        explanation.GetProperty("explanation").GetProperty("sections").EnumerateArray().Single(s => s.GetProperty("aspect").GetString() == aspect);

    [ScenarioFact]
    public async Task ASwapIsStoredWithItsAuthorAndTheExplanationRoadReadsItBack()
    {
        var (_, client) = await PremiumPlanAsync("explain@example.com");
        var (sessionId, original) = await FirstSwappableAsync(client);
        var replacement = await SwapAsync(client, sessionId, original);

        var row = Assert.Single(await RowsAsync());
        var read = DecisionAuthorship.Read(row.ChangesJson);
        Assert.Equal(DecisionReadState.Valid, read.State);
        Assert.Equal(("user", DecisionKinds.Swap, original, replacement), (read.Record!.Author, read.Record.Kind, read.Record.OriginalExerciseId, read.Record.ReplacementExerciseId));
        Assert.Equal(SupersedesBasis.EngineSelection, read.Record.Slots.Single().Basis);
        Assert.Equal(PrescriptionChangeTrace.SchemaVersion, row.SchemaVersion);

        var explanation = await ExplainAsync(client, sessionId, replacement);
        Assert.Equal("full", explanation.GetProperty("access").GetString()); Assert.False(explanation.GetProperty("readOnly").GetBoolean());
        Assert.Equal("user", explanation.GetProperty("explanation").GetProperty("author").GetString());
        Assert.False(explanation.GetProperty("explanation").GetProperty("engineReasonApplies").GetBoolean());
        Assert.Equal("NotApplicable", Section(explanation, "programmaticNeed").GetProperty("basis").GetString());
        Assert.Contains(Section(explanation, "authorship").GetProperty("facts").EnumerateArray(), f => f.GetProperty("code").GetString() == "AUTHOR.SWAP");
        Assert.Equal("Demonstrated", Section(explanation, "volumeChange").GetProperty("basis").GetString());

        // An exercise nobody changed is still the engine's.
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        var untouched = week.GetProperty("sessions").EnumerateArray().SelectMany(s => s.GetProperty("exercises").EnumerateArray().Select(e => (Session: s.GetProperty("id").GetString()!, Exercise: e.GetProperty("exerciseId").GetString()!)))
            .First(x => x.Exercise != replacement);
        var engine = await ExplainAsync(client, Guid.Parse(untouched.Session), untouched.Exercise);
        Assert.Equal("engine", engine.GetProperty("explanation").GetProperty("author").GetString());
        // Since F13.5 the engine's own reasons are stored with the block; an exercise without a row (one the generator did not place through a gap) still reads "not recorded".
        Assert.Contains(Section(engine, "programmaticNeed").GetProperty("basis").GetString(), new[] { "Demonstrated", "NotRecorded" });
    }

    [ScenarioFact]
    public async Task SuccessiveSwapsAreStoredAsAChainAndNoEarlierRowIsEdited()
    {
        var (_, client) = await PremiumPlanAsync("chain@example.com");
        var (sessionId, a) = await FirstSwappableAsync(client);
        var b = await SwapAsync(client, sessionId, a);
        var firstRowBefore = (await RowsAsync()).Single().ChangesJson;
        var c = await SwapAsync(client, sessionId, b);
        var offered = (await JsonAsync(await client.GetAsync($"{Base}/{sessionId}/exercises/{c}/alternatives?limit=10"))).GetProperty("alternatives").EnumerateArray().Select(x => x.GetProperty("exerciseId").GetString()!).ToList();
        // Back to the exercise the engine chose when it is offered again; otherwise to the next one offered (the return itself is covered without the search by the pure tests).
        var last = await SwapAsync(client, sessionId, c, to: offered.Contains(a) ? a : offered.First(x => x != b));

        var rows = await RowsAsync();
        Assert.Equal(3, rows.Count);
        Assert.Equal(firstRowBefore, rows[0].ChangesJson);                                      // the first decision is exactly as it was written
        var records = rows.Select(r => DecisionAuthorship.Read(r.ChangesJson).Record!).ToList();
        Assert.Equal(SupersedesBasis.EngineSelection, records[0].Slots.Single().Basis);
        Assert.Equal(rows[0].Id, records[1].Slots.Single().AdaptationId);
        Assert.Equal(rows[1].Id, records[2].Slots.Single().AdaptationId);

        var explanation = await ExplainAsync(client, sessionId, last);
        Assert.Equal(3, explanation.GetProperty("explanation").GetProperty("chain").GetArrayLength());
        Assert.Equal("user", explanation.GetProperty("explanation").GetProperty("author").GetString());
        Assert.False(explanation.GetProperty("explanation").GetProperty("engineReasonApplies").GetBoolean());   // the engine's reason never returns once the user has decided
    }

    [ScenarioFact]
    public async Task ABlockSwapRecordsWhatItReplacedInEachSessionAndOneRowIsWrittenOnce()
    {
        var (_, client) = await PremiumPlanAsync("block@example.com");
        var (sessionId, from) = await FirstSwappableAsync(client);
        await SwapAsync(client, sessionId, from, block: true);
        var row = Assert.Single(await RowsAsync());
        var record = DecisionAuthorship.Read(row.ChangesJson).Record!;
        Assert.Equal(PrescriptionChangeTrace.BlockScope, record.Scope);
        Assert.Equal(record.SessionsApplied, record.Slots.Count);
        Assert.Equal(record.Slots.Count, PrescriptionChangeTrace.Read(row.ChangesJson!).Select(c => c.SessionId).Distinct().Count());
    }

    [ScenarioFact]
    public async Task AnAddedExerciseIsTheUsersAndNeverTheEngines()
    {
        var (_, client) = await PremiumPlanAsync("add@example.com");
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        var session = week.GetProperty("sessions")[0]; var sessionId = Guid.Parse(session.GetProperty("id").GetString()!);
        var inSession = session.GetProperty("exercises").EnumerateArray().Select(e => e.GetProperty("exerciseId").GetString()!).ToHashSet();
        var options = await JsonAsync(await client.GetAsync($"{Base}/{sessionId}/exercises/{inSession.First()}/alternatives?limit=10"));
        var added = options.GetProperty("alternatives").EnumerateArray().Select(a => a.GetProperty("exerciseId").GetString()!).First(id => !inSession.Contains(id));
        var response = await client.PostAsJsonAsync($"{Base}/{sessionId}/exercises", new { exerciseId = added, sets = 3 });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var record = DecisionAuthorship.Read((await RowsAsync()).Single().ChangesJson).Record!;
        Assert.Equal((DecisionKinds.Addition, "user", added), (record.Kind, record.Author, record.ReplacementExerciseId));
        var explanation = await ExplainAsync(client, sessionId, added);
        Assert.Equal("user", explanation.GetProperty("explanation").GetProperty("author").GetString());
        Assert.False(explanation.GetProperty("explanation").GetProperty("engineReasonApplies").GetBoolean());
    }

    [ScenarioFact]
    public async Task ChangingTheTrainingDaysRecordsOneDecisionThatEndsTheDiscardedSessionsAndKeepsTheirHistory()
    {
        var (_, client) = await PremiumPlanAsync("days@example.com");
        var (sessionId, from) = await FirstSwappableAsync(client);
        var replacement = await SwapAsync(client, sessionId, from, block: true);
        var swapRow = Assert.Single(await RowsAsync());
        var changed = await client.PutAsJsonAsync("/api/v1/plans/current/training-days", new { days = new[] { "Monday", "Wednesday", "Saturday" } });
        Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync());

        var rows = await RowsAsync();
        Assert.Equal(swapRow.ChangesJson, rows.Single(r => r.Id == swapRow.Id).ChangesJson);   // the swap's record is untouched by the regeneration
        var days = rows.Where(r => r.Id != swapRow.Id).Select(r => DecisionAuthorship.Read(r.ChangesJson).Record!).Where(d => d.Kind == DecisionKinds.DaysChange).ToList();
        var one = Assert.Single(days);                                                         // one regeneration, one decision: nothing is duplicated
        Assert.Equal("user", one.Author);
        Assert.Equal(one.EndedSessions.Count, one.EndedSessions.Distinct().Count());
        Assert.Equal(one.CreatedSessions.Count, one.CreatedSessions.Distinct().Count());
        Assert.Empty(one.CreatedSessions.Intersect(one.EndedSessions));
        // Whatever the new sessions hold is the engine's own selection: it inherits nothing from the discarded ones.
        var created = await DbAsync(db => db.PlannedSessions.AsNoTracking().Where(s => one.CreatedSessions.Contains(s.Id)).ToListAsync());
        foreach (var session in created.Take(3))
        {
            var exercise = PrescriptionJson.Read(session.PrescriptionJson).First().ExerciseId;
            var explanation = await ExplainAsync(client, session.Id, exercise);
            Assert.Empty(explanation.GetProperty("explanation").GetProperty("chain").EnumerateArray());
        }
        _ = replacement;
    }

    [ScenarioFact]
    public async Task ChangingTheLimitationsRecordsTheUsersDecisionAndTheEnginesReplacementsAsTheirOwn()
    {
        var (_, client) = await PremiumPlanAsync("limits@example.com");
        var changed = await client.PutAsJsonAsync("/api/v1/plans/current/limitations", new { limitations = new[] { "Knee" } });
        Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync());
        var rows = await RowsAsync();
        var record = rows.Select(r => DecisionAuthorship.Read(r.ChangesJson).Record).Single(d => d is { Kind: DecisionKinds.LimitationChange })!;
        Assert.Equal("user", record.Author);
        Assert.All(record.Replacements, r => Assert.Equal("engine", r.ChosenBy));            // the engine chose the replacement, at the user's request
    }

    [ScenarioFact]
    public async Task ALapsedPremiumKeepsReadingTheRecordedExplanationButCannotMakeNewDecisions()
    {
        var (user, client) = await PremiumPlanAsync("lapsed@example.com");
        var (sessionId, from) = await FirstSwappableAsync(client);
        var replacement = await SwapAsync(client, sessionId, from);
        var before = await ExplainAsync(client, sessionId, replacement);
        await ExpireAsync(user.Id);

        var after = await ExplainAsync(client, sessionId, replacement);
        Assert.Equal("history", after.GetProperty("access").GetString()); Assert.True(after.GetProperty("readOnly").GetBoolean());
        Assert.Equal(before.GetProperty("explanation").GetRawText(), after.GetProperty("explanation").GetRawText());      // the same recorded content
        var swap = await client.PostAsJsonAsync($"{Base}/{sessionId}/exercises/{replacement}/swap", new { replacementExerciseId = from });
        Assert.Equal(HttpStatusCode.PaymentRequired, swap.StatusCode);
    }

    [ScenarioFact]
    public async Task AManualPlanHasNoExplanationsAndAnotherUsersSessionIsNotFound()
    {
        var (user, client) = await PremiumPlanAsync("manual@example.com");
        var (sessionId, exercise) = await FirstSwappableAsync(client);
        var stranger = ClientFor(await AddUserAsync("stranger@example.com", subscribed: true));
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{Base}/{sessionId}/exercises/{exercise}/explanation")).StatusCode);   // no plan of their own
        Assert.Equal(HttpStatusCode.Created, (await stranger.PostAsJsonAsync("/api/v1/plans", Profile())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{Base}/{sessionId}/exercises/{exercise}/explanation")).StatusCode);   // not theirs

        await DbAsync(async db => { (await db.TrainingPlans.SingleAsync(p => p.UserId == user.Id)).Origin = TrainingPlanOrigin.Manual; await db.SaveChangesAsync(); return 0; });
        var response = await client.GetAsync($"{Base}/{sessionId}/exercises/{exercise}/explanation");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("not_allowed", (await JsonAsync(response)).GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Base}/{sessionId}/exercises/not-in-session/explanation")).StatusCode);
    }

    [ScenarioFact]
    public async Task ARecordOlderThanDecisionsAndAnUnreadableOneAreNeverTurnedIntoAnAnswer()
    {
        var (_, client) = await PremiumPlanAsync("legacy@example.com");
        var (sessionId, from) = await FirstSwappableAsync(client);
        var replacement = await SwapAsync(client, sessionId, from);
        async Task Rewrite(Func<JsonObject, JsonObject> edit) => await DbAsync(async db =>
        {
            var row = await db.PlanAdaptations.SingleAsync(a => a.ChangesJson != null);
            row.ChangesJson = edit(JsonNode.Parse(row.ChangesJson!)!.AsObject()).ToJsonString();
            await db.SaveChangesAsync(); return 0;
        });
        await Rewrite(root => { root.Remove("decision"); return root; });                       // a row written before decisions existed
        var legacy = await ExplainAsync(client, sessionId, replacement);
        Assert.Equal("NotRecorded", Section(legacy, "authorship").GetProperty("basis").GetString());
        Assert.False(legacy.GetProperty("explanation").GetProperty("engineReasonApplies").GetBoolean());

        await Rewrite(root => { root["decision"] = new JsonObject { ["schema"] = "decision-authorship/1", ["author"] = "robot" }; return root; });   // present but unreadable
        var unreadable = await ExplainAsync(client, sessionId, replacement);
        Assert.Equal("NotRecorded", Section(unreadable, "authorship").GetProperty("basis").GetString());
        Assert.False(unreadable.GetProperty("explanation").GetProperty("engineReasonApplies").GetBoolean());
    }

    [ScenarioFact]
    public async Task EveryAlternativeCarriesItsSuitabilityAndWhatTheCatalogueCannotCompareIsSaidSo()
    {
        var (_, client) = await PremiumPlanAsync("suitability@example.com");
        var (sessionId, from) = await FirstSwappableAsync(client);
        var alternatives = (await JsonAsync(await client.GetAsync($"{Base}/{sessionId}/exercises/{from}/alternatives?limit=10"))).GetProperty("alternatives").EnumerateArray().ToList();
        Assert.NotEmpty(alternatives);
        string[] categories = ["matches", "close", "partial", "different"];
        foreach (var alternative in alternatives)
        {
            var suitability = alternative.GetProperty("suitability");
            Assert.Contains(suitability.GetProperty("category").GetString(), categories);
            var dimensions = suitability.GetProperty("dimensions").EnumerateArray().ToDictionary(d => d.GetProperty("dimension").GetString()!, d => d.GetProperty("state").GetString());
            Assert.Equal("notCompared", dimensions["hypertrophyEquivalence"]);
            Assert.DoesNotContain("equivalent", suitability.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }
    }

    private async Task ExpireAsync(Guid userId) => await DbAsync(async db =>
    {
        var subscription = await db.Subscriptions.SingleAsync(x => x.UserId == userId);
        subscription.Status = SubscriptionStatus.Expired; subscription.ExpiresAt = Now.AddSeconds(-1);
        await db.SaveChangesAsync(); return 0;
    });
}

public sealed class DecisionPersistenceTests() : DecisionPersistenceScenarios(null);

[Trait("Category", "Postgres")]
public sealed class PostgresDecisionPersistenceTests() : DecisionPersistenceScenarios(PostgresSettings.ConnectionString);
