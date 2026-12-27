using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Planning;
using Trazo.Domain.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// A plan the user wrote only says what they said: no goal or level is filled in for them, no load is asked for or put in the fields
/// that they did not accept, and what they read names exercises, not identifiers.
/// </summary>
public abstract class ManualPlanCoherenceScenarios(string? postgres) : LoadRecommendationBase(postgres)
{
    private static object Body(string? goal = null, string? experience = null) => new
    {
        name = "Mío", totalWeeks = 4, schedulingMode = "Sequence", goal, experience,
        days = new[] { new { title = "A", exercises = new[] { new { exerciseId = Bench, sets = 4, minRepetitions = 6, maxRepetitions = 10, targetRir = 2 } } } }
    };

    private async Task<(Guid UserId, HttpClient Client)> UserAsync(string email, bool premium = true)
    {
        var user = await AddUserAsync(email, subscribed: premium);
        return (user.Id, ClientFor(user));
    }

    private Task<(string? Goal, string? Experience, ObjectiveDeclaration Declaration)> StoredObjectiveAsync(Guid userId) => InDbAsync(async db =>
    {
        var plan = await db.TrainingPlans.AsNoTracking().SingleAsync(p => p.UserId == userId && p.Status == TrainingPlanStatus.Active);
        return (plan.Goal, plan.Experience, plan.ObjectiveDeclaration);
    });

    private static async Task<(string Goal, string Experience)> ShownObjectiveAsync(HttpClient client)
    {
        var plan = await JsonAsync(await client.GetAsync("/api/v1/plans/current"));
        return (plan.GetProperty("goal").GetString()!, plan.GetProperty("experience").GetString()!);
    }

    private static async Task<JsonElement> ExportedPlanAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/account/export");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await JsonAsync(response)).GetProperty("plans")[0];
    }

    private static async Task<JsonElement> NextLastAsync(HttpClient client) =>
        (await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"))).GetProperty("session").GetProperty("exercises")[0]
        .GetProperty("lastPerformance");

    [ScenarioFact]
    public async Task APlanWithoutAGoalIsStoredAndToldWithoutOne()
    {
        var (userId, client) = await UserAsync("nogoal@example.com", premium: false);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/plans/manual", Body())).StatusCode);

        Assert.Equal((null, null, ObjectiveDeclaration.NotDeclared), await StoredObjectiveAsync(userId));
        Assert.Equal(("NotDeclared", "NotDeclared"), await ShownObjectiveAsync(client));
        var exported = await ExportedPlanAsync(client);
        Assert.Equal(JsonValueKind.Null, exported.GetProperty("goal").ValueKind);
        Assert.Equal(JsonValueKind.Null, exported.GetProperty("experience").ValueKind);
        Assert.Equal("NotDeclared", exported.GetProperty("objectiveDeclaration").GetString());
        // The screens that used the level to estimate recovery answer without one.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/plans/current/next")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/plans/current/week")).StatusCode);
    }

    [ScenarioFact]
    public async Task WhatTheUserSaysIsKept_AndAnAppThatDoesNotSayItCannotEraseIt()
    {
        var (userId, client) = await UserAsync("goal@example.com");
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/plans/manual", Body(goal: "Strength"))).StatusCode);
        Assert.Equal(("Strength", null, ObjectiveDeclaration.Declared), await StoredObjectiveAsync(userId));
        Assert.Equal(("Strength", "NotDeclared"), await ShownObjectiveAsync(client));

        Assert.True((await client.PutAsJsonAsync("/api/v1/plans/current/manual", Body())).IsSuccessStatusCode);
        Assert.Equal(("Strength", null, ObjectiveDeclaration.Declared), await StoredObjectiveAsync(userId));

        Assert.True((await client.PutAsJsonAsync("/api/v1/plans/current/manual", Body(experience: "Advanced"))).IsSuccessStatusCode);
        Assert.Equal(("Strength", "Advanced", ObjectiveDeclaration.Declared), await StoredObjectiveAsync(userId));

        Assert.True((await client.PutAsJsonAsync("/api/v1/plans/current/manual", Body("NotDeclared", "NotDeclared"))).IsSuccessStatusCode);
        Assert.Equal((null, null, ObjectiveDeclaration.NotDeclared), await StoredObjectiveAsync(userId));

        var invalid = await client.PutAsJsonAsync("/api/v1/plans/current/manual", Body(goal: "Ganar"));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    /// <summary>Plans created before it was recorded hold a default nobody chose: kept in the row, never acted on or told as theirs.</summary>
    [ScenarioFact]
    public async Task AnOlderPlanKeepsItsRowButItsDefaultsAreNotTreatedAsSaid()
    {
        var (userId, client) = await UserAsync("legacy@example.com");
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/v1/plans/manual", Body())).StatusCode);
        async Task MakeLegacyAsync() => await InDbAsync(async db =>
        {
            var plan = await db.TrainingPlans.SingleAsync(p => p.UserId == userId);
            (plan.Goal, plan.Experience, plan.ObjectiveDeclaration) = ("GeneralFitness", "Intermediate", ObjectiveDeclaration.LegacyUnverified);
            return await db.SaveChangesAsync();
        });
        await MakeLegacyAsync();

        Assert.Equal(("NotDeclared", "NotDeclared"), await ShownObjectiveAsync(client));
        var exported = await ExportedPlanAsync(client);
        Assert.Equal(JsonValueKind.Null, exported.GetProperty("goal").ValueKind);
        Assert.Equal("LegacyUnverified", exported.GetProperty("objectiveDeclaration").GetString());
        Assert.True((await client.PutAsJsonAsync("/api/v1/plans/current/manual", Body())).IsSuccessStatusCode);
        Assert.Equal(("GeneralFitness", "Intermediate", ObjectiveDeclaration.LegacyUnverified), await StoredObjectiveAsync(userId));

        // Saying one of the two does not turn the default of the other into something they said.
        Assert.True((await client.PutAsJsonAsync("/api/v1/plans/current/manual", Body(goal: "Hypertrophy"))).IsSuccessStatusCode);
        Assert.Equal(("Hypertrophy", null, ObjectiveDeclaration.Declared), await StoredObjectiveAsync(userId));
    }

    /// <summary>Before manual plans stopped being rewritten, the engine put loads in them that nobody accepted.</summary>
    [ScenarioTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ALoadNobodyAcceptedIsNeverAskedFor(bool premium)
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        await InDbAsync(async db =>
        {
            var row = await db.PlannedSessions.SingleAsync(s => s.Id == account.Sessions[2]);
            Assert.True(Trazo.Training.TrainingAdaptationPrescriptionAdjuster.TrySetLoad(
                row.PrescriptionJson, Bench, 70m, "Según tu último registro: sube la carga.", out var updated, out _));
            row.PrescriptionJson = updated;
            return await db.SaveChangesAsync();
        });
        if (!premium) await ExpireAsync(account.User.Id);
        var stored = await StoredAsync(account.PlanId);

        var exercise = await ExerciseOfAsync(account.Client, account.Sessions[2]);
        Assert.Equal(JsonValueKind.Null, exercise.GetProperty("targetLoadKg").ValueKind);
        Assert.Equal(JsonValueKind.Null, exercise.GetProperty("loadBasis").ValueKind);
        var last = await NextLastAsync(account.Client); // the card of the next session, which is this one
        if (premium)
        {
            Assert.Equal(60m, Kg(last, "suggestedLoadKg"));
            Assert.Equal(JsonValueKind.Null, (await TheOneAsync(account)).GetProperty("currentTargetKg").ValueKind);
        }
        else Assert.Equal(JsonValueKind.Null, last.GetProperty("suggestedLoadKg").ValueKind);
        Assert.Equal(stored, await StoredAsync(account.PlanId)); // hidden, not deleted
    }

    [ScenarioFact]
    public async Task AnAcceptedLoadIsAskedOnlyInItsSession_AndARefusedOneIsNotAskedAnywhere()
    {
        var account = await StartAsync();
        await EarnAnIncreaseAsync(account);
        Assert.True((await DismissAsync(account.Client, await TheOneAsync(account))).IsSuccessStatusCode);
        Assert.Empty(await RecommendationsAsync(account.Client));
        foreach (var session in account.Sessions.Skip(2).Take(3))
        {
            var exercise = await ExerciseOfAsync(account.Client, session);
            Assert.Equal(JsonValueKind.Null, exercise.GetProperty("targetLoadKg").ValueKind);
        }
        Assert.Equal(60m, Kg(await NextLastAsync(account.Client), "suggestedLoadKg"));

        await LogAsync(account.Client, account.Sessions[2]); // new data: it may be offered again
        var offered = await TheOneAsync(account);
        Assert.True((await AcceptAsync(account.Client, offered)).IsSuccessStatusCode);
        Assert.Equal(Kg(offered, "proposedKg"), await ShownTargetAsync(account.Client, account.Sessions[3]));
        Assert.Null(await ShownTargetAsync(account.Client, account.Sessions[4]));
    }

    [ScenarioTheory]
    [InlineData("es", "Ejercicio bench-press")]
    [InlineData("fr", "Développé couché")]
    public async Task ThePainNoticeNamesTheExercise(string language, string name)
    {
        await InDbAsync(async db =>
        {
            db.ExerciseCatalogTranslations.Add(new ExerciseCatalogTranslation
            {
                ExerciseId = Bench, LanguageCode = "fr", Name = "Développé couché", Status = "published", UpdatedAt = Clock.GetUtcNow()
            });
            return await db.SaveChangesAsync();
        });
        var account = await StartAsync();
        account.Client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        var report = (await LogAsync(account.Client, account.Sessions[0], pain: true)).GetProperty("adaptation");

        var notes = report.GetProperty("notes").EnumerateArray().Select(n => n.GetString()!).ToList();
        Assert.Contains(notes, n => n.StartsWith($"{name}: ", StringComparison.Ordinal));
        Assert.DoesNotContain(notes, n => n.StartsWith($"{Bench}: ", StringComparison.Ordinal));
    }

    /// <summary>An exercise whose name nobody knows any more is said so, never by its identifier.</summary>
    [ScenarioFact]
    public async Task APauseOfAnExerciseThatIsGoneIsNotNamedByItsIdentifier()
    {
        var (userId, client) = await UserAsync("gone@example.com");
        await InDbAsync(async db =>
        {
            db.PainHolds.Add(new PainHold { Id = Guid.NewGuid(), UserId = userId, ExerciseId = "gone-exercise", OpenedAt = Clock.GetUtcNow() });
            return await db.SaveChangesAsync();
        });
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");

        var hold = Assert.Single((await JsonAsync(await client.GetAsync("/api/v1/plans/pain-holds"))).EnumerateArray());

        Assert.Equal("An exercise that is no longer in the catalogue", hold.GetProperty("exerciseName").GetString());
    }
}

public sealed class ManualPlanCoherenceTests() : ManualPlanCoherenceScenarios(null);

/// <summary>The same on a real PostgreSQL with the real migrations (CI job "postgres").</summary>
[Trait("Category", "Postgres")]
public sealed class PostgresManualPlanCoherenceTests() : ManualPlanCoherenceScenarios(PostgresSettings.ConnectionString);

public sealed class NoteIdentifierTests
{
    [ScenarioTheory]
    [InlineData("bench-press: Dolor, no se sube la carga.", "bench-press")]
    [InlineData("ex-HorizontalPush: Dolor.", "ex-HorizontalPush")]
    public void AnExerciseIdentifierIsRecognised(string note, string id) =>
        Assert.Equal(id, Trazo.Infrastructure.Planning.TrainingPlanService.ExerciseNote().Match(note).Groups["id"].Value);

    [ScenarioTheory]
    [InlineData("Chest: objetivo de 10 series efectivas por semana.")]
    [InlineData("Aviso: revisa tu plan.")]
    [InlineData("No se recupera ninguna serie porque hay dolor sin resolver.")]
    public void AMuscleOrAPlainSentenceIsNotTakenForAnExercise(string note) =>
        Assert.False(Trazo.Infrastructure.Planning.TrainingPlanService.ExerciseNote().Match(note).Success);
}
