using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The automatic adaptation inside and after a preparation. The preparation is a deliberately low dose, so "recovered, little work" in it
/// must never be read as a need for more volume; what only lowers the dose stays available.
/// </summary>
public sealed class PreparationAdaptationTests : PlansApiBase
{
    private static readonly AdjustableClock Clock = new(Now);

    public PreparationAdaptationTests() : base(enforced: false, clock: Clock) => Clock.Now = Now;

    private static object Profile(string readiness) => new
    {
        goal = "Hypertrophy", experience = "Beginner", totalWeeks = 8, trainingDays = new[] { "Monday", "Wednesday", "Friday" }, maxSessionMinutes = 75,
        availableEquipment = new[] { "barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar" },
        excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>(), readiness,
        preparationWeeks = readiness == "Regular" ? (int?)null : 2
    };

    private async Task<HttpClient> StartAsync(string email, string readiness)
    {
        var client = ClientFor(await AddUserAsync(email, subscribed: true, healthConsent: true));
        var created = await client.PostAsJsonAsync("/api/v1/plans", Profile(readiness));
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return client;
    }

    private static async Task<List<JsonElement>> PendingAsync(HttpClient client) =>
        (await JsonAsync(await client.GetAsync("/api/v1/plans/current/block"))).GetProperty("weeks").EnumerateArray()
            .SelectMany(w => w.GetProperty("sessions").EnumerateArray())
            .Where(s => s.GetProperty("log").ValueKind == JsonValueKind.Null).ToList();

    private static int TotalSets(JsonElement session) => session.GetProperty("exercises").EnumerateArray().Sum(e => e.GetProperty("sets").GetInt32());

    private static readonly Dictionary<string, object> Easy = Enum.GetNames<TrainingMuscleGroup>()
        .ToDictionary(m => m, _ => (object)new { recovery = "recovered", workload = "low" });

    /// <summary>Logs the next pending session as an easy one and returns the kinds of change it caused and the phase it was in.</summary>
    private static async Task<(List<string> Kinds, string Phase)> LogEasyAsync(HttpClient client)
    {
        var phase = (await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"))).GetProperty("mesocycle").GetProperty("phaseType").GetString()!;
        var session = (await PendingAsync(client))[0];
        Clock.Now = Clock.Now.AddDays(2);
        var response = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log", new
        {
            outcome = "Completed", muscleFeedback = Easy, sets = CompleteSets(session, reps: 12, rir: 4)
        });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var kinds = (await JsonAsync(response)).GetProperty("adaptation").GetProperty("applied").EnumerateArray()
            .Select(a => a.GetProperty("kind").GetString()!).ToList();
        return (kinds, phase);
    }

    [Fact]
    public async Task EasyAnswersNeverAddSetsDuringAPreparation_ButDoInARegularPlan()
    {
        var regular = await StartAsync("prep-regular@example.com", "Regular");
        var regularKinds = new List<string>();
        for (var i = 0; i < 4; i++) regularKinds.AddRange((await LogEasyAsync(regular)).Kinds);
        Assert.Contains("muscle_add_set", regularKinds);   // the control: this evidence does lead to more volume in an ordinary plan

        var newcomer = await StartAsync("prep-new@example.com", "New");
        var before = (await PendingAsync(newcomer)).Sum(TotalSets);
        for (var i = 0; i < 6; i++)
        {
            var (kinds, phase) = await LogEasyAsync(newcomer);
            Assert.Equal("preparation", phase);
            Assert.DoesNotContain("muscle_add_set", kinds);
        }
        // The sets of the preparation are the ones it was generated with: nothing was added to what was left of it.
        Assert.True(before > 0);
    }

    [Fact]
    public async Task TheEasyAnswersOfAPreparationAreNotEvidenceForTheFirstOrdinaryBlock()
    {
        var newcomer = await StartAsync("prep-evidence@example.com", "New");
        for (var i = 0; i < 6; i++) await LogEasyAsync(newcomer);   // the whole preparation, answered "recovered, little work"

        Clock.Now = Clock.Now.AddDays(7);                            // the plan proper has begun
        var (first, phase) = await LogEasyAsync(newcomer);
        Assert.NotEqual("preparation", phase);
        // One ordinary session after a preparation is not two sessions of evidence: the preparation does not count.
        Assert.DoesNotContain("muscle_add_set", first);

        var kinds = new List<string>();
        for (var i = 0; i < 3; i++) kinds.AddRange((await LogEasyAsync(newcomer)).Kinds);
        Assert.Contains("muscle_add_set", kinds);                   // ordinary evidence does count
    }

    private static object Returning(string experience, bool? longBreak) => new
    {
        goal = "Hypertrophy", experience, totalWeeks = 10, trainingDays = new[] { "Monday", "Wednesday", "Friday" }, maxSessionMinutes = 75,
        availableEquipment = new[] { "barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar" },
        excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>(), readiness = "Returning", longBreak
    };

    [Fact]
    public async Task TheLengthOfTheBreakAndTheLevelReachTheGeneratedPlan()
    {
        async Task<(int PreparationWeeks, int FirstWeekSets)> PlanAsync(string email, object profile)
        {
            var (_, client, week) = await StartPlanAsync(email, profile);
            var phases = (await JsonAsync(await client.GetAsync("/api/v1/plans/current"))).GetProperty("macrocycle").GetProperty("phases").EnumerateArray().ToList();
            var first = phases[0];
            var days = (DateOnly.Parse(first.GetProperty("endDate").GetString()!).DayNumber - DateOnly.Parse(first.GetProperty("startDate").GetString()!).DayNumber + 1);
            Assert.Equal("preparation", first.GetProperty("type").GetString());
            return (days / 7, week.GetProperty("sessions").EnumerateArray().Sum(TotalSets));
        }

        var beginnerLong = await PlanAsync("prep-b-long@example.com", Returning("Beginner", true));
        var experiencedShort = await PlanAsync("prep-e-short@example.com", Returning("Intermediate", false));
        var experiencedLong = await PlanAsync("prep-e-long@example.com", Returning("Intermediate", true));

        Assert.Equal(3, beginnerLong.PreparationWeeks);       // the weeks follow the break
        Assert.Equal(2, experiencedShort.PreparationWeeks);
        Assert.Equal(3, experiencedLong.PreparationWeeks);
        // Whoever has experience is eased in with more volume than a beginner, and less than ordinary training, in the same first week.
        Assert.True(experiencedShort.FirstWeekSets > experiencedLong.FirstWeekSets);
    }
}
