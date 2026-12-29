using Trazo.Application.Planning;
using Trazo.Application.Planning.Longitudinal;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;
using M = Trazo.Training.TrainingMuscleGroup;

namespace Trazo.UnitTests.Planning.Longitudinal;

/// <summary>Observations count effective sets, and compare performance only between sessions asking the same repetitions.</summary>
public sealed class FractionalObservationTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 16, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Plan = Guid.NewGuid();
    private static readonly Guid Block = Guid.NewGuid();

    private static PlannedSession Session(int week, int min, int max) => new()
    {
        Id = Guid.NewGuid(), PlanId = Plan, MesocycleId = Block, WeekNumber = week, SequenceIndex = week, Title = "S",
        EstimatedDurationMinutes = 40, Status = PlannedSessionStatus.Completed, UpdatedAt = Start,
        PrescriptionJson = PrescriptionJson.Serialize(
        [
            new TrainingExercisePrescription("bench", "1", "Press", 1, 4, min, max, 2m, 90, TrainingProgressionRule.DoubleProgression, "x",
                [M.Chest], [M.Triceps], EffectiveSecondaryMuscleGroups: [M.Triceps])
        ])
    };

    private static WorkoutLog Done(PlannedSession session, int repetitions)
    {
        var at = Start.AddDays(7 * (session.WeekNumber - 1));
        var log = new WorkoutLog
        {
            Id = Guid.NewGuid(), UserId = Guid.Empty, PlanId = Plan, PlannedSessionId = session.Id, Outcome = WorkoutOutcome.Completed,
            NonCompletionReason = "None", Recovery = "Unknown", PerformedAt = at, LoggedAt = at
        };
        for (var set = 1; set <= 4; set++)
            log.Sets.Add(new WorkoutSetLog
            {
                Id = Guid.NewGuid(), WorkoutLogId = log.Id, ExerciseId = "bench", SetNumber = set, WeightKg = 100m,
                Repetitions = repetitions, Completed = true
            });
        return log;
    }

    private static IReadOnlyList<MuscleWeekObservation> Observe(params (PlannedSession Session, int Reps)[] weeks) =>
        MuscleWeekObserver.Build(Input(weeks));

    private static ObserverInput Input((PlannedSession Session, int Reps)[] weeks) => new(
        Guid.Empty, Plan, weeks.Select(w => w.Session).ToList(), weeks.Select(w => Done(w.Session, w.Reps)).ToList(),
        new Dictionary<Guid, (int, bool)> { [Block] = (1, false) }, weeks.Select(w => w.Session.WeekNumber).ToList(), Start.AddDays(60));

    [Fact]
    public void AssistanceIsNeverReadAsLoad_SoAnAssistedExerciseTeachesNoPerformance()
    {
        var week1 = Session(1, 8, 12);
        var first = Done(week1, 10);
        var session = Session(2, 8, 12);
        var second = Done(session, 10);
        // Less help for the same repetitions: read as a load, this would be a fall in performance.
        foreach (var set in second.Sets) set.WeightKg = 80m;
        var input = Input([(week1, 10), (session, 10)]) with { Logs = [first, second] };

        var rows = MuscleWeekObserver.Build(input with { AssistedExercises = new HashSet<string> { "bench" } });

        var chest = rows.Single(r => r.Muscle == "Chest" && r.Period == 2);
        Assert.Equal((null, 0, 4m), (chest.PerformanceChangePercent, chest.PerformanceSamples, chest.PerformedSets));
    }

    [Fact]
    public void SetsAreEffectiveSets_AndHowTheyWentBelongsToThePrimaryMuscle()
    {
        var rows = Observe((Session(1, 8, 12), 6));

        var chest = rows.Single(r => r.Muscle == "Chest");
        var triceps = rows.Single(r => r.Muscle == "Triceps");
        Assert.Equal((4m, 4m, 4, 4), (chest.PrescribedSets, chest.PerformedSets, chest.CompletedSets, chest.BelowRangeSets));
        Assert.Equal((2m, 2m, 0, 0), (triceps.PrescribedSets, triceps.PerformedSets, triceps.CompletedSets, triceps.BelowRangeSets));
    }

    [Fact]
    public void ANewRepetitionRangeIsNotReadAsAChangeOfPerformance()
    {
        // Fewer repetitions with the same load because the second block asks for fewer.
        var changed = Observe((Session(1, 10, 15), 15), (Session(2, 5, 8), 6));
        var same = Observe((Session(1, 10, 15), 15), (Session(2, 10, 15), 10));

        Assert.Null(changed.Single(r => r.Muscle == "Chest" && r.Period == 2).PerformanceChangePercent);
        Assert.True(same.Single(r => r.Muscle == "Chest" && r.Period == 2).PerformanceChangePercent < 0);
    }
}
