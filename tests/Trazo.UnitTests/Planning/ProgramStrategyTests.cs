using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Domain.Identity;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// A plan keeps the generation rules of its program for its whole life: whole plans lived through the real API and database
/// (SQLite, and the same on real PostgreSQL in CI), week after week, training what is prescribed. The express program is the
/// one with a rule today: sessions of 25 minutes, under the 35 an ordinary plan requires.
/// </summary>
public abstract class ProgramStrategyScenarios : PlansApiBase
{
    private const string Express = "express-hypertrophy-3";
    private readonly AdjustableClock _clock;

    protected ProgramStrategyScenarios(string? postgres) : this(postgres, new AdjustableClock(Now)) { }

    private ProgramStrategyScenarios(string? postgres, AdjustableClock clock) : base(enforced: false, postgres, clock) => _clock = clock;

    private async Task<T> InDbAsync<T>(Func<TrazoDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
    }

    private Task<TrainingPlan> PlanAsync() => InDbAsync(db => db.TrainingPlans.AsNoTracking().SingleAsync());

    private Task<List<TrainingMesocycle>> BlocksAsync() => InDbAsync(db =>
        db.TrainingMesocycles.AsNoTracking().Include(m => m.Sessions).OrderBy(m => m.Sequence).ToListAsync());

    private static JsonElement Snapshot(TrainingMesocycle block) => JsonDocument.Parse(block.GenerationSnapshotJson!).RootElement;

    private async Task<TrazoUser> StartProgramAsync(string program, object? body = null)
    {
        var user = await AddUserAsync($"{program}@example.com");
        var created = await ClientFor(user).PostAsJsonAsync($"/api/v1/plans/programs/{program}", body ?? new { });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return user;
    }

    /// <summary>
    /// One calendar week after another: reads the week (which generates the block when it is the first of one), trains every
    /// session on its date and moves on. A new client each week, as the access token expires.
    /// </summary>
    private async Task TrainAsync(TrazoUser user, int fromWeek, int toWeek)
    {
        for (var week = fromWeek; week <= toWeek; week++)
        {
            _clock.Now = Now.AddDays((week - 1) * 7);
            var read = await ClientFor(user).GetAsync("/api/v1/plans/current/week");
            Assert.True(read.IsSuccessStatusCode, await read.Content.ReadAsStringAsync());
            var view = await JsonAsync(read);
            Assert.Equal(week, view.GetProperty("weekNumber").GetInt32());
            var sessions = view.GetProperty("sessions").EnumerateArray().ToList();
            Assert.True(sessions.Count > 0, $"week {week} has no sessions: {view}");
            // Trained on its own day, as a person who keeps up: a week logged all at once reads as fewer training days.
            foreach (var session in sessions.OrderBy(s => s.GetProperty("date").GetString(), StringComparer.Ordinal))
            {
                var date = DateOnly.Parse(session.GetProperty("date").GetString()!, CultureInfo.InvariantCulture);
                _clock.Now = new DateTimeOffset(date.ToDateTime(new TimeOnly(18, 0)), TimeSpan.Zero);
                var logged = await ClientFor(user).PostAsJsonAsync(
                    $"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log",
                    new { outcome = "Completed", sets = CompleteSets(session, kg: 20m, reps: 12, rir: 3) });
                Assert.True(logged.IsSuccessStatusCode, await logged.Content.ReadAsStringAsync());
            }
        }
    }

    private static void AssertGeneratedAs(TrainingMesocycle block, string program, int minimumMinutes)
    {
        Assert.Equal(MesocycleGenerationTrace.SnapshotSchemaVersion, block.SnapshotSchemaVersion);
        var strategy = Snapshot(block).GetProperty("strategy");
        Assert.Equal(program, strategy.GetProperty("programId").GetString());
        Assert.Equal(1, strategy.GetProperty("version").GetInt32());
        Assert.Equal(minimumMinutes, strategy.GetProperty("minimumSessionMinutes").GetInt32());
    }

    [ScenarioFact]
    public async Task Every_block_of_an_express_plan_is_generated_with_its_rules_up_to_the_last_week()
    {
        var user = await StartProgramAsync(Express);
        var stored = ProgramStrategy.FromJson((await PlanAsync()).GenerationStrategyJson);
        Assert.Equal(new ProgramStrategy(Express, 1, 25), stored);

        await TrainAsync(user, 1, 12);

        var plan = await PlanAsync();
        var blocks = await BlocksAsync();
        Assert.Equal(12, blocks.Sum(b => b.Weeks));
        Assert.True(blocks.Count >= 3, $"{blocks.Count} blocks");
        Assert.Contains(blocks, b => b.IsDeload);
        Assert.Equal(stored, ProgramStrategy.FromJson(plan.GenerationStrategyJson));
        Assert.All(blocks, block =>
        {
            AssertGeneratedAs(block, Express, 25);
            Assert.Equal(25, Snapshot(block).GetProperty("profile").GetProperty("maxSessionMinutes").GetInt32());
            Assert.Equal(3 * block.Weeks, block.Sessions.Count);
            Assert.All(block.Sessions, s => Assert.InRange(s.EstimatedDurationMinutes, 1, 25));
        });

        // The rest of the engine keeps working on those blocks: what was trained is read, exercises are carried or rotated
        // from the previous block, the history is analysed and the deload is lighter.
        var later = blocks.Skip(1).ToList();
        Assert.All(later, b => Assert.NotEmpty(Snapshot(b).GetProperty("inputs").GetProperty("previousBlockExerciseIds").EnumerateArray()));
        Assert.Contains(later, b => Snapshot(b).GetProperty("inputs").GetProperty("loadReferences").GetProperty("items").GetArrayLength() > 0);
        Assert.True(await InDbAsync(db => db.MuscleWeekObservations.AnyAsync(o => o.PlanId == plan.Id)));
        var deload = blocks.First(b => b.IsDeload);
        var before = blocks.Last(b => b.Sequence < deload.Sequence);
        static double SetsPerWeek(TrainingMesocycle b) =>
            b.Sessions.Sum(s => PrescriptionJson.Read(s.PrescriptionJson).Sum(e => e.Sets)) / (double)b.Weeks;
        Assert.True(SetsPerWeek(deload) < SetsPerWeek(before), $"{SetsPerWeek(deload)} / {SetsPerWeek(before)}");
    }

    [ScenarioFact]
    public async Task Every_block_of_a_dense_plan_keeps_its_supersets_rotation_and_adaptations()
    {
        const string density = "advanced-density-3";
        // The small test catalog declares no techniques: the ones the real catalog admits are what makes an exercise pairable.
        await InDbAsync(async db =>
        {
            var admitted = new[] { "chest-press-machine", "machine-shoulder-press", "seated-cable-row", "lat-pulldown" };
            foreach (var item in await db.ExerciseCatalog.ToListAsync())
                if (item.MovementPattern == "Accessory" || admitted.Contains(item.Id)) item.AllowedTechniques = ["DropSet", "MyoReps"];
            return await db.SaveChangesAsync();
        });
        var user = await StartProgramAsync(density, new
        {
            availableEquipment = new[]
            {
                "barbell", "bench", "squat-rack", "dumbbell", "cable", "pull-up-bar", "chest-press-machine", "shoulder-press-machine",
                "leg-press-machine", "leg-curl-machine", "leg-extension-machine", "calf-raise-machine"
            }
        });
        var stored = ProgramStrategy.FromJson((await PlanAsync()).GenerationStrategyJson);
        Assert.Equal(new ProgramStrategy(density, 1, 30, Density: true), stored);

        await TrainAsync(user, 1, 12);

        var plan = await PlanAsync();
        var blocks = await BlocksAsync();
        Assert.Equal(12, blocks.Sum(b => b.Weeks));
        Assert.True(blocks.Count >= 3, $"{blocks.Count} blocks");
        Assert.Equal(stored, ProgramStrategy.FromJson(plan.GenerationStrategyJson));
        Assert.All(blocks, block =>
        {
            AssertGeneratedAs(block, density, 30);
            Assert.True(Snapshot(block).GetProperty("strategy").GetProperty("density").GetBoolean());
            Assert.True(Snapshot(block).GetProperty("supersets").GetProperty("allowed").GetBoolean());
            Assert.Equal(3 * block.Weeks, block.Sessions.Count);
            Assert.All(block.Sessions, s =>
            {
                Assert.InRange(s.EstimatedDurationMinutes, 1, 35);
                Assert.NotEmpty(PrescriptionJson.Supersets(s.PrescriptionJson));
            });
        });

        var later = blocks.Skip(1).ToList();
        Assert.All(later, b => Assert.NotEmpty(Snapshot(b).GetProperty("inputs").GetProperty("previousBlockExerciseIds").EnumerateArray()));
        Assert.Contains(later, b => Snapshot(b).GetProperty("inputs").GetProperty("loadReferences").GetProperty("items").GetArrayLength() > 0);
        Assert.True(await InDbAsync(db => db.MuscleWeekObservations.AnyAsync(o => o.PlanId == plan.Id)));
        static HashSet<string> Exercises(TrainingMesocycle b) =>
            b.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).Select(e => e.ExerciseId).ToHashSet();
        var training = blocks.Where(b => !b.IsDeload).ToList();
        Assert.Contains(training.Skip(1), b => !Exercises(b).SetEquals(Exercises(training[0])));
        var deload = blocks.First(b => b.IsDeload);
        var before = blocks.Last(b => b.Sequence < deload.Sequence);
        static double SetsPerWeek(TrainingMesocycle b) =>
            b.Sessions.Sum(s => PrescriptionJson.Read(s.PrescriptionJson).Sum(e => e.Sets)) / (double)b.Weeks;
        Assert.True(SetsPerWeek(deload) < SetsPerWeek(before), $"{SetsPerWeek(deload)} / {SetsPerWeek(before)}");
    }

    [ScenarioFact]
    public async Task A_sequence_program_keeps_its_strategy_and_its_rotation_from_block_to_block()
    {
        var user = await StartProgramAsync("upper-lower-5");
        // The weeks of a sequence plan advance with the sessions trained, not with the calendar.
        for (var period = 1; period <= 9; period++)
        {
            _clock.Now = Now.AddDays((period - 1) * 7 + 5);
            var client = ClientFor(user);
            var view = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
            foreach (var session in view.GetProperty("sessions").EnumerateArray())
            {
                var logged = await client.PostAsJsonAsync(
                    $"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log",
                    new { outcome = "Completed", sets = CompleteSets(session, kg: 20m, reps: 12, rir: 3) });
                Assert.True(logged.IsSuccessStatusCode, await logged.Content.ReadAsStringAsync());
            }
        }

        var blocks = await BlocksAsync();
        Assert.True(blocks.Count >= 2, $"{blocks.Count} blocks");
        Assert.All(blocks, b => AssertGeneratedAs(b, "upper-lower-5", 35));
        var positions = blocks.Select(b => Snapshot(b).GetProperty("inputs").GetProperty("rotationPosition").GetInt32()).ToList();
        Assert.Equal(positions.Order().Distinct(), positions);
    }

    [ScenarioFact]
    public async Task The_strategy_stored_in_the_plan_rules_even_when_the_library_no_longer_has_that_program()
    {
        var user = await StartProgramAsync(Express);
        // As a plan whose recipe was later retired or changed: nothing is looked up again.
        await InDbAsync(db => db.Database.ExecuteSqlRawAsync(
            "UPDATE training_plans SET \"GenerationStrategyJson\" = REPLACE(\"GenerationStrategyJson\", 'express-hypertrophy-3', 'retired-program')"));
        Assert.Null(ProgramLibrary.Find("retired-program"));

        await TrainAsync(user, 1, 5);

        var blocks = await BlocksAsync();
        Assert.True(blocks.Count > 1);
        AssertGeneratedAs(blocks.Last(), "retired-program", 25);
    }

    [ScenarioFact]
    public async Task The_strategy_of_a_plan_cannot_be_rewritten()
    {
        await StartProgramAsync(Express);

        await Assert.ThrowsAsync<InvalidOperationException>(() => InDbAsync(async db =>
        {
            (await db.TrainingPlans.SingleAsync()).GenerationStrategyJson = null;
            return await db.SaveChangesAsync();
        }));
    }

    [ScenarioFact]
    public async Task An_express_plan_can_change_its_session_time_within_its_own_minimum_and_keeps_it_in_the_next_block()
    {
        var user = await StartProgramAsync(Express);
        var client = ClientFor(user);
        Task<HttpResponseMessage> Minutes(int minutes) => client.PutAsJsonAsync("/api/v1/plans/current/session-minutes", new { minutes });

        var longer = await Minutes(40);
        Assert.True(longer.IsSuccessStatusCode, await longer.Content.ReadAsStringAsync());
        var back = await Minutes(30);
        Assert.True(back.IsSuccessStatusCode, await back.Content.ReadAsStringAsync());
        var tooShort = await Minutes(24);
        Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
        Assert.Contains("25", await tooShort.Content.ReadAsStringAsync());

        await TrainAsync(user, 1, 5);

        var last = (await BlocksAsync()).Last();
        Assert.True(last.Sequence > 1);
        AssertGeneratedAs(last, Express, 25);
        Assert.All(last.Sessions, s => Assert.InRange(s.EstimatedDurationMinutes, 1, 30));
    }

    [ScenarioFact]
    public async Task A_plan_from_the_users_own_profile_has_no_strategy_and_keeps_the_ordinary_minimum()
    {
        var (user, client, _) = await StartPlanAsync("own@example.com");
        var refused = await client.PutAsJsonAsync("/api/v1/plans/current/session-minutes", new { minutes = 30 });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

        await TrainAsync(user, 1, 5);

        Assert.Null((await PlanAsync()).GenerationStrategyJson);
        var blocks = await BlocksAsync();
        Assert.True(blocks.Count > 1);
        Assert.All(blocks, b => Assert.Equal(JsonValueKind.Null, Snapshot(b).GetProperty("strategy").ValueKind));
    }

    [ScenarioFact]
    public async Task A_program_plan_older_than_the_strategy_keeps_generating_as_before()
    {
        var user = await StartProgramAsync("full-body-3");
        // The row as the previous version wrote it: no strategy.
        await InDbAsync(db => db.Database.ExecuteSqlRawAsync("UPDATE training_plans SET \"GenerationStrategyJson\" = NULL"));

        await TrainAsync(user, 1, 6);

        var blocks = await BlocksAsync();
        Assert.True(blocks.Count > 1);
        Assert.All(blocks.Skip(1), b =>
        {
            Assert.Equal(JsonValueKind.Null, Snapshot(b).GetProperty("strategy").ValueKind);
            Assert.NotEmpty(b.Sessions);
        });
    }

    [ScenarioFact]
    public async Task A_manual_plan_never_receives_a_program_strategy()
    {
        var client = ClientFor(await AddUserAsync("manual@example.com"));
        var created = await client.PostAsJsonAsync("/api/v1/plans/manual", new
        {
            name = "Hipertrofia exprés · 3 días", totalWeeks = 8,
            days = new[] { new { day = "Monday", title = "Monday", exercises = new[] { new { exerciseId = "push-up", sets = 3, minRepetitions = 8, maxRepetitions = 12 } } },
                           new { day = "Thursday", title = "Thursday", exercises = new[] { new { exerciseId = "plank", sets = 3, minRepetitions = 8, maxRepetitions = 12 } } } }
        });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());

        Assert.Null((await PlanAsync()).GenerationStrategyJson);
        Assert.All(await BlocksAsync(), b => Assert.Null(b.GenerationSnapshotJson));
    }

    [ScenarioFact]
    public async Task The_account_export_includes_the_strategy_of_the_plan()
    {
        var user = await StartProgramAsync(Express);

        var export = await ClientFor(user).GetAsync("/api/v1/account/export");

        Assert.True(export.IsSuccessStatusCode, await export.Content.ReadAsStringAsync());
        var strategy = (await JsonAsync(export)).GetProperty("plans")[0].GetProperty("strategy");
        Assert.Equal(Express, strategy.GetProperty("programId").GetString());
    }
}

public sealed class ProgramStrategyTests() : ProgramStrategyScenarios(null);

[Trait("Category", "Postgres")]
public sealed class PostgresProgramStrategyTests() : ProgramStrategyScenarios(PostgresSettings.ConnectionString);

public sealed class ProgramStrategyUnitTests
{
    private static readonly string[] Gym = ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"];

    private static PlanProfile ProfileOfProgram(ProgramRecipe recipe)
    {
        var (request, _) = ProgramLibrary.Request(recipe, new PlanProfileInput(
            null, null, null, null, null, null, Gym, null, null, null, null, null));
        var parsed = PlanProfileParser.Parse(request, new DateOnly(2026, 11, 30), recipe.Strategy);
        Assert.True(parsed.Succeeded, string.Join(" | ", parsed.Errors.SelectMany(e => e.Value)));
        return parsed.Profile!;
    }

    private static readonly MesocycleSlot Block = new(2, 1, "accumulation", 5, 4);

    [Fact]
    public void Only_the_programs_with_a_rule_change_what_is_generated()
    {
        foreach (var recipe in ProgramLibrary.All.Where(r => r.MinimumSessionMinutes == PlanProfileParser.MinimumSessionMinutes))
        {
            var profile = ProfileOfProgram(recipe);
            var with = MesocycleGenerator.Generate(profile, 7, Block, RealCatalog.Candidates());
            var without = MesocycleGenerator.Generate(profile with { Strategy = null }, 7, Block, RealCatalog.Candidates());
            Assert.True(with.Succeeded, recipe.Id);
            Assert.Equal(without.Sessions, with.Sessions);
        }
    }

    [Fact]
    public void The_fallback_without_learned_targets_keeps_the_strategy_of_the_plan()
    {
        var profile = ProfileOfProgram(ProgramLibrary.Find("express-hypertrophy-3")!);
        var learned = new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Chest] = 9m };
        var attempts = 0;

        // The attempt with learned targets fails; the second is the real generator on the same profile.
        var (generation, used) = TrainingPlanService.GenerateWithFallback(learned, targets =>
        {
            attempts++;
            return targets is null
                ? MesocycleGenerator.Generate(profile, 7, Block, RealCatalog.Candidates())
                : new MesocycleGeneration([], ["impossible"], null);
        });

        Assert.Equal(2, attempts);
        Assert.Null(used);
        Assert.True(generation.Succeeded, string.Join(" | ", generation.Errors));
        Assert.All(generation.Sessions, s => Assert.InRange(s.EstimatedDurationMinutes, 1, 25));
        // Without the strategy the same profile cannot be generated at all.
        Assert.False(MesocycleGenerator.Generate(profile with { Strategy = null }, 7, Block, RealCatalog.Candidates()).Succeeded);
    }

    [Fact]
    public void The_fallback_without_learned_targets_keeps_a_dense_plan_dense()
    {
        var profile = ProfileOfProgram(ProgramLibrary.Find("advanced-density-3")!);
        var learned = new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Chest] = 9m };

        var (generation, used) = TrainingPlanService.GenerateWithFallback(learned, targets => targets is null
            ? MesocycleGenerator.Generate(profile, 7, Block, RealCatalog.Candidates())
            : new MesocycleGeneration([], ["impossible"], null));

        Assert.Null(used);
        Assert.True(generation.Succeeded, string.Join(" | ", generation.Errors));
        Assert.Contains(generation.Sessions, s => PrescriptionJson.Supersets(s.PrescriptionJson).Count > 0);
    }

    [Fact]
    public void A_stored_strategy_without_a_newer_rule_reads_with_that_rule_off()
    {
        var stored = ProgramStrategy.FromJson("""{"programId":"full-body-3","version":1}""")!;

        Assert.Equal(PlanProfileParser.MinimumSessionMinutes, stored.MinimumSessionMinutes);
        Assert.False(stored.Density);
        Assert.Equal("""{"programId":"full-body-3","version":1,"minimumSessionMinutes":35}""", stored.ToJson());
        Assert.Null(ProgramStrategy.FromJson(null));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    public void A_stored_strategy_that_cannot_be_read_is_never_ignored(string json) =>
        Assert.ThrowsAny<Exception>(() => ProgramStrategy.FromJson(json));
}
