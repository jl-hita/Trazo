using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trazo.Application.Planning.Longitudinal;
using Trazo.Domain.Planning;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>An automatically placed deload is only left out with positive evidence that it is not needed.</summary>
public sealed class DeloadNeedTests
{
    private static List<MuscleWeekObservation> Block(Action<MuscleWeekObservation>? change = null, int weeks = 4) =>
        Enumerable.Range(1, weeks).SelectMany(week => new[] { "Chest", "Lats" }.Select(muscle =>
        {
            var row = new MuscleWeekObservation
            {
                Id = Guid.NewGuid(), UserId = Guid.Empty, PlanId = Guid.Empty, Period = week, Muscle = muscle, Quality = "valid",
                PrescribedSets = 12, PerformedSets = 12, PerformanceChangePercent = 1m, PerformanceSamples = 3, FeedbackAnswers = 1,
                UpdatedAt = DateTimeOffset.UnixEpoch
            };
            change?.Invoke(row);
            return row;
        })).ToList();

    private static DeloadEvidence Evidence(List<MuscleWeekObservation> rows) => new(rows, false, false, 4, 3);

    [Fact]
    public void ACleanAnsweredBlockNeedsNoDeload() => Assert.True(DeloadNeed.CanSkip(Evidence(Block())));

    [Theory]
    [InlineData("silent")]
    [InlineData("fatigue")]
    [InlineData("pain")]
    [InlineData("discomfort")]
    [InlineData("skipped work")]
    [InlineData("falling")]
    [InlineData("nothing to compare")]
    [InlineData("few weeks")]
    [InlineData("trouble")]
    [InlineData("eased")]
    [InlineData("too long without one")]
    public void AnythingElseKeepsIt(string why)
    {
        var evidence = why switch
        {
            "silent" => Evidence(Block(r => r.FeedbackAnswers = 0)),
            "fatigue" => Evidence(Block(r => { if (r.Period == 4 && r.Muscle == "Chest") r.FatigueSignals = 3; })),
            "pain" => Evidence(Block(r => { if (r.Period == 2 && r.Muscle == "Lats") r.PainSessions = 1; })),
            "discomfort" => Evidence(Block(r => { if (r.Period == 1) r.DiscomfortAnswers = 1; })),
            "skipped work" => Evidence(Block(r => r.PerformedSets = 9)),
            "falling" => Evidence(Block(r => { if (r.Period >= 3) r.PerformanceChangePercent = -4m; })),
            "nothing to compare" => Evidence(Block(r => r.PerformanceChangePercent = null)),
            "few weeks" => Evidence(Block(weeks: 2)),
            "trouble" => Evidence(Block()) with { TroubleReported = true },
            "eased" => Evidence(Block()) with { EngineEasedOff = true },
            _ => Evidence(Block()) with { WeeksSinceDeload = 5 }
        };
        Assert.False(DeloadNeed.CanSkip(evidence));
    }
}

/// <summary>The same rule through the API: a twelve-week plan lived up to its first scheduled deload.</summary>
public sealed class DeloadSkippingApiTests : PlansApiBase
{
    private static readonly DateTimeOffset Start = new(2026, 11, 16, 8, 0, 0, TimeSpan.Zero);
    private static readonly AdjustableClock Clock = new(Start);
    private const int Sessions = 3;

    public DeloadSkippingApiTests() : base(enforced: false, clock: Clock) { }

    [Theory]
    [InlineData(true, null, false)]    // answered and clean: the deload is left out
    [InlineData(false, null, true)]    // silence is not evidence
    [InlineData(true, 4, true)]        // an interval the user chose is respected
    public async Task TheFirstDeloadFollowsTheEvidence(bool answers, int? chosenInterval, bool deloadExpected)
    {
        Clock.Now = Start;
        var user = await AddUserAsync($"deload-{answers}-{chosenInterval}@example.com".ToLowerInvariant());
        var client = ClientFor(user);
        var created = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 12, schedulingMode = "Sequence", sessionsPerPeriod = Sessions,
            maxSessionMinutes = 75, availableEquipment = Array.Empty<string>(), excludedExerciseIds = Array.Empty<string>(),
            limitations = Array.Empty<string>(), deloadEveryTrainingWeeks = chosenInterval
        });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());

        for (var n = 0; n < 4 * Sessions; n++)
        {
            var session = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"))).GetProperty("session");
            var sets = new List<object>();
            var muscles = new Dictionary<string, object>();
            foreach (var exercise in session.GetProperty("exercises").EnumerateArray())
            {
                var id = exercise.GetProperty("exerciseId").GetString()!;
                foreach (var muscle in exercise.GetProperty("primaryMuscles").EnumerateArray())
                    muscles[muscle.GetString()!] = new { recovery = "recovered", workload = "adequate" };
                for (var set = 1; set <= exercise.GetProperty("sets").GetInt32(); set++)
                    sets.Add(new { exerciseId = id, setNumber = set, weightKg = 40, repetitions = exercise.GetProperty("minRepetitions").GetInt32() + 1,
                        rir = exercise.GetProperty("targetRir").GetDecimal(), completed = true });
            }
            var logged = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log",
                new { outcome = "Completed", sessionRpe = 7, sets, muscleFeedback = answers ? muscles : null });
            Assert.True(logged.StatusCode == HttpStatusCode.OK, await logged.Content.ReadAsStringAsync());
            Clock.Now = Clock.Now.AddDays(7.0 / Sessions);
        }

        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        Assert.Equal(5, week.GetProperty("weekNumber").GetInt32());
        Assert.Equal(deloadExpected, week.GetProperty("mesocycle").GetProperty("isDeload").GetBoolean());

        var plan = await JsonAsync(await client.GetAsync("/api/v1/plans/current"));
        var phase = plan.GetProperty("macrocycle").GetProperty("phases").EnumerateArray()
            .Single(p => p.GetProperty("startPeriod").GetInt32() <= 5 && p.GetProperty("endPeriod").GetInt32() >= 5);
        if (chosenInterval is null) Assert.Equal(deloadExpected ? "deload" : "accumulation", phase.GetProperty("type").GetString());

        var history = await JsonAsync(await client.GetAsync("/api/v1/plans/current/adaptations?scope=plan"));
        Assert.Equal(!deloadExpected, history.GetProperty("entries").EnumerateArray().Any(e => e.GetProperty("kind").GetString() == "deload_skipped"));
    }
}
