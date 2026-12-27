using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The responses the Android app reads, taken from the real endpoints: the names it relies on (explanation-api/1, suitability, volume parts) must stay. The app keeps a copy of each response as a fixture
/// (set TRAZO_CONTRACT_DUMP to a folder to refresh them), so a rename here fails in this test before it fails on a phone.
/// </summary>
public sealed class AppContractShapeTests() : PlansApiBase(enforced: true, null)
{
    private static void Dump(string name, JsonElement body)
    {
        if (Environment.GetEnvironmentVariable("TRAZO_CONTRACT_DUMP") is not { Length: > 0 } folder) return;
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".json"), JsonSerializer.Serialize(body, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static HashSet<string> Names(JsonElement o) => o.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);

    [Fact]
    public async Task TheExplanationTheAlternativesAndTheVolumeKeepTheNamesTheAppReads()
    {
        var user = await AddUserAsync("contract@example.com", subscribed: true);
        var client = ClientFor(user);
        var created = await client.PostAsJsonAsync("/api/v1/plans", Profile());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        PlanEngineFact row;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            // The first session by date is the one of the week in progress, whenever this runs.
            var firstSession = await db.PlannedSessions.AsNoTracking().OrderBy(s => s.Date).ThenBy(s => s.SequenceIndex).FirstAsync();
            row = await db.PlanEngineFacts.AsNoTracking().Where(f => f.SessionId == firstSession.Id).OrderBy(f => f.ExerciseId).FirstAsync();
        }
        var sessionId = row.SessionId;
        var exerciseId = row.ExerciseId;

        var explanation = await JsonAsync(await client.GetAsync($"/api/v1/plans/current/sessions/{sessionId}/exercises/{exerciseId}/explanation"));
        Dump("explanation", explanation);
        Assert.Superset(new HashSet<string> { "contract", "access", "readOnly", "explanation", "engineRecord" }, Names(explanation));
        var body = explanation.GetProperty("explanation");
        Assert.Superset(new HashSet<string> { "schema", "exerciseId", "author", "engineReasonApplies", "basis", "sections", "chain" }, Names(body));
        var section = body.GetProperty("sections").EnumerateArray().First();
        Assert.Superset(new HashSet<string> { "aspect", "basis", "facts" }, Names(section));
        Assert.Equal(JsonValueKind.String, section.GetProperty("basis").ValueKind);          // enums travel as names, never as numbers
        Assert.Superset(new HashSet<string> { "origin", "recordedAt", "engineVersion", "complete", "decisionId" }, Names(explanation.GetProperty("engineRecord")));

        var alternatives = await JsonAsync(await client.GetAsync($"/api/v1/plans/current/sessions/{sessionId}/exercises/{exerciseId}/alternatives"));
        Dump("alternatives", alternatives);
        Assert.True(alternatives.TryGetProperty("alternatives", out _), alternatives.GetRawText());
        var first = alternatives.GetProperty("alternatives").EnumerateArray().First();
        Assert.Superset(new HashSet<string> { "exerciseId", "similarity", "suitability" }, Names(first));
        var suitability = first.GetProperty("suitability");
        Assert.Superset(new HashSet<string> { "category", "dimensions" }, Names(suitability));
        Assert.Contains(suitability.GetProperty("category").GetString(), new[] { "matches", "close", "partial", "different" });
        Assert.Superset(new HashSet<string> { "dimension", "state", "items" }, Names(suitability.GetProperty("dimensions").EnumerateArray().First()));

        var progress = await JsonAsync(await client.GetAsync("/api/v1/plans/progress"));
        Dump("progress", progress);
        var volume = progress.GetProperty("muscles").EnumerateArray().FirstOrDefault();
        if (volume.ValueKind == JsonValueKind.Object) Assert.Superset(new HashSet<string> { "muscle", "setsByWeek", "directSetsByWeek" }, Names(volume));
    }
}
