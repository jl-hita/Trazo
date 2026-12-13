using Trazo.Training;
using Trazo.UnitTests.Planning.Baseline;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>When a row is the main lift of a strength session that also has a press (INC-001).</summary>
public sealed class StrengthLeadLiftTests
{
    [Fact]
    public void ARowOnlyLeadsAPressWhenNoPressThereTakesHeavyLoadsOrThePressHasItsOwnDay()
    {
        var catalog = RealCatalog.Candidates().ToDictionary(c => c.ExerciseId);
        var profiles = BaselineMatrix.Profiles.Where(p => p.Goal == TrainingGoal.Strength).ToList();
        var snapshot = BaselineSnapshot.Capture(profiles, [1, 7]);
        var seen = 0;
        var wrong = new List<string>();

        foreach (var run in snapshot.Runs.Where(r => r.Kind == "plan" && r.Phase == "accumulation" && r.Ok))
        {
            var week = run.Sessions.Where(s => s.Week == 1).ToList();
            bool Press(string id) => snapshot.Catalog[id].Pattern is "HorizontalPush" or "VerticalPush";
            bool Heavy(string id) => StrengthAptitudes.Of(catalog[id]) == StrengthAptitude.High;
            var pressLeadsADay = week.Any(s => s.Exercises.Any(e => e.Role == nameof(ExerciseRole.PrimaryLift) && Press(e.Id)));
            foreach (var session in week)
            {
                var row = session.Exercises.FirstOrDefault(e =>
                    e.Role == nameof(ExerciseRole.PrimaryLift) && snapshot.Catalog[e.Id].Pattern == "HorizontalPull");
                if (row is null || !session.Exercises.Any(e => Press(e.Id))) continue;
                seen++;
                // With a row that takes heavy loads, a press that also does must be leading another day.
                if (Heavy(row.Id) && session.Exercises.Any(e => Press(e.Id) && Heavy(e.Id)) && !pressLeadsADay)
                    wrong.Add($"{run.Key} {session.Title}: {row.Id}");
            }
        }

        Assert.True(seen > 0, "the sample no longer has the case this pins");
        Assert.True(wrong.Count == 0, string.Join('\n', wrong.Take(10)));
    }
}
