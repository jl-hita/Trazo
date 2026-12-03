using Trazo.Application.Planning;
using Trazo.Application.Planning.Longitudinal;
using Trazo.Training;
using Xunit;
using Xunit.Abstractions;

namespace Trazo.UnitTests.Planning.Longitudinal;

/// <summary>
/// Eighteen kinds of athlete living 24 or 52 weeks on the real catalogue, and the same population under other policies. The way each
/// one "responds" to a dose is an ASSUMPTION written below: these runs show what the engine does with a pattern of records, never
/// which policy makes anybody stronger or bigger.
/// </summary>
public sealed class AthleteBankTests(ITestOutputHelper output)
{
    private sealed record Athlete(
        string Name, TrainingExperience Experience, int Days, int Minutes, Behavior Behavior,
        string[]? Equipment = null, string[]? Limitations = null,
        Dictionary<TrainingMuscleGroup, TrainingMusclePriority>? Priorities = null, TrainingGoal Goal = TrainingGoal.Hypertrophy);

    private static (string, string, string)? Answer(string stimulus, string discomfort = "none", string fatigue = "recovered") =>
        (stimulus, discomfort, fatigue);

    /// <summary>A stable pseudo-random choice: the same run gives the same history.</summary>
    private static int Dice(int period, int salt, int faces) => (int)((uint)HashCode(period, salt) % (uint)faces);
    private static int HashCode(int a, int b) { unchecked { return (a * 73856093) ^ (b * 19349663); } }

    private static readonly Behavior Progresses = new() { MuscleResponse = (_, _, _) => Response.Good, Feedback = (_, _) => Answer("adequate") };
    private static readonly Behavior StallsAndAsksForMore = new() { MuscleResponse = (_, _, _) => Response.Neutral, Feedback = (_, _) => Answer("low") };

    private static readonly Athlete[] Bank =
    [
        new("beginner", TrainingExperience.Beginner, 3, 60, Progresses),
        new("beginner-overweight-knee", TrainingExperience.Beginner, 3, 45, Progresses, Limitations: ["Knee"]),
        new("intermediate", TrainingExperience.Intermediate, 4, 75, new Behavior
            { MuscleResponse = (p, m, _) => Dice(p, (int)m, 3) == 0 ? Response.Neutral : Response.Good, Feedback = (_, _) => Answer("adequate") }),
        new("advanced", TrainingExperience.Advanced, 4, 90, StallsAndAsksForMore),
        new("very-advanced", TrainingExperience.Advanced, 6, 90, StallsAndAsksForMore),
        new("returning", TrainingExperience.Intermediate, 3, 60, new Behavior
            { Attends = (p, _) => p is < 6 or > 11, MuscleResponse = (_, _, _) => Response.Good }),
        new("little-time", TrainingExperience.Intermediate, 2, 40, StallsAndAsksForMore),
        new("lots-of-time", TrainingExperience.Intermediate, 6, 120, StallsAndAsksForMore),
        new("tolerates-volume", TrainingExperience.Intermediate, 4, 90, new Behavior
            { MuscleResponse = (_, _, sets) => sets < 18 ? Response.Neutral : Response.Good, Feedback = (_, _) => Answer("low") }),
        new("tolerates-little", TrainingExperience.Intermediate, 4, 75, new Behavior
            { MuscleResponse = (_, _, sets) => sets > 9 ? Response.Poor : Response.Good, Feedback = (_, _) => Answer("high", fatigue: "loaded") }),
        new("priorities", TrainingExperience.Intermediate, 4, 75, StallsAndAsksForMore, Priorities: new()
            { [TrainingMuscleGroup.Chest] = TrainingMusclePriority.Emphasize, [TrainingMuscleGroup.Quadriceps] = TrainingMusclePriority.Maintain }),
        new("home-dumbbells", TrainingExperience.Intermediate, 3, 60, StallsAndAsksForMore, Equipment: ["dumbbell", "bench", "pull-up-bar"]),
        new("much-cardio", TrainingExperience.Intermediate, 4, 60, new Behavior
            { MuscleResponse = (_, m, _) => m is TrainingMuscleGroup.Quadriceps or TrainingMuscleGroup.Hamstrings ? Response.Poor : Response.Good,
              Feedback = (_, _) => Answer("adequate") }),
        new("irregular", TrainingExperience.Intermediate, 4, 60, new Behavior
            { Attends = (p, i) => Dice(p, i, 2) == 0, MuscleResponse = (_, _, _) => Response.Neutral, Feedback = (_, _) => Answer("low") }),
        new("incomplete-records", TrainingExperience.Intermediate, 4, 60, new Behavior
            { Completion = (p, i) => Dice(p, i, 3) == 0 ? 0.4 : 1.0, MuscleResponse = (_, _, _) => Response.Neutral }),
        new("very-fast-progress", TrainingExperience.Beginner, 3, 60, new Behavior { Feedback = (_, _) => Answer("low") }),
        new("stalled", TrainingExperience.Intermediate, 4, 75, StallsAndAsksForMore),
        new("recurrent-discomfort", TrainingExperience.Intermediate, 4, 75, new Behavior
            { MuscleResponse = (_, _, _) => Response.Neutral, Pain = (p, i) => p % 5 == 0 && i == 0, Feedback = (_, _) => Answer("low", "mild") })
    ];

    public static TheoryData<string> Names()
    {
        var data = new TheoryData<string>();
        foreach (var athlete in Bank) data.Add(athlete.Name);
        return data;
    }

    private sealed record Run(
        List<VolumeDecision> Decisions, List<(int Sequence, IReadOnlyDictionary<TrainingMuscleGroup, decimal> Volume)> Blocks,
        List<HashSet<string>> Exercises);

    private static Run Live(Athlete athlete, int weeks, Func<PlanSimulator, LongitudinalResult, LongitudinalResult>? policy = null)
    {
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday };
        var chosen = athlete.Days switch
        {
            2 => new[] { days[0], days[3] }, 3 => [days[0], days[2], days[4]], 4 => [days[0], days[1], days[3], days[4]], _ => days[..athlete.Days]
        };
        var split = athlete.Days switch { 5 => TrainingProgramSplit.Hybrid, 6 => TrainingProgramSplit.PushPullLegs, _ => TrainingProgramSplit.Automatic };
        var profile = new PlanProfile(athlete.Goal, athlete.Experience, new DateOnly(2026, 11, 16), 52, chosen, athlete.Minutes,
            athlete.Equipment ?? [], [], athlete.Limitations ?? [], split, true, 4, MusclePriorities: athlete.Priorities);
        var simulator = new PlanSimulator(profile) { Library = RealCatalog.Candidates(), Policy = policy };
        var run = new Run([], [], []);
        var lived = 0;
        for (var block = 1; lived < weeks; block++)
        {
            var deload = block % 3 == 0;
            var (generation, result) = simulator.RunBlock(athlete.Behavior, deload);
            lived += deload ? 1 : 4;
            if (deload) continue;
            run.Decisions.AddRange(result.Decisions);
            run.Blocks.Add((block, PlanSimulator.VolumeOfWeek(generation)));
            run.Exercises.Add(generation.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).Select(e => e.ExerciseId).ToHashSet());
        }
        return run;
    }

    /// <summary>Times a muscle's target went one way and then the other.</summary>
    private static int Reversals(IEnumerable<VolumeDecision> decisions) => decisions.GroupBy(d => d.Muscle).Sum(muscle =>
    {
        var moves = muscle.Select(d => Math.Sign(d.ProposedSets - d.PreviousSets)).Where(s => s != 0).ToList();
        return moves.Zip(moves.Skip(1)).Count(pair => pair.First != pair.Second);
    });

    private void Check(Athlete athlete, Run run, int weeks)
    {
        var increases = run.Decisions.Count(d => d.Action == VolumeAction.Increase);
        var decreases = run.Decisions.Count(d => d.Action == VolumeAction.Decrease);
        var peak = run.Blocks.SelectMany(b => b.Volume.Values).Max();
        var kept = run.Exercises.Zip(run.Exercises.Skip(1)).Select(p => p.First.Intersect(p.Second).Count() / (double)p.First.Count).DefaultIfEmpty(1).Average();
        output.WriteLine($"{athlete.Name} {weeks}w: up {increases}, down {decreases}, reversals {Reversals(run.Decisions)}, peak {peak:0.#}, exercises kept {kept:P0}");

        Assert.All(run.Decisions, d =>
        {
            Assert.True(Math.Abs(d.ProposedSets - d.PreviousSets) <= 1m, $"{d.Muscle} {d.PreviousSets}->{d.ProposedSets}");
            Assert.True(d.ProposedSets <= Math.Min(20m, d.BaselineSets + 2m), $"{d.Muscle} {d.ProposedSets} over {d.BaselineSets}");
            Assert.True(d.ProposedSets >= d.BaselineSets - 3m, $"{d.Muscle} {d.ProposedSets} under {d.BaselineSets}");
        });
        Assert.True(peak <= 22m, $"weekly sets {peak}");
        Assert.True(Reversals(run.Decisions) <= run.Decisions.Select(d => d.Muscle).Distinct().Count(), "targets oscillate");
        Assert.True(kept >= 0.4, $"exercises change too much: {kept:P0} kept");
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TwentyFourWeeks(string name)
    {
        var athlete = Bank.Single(a => a.Name == name);
        var run = Live(athlete, 24);
        Check(athlete, run, 24);
        // Records that do not justify more work never add it.
        if (name is "beginner" or "intermediate" or "tolerates-little" or "irregular" or "incomplete-records" or "very-fast-progress" or "recurrent-discomfort")
            Assert.DoesNotContain(run.Decisions, d => d.Action == VolumeAction.Increase);
        // Ordinary variation or good progress never takes work away.
        if (name is "beginner" or "intermediate" or "very-fast-progress" or "stalled")
            Assert.DoesNotContain(run.Decisions, d => d.Action == VolumeAction.Decrease);
    }

    [Theory]
    [InlineData("stalled")]
    [InlineData("advanced")]
    [InlineData("tolerates-little")]
    [InlineData("recurrent-discomfort")]
    public void AWholeYear(string name)
    {
        var athlete = Bank.Single(a => a.Name == name);
        Check(athlete, Live(athlete, 52), 52);
    }

    // ---- Policy comparison

    private static LongitudinalResult With(PlanSimulator s, LongitudinalResult result, Func<VolumeDecision, decimal> dose)
    {
        var decisions = result.Decisions.Select(d => d with { ProposedSets = dose(d) }).ToList();
        var learned = decisions.Where(d => d.ProposedSets != d.BaselineSets)
            .ToDictionary(d => Enum.Parse<TrainingMuscleGroup>(d.Muscle), d => d.ProposedSets);
        return new LongitudinalResult(learned, decisions.Select(d => d with
        {
            Action = d.ProposedSets > d.PreviousSets ? VolumeAction.Increase : d.ProposedSets < d.PreviousSets ? VolumeAction.Decrease : VolumeAction.Hold
        }).ToList());
    }

    [Fact]
    public void TheSamePopulationUnderFourPolicies()
    {
        var policies = new (string Name, Func<PlanSimulator, LongitudinalResult, LongitudinalResult>? Policy)[]
        {
            ("current (3.0)", null),
            // What the engine did before: it could only lower and give back.
            ("previous (2.0)", (s, r) => With(s, r, d => Math.Min(d.ProposedSets, d.BaselineSets))),
            ("never changes", (s, r) => With(s, r, d => d.BaselineSets)),
            // One more set every block unless the block was judged unfavourable.
            ("always progresses", (s, r) => With(s, r, d => d.Action == VolumeAction.Decrease ? d.ProposedSets : Math.Min(d.PreviousSets + 1, d.BaselineSets + 2)))
        };
        var unsafeRaises = new Dictionary<string, int>();
        foreach (var (name, policy) in policies)
        {
            int up = 0, down = 0, bad = 0, reversals = 0;
            decimal sets = 0;
            foreach (var athlete in Bank)
            {
                var run = Live(athlete, 24, policy);
                up += run.Decisions.Count(d => d.ProposedSets > d.PreviousSets);
                down += run.Decisions.Count(d => d.ProposedSets < d.PreviousSets);
                reversals += Reversals(run.Decisions);
                if (athlete.Name is "tolerates-little" or "irregular" or "recurrent-discomfort")
                    bad += run.Decisions.Count(d => d.ProposedSets > d.PreviousSets);
                sets += run.Blocks[^1].Volume.Values.Sum();
            }
            unsafeRaises[name] = bad;
            output.WriteLine($"{name}: up {up}, down {down}, reversals {reversals}, raises against the signals {bad}, final weekly sets (all athletes) {sets:0}");
        }
        Assert.Equal(0, unsafeRaises["current (3.0)"]);
        Assert.True(unsafeRaises["always progresses"] > 0, "the comparison does not tell the policies apart");
    }
}
