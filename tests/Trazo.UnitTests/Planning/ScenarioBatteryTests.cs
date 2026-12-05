using Trazo.Application.Planning;
using Trazo.Application.Planning.Longitudinal;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The twenty expert cases judged against what a good decision must meet (docs/expert-review/criterios.md), not only answered.
/// The criteria were written before looking at which ones pass. A criterion the engine does not meet today is listed in
/// <see cref="KnownGaps"/>: the test fails when one appears or disappears, so no change of quality goes unnoticed. These are
/// product criteria informed by research, not a validation by coaches.
/// </summary>
public sealed class ScenarioBatteryTests
{
    private static readonly TrainingMuscleGroup[] Major =
        [TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Hamstrings,
         TrainingMuscleGroup.Glutes, TrainingMuscleGroup.Deltoids];

    private sealed record Plan(
        TrainingGoal Goal, TrainingExperience Level, int Days, int Minutes, string[]? Equipment = null, string[]? Limitations = null,
        TrainingProgramSplit Split = TrainingProgramSplit.Automatic, Dictionary<TrainingMuscleGroup, TrainingMusclePriority>? Priorities = null);

    private static readonly Dictionary<string, Plan> Plans = new()
    {
        ["C01"] = new(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, 60),
        ["C02"] = new(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, 45, Limitations: ["Knee"]),
        ["C03"] = new(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, 75),
        ["C04"] = new(TrainingGoal.Hypertrophy, TrainingExperience.Advanced, 6, 90, Split: TrainingProgramSplit.PushPullLegs),
        ["C05"] = new(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 2, 40),
        ["C06"] = new(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 3, 60, ["dumbbell", "bench", "pull-up-bar"]),
        ["C07"] = new(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, 75, Priorities: new()
        {
            [TrainingMuscleGroup.Glutes] = TrainingMusclePriority.Emphasize, [TrainingMuscleGroup.Deltoids] = TrainingMusclePriority.Emphasize,
            [TrainingMuscleGroup.Chest] = TrainingMusclePriority.Maintain
        }),
        ["C08"] = new(TrainingGoal.Strength, TrainingExperience.Advanced, 4, 90, Limitations: ["Shoulder"]),
    };

    /// <summary>Criteria not met today, each one a finding of docs/audit.</summary>
    private static readonly string[] KnownGaps =
    [
        // Two days of forty minutes: hamstrings get under four sets, and they and the shoulders are trained directly once.
        "C05 dose:Hamstrings-under-4", "C05 frequency:Hamstrings-once", "C05 frequency:Deltoids-once",
        // Dumbbells and a bench: hamstrings stay under ten sets with three days available.
        "C06 dose:Hamstrings-under-10"
    ];

    private static List<List<TrainingExercisePrescription>> Week(Plan plan, int week)
    {
        var profile = PlanTestCatalog.Profile(plan.Goal, plan.Level, plan.Days, plan.Equipment, null, plan.Limitations, 12, plan.Minutes, plan.Split)
            with { MusclePriorities = plan.Priorities };
        var generation = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), RealCatalog.Candidates());
        Assert.True(generation.Succeeded, string.Join("; ", generation.Errors));
        var sessions = generation.Sessions.Where(s => s.WeekNumber == week).ToList();
        Assert.All(sessions, s => Assert.True(s.EstimatedDurationMinutes <= plan.Minutes, $"{s.EstimatedDurationMinutes} > {plan.Minutes} min"));
        return sessions.Select(s => PrescriptionJson.Read(s.PrescriptionJson).ToList()).ToList();
    }

    private static decimal Contribution(TrainingExercisePrescription e, TrainingMuscleGroup muscle) =>
        e.MuscleContributions is { } all ? all.GetValueOrDefault(muscle) : e.PrimaryMuscleGroups.Contains(muscle) ? 1m : 0m;

    private static decimal Sets(IEnumerable<TrainingExercisePrescription> exercises, TrainingMuscleGroup muscle) =>
        exercises.Sum(e => e.Sets * Contribution(e, muscle));

    private static IEnumerable<string> Unmet(string id)
    {
        var plan = Plans[id];
        var week = Week(plan, 3);
        var all = week.SelectMany(s => s).ToList();
        var banned = LimitationRules.ExcludedExerciseIds(plan.Limitations ?? [], RealCatalog.Candidates(), plan.Equipment).ToHashSet();
        if (all.Any(e => banned.Contains(e.ExerciseId))) yield return $"{id} safety:excluded-exercise";
        if (all.Any(e => e.TargetRepetitionsInReserve is < 1 or > 4)) yield return $"{id} effort:reserve-outside-1-4";
        if (week.Any(s => Major.Any(m => Sets(s, m) > 12m))) yield return $"{id} volume:over-12-in-a-session";
        if (Major.Any(m => Sets(all, m) > 20m)) yield return $"{id} volume:over-20-in-a-week";
        if (plan.Level == TrainingExperience.Beginner && all.Any(e => e.Sets > 4)) yield return $"{id} beginner:over-4-sets";

        if (plan.Goal == TrainingGoal.Hypertrophy)
        {
            // About ten weekly sets per muscle where the days allow it; where they do not, no major muscle under four.
            var floor = plan.Days >= 3 && plan.Level != TrainingExperience.Beginner ? 10m : 4m;
            foreach (var muscle in Major.Where(m => plan.Priorities?.GetValueOrDefault(m) != TrainingMusclePriority.Maintain))
            {
                if (Sets(all, muscle) < floor) yield return $"{id} dose:{muscle}-under-{floor:0}";
                if (week.Count(s => s.Any(e => Contribution(e, muscle) >= 0.5m)) < 2) yield return $"{id} frequency:{muscle}-once";
            }
            if (all.Any(e => e.MaxRepetitions > 30 || e.MinRepetitions < 5)) yield return $"{id} reps:outside-5-30";
        }
        else
        {
            foreach (var session in week)
            {
                var main = session.OrderBy(e => e.Order).First();
                if (main.MaxRepetitions > 6 || main.Sets < 3 || main.RestSeconds < 180) yield return $"{id} strength:opening-lift";
            }
            // The goal is the lifts: a squat, a hinge and a horizontal press pattern, each at least twice or heavy once.
            foreach (var pattern in new[] { TrainingMovementPattern.Squat, TrainingMovementPattern.Hinge, TrainingMovementPattern.HorizontalPush })
            {
                var ids = RealCatalog.Candidates().Where(c => c.MovementPattern == pattern).Select(c => c.ExerciseId).ToHashSet();
                var done = all.Where(e => ids.Contains(e.ExerciseId)).ToList();
                if (done.Count == 0) yield return $"{id} strength:no-{pattern}";
                // With a shoulder limitation no press is asked under six repetitions, on purpose.
                else if (!(pattern == TrainingMovementPattern.HorizontalPush && (plan.Limitations?.Contains("Shoulder") ?? false))
                         && !done.Any(e => e.MaxRepetitions <= 6)) yield return $"{id} strength:no-heavy-{pattern}";
            }
        }
    }

    [Fact]
    public void ThePlansOfC01ToC08MeetTheirCriteriaButForTheKnownGaps()
    {
        var unmet = Plans.Keys.SelectMany(Unmet).Distinct().Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(KnownGaps.Order(StringComparer.Ordinal), unmet);
    }

    [Fact]
    public void C07GivesThePrioritisedMusclesMoreThanThePlanWithoutPrioritiesAndTheMaintainedOneLess()
    {
        var plain = Week(Plans["C03"], 3).SelectMany(s => s).ToList();
        var chosen = Week(Plans["C07"], 3).SelectMany(s => s).ToList();

        Assert.True(Sets(chosen, TrainingMuscleGroup.Glutes) > Sets(plain, TrainingMuscleGroup.Glutes));
        Assert.True(Sets(chosen, TrainingMuscleGroup.Deltoids) > Sets(plain, TrainingMuscleGroup.Deltoids));
        Assert.True(Sets(chosen, TrainingMuscleGroup.Chest) < Sets(plain, TrainingMuscleGroup.Chest));
    }

    // ---------------------------------------------------------------- the next block (C09-C15)

    private static ExpertReviewCases.Week W(
        decimal change, int fatigue = 0, int answers = 2, int low = 0, int discomfort = 0, int pain = 0, decimal done = 1m) =>
        new(change, fatigue, answers, low, discomfort, pain, done);

    private static decimal Proposed(params ExpertReviewCases.Week[] blocks)
    {
        var plan = Guid.NewGuid();
        var baseline = new TrainingMuscleBaseline(TrainingMuscleGroup.Chest, TrainingMusclePriority.Grow, 13m, 8m);
        var rows = blocks.SelectMany((w, i) => ExpertReviewCases.Rows(plan, i + 1, w)).ToList();
        return LongitudinalEngine.Propose(plan, blocks.Length + 1, [baseline], rows, []).Decisions.Single().ProposedSets;
    }

    /// <summary>The weekly sets of chest a good decision may give, starting from 13.</summary>
    [Fact]
    public void C09ToC15DecideTheVolumeWithinWhatIsDefensible()
    {
        Assert.Equal(13m, Proposed(W(1.5m), W(1.2m)));                                                   // C09 progress: keep
        Assert.InRange(Proposed(W(0m, low: 2), W(0m, low: 2)), 14m, 15m);                                // C10 stalled, easy: try more
        Assert.Equal(13m, Proposed(W(0m, answers: 0), W(0m, answers: 0)));                               // C11 no answers: do not guess
        Assert.InRange(Proposed(W(1m), W(-4m, fatigue: 3)), 10m, 12m);                                   // C12 falling and tired: less
        Assert.InRange(Proposed(W(0m, low: 2), W(0m, low: 2, discomfort: 1)), 11m, 13m);                 // C13 discomfort: never more
        Assert.InRange(Proposed(W(0m, low: 2, done: 0.65m), W(0m, low: 2, done: 0.65m)), 11m, 13m);      // C14 a third not done: never more
        Assert.InRange(Proposed(W(0.8m), W(0m, pain: 1)), 11m, 13m);                                     // C15 pain: never more
    }

    [Fact]
    public void C16SkipsOnlyADeloadWithoutAnySignal()
    {
        DeloadEvidence Evidence(ExpertReviewCases.Week week) => new(ExpertReviewCases.Rows(Guid.NewGuid(), 1, week), false, false, 4, 3);

        Assert.True(DeloadNeed.CanSkip(Evidence(W(1m))));
        Assert.False(DeloadNeed.CanSkip(Evidence(W(-4m, fatigue: 3))));
        Assert.False(DeloadNeed.CanSkip(Evidence(W(1m, pain: 1))));
    }

    // ---------------------------------------------------------------- loads (C17-C20)

    private static ExerciseAdvice Advice(params ExerciseExposureRecord[] history) => AdaptationPlanner.Evaluate(new AdaptationInput(
        history, [new SessionRecord(history[^1].At, WorkoutOutcome.Completed, "None", "Good", false, null, 1m)], ["bench-press"], [], history[^1].At)).Exercises.Single();

    [Fact]
    public void C17To19DecideTheLoadWithinWhatIsDefensible()
    {
        var c17 = Advice(ExpertReviewCases.Press(7, 60, 12), ExpertReviewCases.Press(0, 60, 12));
        Assert.InRange(c17.NextLoadKg!.Value, 61m, 63m);          // one small step, at most 5 %

        var c18 = Advice(ExpertReviewCases.Press(14, 80, 9), ExpertReviewCases.Press(7, 80, 7, 0), ExpertReviewCases.Press(0, 80, 7, 0));
        Assert.InRange(c18.NextLoadKg!.Value, 72m, 78m);          // down, by no more than 10 %

        var c19 = Advice(ExpertReviewCases.Press(14, 40, 10), ExpertReviewCases.Press(7, 40, 10), ExpertReviewCases.Press(0, 100, 10));
        Assert.InRange(c19.NextLoadKg!.Value, 40m, 42.5m);        // one unconfirmed figure is not a reference
    }

    [Fact]
    public void C20AfterEightMonthsNoOldLoadIsUsed() =>
        Assert.True(StaleHistory.IsStale(ExpertReviewCases.Now.AddDays(-240), ExpertReviewCases.Now));
}
