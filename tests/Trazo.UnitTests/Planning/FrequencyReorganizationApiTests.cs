using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Domain.Identity;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The frequency reorganisation through the real API and database (SQLite here, the same flow on PostgreSQL in <c>PostgresPlanningTests</c>):
/// a proposal is created once for a persistent change, can be declined, accepted and reverted, never touches the sessions that exist, and
/// the next block is generated with the new days and leaves its learning decisions stored.
/// </summary>
public abstract class FrequencyReorganizationApiScenarios(string? postgres) : PlansApiBase(enforced: false, postgres)
{
    private const string Url = "/api/v1/plans/current/frequency";

    /// <summary>A four-day plan whose user has trained Monday, Wednesday and Friday for five complete weeks.</summary>
    private Task<(TrazoUser User, HttpClient Client)> ThreeDaysForFiveWeeksAsync(bool registered = true) =>
        TrainedForFiveWeeksAsync(daysPerWeek: 3, registered);

    private async Task<(TrazoUser User, HttpClient Client)> TrainedForFiveWeeksAsync(int daysPerWeek, bool registered)
    {
        var (user, client, _) = await StartPlanAsync();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        var plan = await db.TrainingPlans.SingleAsync(p => p.UserId == user.Id);
        plan.StartDate = DateOnly.FromDateTime(Now.UtcDateTime).AddDays(-35); // Monday, five complete weeks ago
        var sessions = await db.PlannedSessions.Where(s => s.PlanId == plan.Id).OrderBy(s => s.SequenceIndex).Take(5 * daysPerWeek).ToListAsync();
        for (var i = 0; i < sessions.Count; i++)
        {
            var on = plan.StartDate.AddDays(7 * (i / daysPerWeek) + (i % daysPerWeek) * 2);
            var at = new DateTimeOffset(on.ToDateTime(new TimeOnly(9, 0)), TimeSpan.Zero);
            db.WorkoutLogs.Add(new WorkoutLog
            {
                Id = Guid.NewGuid(), UserId = user.Id, PlanId = plan.Id, PlannedSessionId = sessions[i].Id, LoggedAt = at.AddHours(1),
                PerformedAt = at, PerformedOn = on, TimeZoneId = "UTC", Outcome = WorkoutOutcome.Completed, Recovery = "Good"
            });
            sessions[i].Status = PlannedSessionStatus.Completed;
        }
        await db.SaveChangesAsync();
        if (registered) await RegisteredAsync(user);
        return (user, client);
    }

    /// <summary>What happens when the user registers a workout: the write that keeps the proposal in line with the pace. A GET never does it.</summary>
    private async Task RegisteredAsync(TrazoUser user)
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<Trazo.Infrastructure.Planning.ITrainingPlanService>()
            .RefreshFrequencyProposalAsync(user.Id, CancellationToken.None);
    }

    private static string[] Days(JsonElement element) => element.EnumerateArray().Select(d => d.GetString()!).ToArray();

    protected async Task<int> CountAsync<T>(Func<TrazoDbContext, IQueryable<T>> query)
    {
        using var scope = _factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<TrazoDbContext>()).CountAsync();
    }

    /// <summary>Reduced to two days over a full catalog: a preview with every muscle and its warnings, longer than the old column.</summary>
    [ScenarioFact]
    public async Task A_workout_is_registered_when_the_preview_of_the_proposal_it_brings_is_long()
    {
        var (user, client) = await TrainedForFiveWeeksAsync(daysPerWeek: 2, registered: false);
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        var session = week.GetProperty("sessions").EnumerateArray().First(s => s.GetProperty("status").GetString() == "Planned");
        var request = new { outcome = "Completed", sets = CompleteSets(session), clientRequestId = Guid.NewGuid() };
        var url = $"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log";

        var logged = await client.PostAsJsonAsync(url, request);

        Assert.True(logged.IsSuccessStatusCode, await logged.Content.ReadAsStringAsync());
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            var proposal = await db.FrequencyProposals.AsNoTracking().SingleAsync(p => p.UserId == user.Id);
            Assert.True(proposal.PreviewJson.Length > 4000, $"{proposal.PreviewJson.Length} characters");
        }
        var pending = (await JsonAsync(await client.GetAsync(Url))).GetProperty("pending");
        Assert.True(pending.GetProperty("preview").GetProperty("muscles").GetArrayLength() > 0);

        // The app that lost the answer sends it again and gets the stored result.
        var again = await client.PostAsJsonAsync(url, request);
        Assert.True(again.IsSuccessStatusCode, await again.Content.ReadAsStringAsync());
        Assert.True((await JsonAsync(again)).GetProperty("replayed").GetBoolean());
        Assert.Equal(1, await CountAsync(db => db.FrequencyProposals));
    }

    [ScenarioFact]
    public async Task A_regular_user_gets_no_proposal()
    {
        var (_, client, _) = await StartPlanAsync();
        var overview = await JsonAsync(await client.GetAsync(Url));
        Assert.Equal(JsonValueKind.Null, overview.GetProperty("pending").ValueKind);
        Assert.NotEqual("PersistentReduction", overview.GetProperty("pattern").GetString());
        Assert.Equal(0, await CountAsync(db => db.FrequencyProposals));
    }

    [ScenarioFact]
    public async Task A_persistent_change_creates_one_proposal_and_asking_again_keeps_it()
    {
        var (_, client) = await ThreeDaysForFiveWeeksAsync();
        var first = await JsonAsync(await client.GetAsync(Url));
        Assert.Equal("PersistentReduction", first.GetProperty("pattern").GetString());
        Assert.True(first.GetProperty("pending").ValueKind != JsonValueKind.Null, first.GetProperty("message").ToString());
        var pending = first.GetProperty("pending");
        Assert.Equal(["Monday", "Wednesday", "Friday"], Days(pending.GetProperty("toDays")));
        Assert.Equal(["Monday", "Tuesday", "Thursday", "Friday"], Days(pending.GetProperty("fromDays")));
        Assert.Equal(3, pending.GetProperty("preview").GetProperty("proposedSessionsPerWeek").GetInt32());
        Assert.Contains("no es algo puntual", pending.GetProperty("reason").GetString());
        Assert.Equal("frequency-1.0", pending.GetProperty("policyVersion").GetString());

        var second = await JsonAsync(await client.GetAsync(Url));
        Assert.Equal(pending.GetProperty("id").GetGuid(), second.GetProperty("pending").GetProperty("id").GetGuid());
        Assert.Equal(1, await CountAsync(db => db.FrequencyProposals));

        // The same proposal is announced where the user already looks at the pace.
        var next = await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"));
        Assert.Equal(pending.GetProperty("id").GetGuid(), next.GetProperty("frequency").GetProperty("proposalId").GetGuid());
        Assert.Equal(1, await CountAsync(db => db.FrequencyProposals));
    }

    [ScenarioFact]
    public async Task Reading_the_pace_never_writes_a_proposal_only_registering_a_workout_does()
    {
        var (user, client) = await ThreeDaysForFiveWeeksAsync(registered: false);
        for (var i = 0; i < 3; i++)
        {
            var overview = await JsonAsync(await client.GetAsync(Url));
            Assert.Equal("PersistentReduction", overview.GetProperty("pattern").GetString()); // the pace is reported...
            Assert.Equal(JsonValueKind.Null, overview.GetProperty("pending").ValueKind);       // ...but nothing is created by reading
            var next = await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"));
            Assert.Equal("Below", next.GetProperty("frequency").GetProperty("state").GetString());
            Assert.Equal(JsonValueKind.Null, next.GetProperty("frequency").GetProperty("proposalId").ValueKind);
        }
        Assert.Equal(0, await CountAsync(db => db.FrequencyProposals));

        await RegisteredAsync(user);
        await RegisteredAsync(user); // doing it again creates no second proposal
        Assert.Equal(1, await CountAsync(db => db.FrequencyProposals));
        var shown = await JsonAsync(await client.GetAsync(Url));
        Assert.NotEqual(JsonValueKind.Null, shown.GetProperty("pending").ValueKind);
        Assert.Equal(1, await CountAsync(db => db.FrequencyProposals));
    }

    [ScenarioFact]
    public async Task A_proposal_whose_pattern_no_longer_holds_is_neither_shown_nor_accepted()
    {
        var (_, client) = await ThreeDaysForFiveWeeksAsync();
        var id = (await JsonAsync(await client.GetAsync(Url))).GetProperty("pending").GetProperty("id").GetGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            (await db.FrequencyProposals.SingleAsync(p => p.Id == id)).ToDays = "Monday,Friday"; // the pace the proposal was for has changed
            await db.SaveChangesAsync();
        }
        Assert.Equal(JsonValueKind.Null, (await JsonAsync(await client.GetAsync(Url))).GetProperty("pending").ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"{Url}/proposals/{id}/accept", null)).StatusCode);
        var plan = await JsonAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.Equal(4, plan.GetProperty("trainingDays").GetArrayLength());
    }

    [ScenarioFact]
    public async Task The_proposal_its_messages_the_adaptation_it_leaves_and_its_errors_are_in_English_when_asked()
    {
        var (_, client) = await ThreeDaysForFiveWeeksAsync();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        var overview = await JsonAsync(await client.GetAsync(Url));
        var pending = overview.GetProperty("pending");
        NewTextsInBothLanguagesTests.AssertEnglish(overview.GetProperty("message").GetString(), "overview message");
        NewTextsInBothLanguagesTests.AssertEnglish(pending.GetProperty("reason").GetString(), "proposal reason");
        foreach (var warning in pending.GetProperty("preview").GetProperty("warnings").EnumerateArray())
            NewTextsInBothLanguagesTests.AssertEnglish(warning.GetString(), "preview warning");
        var next = await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"));
        NewTextsInBothLanguagesTests.AssertEnglish(next.GetProperty("frequency").GetProperty("message").GetString(), "frequency message");

        var missing = await client.PostAsync($"{Url}/proposals/{Guid.NewGuid()}/accept", null);
        NewTextsInBothLanguagesTests.AssertEnglish((await JsonAsync(missing)).GetProperty("detail").GetString(), "error");

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"{Url}/proposals/{pending.GetProperty("id").GetGuid()}/accept", null)).StatusCode);
        var adaptations = await JsonAsync(await client.GetAsync("/api/v1/plans/current/adaptations?scope=plan"));
        var entry = adaptations.GetProperty("entries").EnumerateArray().First(e => e.GetProperty("kind").GetString() == "frequency_reorganization");
        NewTextsInBothLanguagesTests.AssertEnglish(entry.GetProperty("summary").GetString(), "adaptation summary");
        NewTextsInBothLanguagesTests.AssertEnglish(entry.GetProperty("explanation").GetString(), "adaptation explanation");
        var revert = await JsonAsync(await client.PostAsync($"{Url}/revert", null));
        NewTextsInBothLanguagesTests.AssertEnglish(revert.GetProperty("history")[0].GetProperty("reason").GetString(), "revert reason");
    }

    [ScenarioFact]
    public async Task Declining_a_proposal_does_not_offer_the_same_days_again_for_a_while()
    {
        var (_, client) = await ThreeDaysForFiveWeeksAsync();
        var id = (await JsonAsync(await client.GetAsync(Url))).GetProperty("pending").GetProperty("id").GetGuid();
        var declined = await client.PostAsync($"{Url}/proposals/{id}/dismiss", null);
        Assert.Equal(HttpStatusCode.OK, declined.StatusCode);
        var again = await JsonAsync(await client.GetAsync(Url));
        Assert.Equal(JsonValueKind.Null, again.GetProperty("pending").ValueKind);
        Assert.Equal("dismissed", again.GetProperty("history")[0].GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"{Url}/proposals/{id}/accept", null)).StatusCode);
        var plan = await JsonAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.Equal(4, plan.GetProperty("trainingDays").GetArrayLength());
    }

    [ScenarioFact]
    public async Task Accepting_changes_the_next_block_only_and_reverting_goes_back_keeping_the_history()
    {
        var (_, client) = await ThreeDaysForFiveWeeksAsync();
        var id = (await JsonAsync(await client.GetAsync(Url))).GetProperty("pending").GetProperty("id").GetGuid();
        var sessionsBefore = await CountAsync(db => db.PlannedSessions);
        var logsBefore = await CountAsync(db => db.WorkoutLogs);

        var accepted = await client.PostAsync($"{Url}/proposals/{id}/accept", null);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var overview = await JsonAsync(accepted);
        Assert.Equal(JsonValueKind.Null, overview.GetProperty("pending").ValueKind);
        Assert.True(overview.GetProperty("canRevert").GetBoolean());
        Assert.Equal("accepted", overview.GetProperty("history")[0].GetProperty("status").GetString());
        // Nothing that exists was rewritten.
        Assert.Equal(sessionsBefore, await CountAsync(db => db.PlannedSessions));
        Assert.Equal(logsBefore, await CountAsync(db => db.WorkoutLogs));
        var plan = await JsonAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.Equal(["Monday", "Wednesday", "Friday"], Days(plan.GetProperty("trainingDays")));
        Assert.True(plan.GetProperty("maxSessionMinutes").GetInt32() <= 75);
        // Accepting twice does nothing.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"{Url}/proposals/{id}/accept", null)).StatusCode);

        // The block generated from now on has three sessions a week and leaves its learning decisions, once.
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        Assert.Equal(3, week.GetProperty("sessions").GetArrayLength());
        var decisions = await CountAsync(db => db.LongitudinalDecisions);
        Assert.True(decisions > 0);
        await client.GetAsync("/api/v1/plans/current/week");
        Assert.Equal(decisions, await CountAsync(db => db.LongitudinalDecisions));
        var volume = await JsonAsync(await client.GetAsync("/api/v1/plans/current/volume-decisions"));
        // Week 5 of a 12-week plan is a deload; the block the user is in (week 6) is the first one generated with the new days.
        Assert.All(volume.GetProperty("decisions").EnumerateArray(), d => Assert.True(d.GetProperty("blockSequence").GetInt32() > 1));
        Assert.All(volume.GetProperty("decisions").EnumerateArray(), d => Assert.False(string.IsNullOrWhiteSpace(d.GetProperty("reason").GetString())));

        var revertResponse = await client.PostAsync($"{Url}/revert", null);
        Assert.True(revertResponse.IsSuccessStatusCode, await revertResponse.Content.ReadAsStringAsync());
        var reverted = await JsonAsync(revertResponse);
        Assert.False(reverted.GetProperty("canRevert").GetBoolean());
        Assert.Equal(2, reverted.GetProperty("history").GetArrayLength());
        var after = await JsonAsync(await client.GetAsync("/api/v1/plans/current"));
        Assert.Equal(["Monday", "Tuesday", "Thursday", "Friday"], Days(after.GetProperty("trainingDays")));
        Assert.Equal(75, after.GetProperty("maxSessionMinutes").GetInt32());
        // The generated block and the logs are still there; reverting again has nothing to revert.
        Assert.Equal(logsBefore, await CountAsync(db => db.WorkoutLogs));
        Assert.True(await CountAsync(db => db.PlannedSessions) >= sessionsBefore);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"{Url}/revert", null)).StatusCode);
    }

    [ScenarioFact]
    public async Task The_export_and_the_deletion_cover_the_new_tables()
    {
        var (user, client) = await ThreeDaysForFiveWeeksAsync();
        var id = (await JsonAsync(await client.GetAsync(Url))).GetProperty("pending").GetProperty("id").GetGuid();
        await client.PostAsync($"{Url}/proposals/{id}/accept", null);
        await client.GetAsync("/api/v1/plans/current/week");

        var export = await JsonAsync(await client.GetAsync("/api/v1/account/export"));
        Assert.Equal(1, export.GetProperty("frequencyProposals").GetArrayLength());
        Assert.True(export.GetProperty("longitudinalDecisions").GetArrayLength() > 0);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
        Assert.Contains(typeof(FrequencyProposal), Trazo.Infrastructure.Accounts.AccountData.UserOwned);
        Assert.True(await db.FrequencyProposals.AnyAsync(p => p.UserId == user.Id));
    }

    [ScenarioFact]
    public async Task Nobody_sees_or_decides_another_users_proposal()
    {
        var (_, owner) = await ThreeDaysForFiveWeeksAsync();
        var id = (await JsonAsync(await owner.GetAsync(Url))).GetProperty("pending").GetProperty("id").GetGuid();
        var stranger = ClientFor(await AddUserAsync("other@example.com"));
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(Url)).StatusCode); // no plan of their own
        var other = await StartOtherPlanAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsync($"{Url}/proposals/{id}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsync($"{Url}/proposals/{id}/dismiss", null)).StatusCode);
        Assert.True(await CountAsync(db => db.FrequencyProposals.Where(p => p.Id == id && p.Status == FrequencyProposal.Pending)) == 1);
    }

    private async Task<HttpClient> StartOtherPlanAsync()
    {
        var (_, client, _) = await StartPlanAsync("third@example.com");
        return client;
    }
}

public sealed class FrequencyReorganizationApiTests() : FrequencyReorganizationApiScenarios(null)
{
    /// <summary>A proposal that cannot be stored, whatever the reason, never turns a saved workout (or its undo) into an error.</summary>
    [Fact]
    public async Task A_proposal_that_cannot_be_saved_fails_neither_the_registration_nor_its_undo()
    {
        var (_, client, week) = await StartPlanAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            // Every statement on the proposals fails, as a database error would.
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE frequency_proposals RENAME TO frequency_proposals_away");
        }
        var session = week.GetProperty("sessions")[0];
        var url = $"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log";

        var logged = await client.PostAsJsonAsync(url, new { outcome = "Completed", sets = CompleteSets(session) });

        Assert.True(logged.IsSuccessStatusCode, await logged.Content.ReadAsStringAsync());
        Assert.Equal("Completed", (await JsonAsync(logged)).GetProperty("session").GetProperty("status").GetString());
        var undone = await client.DeleteAsync(url);
        Assert.True(undone.IsSuccessStatusCode, await undone.Content.ReadAsStringAsync());
        Assert.Equal(0, await CountAsync(db => db.WorkoutLogs));
    }
}

/// <summary>The same scenarios on a real PostgreSQL with the real migrations (CI job "postgres"; needs TRAZO_TEST_POSTGRES).</summary>
[Trait("Category", "Postgres")]
public sealed class PostgresFrequencyReorganizationApiTests() : FrequencyReorganizationApiScenarios(
    PostgresSettings.ConnectionString);
