using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The role of an exercise in a generated session: what the generator writes, that it does not come from the position, and the
/// aptitude it reads.
/// </summary>
public sealed class ExerciseRoleTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = RealCatalog.Candidates();

    private static IReadOnlyList<TrainingExercisePrescription> Exercises(GeneratedSession session) =>
        PrescriptionJson.Read(session.PrescriptionJson);

    private static IReadOnlyList<GeneratedSession> Block(
        TrainingGoal goal, TrainingExperience experience = TrainingExperience.Intermediate, int days = 3, string[]? equipment = null)
    {
        var profile = PlanTestCatalog.Profile(goal, experience, days, equipment ?? [], null, null, 12, 75, TrainingProgramSplit.Automatic);
        var result = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog);
        Assert.True(result.Succeeded, string.Join(" || ", result.Errors));
        return result.Sessions;
    }

    private static TrainingMovementPattern PatternOf(string exerciseId) =>
        Catalog.Single(c => c.ExerciseId == exerciseId).MovementPattern;

    [Theory]
    [InlineData(TrainingGoal.Strength)]
    [InlineData(TrainingGoal.Hypertrophy)]
    [InlineData(TrainingGoal.GeneralFitness)]
    public void EveryGeneratedExerciseHasTheRoleOfItsGoalAndPattern(TrainingGoal goal)
    {
        foreach (var days in new[] { 2, 3, 4 })
            foreach (var session in Block(goal, days: days))
            {
                var exercises = Exercises(session);
                Assert.All(exercises, e => Assert.NotNull(e.Role));
                var leads = exercises.Count(e => e.Role == ExerciseRole.PrimaryLift);
                Assert.Equal(goal == TrainingGoal.Strength ? 1 : 0, leads);
                foreach (var e in exercises.Where(e => e.Role != ExerciseRole.PrimaryLift))
                    Assert.Equal(ExerciseRoles.For(goal, PatternOf(e.ExerciseId), leads: false), e.Role);
            }
    }

    [Fact]
    public void RolesAreTheOnesTheDesignDescribes()
    {
        Assert.Equal(ExerciseRole.PrimaryLift, ExerciseRoles.For(TrainingGoal.Strength, TrainingMovementPattern.Squat, true));
        Assert.Equal(ExerciseRole.StrengthDevelopment, ExerciseRoles.For(TrainingGoal.Strength, TrainingMovementPattern.Squat, false));
        Assert.Equal(ExerciseRole.MuscleDevelopment, ExerciseRoles.For(TrainingGoal.Strength, TrainingMovementPattern.Accessory, false));
        Assert.Equal(ExerciseRole.MuscleDevelopment, ExerciseRoles.For(TrainingGoal.Hypertrophy, TrainingMovementPattern.Squat, false));
        Assert.Equal(ExerciseRole.StrengthDevelopment, ExerciseRoles.For(TrainingGoal.GeneralFitness, TrainingMovementPattern.Squat, false));
        Assert.Equal(ExerciseRole.Complementary, ExerciseRoles.For(TrainingGoal.GeneralFitness, TrainingMovementPattern.Accessory, false));
        foreach (var goal in Enum.GetValues<TrainingGoal>())
            Assert.Equal(ExerciseRole.Complementary, ExerciseRoles.For(goal, TrainingMovementPattern.Core, false));
    }

    /// <summary>In hypertrophy no compound rests longer for being first (0.32.0, provisional value).</summary>
    [Fact]
    public void HypertrophyCompoundsRestTheSameWhateverTheirPlace()
    {
        foreach (var experience in Enum.GetValues<TrainingExperience>())
            foreach (var days in new[] { 2, 3, 4 })
            {
                var exercises = Block(TrainingGoal.Hypertrophy, experience, days).SelectMany(Exercises).ToList();
                Assert.All(exercises, e => Assert.True(e.RestSeconds <= 120, $"{e.ExerciseId} {e.RestSeconds}"));
                Assert.Contains(exercises, e => e.RestSeconds == 120);
            }
    }

    /// <summary>The generator writes the shorter rest too when no caller is left to write it (the admin preview).</summary>
    [Fact]
    public void TheGeneratorAloneWritesTheShorterHypertrophyRest()
    {
        var request = new TrainingProgramGenerationRequest(
            TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, new DateOnly(2026, 1, 5), 4,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], 75, [], []);
        var exercises = TrainingProgramGenerator.Generate(request, Catalog).Prescription!.Sessions.SelectMany(s => s.Exercises).ToList();
        Assert.Equal(120, exercises.Max(e => e.RestSeconds));
    }

    /// <summary>The shorter rest is written once everything is decided: the freed time is not turned into more work.</summary>
    [Fact]
    public void TheShorterHypertrophyRestAddsNoWork()
    {
        foreach (var experience in Enum.GetValues<TrainingExperience>())
            foreach (var days in new[] { 2, 3, 4 })
                foreach (var minutes in new[] { 30, 40, 60, 90 })
                {
                    var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, experience, days, [], null, null, 12, minutes, TrainingProgramSplit.Automatic);
                    var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
                    GeneratedSession[] Generate(bool before) => MesocycleGenerator.Generate(
                        profile, 7, slot, Catalog, techniques: TechniqueAllowance.NoPain, rulesBeforeRoles: before,
                        // The rules of engine 0.38.0 shorten rests and add work on purpose; this is about the written rest alone.
                        rulesBeforeWeeklyVolume: true).Sessions.ToArray();
                    var now = Generate(false);
                    var earlier = Generate(true);
                    Assert.Equal(earlier.Length, now.Length);
                    foreach (var (old, current) in earlier.Zip(now))
                    {
                        Assert.Equal(
                            Exercises(old).Select(e => (e.ExerciseId, e.Sets, e.Technique?.Type, TrainingProgramGenerator.WrittenHypertrophyRest(e.RestSeconds))),
                            Exercises(current).Select(e => (e.ExerciseId, e.Sets, e.Technique?.Type, e.RestSeconds)));
                        Assert.Equal(old.PlanningMinutes, current.PlanningMinutes);
                        Assert.True(current.EstimatedDurationMinutes <= old.EstimatedDurationMinutes);
                    }
                }
    }

    [Fact]
    public void TheRampIsOfTheLeadLift_AndWhatSaysNoRoleIsReadAsBefore()
    {
        Assert.True(TrainingWarmupRamp.Applies(6, 240, ExerciseRole.PrimaryLift));
        Assert.False(TrainingWarmupRamp.Applies(6, 240, ExerciseRole.StrengthDevelopment));
        Assert.True(TrainingWarmupRamp.Applies(6, 240));
        Assert.False(TrainingWarmupRamp.Applies(8, 240, ExerciseRole.PrimaryLift));
    }

    /// <summary>Reordering a stored session changes the order and nothing about what each exercise is or how much of it is done.</summary>
    [Fact]
    public void ReorderingAStoredSessionKeepsRoleAndDose()
    {
        var facts = ExerciseFacts.From(Catalog);
        foreach (var session in Block(TrainingGoal.Strength))
        {
            var before = Exercises(session);
            var reversed = before.OrderByDescending(e => e.Order).Select((e, i) => e with { Order = i + 1 }).ToList();
            var after = PrescriptionJson.Read(SessionClosure.Close(PrescriptionJson.Serialize(reversed), SessionModel.Generated, facts).Json);
            static object Dose(TrainingExercisePrescription e) =>
                (e.ExerciseId, e.Role, e.Sets, e.MinRepetitions, e.MaxRepetitions, e.TargetRepetitionsInReserve, e.RestSeconds);
            Assert.Equal(before.Select(Dose).OrderBy(x => x.ToString()), after.Select(Dose).OrderBy(x => x.ToString()));
            var lead = before.Single(e => e.Role == ExerciseRole.PrimaryLift);
            Assert.Equal(lead.WarmupSets, after.Single(e => e.ExerciseId == lead.ExerciseId).WarmupSets);
        }
    }

    /// <summary>Closing a session stored without roles gives what it gave before: nothing is added to it.</summary>
    [Fact]
    public void ASessionWithoutRolesIsClosedAsBefore()
    {
        var facts = ExerciseFacts.From(Catalog);
        foreach (var session in Block(TrainingGoal.Strength))
        {
            var withRoles = SessionClosure.Close(session.PrescriptionJson, SessionModel.Generated, facts);
            var without = System.Text.RegularExpressions.Regex.Replace(session.PrescriptionJson, ",\"role\":\"[A-Za-z]+\"", "");
            var closed = SessionClosure.Close(without, SessionModel.Generated, facts);
            Assert.Equal(without, closed.Json);
            Assert.Equal(withRoles.Minutes, closed.Minutes);
        }
    }

    [Fact]
    public void RulesBeforeRolesWriteNone()
    {
        var request = new TrainingProgramGenerationRequest(
            TrainingGoal.Strength, TrainingExperience.Intermediate, new DateOnly(2026, 1, 5), 4,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], 75, [], [], RulesBeforeRoles: true);
        var plan = TrainingProgramGenerator.Generate(request, Catalog).Prescription!;
        Assert.All(plan.Sessions.SelectMany(s => s.Exercises), e => Assert.Null(e.Role));
    }

    [Fact]
    public void APrescriptionWithoutARoleIsStoredAsBefore()
    {
        var stored = PrescriptionJson.Serialize(Exercises(Block(TrainingGoal.Strength)[0]).Select(e => e with { Role = null }));
        Assert.DoesNotContain("\"role\"", stored);
        Assert.All(PrescriptionJson.Read(stored), e => Assert.Null(e.Role));
    }

    [Fact]
    public void TheRoleIsWrittenByNameAndSurvivesAReadAndAWrite()
    {
        var stored = Block(TrainingGoal.Strength)[0].PrescriptionJson;
        Assert.Contains("\"role\":\"PrimaryLift\"", stored);
        Assert.Equal(PrescriptionJson.Read(stored).Select(e => e.Role),
            PrescriptionJson.Read(PrescriptionJson.Serialize(PrescriptionJson.Read(stored))).Select(e => e.Role));
    }

    /// <summary>Unless the exercise states its own, what its equipment allows; never the selection score nor which exercise it is.</summary>
    [Fact]
    public void AptitudeIsApartFromTheSelectionScore_AndFollowsTheEquipmentUnlessStated()
    {
        var bench = Catalog.Single(c => c.ExerciseId == "bench-press");
        Assert.Equal(StrengthAptitude.High, StrengthAptitudes.Of(bench with { SelectionPriority = 0 }));
        Assert.Equal(StrengthAptitude.High, StrengthAptitudes.Of(bench with { SelectionPriority = 100 }));
        Assert.Equal(StrengthAptitude.High, StrengthAptitudes.Of(bench with { ExerciseId = "own-lift" }));
        Assert.Equal(StrengthAptitude.Moderate, StrengthAptitudes.Of(bench with { RequiredEquipment = ["cable"] }));
        Assert.Equal(StrengthAptitude.None, StrengthAptitudes.Of(bench with { StrengthAptitude = StrengthAptitude.None }));
    }
}
