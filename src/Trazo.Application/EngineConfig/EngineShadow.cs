using System.Text;
using Trazo.Application.Planning;
using Trazo.Training;

namespace Trazo.Application.EngineConfig;

/// <summary>One block to generate under two configurations: the same profile, seed and slot.</summary>
public sealed record ShadowCase(string Name, PlanProfile Profile, int Seed, MesocycleSlot Slot);

public enum ShadowCategory
{
    /// <summary>The same exercise in the same position under both configurations.</summary>
    Unchanged,
    /// <summary>A different exercise (or none) in that position. Whether it is expected or harmful needs the rule that produced it (stage F5).</summary>
    Changed,
    /// <summary>One of the two generations failed, so the position cannot be compared. Never counted as unchanged.</summary>
    NotEvaluable
}

/// <summary>One position of the plan: week, session of the week, place in the session. Only identifiers, never anything about a person.</summary>
public sealed record ShadowPosition(string Case, int Week, int Session, int Place, string? Current, string? Alternative, ShadowCategory Category);

public sealed record ShadowReport(int Cases, int Positions, int Unchanged, int Changed, int NotEvaluable, IReadOnlyList<ShadowPosition> Differences)
{
    /// <summary>The report as text: equal inputs give the same bytes (the order is the order of the cases and of the plan).</summary>
    public string ToText()
    {
        var text = new StringBuilder();
        text.Append($"cases={Cases} positions={Positions} unchanged={Unchanged} changed={Changed} notEvaluable={NotEvaluable}\n");
        foreach (var d in Differences)
            text.Append($"{d.Case}|w{d.Week}|s{d.Session}|p{d.Place}|{d.Category}|{d.Current ?? "-"}|{d.Alternative ?? "-"}\n");
        return text.ToString();
    }

    public string Hash() => EngineCanonical.Sha256Hex(ToText());
}

/// <summary>
/// Compares what the engine generates under the configuration in force with what it would generate under another one, without any
/// of it reaching a plan: it is a pure function over candidates, with no database, no clock and no state, so it cannot change a real result.
/// The comparison is per position of the prescription. The finer classification of a difference (expected, potentially harmful, few
/// candidates, dependence on equipment, tolerance and novelty) needs the selection rule to expose its candidate lists; that comes with
/// the rule itself, not here.
/// </summary>
public static class EngineShadow
{
    public static ShadowReport Compare(
        IReadOnlyList<ShadowCase> cases, IReadOnlyCollection<TrainingExerciseCandidate> current, IReadOnlyCollection<TrainingExerciseCandidate> alternative)
    {
        var differences = new List<ShadowPosition>();
        int positions = 0, unchanged = 0, changed = 0, notEvaluable = 0;
        foreach (var c in cases)
        {
            var a = MesocycleGenerator.Generate(c.Profile, c.Seed, c.Slot, current);
            var b = MesocycleGenerator.Generate(c.Profile, c.Seed, c.Slot, alternative);
            if (!a.Succeeded || !b.Succeeded)
            {
                positions++; notEvaluable++;
                differences.Add(new(c.Name, 0, 0, 0, null, null, ShadowCategory.NotEvaluable));
                continue;
            }
            var left = Positions(a);
            var right = Positions(b);
            foreach (var key in left.Keys.Union(right.Keys).OrderBy(k => k.Week).ThenBy(k => k.Session).ThenBy(k => k.Place))
            {
                left.TryGetValue(key, out var x);
                right.TryGetValue(key, out var y);
                positions++;
                if (x == y) { unchanged++; continue; }
                changed++;
                differences.Add(new(c.Name, key.Week, key.Session, key.Place, x, y, ShadowCategory.Changed));
            }
        }
        return new(cases.Count, positions, unchanged, changed, notEvaluable, differences);
    }

    private static Dictionary<(int Week, int Session, int Place), string> Positions(MesocycleGeneration generation)
    {
        var result = new Dictionary<(int, int, int), string>();
        foreach (var week in generation.Sessions.GroupBy(s => s.WeekNumber))
        {
            var session = 0;
            foreach (var s in week.OrderBy(s => s.Date).ThenBy(s => s.Day))
            {
                var place = 0;
                foreach (var exercise in PrescriptionJson.Read(s.PrescriptionJson))
                    result[(week.Key, session, place++)] = exercise.ExerciseId;
                session++;
            }
        }
        return result;
    }
}

/// <summary>The configuration that conditioned a generation, as it is written into its trace.</summary>
public sealed record EngineConfigStamp(int ConfigId, int ContributionSet, int PriorityModel, int SelectionRule, string ManifestHash, string Source);
