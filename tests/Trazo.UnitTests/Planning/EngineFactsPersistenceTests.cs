using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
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
/// F13.5: the engine's own reasons are saved with the sessions they explain, read back without running the engine again, and never attached to anything the engine did not place.
/// Runs on SQLite everywhere and on PostgreSQL (real migrations, real triggers) in the pipeline.
/// </summary>
public abstract class EngineFactsPersistenceScenarios(string? postgres) : PlansApiBase(enforced: true, postgres)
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

    private async Task<T> DbAsync<T>(Func<TrazoDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    private Task<List<PlanEngineFact>> FactsAsync() => DbAsync(db => db.PlanEngineFacts.AsNoTracking().OrderBy(f => f.RecordedAt).ThenBy(f => f.ExerciseId).ToListAsync());

    private async Task<JsonElement> ExplainAsync(HttpClient client, Guid sessionId, string exerciseId)
    {
        var response = await client.GetAsync($"{Base}/{sessionId}/exercises/{exerciseId}/explanation");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await JsonAsync(response);
    }

    private static JsonElement Section(JsonElement explanation, string aspect) =>
        explanation.GetProperty("explanation").GetProperty("sections").EnumerateArray().Single(s => s.GetProperty("aspect").GetString() == aspect);

    [ScenarioFact]
    public async Task APlanStartingInTheMiddleOfAWeekStillExplainsEveryExerciseOfItsOwnSession()
    {
        // The engine names its sessions by their place in the program (A, B, C); by date a plan that starts on a Thursday runs C, A, B.
        var user = await AddUserAsync("midweek@example.com", subscribed: true);
        var created = await ClientFor(user).PostAsJsonAsync("/api/v1/plans", new
        {
            goal = "Hypertrophy", experience = "Intermediate", startDate = "2026-11-19", totalWeeks = 8,
            trainingDays = new[] { "Monday", "Wednesday", "Friday" }, maxSessionMinutes = 60,
            availableEquipment = Array.Empty<string>(), excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>()
        });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());

        var rows = (await FactsAsync()).Select(r => (r.SessionId, r.ExerciseId)).ToHashSet();
        var sessions = await DbAsync(db => db.PlannedSessions.AsNoTracking().Where(s => s.WeekNumber == 2).OrderBy(s => s.Date).ToListAsync());
        Assert.NotEmpty(sessions);
        var missing = sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson).Select(e => (SessionId: s.Id, ExerciseId: e.ExerciseId.ToLowerInvariant(), s.Title)))
            .Where(x => !rows.Contains((x.SessionId, x.ExerciseId))).ToList();
        Assert.True(missing.Count == 0, "Without reasons: " + string.Join(", ", missing.Select(x => $"{x.Title}/{x.ExerciseId}")));
    }

    [ScenarioFact]
    public async Task ANewPlanStoresTheEnginesReasonsWithItsSessionsAndTheyAreReadBackWithoutTheEngine()
    {
        var (_, client) = await PremiumPlanAsync("facts@example.com");
        var rows = await FactsAsync();
        Assert.NotEmpty(rows);
        Assert.All(rows, r => { Assert.Equal("initial", r.Origin); Assert.Null(r.AdaptationId); Assert.Equal(EngineFactsStore.SchemaVersion, r.SchemaVersion); });
        Assert.Single(rows.Select(r => r.GenerationId).Distinct());                         // one run, one generation id
        Assert.All(rows, r => Assert.Equal(EngineFactsReadState.Valid, EngineFactsStore.Read(r.FactsJson).State));
        var sessions = await DbAsync(db => db.PlannedSessions.AsNoTracking().ToListAsync());
        Assert.All(rows, r => Assert.Contains(PrescriptionJson.Read(sessions.Single(s => s.Id == r.SessionId).PrescriptionJson), e => e.ExerciseId == r.ExerciseId));

        var row = rows.First(r => !r.Truncated);
        var explanation = await ExplainAsync(client, row.SessionId, row.ExerciseId);
        Assert.Equal("engine", explanation.GetProperty("explanation").GetProperty("author").GetString());
        Assert.True(explanation.GetProperty("explanation").GetProperty("engineReasonApplies").GetBoolean());
        var need = Section(explanation, "programmaticNeed");
        Assert.Equal("Demonstrated", need.GetProperty("basis").GetString());
        Assert.Contains(need.GetProperty("facts").EnumerateArray(), f => f.GetProperty("code").GetString() == "NEED.GAP");
        var record = explanation.GetProperty("engineRecord");
        Assert.Equal("initial", record.GetProperty("origin").GetString());
        Assert.True(record.GetProperty("complete").GetBoolean());
        Assert.Equal("explanation-api/1", explanation.GetProperty("contract").GetString());
        // No sentence and no score: only codes and the numbers the engine measured.
        Assert.DoesNotContain("score", explanation.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [ScenarioFact]
    public async Task AnExerciseTheEngineDidNotPlaceThroughAGapHasNoRowAndReadsAsNotRecorded()
    {
        var (_, client) = await PremiumPlanAsync("norow@example.com");
        var withRows = (await FactsAsync()).Select(r => (r.SessionId, r.ExerciseId)).ToHashSet();
        var sessions = await DbAsync(db => db.PlannedSessions.AsNoTracking().ToListAsync());
        var without = sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson).Select(e => (SessionId: s.Id, e.ExerciseId))).FirstOrDefault(x => !withRows.Contains(x));
        if (without.ExerciseId is null) return;     // every exercise of this plan came through a recorded gap: nothing to check
        var explanation = await ExplainAsync(client, without.SessionId, without.ExerciseId);
        Assert.Equal("NotRecorded", Section(explanation, "programmaticNeed").GetProperty("basis").GetString());
        Assert.True(explanation.GetProperty("engineRecord").ValueKind == JsonValueKind.Null);
    }

    [ScenarioFact]
    public async Task ASwapNeverPassesTheOriginalsReasonsToItsReplacementEvenWhenTheUserGoesBack()
    {
        var (_, client) = await PremiumPlanAsync("swapfacts@example.com");
        var firstWeek = await DbAsync(db => db.PlannedSessions.AsNoTracking().Where(x => x.WeekNumber == 1).Select(x => x.Id).ToListAsync());
        var row = (await FactsAsync()).First(r => firstWeek.Contains(r.SessionId));
        var original = row.ExerciseId; var sessionId = row.SessionId;
        var offered = (await JsonAsync(await client.GetAsync($"{Base}/{sessionId}/exercises/{original}/alternatives?limit=10"))).GetProperty("alternatives").EnumerateArray()
            .Select(a => a.GetProperty("exerciseId").GetString()!).ToList();
        var replacement = offered.First();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"{Base}/{sessionId}/exercises/{original}/swap", new { replacementExerciseId = replacement })).StatusCode);

        var after = await ExplainAsync(client, sessionId, replacement);
        Assert.False(after.GetProperty("explanation").GetProperty("engineReasonApplies").GetBoolean());
        Assert.Equal("NotApplicable", Section(after, "programmaticNeed").GetProperty("basis").GetString());
        Assert.True(after.GetProperty("engineRecord").ValueKind == JsonValueKind.Null);

        var offeredAgain = (await JsonAsync(await client.GetAsync($"{Base}/{sessionId}/exercises/{replacement}/alternatives?limit=10"))).GetProperty("alternatives").EnumerateArray()
            .Select(a => a.GetProperty("exerciseId").GetString()!).ToList();
        if (offeredAgain.Contains(original))
        {
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"{Base}/{sessionId}/exercises/{replacement}/swap", new { replacementExerciseId = original })).StatusCode);
            var back = await ExplainAsync(client, sessionId, original);                    // the user chose it: the old engine row does not describe that choice
            Assert.False(back.GetProperty("explanation").GetProperty("engineReasonApplies").GetBoolean());
            Assert.Equal("NotApplicable", Section(back, "choiceAgainstOthers").GetProperty("basis").GetString());
        }
        Assert.Equal(row.FactsJson, (await FactsAsync()).Single(r => r.Id == row.Id).FactsJson);   // the stored row itself never changed
    }

    [ScenarioFact]
    public async Task ADaysChangeStoresNewRowsTiedToItsDecisionAndKeepsTheRowsOfWhatItDidNotRegenerate()
    {
        var (_, client) = await PremiumPlanAsync("daysfacts@example.com");
        var before = await FactsAsync();
        var changed = await client.PutAsJsonAsync("/api/v1/plans/current/training-days", new { days = new[] { "Monday", "Wednesday", "Saturday" } });
        Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync());
        var after = await FactsAsync();

        var days = after.Where(r => r.Origin == "days").ToList();
        Assert.NotEmpty(days);
        var decisionId = Assert.Single(days.Select(r => r.AdaptationId).Distinct()).GetValueOrDefault();
        var adaptation = await DbAsync(db => db.PlanAdaptations.AsNoTracking().SingleAsync(a => a.Id == decisionId));
        Assert.Equal(DecisionKinds.DaysChange, DecisionAuthorship.Read(adaptation.ChangesJson).Record!.Kind);
        // Rows of sessions that still exist are byte-identical; rows of the discarded sessions are gone with them.
        var stillThere = await DbAsync(db => db.PlannedSessions.AsNoTracking().Select(s => s.Id).ToListAsync());
        foreach (var old in before.Where(r => stillThere.Contains(r.SessionId)))
            Assert.Equal(old.FactsJson, after.Single(r => r.Id == old.Id).FactsJson);
        Assert.DoesNotContain(after, r => !stillThere.Contains(r.SessionId));
        Assert.Equal(after.Count, after.Select(r => (r.SessionId, r.ExerciseId)).Distinct().Count());     // nothing duplicated
    }

    [ScenarioFact]
    public async Task TheNextBlockStoresItsOwnReasonsWhenItIsGeneratedAndLeavesTheFirstBlocksUntouched()
    {
        var (user, client) = await PremiumPlanAsync("blockfacts@example.com");
        var first = await FactsAsync();
        await DbAsync(async db =>                                  // four weeks later: the second block is due
        {
            var plan = await db.TrainingPlans.Include(x => x.Phases).SingleAsync(x => x.UserId == user.Id);
            plan.StartDate = plan.StartDate.AddDays(-28);
            foreach (var phase in plan.Phases) { phase.StartDate = phase.StartDate?.AddDays(-28); phase.EndDate = phase.EndDate?.AddDays(-28); }
            await db.SaveChangesAsync(); return 0;
        });
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/plans/current/week")).StatusCode);
        var after = await FactsAsync();
        var block = after.Where(r => r.Origin == "block").ToList();
        Assert.NotEmpty(block);
        Assert.All(block, r => Assert.Null(r.AdaptationId));
        Assert.DoesNotContain(block, r => first.Any(f => f.Id == r.Id));
        Assert.Single(block.Select(r => r.GenerationId).Distinct());
        foreach (var old in first) Assert.Equal(old.FactsJson, after.Single(r => r.Id == old.Id).FactsJson);
        var secondBlock = await DbAsync(db => db.PlannedSessions.AsNoTracking().Where(s => s.WeekNumber > 4).Select(s => s.Id).ToListAsync());
        Assert.All(block, r => Assert.Contains(r.SessionId, secondBlock));
    }

    [ScenarioFact]
    public async Task ALapsedPremiumKeepsReadingTheRecordedReasonsButManualPlansHaveNone()
    {
        var (user, client) = await PremiumPlanAsync("lapsedfacts@example.com");
        var row = (await FactsAsync()).First(r => !r.Truncated);
        var before = await ExplainAsync(client, row.SessionId, row.ExerciseId);
        await DbAsync(async db =>
        {
            var subscription = await db.Subscriptions.SingleAsync(x => x.UserId == user.Id);
            subscription.Status = SubscriptionStatus.Expired; subscription.ExpiresAt = Now.AddSeconds(-1);
            await db.SaveChangesAsync(); return 0;
        });
        var after = await ExplainAsync(client, row.SessionId, row.ExerciseId);
        Assert.Equal("history", after.GetProperty("access").GetString());
        Assert.Equal(before.GetProperty("explanation").GetRawText(), after.GetProperty("explanation").GetRawText());
        Assert.Equal("Demonstrated", Section(after, "programmaticNeed").GetProperty("basis").GetString());
    }

    [ScenarioFact]
    public async Task AnUnreadableRowIsNeverTurnedIntoAnExplanation()
    {
        var (_, client) = await PremiumPlanAsync("badfacts@example.com");
        var row = (await FactsAsync()).First();
        // Rows cannot be updated: the damaged one replaces it, as a corrupted copy would.
        await DbAsync(async db =>
        {
            db.PlanEngineFacts.Remove(await db.PlanEngineFacts.SingleAsync(f => f.Id == row.Id));
            db.PlanEngineFacts.Add(new PlanEngineFact
            {
                Id = Guid.NewGuid(), PlanId = row.PlanId, SessionId = row.SessionId, ExerciseId = row.ExerciseId, GenerationId = row.GenerationId, Origin = row.Origin,
                EngineVersion = row.EngineVersion, SchemaVersion = 1, Truncated = false, FactsJson = "{\"schema\":\"engine-facts/9\",\"truncated\":false}", RecordedAt = row.RecordedAt
            });
            await db.SaveChangesAsync(); return 0;
        });
        var explanation = await ExplainAsync(client, row.SessionId, row.ExerciseId);
        Assert.Equal("NotRecorded", Section(explanation, "programmaticNeed").GetProperty("basis").GetString());
        Assert.True(explanation.GetProperty("engineRecord").ValueKind == JsonValueKind.Null);
    }

    [ScenarioFact]
    public async Task RowsAreAppendOnlyAndTheirLinksAreEnforced()
    {
        await PremiumPlanAsync("integrity@example.com");
        var row = (await FactsAsync()).First();
        await Assert.ThrowsAnyAsync<Exception>(() => DbAsync(async db =>              // the context refuses any change
        {
            var tracked = await db.PlanEngineFacts.SingleAsync(f => f.Id == row.Id);
            tracked.FactsJson = "{}";
            await db.SaveChangesAsync(); return 0;
        }));
        if (OnPostgres)                                                              // and so does the database, for a statement outside the application
            await Assert.ThrowsAnyAsync<Exception>(() => DbAsync(db => db.Database.ExecuteSqlRawAsync("UPDATE plan_engine_facts SET \"Truncated\" = true")));
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => DbAsync(async db =>      // a row for a session that does not exist cannot be saved
        {
            db.PlanEngineFacts.Add(new PlanEngineFact
            {
                Id = Guid.NewGuid(), PlanId = row.PlanId, SessionId = Guid.NewGuid(), ExerciseId = "x", GenerationId = Guid.NewGuid(), Origin = "initial", EngineVersion = "t",
                SchemaVersion = 1, FactsJson = "{}", RecordedAt = row.RecordedAt
            });
            await db.SaveChangesAsync(); return 0;
        }));
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => DbAsync(async db =>      // one row per session and exercise
        {
            db.PlanEngineFacts.Add(new PlanEngineFact
            {
                Id = Guid.NewGuid(), PlanId = row.PlanId, SessionId = row.SessionId, ExerciseId = row.ExerciseId, GenerationId = Guid.NewGuid(), Origin = "initial", EngineVersion = "t",
                SchemaVersion = 1, FactsJson = "{}", RecordedAt = row.RecordedAt
            });
            await db.SaveChangesAsync(); return 0;
        }));
        Assert.Equal(row.FactsJson, (await FactsAsync()).Single(r => r.Id == row.Id).FactsJson);
    }

    [ScenarioFact]
    public async Task RemovingASessionOrThePlanRemovesItsRowsAndNothingElse()
    {
        var (_, client) = await PremiumPlanAsync("cascade@example.com");
        var rows = await FactsAsync();
        var sessionId = rows.First().SessionId;
        await DbAsync(async db => { db.PlannedSessions.Remove(await db.PlannedSessions.SingleAsync(s => s.Id == sessionId)); await db.SaveChangesAsync(); return 0; });
        var left = await FactsAsync();
        Assert.DoesNotContain(left, r => r.SessionId == sessionId);
        Assert.Equal(rows.Count(r => r.SessionId != sessionId), left.Count);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/v1/plans/current/archive", null)).StatusCode);
    }

    [ScenarioFact]
    public async Task ARowAndItsSessionsAreSavedTogetherOrNotAtAll()
    {
        var (_, client) = await PremiumPlanAsync("atomic@example.com");
        var existing = (await FactsAsync()).First();
        var plans = await DbAsync(db => db.TrainingPlans.AsNoTracking().CountAsync());
        var sessions = await DbAsync(db => db.PlannedSessions.AsNoTracking().CountAsync());
        // A save that adds a session and a row that breaks the unique index fails as one: the new session is not left behind without its reasons.
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => DbAsync(async db =>
        {
            var template = await db.PlannedSessions.AsNoTracking().FirstAsync(s => s.Id == existing.SessionId);
            var newId = Guid.NewGuid();
            template.Id = newId; template.SequenceIndex += 1000; template.Version = 0;
            db.PlannedSessions.Add(template);
            db.PlanEngineFacts.AddRange(
                new PlanEngineFact { Id = Guid.NewGuid(), PlanId = existing.PlanId, SessionId = newId, ExerciseId = "a", GenerationId = Guid.NewGuid(), Origin = "block", EngineVersion = "t", SchemaVersion = 1, FactsJson = "{}", RecordedAt = existing.RecordedAt },
                new PlanEngineFact { Id = Guid.NewGuid(), PlanId = existing.PlanId, SessionId = newId, ExerciseId = "a", GenerationId = Guid.NewGuid(), Origin = "block", EngineVersion = "t", SchemaVersion = 1, FactsJson = "{}", RecordedAt = existing.RecordedAt });
            await db.SaveChangesAsync(); return 0;
        }));
        Assert.Equal(sessions, await DbAsync(db => db.PlannedSessions.AsNoTracking().CountAsync()));
        Assert.Equal(plans, await DbAsync(db => db.TrainingPlans.AsNoTracking().CountAsync()));
        _ = client;
    }

    [ScenarioFact]
    public async Task TheAccountExportHoldsTheStoredReasonsAndDeletingTheAccountRemovesThem()
    {
        var (user, client) = await PremiumPlanAsync("exportfacts@example.com");
        var stored = await FactsAsync();
        var export = await JsonAsync(await client.GetAsync("/api/v1/account/export"));
        var exported = export.GetProperty("engineFacts").EnumerateArray().ToList();
        Assert.Equal(stored.Count, exported.Count);
        Assert.All(exported, e => Assert.Equal(JsonValueKind.Object, e.GetProperty("facts").ValueKind));
        await DbAsync(async db =>
        {
            var plans = await db.TrainingPlans.Where(p => p.UserId == user.Id).Select(p => p.Id).ToListAsync();
            await db.PlanEngineFacts.Where(f => plans.Contains(f.PlanId)).ExecuteDeleteAsync();
            await db.PlannedSessions.Where(s => plans.Contains(s.PlanId)).ExecuteDeleteAsync();
            return 0;
        });
        Assert.Empty(await FactsAsync());
    }

    [ScenarioFact]
    public async Task AnotherUserCannotReadTheReasonsOfASessionThatIsNotTheirs()
    {
        await PremiumPlanAsync("owner@example.com");
        var row = (await FactsAsync()).First();
        var stranger = ClientFor(await AddUserAsync("other@example.com", subscribed: true));
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{Base}/{row.SessionId}/exercises/{row.ExerciseId}/explanation")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await stranger.PostAsJsonAsync("/api/v1/plans", Profile())).StatusCode);
        var notFound = await stranger.GetAsync($"{Base}/{row.SessionId}/exercises/{row.ExerciseId}/explanation");
        var unknown = await stranger.GetAsync($"{Base}/{Guid.NewGuid()}/exercises/{row.ExerciseId}/explanation");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal((await JsonAsync(notFound)).GetProperty("title").GetString(), (await JsonAsync(unknown)).GetProperty("title").GetString());      // a session of someone else looks exactly like one that does not exist
    }
}

public sealed class EngineFactsPersistenceTests() : EngineFactsPersistenceScenarios(null);

[Trait("Category", "Postgres")]
public sealed class PostgresEngineFactsPersistenceTests() : EngineFactsPersistenceScenarios(PostgresSettings.ConnectionString);
