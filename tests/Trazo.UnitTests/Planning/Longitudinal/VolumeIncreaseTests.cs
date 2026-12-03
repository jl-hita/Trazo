using Trazo.Application.Planning.Longitudinal;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning.Longitudinal;

/// <summary>
/// The response states and the rule that raises a dose (longitudinal-3.0), including long runs of 24 and 52 weeks and records that are
/// wrong on purpose. They prove how the engine reacts to signals; they cannot prove that the reaction grows anybody's muscle.
/// </summary>
public sealed class VolumeIncreaseTests
{
    private static readonly TrainingMuscleBaseline Chest = new(TrainingMuscleGroup.Chest, TrainingMusclePriority.Grow, 13m, 8m);
    private static readonly Guid Plan = Guid.NewGuid();

    /// <summary>What a simulated person's block looks like. The default is the only pattern that may raise a dose.</summary>
    private sealed record Week(
        decimal Change = 0m, int Fatigue = 0, int Answers = 2, int Low = 2, int Discomfort = 0, int Pain = 0,
        decimal Done = 1m, int Samples = 3, string Quality = "valid", string? Reason = null);

    private static IEnumerable<MuscleWeekObservation> Block(int sequence, Week week, string muscle = "Chest", int weeks = 4) =>
        Enumerable.Range(0, weeks).Select(i => new MuscleWeekObservation
        {
            Id = Guid.NewGuid(), UserId = Guid.Empty, PlanId = Plan, Period = (sequence - 1) * 4 + i + 1, MesocycleSequence = sequence,
            Muscle = muscle, Quality = week.Quality, Reason = week.Reason, PrescribedSets = 13m, PerformedSets = 13m * week.Done,
            Exposures = 2, CompletedSets = (int)(13 * week.Done), PerformanceChangePercent = week.Samples == 0 ? null : week.Change,
            PerformanceSamples = week.Samples, FatigueSignals = week.Fatigue, FeedbackAnswers = week.Answers, LowStimulusAnswers = week.Low,
            DiscomfortAnswers = week.Discomfort, PainSessions = week.Pain, UpdatedAt = DateTimeOffset.UnixEpoch
        });

    /// <summary>Lives <paramref name="blocks"/> blocks, feeding each decision back as the dose of the next block.</summary>
    private static List<VolumeDecision> Live(int blocks, Func<int, decimal, Week> person, TrainingMuscleBaseline? baseline = null)
    {
        var muscle = baseline ?? Chest;
        var observations = new List<MuscleWeekObservation>();
        var applied = new List<AppliedTarget>();
        var decisions = new List<VolumeDecision>();
        for (var sequence = 1; sequence <= blocks; sequence++)
        {
            var result = LongitudinalEngine.Propose(Plan, sequence, [muscle], observations, applied);
            var dose = result.Decisions.FirstOrDefault()?.ProposedSets ?? muscle.Target;
            decisions.AddRange(result.Decisions);
            applied.Add(new AppliedTarget(sequence, "Chest", dose, muscle.Target));
            observations.AddRange(Block(sequence, person(sequence, dose)));
        }
        return decisions;
    }

    [Fact]
    public void Two_stalled_blocks_reported_as_too_little_add_one_set_and_the_dose_is_then_given_time()
    {
        var decisions = Live(4, (_, _) => new Week());
        Assert.Equal([VolumeAction.Hold, VolumeAction.Increase, VolumeAction.Hold], decisions.Select(d => d.Action));
        Assert.Equal(14m, decisions[1].ProposedSets);
        Assert.Contains("StalledWellTolerated", decisions[1].SignalsJson);
    }

    [Fact]
    public void A_year_of_the_best_case_stops_two_sets_above_the_plan() // 13 blocks of 4 weeks
    {
        var decisions = Live(13, (_, _) => new Week());
        Assert.Equal(15m, decisions[^1].ProposedSets);
        Assert.Equal(2, decisions.Count(d => d.Action == VolumeAction.Increase));
        Assert.All(decisions, d => Assert.InRange(d.ProposedSets, 13m, 15m));
    }

    public static TheoryData<string> NeverRaises => new()
    {
        "progressing", "silent", "work felt right", "one low answer in four", "fatigue", "discomfort", "pain", "skipped work",
        "no comparable lift", "too few samples", "mostly missing weeks"
    };

    [Theory]
    [MemberData(nameof(NeverRaises))]
    public void Nothing_short_of_the_whole_pattern_raises_a_dose(string person)
    {
        var week = person switch
        {
            "progressing" => new Week(Change: 2m),
            "silent" => new Week(Answers: 0, Low: 0),
            "work felt right" => new Week(Low: 0),
            "one low answer in four" => new Week(Answers: 4, Low: 1),
            "fatigue" => new Week(Fatigue: 3),
            "discomfort" => new Week(Discomfort: 1),
            "pain" => new Week(Pain: 1),
            "skipped work" => new Week(Done: 0.7m),
            "no comparable lift" => new Week(Samples: 0),
            "too few samples" => new Week(Samples: 0, Change: 0m),
            _ => new Week(Done: 0m, Quality: "excluded", Reason: "no_valid_exposure")
        };
        Assert.DoesNotContain(Live(8, (_, _) => week), d => d.Action == VolumeAction.Increase);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Extra_volume_that_stops_being_tolerated_is_taken_back_and_does_not_oscillate(int kind)
    {
        // The person stalls and asks for more at the plan's dose; above it they tire (1) or start missing sets (2).
        var decisions = Live(13, (_, dose) => dose <= 13m ? new Week() : kind == 1 ? new Week(Change: -4m, Fatigue: 3) : new Week(Done: 0.7m));
        Assert.All(decisions, d => Assert.InRange(d.ProposedSets, 13m, 14m));
        var increases = decisions.Count(d => d.Action == VolumeAction.Increase);
        Assert.Equal(increases, decisions.Count(d => d.Action == VolumeAction.Decrease && d.PreviousSets > 13m) + (decisions[^1].ProposedSets > 13m ? 1 : 0));
        // A try needs two clean blocks again: at most one in three blocks.
        Assert.True(increases <= 4, increases.ToString());
    }

    [Theory]
    [InlineData(7)]
    [InlineData(11)]
    [InlineData(23)]
    public void A_year_of_noisy_records_never_leaves_the_band_nor_moves_more_than_one_set(int seed)
    {
        var random = new Random(seed);
        var decisions = Live(13, (_, _) => new Week(
            Change: random.Next(-5, 6), Fatigue: random.Next(0, 4), Answers: random.Next(0, 4), Low: random.Next(0, 3),
            Discomfort: random.Next(0, 6) == 0 ? 1 : 0, Pain: random.Next(0, 8) == 0 ? 1 : 0, Done: random.Next(3, 11) / 10m,
            Samples: random.Next(0, 5)));
        Assert.All(decisions, d =>
        {
            Assert.InRange(d.ProposedSets, 10m, 15m);
            Assert.True(Math.Abs(d.ProposedSets - d.PreviousSets) <= 1m);
        });
    }

    [Fact]
    public void A_block_that_never_held_its_target_does_not_raise_it()
    {
        var high = Chest with { Target = 16m };   // the observations only ever hold 13 sets
        Assert.DoesNotContain(Live(8, (_, _) => new Week(), high), d => d.Action == VolumeAction.Increase);
    }

    [Fact]
    public void A_maintained_muscle_is_never_raised_and_twenty_sets_is_the_absolute_limit()
    {
        var maintained = new TrainingMuscleBaseline(TrainingMuscleGroup.Chest, TrainingMusclePriority.Maintain, 6m, 2m);
        Assert.DoesNotContain(Live(8, (_, _) => new Week(), maintained), d => d.Action == VolumeAction.Increase);
        var high = new TrainingMuscleBaseline(TrainingMuscleGroup.Chest, TrainingMusclePriority.Grow, 19m, 12m);
        var rows = Enumerable.Range(1, 2).SelectMany(s => Block(s, new Week(Done: 1.5m))).ToList();
        foreach (var row in rows) row.PrescribedSets = row.PerformedSets = 19m;
        var result = LongitudinalEngine.Propose(Plan, 3, [high], rows, []);
        Assert.Equal(20m, result.Decisions.Single().ProposedSets);
    }

    [Fact]
    public void At_most_two_muscles_go_up_in_the_same_block()
    {
        var muscles = new[] { TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.Biceps, TrainingMuscleGroup.Triceps };
        var observations = muscles.SelectMany(m => Block(1, new Week(), m.ToString()).Concat(Block(2, new Week(), m.ToString()))).ToList();
        var result = LongitudinalEngine.Propose(Plan, 3, muscles.Select(m => Chest with { Muscle = m }).ToList(), observations, []);
        Assert.Equal(2, result.Decisions.Count(d => d.Action == VolumeAction.Increase));
    }

    [Theory]
    [InlineData(1.0, 0, ResponseState.ProgressingWellTolerated)]
    [InlineData(1.0, 3, ResponseState.ProgressingWithFatigue)]
    [InlineData(0.0, 0, ResponseState.StalledWellTolerated)]
    [InlineData(-4.0, 3, ResponseState.StalledWithFatigue)]
    public void The_response_of_a_block_is_named_from_performance_and_fatigue(double change, int fatigue, ResponseState expected) =>
        Assert.Equal(expected, BlockAssessor.Summarize(new BlockEvidence(Plan, 1, false, Block(1, new Week(Change: (decimal)change, Fatigue: fatigue)).ToList())).State);

    [Fact]
    public void A_dose_raised_from_another_target_does_not_survive_a_change_of_plan()
    {
        var observations = Block(1, new Week()).ToList();
        var decision = LongitudinalEngine.Propose(Plan, 2, [Chest], observations, [new AppliedTarget(1, "Chest", 15m, 17m)]).Decisions.Single();
        Assert.True(decision.ProposedSets <= 13m);
    }
}
