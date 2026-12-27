using Trazo.Application.Planning;
using Trazo.Domain.Planning;

namespace Trazo.Infrastructure.Planning;

public sealed partial class TrainingPlanService
{
    /// <summary>
    /// The rows of the engine's own reasons for the sessions a generation has just produced (F13.5). A row exists only for an exercise that is in the saved session AND that the generator placed
    /// through a gap it recorded, at the same position of the week: an exercise the user or a later rule put there has none, and none is rebuilt from the plan afterwards. The generator opens its gaps
    /// for the first week of the block and repeats them, so the reason recorded for a position is the one of every week that holds the same exercise there.
    /// </summary>
    /// <param name="generated">The generator's sessions that the saved ones came from, when they are not all of them in order (a days change keeps only the weeks that are regenerated).</param>
    internal static List<PlanEngineFact> EngineFactsFor(
        Guid planId, MesocycleGeneration generation, IReadOnlyList<PlannedSession> saved, string origin, Guid? adaptationId, DateTimeOffset now,
        IReadOnlyList<GeneratedSession>? generated = null)
    {
        var rows = new List<PlanEngineFact>();
        if (generation.Recorder is not { } recorder) return rows;
        var sources = generated ?? generation.Sessions;
        if (sources.Count != saved.Count) return rows;  // the pairing is not certain: nothing is claimed
        // Position of each source session in its week, counted over the generator's own list (a days change passes only a part of it).
        var position = new Dictionary<GeneratedSession, int>(ReferenceEqualityComparer.Instance);
        var counter = new Dictionary<int, int>();
        foreach (var session in generation.Sessions)
        {
            position[session] = counter.GetValueOrDefault(session.WeekNumber);
            counter[session.WeekNumber] = position[session] + 1;
        }
        // The pairing is by week and title: when two sessions of a week share a title it cannot tell them apart, so neither of them is claimed.
        var ambiguous = sources.GroupBy(x => (x.WeekNumber, x.Title)).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var generationId = Guid.NewGuid();
        for (var i = 0; i < sources.Count; i++)
        {
            if (ambiguous.Contains((sources[i].WeekNumber, sources[i].Title)) || !position.TryGetValue(sources[i], out var place) || saved[i].WeekNumber != sources[i].WeekNumber || saved[i].Title != sources[i].Title) continue;
            foreach (var exerciseId in PrescriptionJson.Read(saved[i].PrescriptionJson).Select(e => e.ExerciseId).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (recorder.FactsFor(exerciseId, place) is not { } facts || !EngineFactsStore.HasAnyAspect(facts)) continue;
                rows.Add(new PlanEngineFact
                {
                    Id = Guid.NewGuid(), PlanId = planId, SessionId = saved[i].Id, ExerciseId = exerciseId.ToLowerInvariant(), GenerationId = generationId, Origin = origin,
                    AdaptationId = adaptationId, EngineVersion = generation.EngineVersion, SchemaVersion = EngineFactsStore.SchemaVersion, Truncated = facts.Truncated,
                    FactsJson = EngineFactsStore.Serialize(facts), RecordedAt = now
                });
            }
        }
        return rows;
    }
}
