using Trazo.Application.Localization;
using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

public sealed class PreparationPhaseTests
{
    private static readonly DateOnly Today = new(2026, 11, 16);

    private static PlanProfileInput Input(string? readiness, int? weeks = null, int? total = 12) => new(
        "Hypertrophy", "Beginner", null, total, ["Monday", "Wednesday", "Friday"], null, ["dumbbell"], null, null, null, null, null,
        Readiness: readiness, PreparationWeeks: weeks);

    private static PlanProfile Profile(TrainingReadiness readiness, int preparation, int total = 12) =>
        PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, ["dumbbell", "barbell", "bench", "squat-rack", "cable", "machine"],
            weeks: total) with { Readiness = readiness, PreparationWeeks = preparation };

    [Fact]
    public void ARegularPlanHasNoPreparation_AndNothingChangesWhenTheFieldIsAbsent()
    {
        var absent = PlanProfileParser.Parse(Input(null), Today).Profile!;
        var regular = PlanProfileParser.Parse(Input("Regular"), Today).Profile!;
        Assert.Equal(0, absent.PreparationWeeks);
        Assert.Equal(TrainingReadiness.Regular, regular.Readiness);
        Assert.Equal(0, regular.PreparationWeeks);
    }

    [Theory]
    [InlineData("New", null, 2)]
    [InlineData("Returning", null, 2)]
    [InlineData("Returning", 3, 3)]
    [InlineData("New", 1, 1)]
    [InlineData("New", 4, 4)]
    public void NewAndReturningUsersGetTheirDefaultOrTheWeeksTheyChose(string readiness, int? weeks, int expected)
    {
        var result = PlanProfileParser.Parse(Input(readiness, weeks), Today);
        Assert.True(result.Succeeded);
        Assert.Equal(expected, result.Profile!.PreparationWeeks);
    }

    [Theory]
    [InlineData("Beginner-ish", null, 12, "readiness")]
    [InlineData("New", 0, 12, "preparationWeeks")]
    [InlineData("New", 5, 12, "preparationWeeks")]
    [InlineData("New", 3, 6, "preparationWeeks")]   // 6 - 3 leaves 3 weeks of plan, fewer than the minimum
    [InlineData("Regular", 2, 12, "preparationWeeks")]
    public void InvalidPreparationIsRejectedWithAMessageForTheField(string readiness, int? weeks, int total, string field)
    {
        var result = PlanProfileParser.Parse(Input(readiness, weeks, total), Today);
        Assert.False(result.Succeeded);
        Assert.Contains(field, result.Errors.Keys);
    }

    [Fact]
    public void ThePreparationOpensTheMacrocycle_AndThePlanProperStartsAfterIt()
    {
        var draft = MacrocyclePlanner.Build(Profile(TrainingReadiness.New, 2)).Draft!;

        var first = draft.Phases[0];
        Assert.Equal(PreparationPhase.PhaseType, first.PhaseType);
        Assert.Equal(1, first.SequenceNumber);
        Assert.Equal(Today, first.StartDate);
        Assert.Equal(Today.AddDays(13), first.EndDate);
        Assert.Equal(Today.AddDays(14), draft.Phases[1].StartDate);
        Assert.Equal(Today.AddDays(12 * 7 - 1), draft.Phases[^1].EndDate);
        Assert.Equal(Today.AddDays(12 * 7 - 1), draft.EndDate);
        Assert.Equal(Enumerable.Range(1, draft.Phases.Count), draft.Phases.Select(p => p.SequenceNumber));
        Assert.DoesNotContain(draft.Phases.Skip(1), p => p.PhaseType == PreparationPhase.PhaseType);
    }

    [Fact]
    public void DeloadsAreLaidOverThePlanProper_NeverOverThePreparation()
    {
        var withPreparation = MacrocyclePlanner.Build(Profile(TrainingReadiness.Returning, 3, total: 14)).Draft!;
        var without = MacrocyclePlanner.Build(Profile(TrainingReadiness.Regular, 0, total: 11)).Draft!;

        Assert.NotEqual("deload", withPreparation.Phases[0].PhaseType);
        // The plan proper is the same as a plan of the remaining length that starts when the preparation ends.
        Assert.Equal(without.Phases.Select(p => p.PhaseType), withPreparation.Phases.Skip(1).Select(p => p.PhaseType));
    }

    [Fact]
    public void ThePreparationRampsTheVolumeAndKeepsTheEffortFarFromFailure()
    {
        var novice = PreparationPhase.Novice;
        Assert.Equal(0.5m, PreparationPhase.VolumeFactor(novice, 1, 1));
        Assert.Equal(0.5m, PreparationPhase.VolumeFactor(novice, 1, 2));
        Assert.Equal(0.75m, PreparationPhase.VolumeFactor(novice, 2, 2));
        Assert.Equal(0.625m, PreparationPhase.VolumeFactor(novice, 2, 3));
        Assert.Equal(4m, PreparationPhase.RepetitionsInReserve(novice, 1, 3));
        Assert.Equal(4m, PreparationPhase.RepetitionsInReserve(novice, 2, 3));
        Assert.Equal(3m, PreparationPhase.RepetitionsInReserve(novice, 3, 3));
        Assert.Equal(4m, PreparationPhase.RepetitionsInReserve(novice, 1, 1));
    }

    [Theory]
    [InlineData(TrainingReadiness.New, TrainingExperience.Beginner, false, "novice")]
    [InlineData(TrainingReadiness.New, TrainingExperience.Intermediate, true, "novice")]       // new to the gym is a novice whatever level they said
    [InlineData(TrainingReadiness.Returning, TrainingExperience.Beginner, false, "novice")]
    [InlineData(TrainingReadiness.Returning, TrainingExperience.Beginner, true, "novice")]
    [InlineData(TrainingReadiness.Returning, TrainingExperience.Intermediate, false, "experienced-short-break")]
    [InlineData(TrainingReadiness.Returning, TrainingExperience.Advanced, false, "experienced-short-break")]
    [InlineData(TrainingReadiness.Returning, TrainingExperience.Intermediate, true, "experienced-long-break")]
    [InlineData(TrainingReadiness.Returning, TrainingExperience.Advanced, true, "experienced-long-break")]
    public void TheProfileDependsOnTheStartingPointTheLevelAndTheLengthOfTheBreak(
        TrainingReadiness readiness, TrainingExperience experience, bool longBreak, string expected) =>
        Assert.Equal(expected, PreparationPhase.ProfileFor(readiness, experience, longBreak).Name);

    [Fact]
    public void AnExperiencedLifterIsEasedInLessThanANewcomer_ButNeverAtOrdinaryEffort()
    {
        var novice = PreparationPhase.Novice;
        foreach (var profile in new[] { PreparationPhase.ExperiencedLongBreak, PreparationPhase.ExperiencedShortBreak })
        {
            Assert.True(profile.FirstWeekVolume > novice.FirstWeekVolume);
            Assert.True(profile.LastWeekVolume >= novice.LastWeekVolume);
            Assert.True(profile.LastWeekVolume < 1m);                // the preparation never reaches the ordinary dose
            Assert.True(profile.FirstWeeksRir >= 3m && profile.LastWeekRir >= 3m);
        }
        Assert.True(PreparationPhase.ExperiencedShortBreak.FirstWeekVolume > PreparationPhase.ExperiencedLongBreak.FirstWeekVolume);
    }

    [Theory]
    [InlineData("Returning", true, null, 3)]
    [InlineData("Returning", false, null, 2)]
    [InlineData("Returning", true, 4, 4)]
    [InlineData("New", true, null, 2)]            // the break of a newcomer means nothing: ignored, not an error
    public void TheLengthOfTheBreakSetsTheDefaultWeeks(string readiness, bool longBreak, int? weeks, int expected)
    {
        var result = PlanProfileParser.Parse(Input(readiness, weeks) with { LongBreak = longBreak }, Today);
        Assert.True(result.Succeeded);
        Assert.Equal(expected, result.Profile!.PreparationWeeks);
        Assert.Equal(readiness == "Returning" && longBreak, result.Profile.LongBreak);
    }

    [Fact]
    public void TheBreakOfARegularPlanMeansNothing_AndIsIgnored()
    {
        var result = PlanProfileParser.Parse(Input("Regular") with { LongBreak = true }, Today);
        Assert.True(result.Succeeded);
        Assert.False(result.Profile!.LongBreak);
        Assert.Equal(0, result.Profile.PreparationWeeks);
    }

    private static TrainingExercisePrescription Ex(int order, int sets, decimal? rir = 2m) =>
        new($"e{order}", "1", $"E{order}", order, sets, 8, 12, rir, 90, TrainingProgressionRule.DoubleProgression, "t", [TrainingMuscleGroup.Chest], []);

    [Theory]
    [InlineData(new[] { 3, 3, 2, 2 }, 1, 2, 5)]       // 50 %: half of ten sets, not the seven that rounding each exercise would leave
    [InlineData(new[] { 3, 3, 2, 2 }, 2, 2, 7)]       // 75 %: 7.5 rounds down to 7
    [InlineData(new[] { 2, 2, 2, 2, 2, 2 }, 2, 2, 9)] // two-set exercises are reduced at 75 %: rounding each one would keep all twelve sets
    [InlineData(new[] { 2, 2, 2, 2, 2, 2 }, 1, 2, 6)]
    [InlineData(new[] { 4, 3, 3, 2 }, 1, 2, 6)]
    [InlineData(new[] { 1, 1, 1 }, 1, 2, 3)]          // already at the floor: nothing to take
    [InlineData(new[] { 2, 1, 1, 1 }, 1, 2, 4)]       // the floor of one set per exercise wins over the 50 %
    public void TheSetsOfASessionAreScaledAsAWhole_NotRoundedExerciseByExercise(int[] sets, int week, int weeks, int expectedTotal)
    {
        var result = PreparationPhase.Apply(sets.Select((n, i) => Ex(i, n)).ToList(), week, weeks, PreparationPhase.Novice);
        Assert.Equal(expectedTotal, result.Sum(e => e.Sets));
        Assert.All(result, e => Assert.True(e.Sets >= 1));
        Assert.All(result.Zip(sets), x => Assert.True(x.First.Sets <= x.Second));
    }

    [Fact]
    public void TheSetsAreTakenFromTheExercisesWithMost_AndTheLastOnesOnATie()
    {
        var result = PreparationPhase.Apply([Ex(0, 4), Ex(1, 3), Ex(2, 2), Ex(3, 2)], 1, 2, PreparationPhase.Novice);
        Assert.Equal([2, 1, 1, 1], result.Select(e => e.Sets));   // 11 sets at 50 % is 5.5, which rounds down to 5
    }

    [Fact]
    public void ARoundingNeverLeavesTheVolumeUntouchedWhenThereIsRoomToReduce()
    {
        // Every session of 4 sets or more loses at least one set, for every profile and every week of a preparation of up to four.
        foreach (var profile in new[] { PreparationPhase.Novice, PreparationPhase.ExperiencedLongBreak, PreparationPhase.ExperiencedShortBreak })
            for (var weeks = 1; weeks <= 4; weeks++)
                for (var week = 1; week <= weeks; week++)
                    for (var total = 4; total <= 30; total++)
                    {
                        var exercises = Enumerable.Range(0, Math.Min(total / 2, 8)).Select(i => Ex(i, 2)).ToList();
                        exercises[0] = exercises[0] with { Sets = 2 + total - exercises.Sum(e => e.Sets) };
                        var before = exercises.Sum(e => e.Sets);
                        var after = PreparationPhase.Apply(exercises, week, weeks, profile).Sum(e => e.Sets);
                        var expected = Math.Max(exercises.Count, (int)Math.Ceiling(before * PreparationPhase.VolumeFactor(profile, week, weeks) - 0.5m));
                        Assert.Equal(Math.Min(before, expected), after);
                        // The volume asked for is below the generated one by more than a rounding, so something must have been taken.
                        if (before * PreparationPhase.VolumeFactor(profile, week, weeks) <= before - 0.5m && exercises.Count < before)
                            Assert.True(after < before, $"{profile.Name} {week}/{weeks}: {before} sets stayed {after}");
                    }
    }

    private static readonly string[] FullEquipment = ["dumbbell", "barbell", "bench", "squat-rack", "cable", "machine", "leg-press-machine"];

    private static PlanProfile Custom(
        TrainingGoal goal, TrainingExperience experience, TrainingReadiness readiness, bool longBreak, int days, string[] equipment,
        int preparation = 2, int total = 12) =>
        PlanTestCatalog.Profile(goal, experience, days, equipment, weeks: total) with
        { Readiness = readiness, PreparationWeeks = preparation, LongBreak = longBreak };

    private static int Sets(GeneratedSession s) => PrescriptionJson.Read(s.PrescriptionJson).Sum(e => e.Sets);

    public static IEnumerable<object[]> Situations()
    {
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            foreach (var days in new[] { 2, 3, 4 })
            {
                yield return [goal, TrainingExperience.Beginner, TrainingReadiness.New, false, days, 2];
                yield return [goal, TrainingExperience.Intermediate, TrainingReadiness.Returning, false, days, 2];
                yield return [goal, TrainingExperience.Intermediate, TrainingReadiness.Returning, true, days, 3];
                yield return [goal, TrainingExperience.Advanced, TrainingReadiness.Returning, true, days, 4];
            }
    }

    [Theory]
    [MemberData(nameof(Situations))]
    public void EverySessionOfEveryPreparationDeliversTheVolumeItAsksFor(
        TrainingGoal goal, TrainingExperience experience, TrainingReadiness readiness, bool longBreak, int days, int weeks)
    {
        var profile = Custom(goal, experience, readiness, longBreak, days, FullEquipment, weeks);
        var catalog = PlanTestCatalog.Candidates();
        var normal = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, weeks), catalog);
        var prepared = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, PreparationPhase.PhaseType, 1, weeks), catalog);
        Assert.True(normal.Succeeded && prepared.Succeeded);
        Assert.Equal(normal.Sessions.Count, prepared.Sessions.Count);   // the preparation applies to every session foreseen, none is skipped
        var rules = PreparationPhase.ProfileFor(readiness, experience, longBreak);

        foreach (var (before, after) in normal.Sessions.Zip(prepared.Sessions))
        {
            var original = PrescriptionJson.Read(before.PrescriptionJson);
            var lowered = PrescriptionJson.Read(after.PrescriptionJson);
            var week = after.WeekNumber - 0;
            var expected = Math.Max(original.Count, (int)Math.Ceiling(
                original.Sum(e => e.Sets) * PreparationPhase.VolumeFactor(rules, week, weeks) - 0.5m));
            Assert.Equal(original.Select(e => e.ExerciseId), lowered.Select(e => e.ExerciseId));     // same exercises, equipment and priorities as the plan proper
            Assert.Equal(Math.Min(original.Sum(e => e.Sets), expected), lowered.Sum(e => e.Sets));
            Assert.All(lowered.Zip(original), x =>
            {
                Assert.Equal(x.Second.MinRepetitions, x.First.MinRepetitions);
                Assert.Equal(x.Second.MaxRepetitions, x.First.MaxRepetitions);
                Assert.True(x.First.TargetRepetitionsInReserve >= PreparationPhase.RepetitionsInReserve(rules, week, weeks));
                Assert.Null(x.First.Technique);                                                       // no intensity techniques in a preparation
            });
            Assert.True(after.EstimatedDurationMinutes <= before.EstimatedDurationMinutes);
        }
        // The sessions that lose sets are also shorter, not just lighter.
        Assert.Contains(normal.Sessions.Zip(prepared.Sessions), x => x.Second.EstimatedDurationMinutes < x.First.EstimatedDurationMinutes);
    }

    public static IEnumerable<object[]> EquipmentLevels() =>
    [
        [new[] { "dumbbell" }],
        [Array.Empty<string>()],
        [new[] { "dumbbell", "barbell", "bench", "squat-rack", "cable", "machine", "leg-press-machine" }]
    ];

    [Theory]
    [MemberData(nameof(EquipmentLevels))]
    public void TheEquipmentOfTheUserDecidesTheExercises_AlsoInAPreparation(string[] equipment)
    {
        var profile = Custom(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, TrainingReadiness.New, false, 3, equipment);
        var catalog = PlanTestCatalog.Candidates();
        var normal = MesocycleGenerator.Generate(profile, 3, new MesocycleSlot(1, 1, "accumulation", 1, 2), catalog);
        var prepared = MesocycleGenerator.Generate(profile, 3, new MesocycleSlot(1, 1, PreparationPhase.PhaseType, 1, 2), catalog);
        Assert.True(prepared.Succeeded);
        Assert.Equal(
            normal.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).Select(e => e.ExerciseId),
            prepared.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).Select(e => e.ExerciseId));
    }

    [Fact]
    public void TheMusclePrioritiesOfTheUserSurviveThePreparation()
    {
        var priorities = new Dictionary<TrainingMuscleGroup, TrainingMusclePriority> { [TrainingMuscleGroup.Biceps] = TrainingMusclePriority.Emphasize };
        var profile = Custom(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, TrainingReadiness.Returning, true, 3, FullEquipment, 3) with { MusclePriorities = priorities };
        var catalog = PlanTestCatalog.Candidates();
        var normal = MesocycleGenerator.Generate(profile, 5, new MesocycleSlot(1, 1, "accumulation", 1, 3), catalog);
        var prepared = MesocycleGenerator.Generate(profile, 5, new MesocycleSlot(1, 1, PreparationPhase.PhaseType, 1, 3), catalog);
        Assert.True(normal.Succeeded && prepared.Succeeded);
        decimal Share(MesocycleGeneration g, int week, TrainingMuscleGroup m) =>
            (decimal)g.Sessions.Where(s => s.WeekNumber == week).SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))
                .Where(e => e.PrimaryMuscleGroups.Contains(m)).Sum(e => e.Sets)
            / Math.Max(1, g.Sessions.Where(s => s.WeekNumber == week).Sum(Sets));
        // The emphasised muscle keeps (at least) its place in the distribution of the week: it is scaled, not dropped.
        Assert.True(Share(prepared, 1, TrainingMuscleGroup.Biceps) >= Share(normal, 1, TrainingMuscleGroup.Biceps) - 0.08m);
    }

    [Fact]
    public void ThePreparationNeverAddsAbdominalWorkThePlanProperDoesNotHave()
    {
        var profile = Custom(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, TrainingReadiness.New, false, 3, FullEquipment);
        var normal = MesocycleGenerator.Generate(profile, 9, new MesocycleSlot(1, 1, "accumulation", 1, 2), PlanTestCatalog.Candidates());
        var prepared = MesocycleGenerator.Generate(profile, 9, new MesocycleSlot(1, 1, PreparationPhase.PhaseType, 1, 2), PlanTestCatalog.Candidates());
        bool Abs(MesocycleGeneration g) => g.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))
            .Any(e => e.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Abdominals));
        Assert.Equal(Abs(normal), Abs(prepared));
    }

    [Theory]
    [InlineData(TrainingReadiness.New, TrainingExperience.Beginner, false, 2)]
    [InlineData(TrainingReadiness.Returning, TrainingExperience.Intermediate, true, 3)]
    [InlineData(TrainingReadiness.Returning, TrainingExperience.Intermediate, false, 2)]
    public void TheFirstOrdinaryWeekDoesNotJumpFarAboveTheLastWeekOfThePreparation(
        TrainingReadiness readiness, TrainingExperience experience, bool longBreak, int weeks)
    {
        var profile = Custom(TrainingGoal.Hypertrophy, experience, readiness, longBreak, 3, FullEquipment, weeks);
        var catalog = PlanTestCatalog.Candidates();
        var prepared = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, PreparationPhase.PhaseType, 1, weeks), catalog);
        var ordinary = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(2, 2, "accumulation", 1 + weeks, 4), catalog, continuesPreviousBlock: false);
        Assert.True(prepared.Succeeded && ordinary.Succeeded);
        int Week(MesocycleGeneration g, int n) => g.Sessions.Where(s => s.WeekNumber == n).Sum(Sets);
        var last = Week(prepared, weeks);
        var first = Week(ordinary, 1 + weeks);
        // The plan proper does not start far below where the preparation ended (its first week trims a set), nor far above it.
        Assert.True(first >= last * 0.9m, $"preparation ends at {last} sets and the plan proper starts at {first}");
        Assert.True(first <= last * 1.5m, $"preparation ends at {last} sets and the plan proper starts at {first}");
    }

    [Fact]
    public void EveryTextOfThePreparationExistsInEnglish()
    {
        var draft = MacrocyclePlanner.Build(Profile(TrainingReadiness.New, 2)).Draft!;
        NewTextsInBothLanguagesTests.AssertEnglish(draft.Phases[0].Name, "phase name");
        NewTextsInBothLanguagesTests.AssertEnglish(draft.Phases[0].Objective, "objective");
        NewTextsInBothLanguagesTests.AssertEnglish(draft.Notes, "notes");
        foreach (var message in PlanProfileParser.Parse(Input("Nope", 9, 5), Today).Errors.Values.SelectMany(m => m))
            NewTextsInBothLanguagesTests.AssertEnglish(message, message);
        Assert.Equal("Preparation", Localizer.Translate("Preparación", AppLanguage.En));
    }
}
