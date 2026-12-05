using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// With a shoulder limitation a press keeps two repetitions in reserve in every week of a block, also when its range needed no
/// change: the peak week of the ramp used to leave it at one.
/// </summary>
public sealed class ShoulderPressReserveTests
{
    private static readonly string[] Shoulder = ["Shoulder"];
    private static readonly HashSet<string> Presses = new(["db-bench-press"]);

    private static TrainingExercisePrescription Press(int min, int max, decimal? rir, decimal? load = 24m) => new(
        "db-bench-press", "1", "Press", 1, 4, min, max, rir, 120, TrainingProgressionRule.DoubleProgression, "x",
        [TrainingMuscleGroup.Chest], [], TargetLoadKg: load, LoadBasis: load is null ? null : "b");

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void ALowReserveIsRaisedWithoutTouchingARangeThatWasAlreadyModerate(int rir)
    {
        var guarded = LimitationRules.ProtectPresses([Press(6, 12, rir)], Shoulder, Presses).Single();

        Assert.Equal(2m, guarded.TargetRepetitionsInReserve);
        Assert.Equal((6, 12), (guarded.MinRepetitions, guarded.MaxRepetitions));
        // The range is the same, so the load written for it stays.
        Assert.Equal(24m, guarded.TargetLoadKg);
    }

    [Fact]
    public void APressAlreadyInsideTheProtectionIsLeftAsItIs()
    {
        var press = Press(8, 12, 3m);
        Assert.Same(press, LimitationRules.ProtectPresses([press], Shoulder, Presses).Single());
        var other = Press(8, 12, 1m);
        Assert.Same(other, LimitationRules.ProtectPresses([other], ["Knee"], Presses).Single());
    }

    [Fact]
    public void AStoredSessionOnlyChangesTheReserve_AndKeepsWhatTheUserFixedElsewhere()
    {
        var root = JsonNode.Parse(PrescriptionJson.Serialize([Press(8, 10, 1m)]))!.AsObject();
        root["exercises"]![0]![UserAdjustments.FixedMark] = new JsonArray("minRepetitions", "targetRepetitionsInReserve");

        var stored = LimitationRules.ProtectStored(root.ToJsonString(), Shoulder, Presses);

        var press = PrescriptionJson.Read(stored).Single();
        Assert.Equal((8, 10, 2m, 24m), (press.MinRepetitions, press.MaxRepetitions, press.TargetRepetitionsInReserve!.Value, press.TargetLoadKg!.Value));
        var marks = JsonNode.Parse(stored)!["exercises"]![0]![UserAdjustments.FixedMark]!.AsArray().Select(m => (string)m!).ToArray();
        Assert.Equal(["minRepetitions"], marks);
        Assert.Equal(stored, LimitationRules.ProtectStored(stored, Shoulder, Presses));
    }

    [Fact]
    public void EveryWeekOfEveryKindOfBlockKeepsThePressesProtected()
    {
        var catalog = RealCatalog.Candidates();
        var presses = LimitationRules.PressIds(catalog);
        string[][] materials = [[], ["dumbbell", "bench", "pull-up-bar"]];
        var slots = new[]
        {
            new MesocycleSlot(1, 1, "accumulation", 1, 4), new MesocycleSlot(3, 1, IntensificationPhase.PhaseType, 9, 4),
            new MesocycleSlot(2, 1, "deload", 5, 1)
        };
        var broken = new List<string>();
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        foreach (var level in Enum.GetValues<TrainingExperience>())
        foreach (var days in new[] { 3, 4 })
        foreach (var material in materials)
        foreach (var slot in slots)
        foreach (var seed in new[] { 1, 7 })
        {
            var profile = PlanTestCatalog.Profile(goal, level, days, material, null, Shoulder, 12, 75);
            var generation = MesocycleGenerator.Generate(profile, seed, slot, catalog);
            Assert.True(generation.Succeeded, string.Join("; ", generation.Errors));
            broken.AddRange(generation.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)
                .Where(e => presses.Contains(e.ExerciseId) && (e.MinRepetitions < 6 || e.TargetRepetitionsInReserve is null or < 2m))
                .Select(e => $"{goal} {level} {days}d {slot.PhaseType} week {s.WeekNumber}: {e.ExerciseId} {e.MinRepetitions} reps, reserve {e.TargetRepetitionsInReserve}")));
        }
        Assert.True(broken.Count == 0, $"{broken.Count} unprotected presses, such as {string.Join(" | ", broken.Take(3))}");
    }
}

/// <summary>Plans stored before the fix are repaired, and neither history nor later operations bring the old reserve back.</summary>
public sealed class ShoulderPressReserveStoredPlanTests() : PlansApiBase(enforced: false)
{
    private static string WithLowReserve(string json, IReadOnlySet<string> presses)
    {
        var root = JsonNode.Parse(json)!.AsObject();
        foreach (var item in root["exercises"]!.AsArray().OfType<JsonObject>())
            if (presses.Contains((string)item["exerciseId"]!))
                item["targetRepetitionsInReserve"] = 1;
        return root.ToJsonString();
    }

    [Fact]
    public async Task PendingSessionsStoredBeforeTheFixAreRepairedOnce_AndDoneOnesAreLeftAlone()
    {
        var (user, client, _) = await StartPlanAsync(profile: Profile(goal: "Strength", limitations: new[] { "Shoulder" }));
        var presses = LimitationRules.PressIds(PlanTestCatalog.Candidates());
        Dictionary<Guid, string> done;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            var sessions = await db.PlannedSessions.Where(s => db.TrainingPlans.Any(p => p.Id == s.PlanId && p.UserId == user.Id))
                .OrderBy(s => s.SequenceIndex).ToListAsync();
            foreach (var session in sessions) session.PrescriptionJson = WithLowReserve(session.PrescriptionJson, presses);
            var history = sessions.First(s => PrescriptionJson.Read(s.PrescriptionJson).Any(e => presses.Contains(e.ExerciseId)));
            history.Status = PlannedSessionStatus.Completed;
            done = new() { [history.Id] = history.PrescriptionJson };
            await db.SaveChangesAsync();
        }

        int first, second;
        using (var scope = _factory.Services.CreateScope())
            first = await ShoulderPressRepair.RunAsync(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());
        using (var scope = _factory.Services.CreateScope())
            second = await ShoulderPressRepair.RunAsync(scope.ServiceProvider.GetRequiredService<TrazoDbContext>());

        Assert.True(first > 0);
        Assert.Equal(0, second);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            var sessions = await db.PlannedSessions.AsNoTracking().ToListAsync();
            foreach (var session in sessions)
            {
                if (done.TryGetValue(session.Id, out var before))
                    Assert.Equal(before, session.PrescriptionJson);
                else
                    Assert.All(PrescriptionJson.Read(session.PrescriptionJson).Where(e => presses.Contains(e.ExerciseId)),
                        e => Assert.True(e.TargetRepetitionsInReserve >= 2m));
            }
        }
    }

    [Fact]
    public async Task AnotherProcessRepairingAtTheSameTimeDoesNotStopTheStartUp()
    {
        var (_, _, _) = await StartPlanAsync(profile: Profile(goal: "Strength", limitations: new[] { "Shoulder" }));
        var presses = LimitationRules.PressIds(PlanTestCatalog.Candidates());
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            foreach (var session in await db.PlannedSessions.ToListAsync())
                session.PrescriptionJson = WithLowReserve(session.PrescriptionJson, presses);
            await db.SaveChangesAsync();
        }
        // The other process gets in right between the reading and the saving of the first session.
        Race.Arm(async () =>
        {
            using var other = _factory.Services.CreateScope();
            await ShoulderPressRepair.RunAsync(other.ServiceProvider.GetRequiredService<TrazoDbContext>());
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            await ShoulderPressRepair.RunAsync(db);
            Assert.All((await db.PlannedSessions.AsNoTracking().ToListAsync()).SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))
                .Where(e => presses.Contains(e.ExerciseId)), e => Assert.True(e.TargetRepetitionsInReserve >= 2m));
        }
    }

    [Fact]
    public async Task UndoingAWorkoutDoesNotBringBackAPressWithoutItsReserve()
    {
        var (user, client, week) = await StartPlanAsync(profile: Profile(goal: "Strength", limitations: new[] { "Shoulder" }));
        var presses = LimitationRules.PressIds(PlanTestCatalog.Candidates());
        var logged = week.GetProperty("sessions")[0];
        var loggedId = logged.GetProperty("id").GetGuid();
        var sets = logged.GetProperty("exercises").EnumerateArray().Select(e => new
        {
            exerciseId = e.GetProperty("exerciseId").GetString(), setNumber = 1, weightKg = 40, repetitions = 8, rir = 2, completed = true
        }).ToArray();
        (await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{loggedId}/log", new { outcome = "Completed", sets })).EnsureSuccessStatusCode();

        // The workout is recorded as having changed a later session that, before it, was stored without the protection.
        Guid changedId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            var log = await db.WorkoutLogs.SingleAsync(l => l.PlannedSessionId == loggedId);
            var later = (await db.PlannedSessions.Where(s => s.PlanId == log.PlanId && s.Status == PlannedSessionStatus.Planned)
                .OrderBy(s => s.SequenceIndex).ToListAsync()).First(s => PrescriptionJson.Read(s.PrescriptionJson).Any(e => presses.Contains(e.ExerciseId)));
            changedId = later.Id;
            // Only this record: another of the same log would be peeled off first and hide what is being tested.
            db.PlanAdaptations.RemoveRange(await db.PlanAdaptations.Where(x => x.WorkoutLogId == log.Id).ToListAsync());
            db.PlanAdaptations.Add(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = log.PlanId, WorkoutLogId = log.Id, Kind = "raise_reserve", ExerciseIds = [],
                SessionsChanged = 1, AppliedAt = log.LoggedAt, Explanation = "x", Source = PrescriptionSources.Engine,
                SchemaVersion = PrescriptionChangeTrace.SchemaVersion,
                ChangesJson = PrescriptionChangeTrace.Serialize([new SessionChange(PrescriptionChangeTrace.Modified, later.Id, later.MesocycleId,
                    later.WeekNumber, later.SequenceIndex, WithLowReserve(later.PrescriptionJson, presses), later.PrescriptionJson)])
            });
            await db.SaveChangesAsync();
        }

        var undone = await client.DeleteAsync($"/api/v1/plans/current/sessions/{loggedId}/log");
        Assert.True(undone.IsSuccessStatusCode, await undone.Content.ReadAsStringAsync());

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            var session = await db.PlannedSessions.AsNoTracking().SingleAsync(s => s.Id == changedId);
            Assert.All(PrescriptionJson.Read(session.PrescriptionJson).Where(e => presses.Contains(e.ExerciseId)),
                e => Assert.True(e.TargetRepetitionsInReserve >= 2m));
        }
    }
}
