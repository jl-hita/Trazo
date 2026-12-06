using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trazo.Application.Planning;
using Trazo.Infrastructure.Persistence;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// INC-055: what the notice of a shoulder limitation says must be what was done. The protection of a press can raise the reserve
/// without touching the repetitions, and the record of the change must not claim more repetitions in that case.
/// </summary>
public sealed class ShoulderNoticeTests() : PlansApiBase(enforced: false)
{
    private const string Said = "Los press de las sesiones pendientes respetan el mínimo de repeticiones y de repeticiones en reserva previsto para el hombro.";

    [Fact]
    public async Task DeclaringTheShoulderRaisesOnlyTheReserveOfAPressAlreadyInsideTheRepetitionMinimum_AndTheRecordSaysWhatItDid()
    {
        var (user, client, _) = await StartPlanAsync("shoulder-notice@example.com");
        var presses = LimitationRules.PressIds(PlanTestCatalog.Candidates());
        Dictionary<(Guid Session, string Exercise), int> minimumBefore = [];
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();
            // A press with a normal range (8 to 12) and one repetition in reserve: the case of the baseline (INC-052).
            foreach (var session in await db.PlannedSessions.ToListAsync())
            {
                var root = JsonNode.Parse(session.PrescriptionJson)!.AsObject();
                foreach (var item in root["exercises"]!.AsArray().OfType<JsonObject>().Where(i => presses.Contains((string)i["exerciseId"]!)))
                {
                    item["targetRepetitionsInReserve"] = 1;
                    minimumBefore[(session.Id, (string)item["exerciseId"]!)] = (int)item["minRepetitions"]!;
                }
                session.PrescriptionJson = root.ToJsonString();
            }
            await db.SaveChangesAsync();
        }
        Assert.NotEmpty(minimumBefore);

        var response = await client.PutAsJsonAsync("/api/v1/plans/current/limitations", new { limitations = new[] { "Shoulder" } });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

        var kept = 0;
        using var check = _factory.Services.CreateScope();
        var context = check.ServiceProvider.GetRequiredService<TrazoDbContext>();
        foreach (var session in await context.PlannedSessions.AsNoTracking().ToListAsync())
            foreach (var press in PrescriptionJson.Read(session.PrescriptionJson).Where(e => presses.Contains(e.ExerciseId)))
            {
                Assert.True(press.TargetRepetitionsInReserve >= 2m, $"{session.Title}: reserve {press.TargetRepetitionsInReserve}");
                // A press the limitation replaced is another exercise; one that stayed had enough repetitions, so nothing in them changed.
                if (minimumBefore.TryGetValue((session.Id, press.ExerciseId), out var before))
                {
                    Assert.Equal(before, press.MinRepetitions);
                    kept++;
                }
            }
        Assert.True(kept > 0, "at least one press stays and only gets its reserve raised");
        var record = (await context.PlanAdaptations.AsNoTracking().Where(a => a.PlanId != Guid.Empty).ToListAsync())
            .Single(a => a.Explanation.Contains("zonas lesionadas"));
        Assert.Contains(Said, record.Explanation);
        Assert.DoesNotContain("más alto", record.Explanation);
        Assert.DoesNotContain("más repeticiones", record.Explanation);
        Assert.Equal(user.Id, (await context.TrainingPlans.AsNoTracking().SingleAsync()).UserId);
    }
}
