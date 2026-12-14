using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>Weekly volume and the time of a session (docs/planning-engine.md, "Weekly volume and session time").</summary>
public sealed class WeeklyVolumePhase5Tests
{
    private static IReadOnlyCollection<TrainingExerciseCandidate> Catalog => RealCatalog.Candidates();
    private static readonly int[] Seeds = [1, 2, 3, 7, 42];
    private static readonly DayOfWeek[] Days =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday];
    private static readonly string[] AddedForAShortfall = ["Accesorio añadido porque"];

    private static GeneratedSession[] Block(
        int seed, TrainingGoal goal = TrainingGoal.Hypertrophy, TrainingExperience level = TrainingExperience.Advanced,
        int days = 4, int minutes = 40, Dictionary<TrainingMuscleGroup, TrainingMusclePriority>? priorities = null, int slot = 1)
    {
        var profile = new PlanProfile(goal, level, new DateOnly(2026, 11, 16), 12, Days.Take(days).ToList(), minutes, [], [], [],
            TrainingProgramSplit.Automatic, true, 4, PlanSchedulingMode.Calendar, 0, priorities, TrainingReadiness.Regular, 0);
        // The first block of the plan, and its last one (intensification).
        var block = slot == 1 ? new MesocycleSlot(1, 1, "accumulation", 1, 4) : new MesocycleSlot(3, 1, IntensificationPhase.PhaseType, 9, 4);
        var result = MesocycleGenerator.Generate(profile, seed, block, Catalog);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        return result.Sessions.ToArray();
    }

    private static IReadOnlyList<TrainingExercisePrescription> Exercises(GeneratedSession session) =>
        PrescriptionJson.Read(session.PrescriptionJson);

    private static TrainingExerciseCandidate Of(string id) => Catalog.Single(c => c.ExerciseId == id);

    [Theory]
    [InlineData(TrainingGoal.Hypertrophy, TrainingExperience.Advanced, 2, 40)]
    [InlineData(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, 40)]
    [InlineData(TrainingGoal.Hypertrophy, TrainingExperience.Advanced, 2, 90)]
    [InlineData(TrainingGoal.Strength, TrainingExperience.Advanced, 4, 40)]
    [InlineData(TrainingGoal.Strength, TrainingExperience.Intermediate, 3, 60)]
    public void NoGeneratedSessionIsToldToLastLongerThanTheMaximum(TrainingGoal goal, TrainingExperience level, int days, int minutes) =>
        Assert.All(Seeds, seed => Assert.All(new[] { 1, 2 }, slot => Assert.All(
            Block(seed, goal, level, days, minutes, slot: slot), session => Assert.InRange(session.EstimatedDurationMinutes, 1, minutes))));

    [Fact]
    public void FittingTheTimeKeepsEveryCompoundMovementAndTheSetsOfTheMainLift() => Assert.All(Seeds, seed =>
    {
        // The shortest strength sessions of an advanced lifter are where time binds most.
        var sessions = Block(seed, TrainingGoal.Strength);
        Assert.All(sessions, session =>
        {
            var lead = Exercises(session).Single(e => e.Role == ExerciseRole.PrimaryLift);
            Assert.InRange(lead.Sets, 3, 5);
            Assert.True(Exercises(session).Count(e => Of(e.ExerciseId).MovementPattern != TrainingMovementPattern.Accessory) >= 3);
        });
    });

    [Fact]
    public void AStrengthPlanIsNotGivenExercisesForAShortfall() => Assert.All(Seeds, seed =>
        Assert.DoesNotContain(Block(seed, TrainingGoal.Strength, minutes: 75), session =>
            Exercises(session).Any(e => AddedForAShortfall.Any(e.SelectionRationale.Contains))));

    [Fact]
    public void AMuscleLeftUnderItsRangeWithTimeToSpareGetsAnotherExerciseWithinItsLimits()
    {
        var added = 0;
        foreach (var seed in Seeds)
        foreach (var days in new[] { 2, 3, 4 })
        foreach (var minutes in new[] { 40, 60, 75 })
        {
            var sessions = Block(seed, days: days, minutes: minutes);
            foreach (var session in sessions)
            {
                var extra = Exercises(session).Where(e => AddedForAShortfall.Any(e.SelectionRationale.Contains)).ToArray();
                added += extra.Length;
                if (extra.Length == 0) continue;
                Assert.InRange(Exercises(session).Count, 1, TrainingProgramGenerator.MaximumExercisesPerSession);
                Assert.All(extra, e => Assert.Equal(TrainingMovementPattern.Accessory, Of(e.ExerciseId).MovementPattern));
            }
        }
        Assert.True(added > 0, "No profile of the grid needed or could take an added exercise.");
    }

    [Fact]
    public void AskingForMoreShoulderAddsLateralRaisesAndNeverFrontRaises()
    {
        static int Sets(GeneratedSession[] block, Func<TrainingExerciseCandidate, bool> wanted) =>
            block.Where(s => s.WeekNumber == 3).SelectMany(Exercises).Where(e => wanted(Of(e.ExerciseId))).Sum(e => e.Sets);
        static bool Lateral(TrainingExerciseCandidate c) => c.Functions is { } f &&
            f.TryGetValue(TrainingMuscleFunction.LateralDeltoid, out var role) && role == TrainingFunctionRole.Direct;
        var wish = new Dictionary<TrainingMuscleGroup, TrainingMusclePriority> { [TrainingMuscleGroup.Deltoids] = TrainingMusclePriority.Emphasize };

        Assert.All(Seeds, seed => Assert.All(new[] { 2, 3, 4 }, days =>
        {
            var plain = Block(seed, level: TrainingExperience.Intermediate, days: days, minutes: 90);
            var asked = Block(seed, level: TrainingExperience.Intermediate, days: days, minutes: 90, priorities: wish);
            Assert.True(Sets(asked, Lateral) >= Sets(plain, Lateral), $"seed {seed}, {days} days");
            Assert.Equal(0, Sets(asked, c => c.ExerciseId.EndsWith("front-raise", StringComparison.Ordinal)));
        }));
    }
}
