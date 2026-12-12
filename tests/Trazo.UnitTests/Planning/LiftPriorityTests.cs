using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The lifts a person wants to get stronger at (F2-04, D-P05a): what the engine does with them, where it does nothing, and that none of
/// it depends on the place of an exercise in its session. The expectations are about the training that comes out, not about internal
/// figures.
/// </summary>
public sealed class LiftPriorityTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Catalog = RealCatalog.Candidates();
    private static readonly string[] Gym = ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"];

    private static MesocycleGeneration Generate(
        TrainingGoal goal, int days, TrainingMovementPattern[]? lifts, TrainingExperience experience = TrainingExperience.Intermediate,
        string[]? equipment = null, TrainingProgramSplit split = TrainingProgramSplit.Automatic, int minutes = 75,
        IReadOnlyCollection<TrainingExerciseCandidate>? catalog = null, bool rulesBeforeRoles = false)
    {
        var profile = PlanTestCatalog.Profile(goal, experience, days, equipment ?? [], null, null, 12, minutes, split) with { PriorityLifts = lifts };
        var result = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), catalog ?? Catalog, rulesBeforeRoles: rulesBeforeRoles);
        Assert.True(result.Succeeded, string.Join(" || ", result.Errors));
        return result;
    }

    private static IReadOnlyList<TrainingExercisePrescription> Exercises(GeneratedSession session) => PrescriptionJson.Read(session.PrescriptionJson);

    private static TrainingMovementPattern PatternOf(string id) => Catalog.Single(c => c.ExerciseId == id).MovementPattern;

    private static IEnumerable<GeneratedSession> Week(MesocycleGeneration block, int week) => block.Sessions.Where(s => s.WeekNumber == week);

    private static IEnumerable<(GeneratedSession Session, TrainingExercisePrescription Lead)> Leads(MesocycleGeneration block, int week = 1) =>
        Week(block, week).SelectMany(s => Exercises(s).Where(e => e.Role == ExerciseRole.PrimaryLift).Select(e => (s, e)));

    private const TrainingMovementPattern Squat = TrainingMovementPattern.Squat;
    private const TrainingMovementPattern Bench = TrainingMovementPattern.HorizontalPush;
    private const TrainingMovementPattern Hinge = TrainingMovementPattern.Hinge;
    private const TrainingMovementPattern Press = TrainingMovementPattern.VerticalPush;

    // 1 and 2 ---------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void AHypertrophyPlanWithoutPrioritiesHasNoSpecificWork_AndEmptyIsTheSameAsNothing()
    {
        foreach (var days in new[] { 2, 3, 4 })
        {
            var none = Generate(TrainingGoal.Hypertrophy, days, null);
            Assert.Empty(none.Sessions.SelectMany(Exercises).Where(e => e.Role == ExerciseRole.PrimaryLift));
            var empty = Generate(TrainingGoal.Hypertrophy, days, []);
            Assert.Equal(none.Sessions.Select(s => s.PrescriptionJson), empty.Sessions.Select(s => s.PrescriptionJson));
        }
    }

    [Fact]
    public void AStrengthPlanWithoutPrioritiesStillLeadsEverySessionWithOneLift_AndEmptyIsTheSameAsNothing()
    {
        foreach (var days in new[] { 2, 3, 4 })
        {
            var none = Generate(TrainingGoal.Strength, days, null);
            foreach (var session in none.Sessions)
            {
                var exercises = Exercises(session);
                Assert.Equal(1, exercises.Count(e => e.Role == ExerciseRole.PrimaryLift));
                Assert.Equal(ExerciseRole.PrimaryLift, exercises.OrderBy(e => e.Order).First().Role);
            }
            var empty = Generate(TrainingGoal.Strength, days, []);
            Assert.Equal(none.Sessions.Select(s => s.PrescriptionJson), empty.Sessions.Select(s => s.PrescriptionJson));
        }
    }

    // 3 ---------------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(TrainingExperience.Intermediate, "squat", 5, 8, 180)]
    [InlineData(TrainingExperience.Advanced, "squat", 5, 8, 180)]
    [InlineData(TrainingExperience.Beginner, "bench-press", 6, 10, 150)]
    public void AHypertrophyPriorityGivesTheReferenceLiftTwoHeavyExposuresPerWeek(
        TrainingExperience experience, string expected, int min, int max, int rest)
    {
        // A beginner's catalog has the bench press; the barbell squat is for later, which the test below looks at.
        var family = PatternOf(expected);
        var block = Generate(TrainingGoal.Hypertrophy, 3, [family], experience);
        foreach (var week in Enumerable.Range(1, 4))
        {
            var leads = Leads(block, week).ToList();
            Assert.Equal(2, leads.Count);
            Assert.Equal(2, leads.Select(l => l.Session.Title).Distinct().Count());
            foreach (var (_, lead) in leads)
            {
                Assert.Equal(expected, lead.ExerciseId);
                Assert.Equal((min, max, rest), (lead.MinRepetitions, lead.MaxRepetitions, lead.RestSeconds));
                Assert.True(lead.Sets is >= 2 and <= 5, $"{lead.Sets} sets");
                // Never closer to failure than two repetitions, whatever the week of the ramp.
                Assert.True(lead.TargetRepetitionsInReserve >= 2m);
                Assert.Equal(1, lead.Order);
            }
        }
        // The rest of the squat pattern in the week is muscle work, as before.
        var others = Week(block, 1).SelectMany(Exercises).Where(e => e.Role != ExerciseRole.PrimaryLift && PatternOf(e.ExerciseId) == family);
        Assert.All(others, e => Assert.Equal(ExerciseRole.MuscleDevelopment, e.Role));
    }

    // 4 ---------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void TwoPrioritiesNeverShareASession_AndEachGetsItsOwnDays()
    {
        var block = Generate(TrainingGoal.Hypertrophy, 4, [Squat, Bench]);
        foreach (var session in Week(block, 1))
            Assert.True(Exercises(session).Count(e => e.Role == ExerciseRole.PrimaryLift) <= 1, session.Title);
        var leads = Leads(block).ToList();
        Assert.Equal(2, leads.Count(l => PatternOf(l.Lead.ExerciseId) == Squat));
        Assert.Equal(2, leads.Count(l => PatternOf(l.Lead.ExerciseId) == Bench));
        Assert.Equal(["bench-press", "bench-press", "squat", "squat"], leads.Select(l => l.Lead.ExerciseId).Order().ToArray());
    }

    [Fact]
    public void TheHingeGetsOneHeavySessionAWeek_BecauseItCostsTheMostToRecoverFrom()
    {
        var block = Generate(TrainingGoal.Hypertrophy, 4, [Hinge, Press]);
        var leads = Leads(block).ToList();
        Assert.Single(leads, l => l.Lead.ExerciseId == "deadlift");
        Assert.Equal(2, leads.Count(l => l.Lead.ExerciseId == "ohp"));
    }

    // 5 ---------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void AStrengthPlanGivesItsPriorityFamiliesTheLeadAndKeepsTheRestAsGeneralStrengthAndMuscleWork()
    {
        var block = Generate(TrainingGoal.Strength, 4, [Squat, Bench]);
        var leads = Leads(block).ToList();
        Assert.Equal(4, leads.Count);
        Assert.Equal(2, leads.Count(l => PatternOf(l.Lead.ExerciseId) == Squat));
        Assert.Equal(2, leads.Count(l => PatternOf(l.Lead.ExerciseId) == Bench));
        Assert.All(leads, l => Assert.True(l.Lead.MaxRepetitions <= 6 && l.Lead.RestSeconds >= 240));
        // The families that are not a priority are trained as general strength, not as the lift of the session.
        var rest = Week(block, 1).SelectMany(Exercises).Where(e => e.Role != ExerciseRole.PrimaryLift).ToList();
        Assert.Contains(rest, e => e.Role == ExerciseRole.StrengthDevelopment);
        Assert.Contains(rest, e => e.Role == ExerciseRole.MuscleDevelopment);
        Assert.All(rest, e => Assert.NotEqual(ExerciseRole.Complementary, e.Role == ExerciseRole.Complementary && PatternOf(e.ExerciseId) != TrainingMovementPattern.Core ? e.Role : ExerciseRole.MuscleDevelopment));
    }

    [Fact]
    public void AStrengthPriorityLeadsMoreOftenThanWithoutOne_AndOtherFamiliesLeadLess()
    {
        var general = Leads(Generate(TrainingGoal.Strength, 3, null)).Select(l => PatternOf(l.Lead.ExerciseId)).ToList();
        var specific = Leads(Generate(TrainingGoal.Strength, 3, [Squat])).Select(l => PatternOf(l.Lead.ExerciseId)).ToList();
        Assert.True(specific.Count(p => p == Squat) >= general.Count(p => p == Squat));
        Assert.Equal(2, specific.Count(p => p == Squat));
        Assert.Equal(3, specific.Count);
    }

    // 3 and 4: the week is not made heavier ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData(TrainingGoal.Hypertrophy, 3)]
    [InlineData(TrainingGoal.Hypertrophy, 4)]
    [InlineData(TrainingGoal.Strength, 3)]
    [InlineData(TrainingGoal.Strength, 4)]
    public void APriorityDoesNotRaiseTheVolumeOfTheWeekOrLengthenTheSessions(TrainingGoal goal, int days)
    {
        var without = Generate(goal, days, null);
        var with = Generate(goal, days, days >= 4 ? [Squat, Bench] : [Squat]);
        foreach (var week in Enumerable.Range(1, 4))
        {
            var before = TrainingProgramVolumeAllocator.CalculateEffectiveVolume(Week(without, week).Select(ToSession));
            var after = TrainingProgramVolumeAllocator.CalculateEffectiveVolume(Week(with, week).Select(ToSession));
            foreach (var muscle in after.Keys.Union(before.Keys))
                Assert.True(Math.Abs(after.GetValueOrDefault(muscle) - before.GetValueOrDefault(muscle)) <= 3m,
                    $"{goal} {days}d week {week} {muscle}: {before.GetValueOrDefault(muscle)} -> {after.GetValueOrDefault(muscle)}");
            var setsBefore = Week(without, week).SelectMany(Exercises).Sum(e => e.Sets);
            var setsAfter = Week(with, week).SelectMany(Exercises).Sum(e => e.Sets);
            Assert.True(setsAfter <= setsBefore + 4, $"{goal} {days}d week {week}: {setsBefore} -> {setsAfter} sets");
        }
        // The only time it adds is the longer rest and approach sets of the heavy lift (a strength lead that changes also changes its sets).
        foreach (var (a, b) in without.Sessions.Zip(with.Sessions))
            Assert.True(b.EstimatedDurationMinutes <= a.EstimatedDurationMinutes + 10, $"{b.Title} w{b.WeekNumber}: {a.EstimatedDurationMinutes} -> {b.EstimatedDurationMinutes} min");
        Assert.All(with.Sessions, s => Assert.True(Exercises(s).Sum(e => e.Sets) <= 40));
    }

    private static TrainingSessionPrescription ToSession(GeneratedSession s) =>
        new(s.WeekNumber, s.Day ?? DayOfWeek.Monday, s.Title, 10, Exercises(s));

    // 9 and 10 --------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(TrainingGoal.Hypertrophy)]
    [InlineData(TrainingGoal.Strength)]
    public void APriorityTheEquipmentCannotCarryIsSaidAndNotInvented(TrainingGoal goal)
    {
        // Dumbbells and a bench: no exercise of the squat family takes heavy loads.
        var block = Generate(goal, 3, [Squat], equipment: ["dumbbell", "bench"]);
        var squatLeads = Leads(block).Where(l => PatternOf(l.Lead.ExerciseId) == Squat).ToList();
        // A strength session always has a lead lift and keeps the best one it has; a hypertrophy plan gets no specific work it cannot give.
        if (goal == TrainingGoal.Hypertrophy) Assert.Empty(squatLeads);
        else Assert.All(squatLeads, l => Assert.NotEqual(StrengthAptitude.High, StrengthAptitudes.Of(Catalog.Single(c => c.ExerciseId == l.Lead.ExerciseId))));
        Assert.Contains(block.Quality!.Warnings, w => w.StartsWith("Prioridad de la sentadilla:") && w.Contains("ni el levantamiento ni una variante"));
    }

    [Fact]
    public void ALimitationThatExcludesTheLiftIsSaid_AndTheOtherPriorityStillWorks()
    {
        var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, Gym, ["squat"], null, 12, 75, TrainingProgramSplit.Automatic)
            with { PriorityLifts = [Squat, Bench] };
        var block = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog);
        Assert.True(block.Succeeded, string.Join("; ", block.Errors));
        var leads = Leads(block).ToList();
        Assert.DoesNotContain(leads, l => l.Lead.ExerciseId == "squat");
        Assert.Equal(2, leads.Count(l => l.Lead.ExerciseId == "bench-press"));
    }

    [Fact]
    public void ALiftTheWeekHoldsInOneSessionOnlyIsTrainedThereAndTheLimitIsSaid()
    {
        // Two upper/lower days: the squat is only in the lower one, the bench only in the upper one.
        var block = Generate(TrainingGoal.Hypertrophy, 2, [Squat, Bench], split: TrainingProgramSplit.UpperLower);
        Assert.Single(Leads(block), l => PatternOf(l.Lead.ExerciseId) == Squat);
        Assert.Single(Leads(block), l => PatternOf(l.Lead.ExerciseId) == Bench);
        Assert.Contains(block.Quality!.Warnings, w => w.StartsWith("Prioridad de la sentadilla:") && w.Contains("solo una sesión"));
        Assert.Contains(block.Quality!.Warnings, w => w.StartsWith("Prioridad del press banca:") && w.Contains("solo una sesión"));
    }

    [Fact]
    public void TwoPrioritiesOnTwoSharedDaysLeaveTheFamilyWithFewerSessionsItsOwn()
    {
        // Full body A and B hold the squat; only A holds the bench. The bench must not be the one left out.
        var allocation = TrainingLiftPriorities.Allocate(
            [[Squat, Bench], [Squat]], [Squat, Bench], _ => LiftSpecificity.Reference);
        Assert.Equal([Bench, Squat], allocation.Lead.ToArray());
        Assert.Contains(allocation.Warnings, w => w.StartsWith("Prioridad de la sentadilla:") && w.Contains("solo una sesión"));
    }

    [Fact]
    public void AFamilyTheWeekDoesNotHoldIsSaidAndGetsNoSession()
    {
        var allocation = TrainingLiftPriorities.Allocate([[Squat], [Squat]], [Bench], _ => LiftSpecificity.Reference);
        Assert.All(allocation.Lead, l => Assert.Null(l));
        Assert.Contains(allocation.Warnings, w => w.Contains("no la incluye en ninguna sesión"));
        var occupied = TrainingLiftPriorities.Allocate([[Squat, Press]], [Squat, Press], _ => LiftSpecificity.Reference);
        Assert.Contains(occupied.Warnings, w => w.Contains("ocupadas por la otra prioridad"));
    }

    [Fact]
    public void HeavySessionsAreSpacedAcrossTheWeek()
    {
        // Squat in five of five sessions: the two heavy ones are the first and the last, never two neighbours.
        var allocation = TrainingLiftPriorities.Allocate(Enumerable.Repeat<IReadOnlyList<TrainingMovementPattern>>([Squat], 5).ToArray(), [Squat], _ => LiftSpecificity.Reference);
        Assert.Equal([0, 4], allocation.Lead.Select((l, i) => (l, i)).Where(x => x.l is not null).Select(x => x.i).ToArray());
    }

    // 11 --------------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(TrainingGoal.Hypertrophy)]
    [InlineData(TrainingGoal.Strength)]
    public void WhatTheEngineWritesDoesNotDependOnTheOrderOfTheCatalogOrOfTheStoredExercises(TrainingGoal goal)
    {
        var lifts = new[] { Squat, Bench };
        var a = Generate(goal, 4, lifts);
        var b = Generate(goal, 4, lifts, catalog: Catalog.Reverse().ToArray());
        Assert.Equal(a.Sessions.Select(s => s.PrescriptionJson), b.Sessions.Select(s => s.PrescriptionJson));

        // A stored session read back in the opposite order keeps the role and the dose of every exercise.
        var facts = ExerciseFacts.From(Catalog);
        foreach (var session in a.Sessions)
        {
            var before = Exercises(session);
            var reversed = before.OrderByDescending(e => e.Order).Select((e, i) => e with { Order = i + 1 }).ToList();
            var after = PrescriptionJson.Read(SessionClosure.Close(PrescriptionJson.Serialize(reversed), SessionModel.Generated, facts).Json);
            static object Dose(TrainingExercisePrescription e) =>
                (e.ExerciseId, e.Role, e.Sets, e.MinRepetitions, e.MaxRepetitions, e.TargetRepetitionsInReserve, e.RestSeconds);
            Assert.Equal(before.Select(Dose).OrderBy(x => x.ToString()), after.Select(Dose).OrderBy(x => x.ToString()));
        }
    }

    [Fact]
    public void ThePriorityLiftOpensItsSessionWithoutThePositionBeingTheReason()
    {
        // In a hypertrophy plan the lift is the one declared; the first exercise of any other session gets no specific dose.
        var block = Generate(TrainingGoal.Hypertrophy, 4, [Squat]);
        foreach (var session in Week(block, 1))
        {
            var exercises = Exercises(session).OrderBy(e => e.Order).ToList();
            var lead = exercises.SingleOrDefault(e => e.Role == ExerciseRole.PrimaryLift);
            if (lead is null) Assert.All(exercises, e => Assert.True(e.RestSeconds <= 120 && e.MaxRepetitions >= 8 || e.MaxRepetitions >= 6));
            else Assert.Equal(lead, exercises[0]);
        }
    }

    // 15 and 16: what was generated before is read as it was --------------------------------------------------------------------------

    [Fact]
    public void AnEngineBeforeRolesIgnoresThePriorities()
    {
        var block = Generate(TrainingGoal.Hypertrophy, 3, [Squat], rulesBeforeRoles: true);
        Assert.All(block.Sessions.SelectMany(Exercises), e => Assert.Null(e.Role));
        Assert.DoesNotContain(block.Quality!.Warnings, w => w.StartsWith("Prioridad de"));
    }

    [Fact]
    public void ThePrioritiesOfAGoalThatCannotHaveThemAreNotApplied()
    {
        var block = Generate(TrainingGoal.GeneralFitness, 3, [Squat]);
        Assert.Empty(block.Sessions.SelectMany(Exercises).Where(e => e.Role == ExerciseRole.PrimaryLift));
        Assert.Empty(TrainingLiftPriorities.Normalise(TrainingGoal.GeneralFitness, [Squat]));
        Assert.Equal([Squat, Bench], TrainingLiftPriorities.Normalise(TrainingGoal.Hypertrophy, [Squat, Squat, Bench, Press, TrainingMovementPattern.Core]));
    }

    // Parsing ---------------------------------------------------------------------------------------------------------------------

    private static (IReadOnlyList<TrainingMovementPattern> Result, List<string> Errors) Parse(string[]? input, TrainingGoal? goal = TrainingGoal.Hypertrophy)
    {
        var errors = new List<string>();
        var result = PlanProfileParser.ParsePriorityLifts(input, goal, (_, message) => errors.Add(message));
        return (result, errors);
    }

    [Fact]
    public void NothingDeclaredIsNotAnError_AndTheFamiliesAreCaseInsensitive()
    {
        Assert.Empty(Parse(null).Errors);
        Assert.Empty(Parse([]).Errors);
        Assert.Equal([Squat, Bench], Parse(["squat", "HorizontalPush"]).Result);
        Assert.Equal([Squat], Parse(["Squat"], TrainingGoal.Strength).Result);
        Assert.Empty(Parse(["Squat"], null).Errors); // the goal failed elsewhere: it is not reported twice
    }

    [Theory]
    [InlineData("Core")]
    [InlineData("HorizontalPull")]
    [InlineData("Accessory")]
    [InlineData("Banca")]
    [InlineData("1")]
    [InlineData("")]
    public void OnlyTheFourFamiliesCanBeDeclared(string family)
    {
        var (result, errors) = Parse([family]);
        Assert.Empty(result);
        Assert.Single(errors);
    }

    [Fact]
    public void AFamilyIsDeclaredOnce_AtMostTwo_AndOnlyInStrengthOrHypertrophy()
    {
        Assert.Contains("repetida", Assert.Single(Parse(["Squat", "squat"]).Errors));
        Assert.Contains("como máximo 2", Assert.Single(Parse(["Squat", "Hinge", "VerticalPush"]).Errors));
        var (result, errors) = Parse(["Squat"], TrainingGoal.GeneralFitness);
        Assert.Empty(result);
        Assert.Contains("fuerza o de hipertrofia", Assert.Single(errors));
    }

    [Fact]
    public void ThePriorityOfTheProfileTravelsThroughTheParser()
    {
        var input = new PlanProfileInput(
            "Hypertrophy", "Intermediate", new DateOnly(2026, 11, 16), 12, ["Monday", "Wednesday", "Friday"], 75, Gym, [], [], "Automatic", true, 4,
            PriorityLifts: ["Squat", "HorizontalPush"]);
        var parsed = PlanProfileParser.Parse(input, new DateOnly(2026, 11, 16));
        Assert.True(parsed.Succeeded, string.Join("; ", parsed.Errors.SelectMany(e => e.Value)));
        Assert.Equal([Squat, Bench], parsed.Profile!.PriorityLifts);
        var none = PlanProfileParser.Parse(input with { PriorityLifts = null }, new DateOnly(2026, 11, 16));
        Assert.Empty(none.Profile!.PriorityLifts ?? []);
    }

    // 8 ---------------------------------------------------------------------------------------------------------------------------

    private static string LeadSession(TrainingGoal goal, TrainingMovementPattern[] lifts)
    {
        var block = Generate(goal, 3, lifts);
        return block.Sessions.First(s => Exercises(s).Any(e => e.ExerciseId == "squat" && e.Role == ExerciseRole.PrimaryLift)).PrescriptionJson;
    }

    [Theory]
    [InlineData(TrainingGoal.Hypertrophy)]
    [InlineData(TrainingGoal.Strength)]
    public void AReplacementThatTakesHeavyLoadsKeepsTheLead(TrainingGoal goal)
    {
        var json = LeadSession(goal, [Squat]);
        var front = Catalog.Single(c => c.ExerciseId == "front-squat");
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(json, "squat", front, out var swapped, out _, priorityFamilies: ["Squat"]));
        var lead = PrescriptionJson.Read(swapped).Single(e => e.ExerciseId == "front-squat");
        Assert.Equal(ExerciseRole.PrimaryLift, lead.Role);
    }

    [Theory]
    [InlineData(TrainingGoal.Hypertrophy, ExerciseRole.MuscleDevelopment, 120)]
    [InlineData(TrainingGoal.Strength, ExerciseRole.StrengthDevelopment, 180)]
    public void AReplacementThatCannotTakeHeavyLoadsDoesNotInheritTheLiftOrItsDose(TrainingGoal goal, ExerciseRole expected, int maximumRest)
    {
        var json = LeadSession(goal, [Squat]);
        var before = PrescriptionJson.Read(json).Single(e => e.ExerciseId == "squat");
        var goblet = Catalog.Single(c => c.ExerciseId == "goblet-squat");
        Assert.NotEqual(StrengthAptitude.High, StrengthAptitudes.Of(goblet));
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(json, "squat", goblet, out var swapped, out _, priorityFamilies: ["Squat"]));
        var after = PrescriptionJson.Read(swapped).Single(e => e.ExerciseId == "goblet-squat");
        Assert.Equal(expected, after.Role);
        Assert.True(after.RestSeconds <= maximumRest);
        Assert.True(after.MaxRepetitions > before.MaxRepetitions || after.MinRepetitions >= 5);
        Assert.Contains("deja de ser el levantamiento principal", after.SelectionRationale);
        // No ramp of approach sets is left for a lift that is no longer the heavy one.
        Assert.False(TrainingWarmupRamp.Applies(after.MaxRepetitions, after.RestSeconds, after.Role));
    }

    [Fact]
    public void AReplacementOfAnExerciseThatWasNotTheLeadChangesNoRole()
    {
        var block = Generate(TrainingGoal.Hypertrophy, 3, [Squat]);
        var session = block.Sessions.First(s => Exercises(s).Any(e => e.Role == ExerciseRole.PrimaryLift));
        var other = Exercises(session).First(e => e.Role == ExerciseRole.MuscleDevelopment && PatternOf(e.ExerciseId) == TrainingMovementPattern.Accessory);
        var goblet = Catalog.Single(c => c.ExerciseId == "goblet-squat");
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(session.PrescriptionJson, other.ExerciseId, goblet, out var swapped, out _));
        Assert.Equal(ExerciseRole.MuscleDevelopment, PrescriptionJson.Read(swapped).Single(e => e.ExerciseId == "goblet-squat").Role);
        Assert.Single(PrescriptionJson.Read(swapped), e => e.Role == ExerciseRole.PrimaryLift);
    }

    // Which exercise is the lift of its family ------------------------------------------------------------------------------------

    [Fact]
    public void TheCatalogNamesOneLiftPerFamily_AndOnlyInTheFamiliesThatCanBeDeclared()
    {
        var marked = Catalog.Where(c => c.LiftSpecificity is not null).ToList();
        Assert.All(marked, c => Assert.Contains(c.MovementPattern, TrainingLiftPriorities.Eligible));
        Assert.All(marked, c => Assert.Equal(StrengthAptitude.High, StrengthAptitudes.Of(c)));
        Assert.Equal(["bench-press", "deadlift", "ohp", "squat"],
            marked.Where(c => c.LiftSpecificity == LiftSpecificity.Reference).Select(c => c.ExerciseId).Order().ToArray());
        // The same bar is not the same lift: none of these is the squat, the deadlift or a press the person named.
        Assert.DoesNotContain(marked, c => c.ExerciseId is "hip-thrust" or "barbell-glute-bridge" or "good-morning" or "rack-pull"
            or "leg-press" or "hack-squat" or "push-press");
    }

    [Theory]
    [InlineData(TrainingGoal.Hypertrophy)]
    [InlineData(TrainingGoal.Strength)]
    public void ADeclaredDeadliftIsTrainedWithTheDeadlift_NotWithAnotherHingeOnTheSameBar(TrainingGoal goal)
    {
        foreach (var days in new[] { 3, 4 })
        {
            var leads = Leads(Generate(goal, days, [Hinge])).Where(l => PatternOf(l.Lead.ExerciseId) == Hinge).ToList();
            Assert.Equal(["deadlift"], leads.Select(l => l.Lead.ExerciseId).ToArray());
        }
    }

    [Fact]
    public void WithoutTheLiftOrAVariationNothingLeadsInItsName_AndThePlanSaysSo()
    {
        // Machines only: a leg press or a hip thrust machine takes heavy loads and is neither the squat nor the deadlift.
        string[] machines = ["leg-press-machine", "hip-thrust-machine", "chest-press-machine", "shoulder-press-machine", "cable"];
        var block = Generate(TrainingGoal.Hypertrophy, 4, [Squat, Hinge], equipment: machines);
        Assert.Empty(Leads(block));
        Assert.Equal(2, block.Quality!.Warnings.Count(w => w.StartsWith("Prioridad") && w.Contains("ni el levantamiento ni una variante")));
        Assert.Equal(Generate(TrainingGoal.Hypertrophy, 4, null, equipment: machines).Sessions.Select(s => s.PrescriptionJson),
            block.Sessions.Select(s => s.PrescriptionJson));
    }

    [Fact]
    public void ABeginnerWhoDeclaresALiftTheCatalogKeepsForLaterIsToldSo_AndGetsTheirUsualPlan()
    {
        var block = Generate(TrainingGoal.Hypertrophy, 3, [Squat], TrainingExperience.Beginner);
        Assert.Empty(Leads(block));
        Assert.Contains(block.Quality!.Warnings, w => w.StartsWith("Prioridad de la sentadilla:"));
        Assert.Equal(Generate(TrainingGoal.Hypertrophy, 3, null, TrainingExperience.Beginner).Sessions.Select(s => s.PrescriptionJson),
            block.Sessions.Select(s => s.PrescriptionJson));
    }

    [Fact]
    public void AVariationLeadsOnlyWhenTheLiftItselfCannot_AndThePlanSaysSo()
    {
        var withoutSquat = Catalog.Where(c => c.ExerciseId != "squat").ToArray();
        var block = Generate(TrainingGoal.Hypertrophy, 3, [Squat], catalog: withoutSquat);
        Assert.All(Leads(block), l => Assert.Contains(l.Lead.ExerciseId, new[] { "front-squat", "pause-squat" }));
        Assert.NotEmpty(Leads(block));
        Assert.Contains(block.Quality!.Warnings, w => w.StartsWith("Prioridad de la sentadilla:") && w.Contains("variante"));
    }

    [Fact]
    public void WhateverTheWeekAndTheEquipment_AHypertrophyLeadIsALiftOfADeclaredFamily_AndNoSessionHasTwo()
    {
        var families = new[] { Squat, Hinge, Bench, Press };
        var equipments = new[] { Array.Empty<string>(), new[] { "barbell", "bench", "squat-rack" }, new[] { "dumbbell", "bench" } };
        var splits = new (int Days, TrainingProgramSplit Split)[]
            { (3, TrainingProgramSplit.Automatic), (4, TrainingProgramSplit.Automatic), (5, TrainingProgramSplit.Hybrid), (6, TrainingProgramSplit.PushPullLegs) };
        foreach (var (days, split) in splits)
        foreach (var equipment in equipments)
        for (var i = 0; i < families.Length; i++)
        for (var j = i + 1; j < families.Length; j++)
        {
            TrainingMovementPattern[] declared = [families[i], families[j]];
            var block = Generate(TrainingGoal.Hypertrophy, days, declared, equipment: equipment, split: split);
            var leads = Leads(block).ToList();
            foreach (var (_, lead) in leads)
            {
                var candidate = Catalog.Single(c => c.ExerciseId == lead.ExerciseId);
                Assert.NotNull(candidate.LiftSpecificity);
                Assert.Contains(candidate.MovementPattern, declared);
            }
            Assert.Equal(leads.Count, leads.Select(l => l.Session.Title).Distinct().Count());
            Assert.True(leads.Count(l => PatternOf(l.Lead.ExerciseId) == Hinge) <= 1);
            foreach (var family in declared)
                Assert.True(leads.Count(l => PatternOf(l.Lead.ExerciseId) == family) <= 2);
            // With the barbell every declared lift gets at least one session, in every week of 3 to 6 days.
            if (equipment.Length != 2)
                foreach (var family in declared)
                    Assert.Contains(leads, l => PatternOf(l.Lead.ExerciseId) == family);
        }
    }

    // A replacement of a declared lift --------------------------------------------------------------------------------------------

    [Fact]
    public void AMachineInPlaceOfADeclaredLiftDoesNotKeepItsPlace_ButWithoutADeclarationAStrengthSessionKeepsItsLead()
    {
        var json = LeadSession(TrainingGoal.Strength, [Squat]);
        var hack = Catalog.Single(c => c.ExerciseId == "hack-squat");
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(json, "squat", hack, out var declared, out _, priorityFamilies: ["Squat"]));
        Assert.Equal(ExerciseRole.StrengthDevelopment, PrescriptionJson.Read(declared).Single(e => e.ExerciseId == "hack-squat").Role);
        Assert.True(TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(json, "squat", hack, out var undeclared, out _));
        Assert.Equal(ExerciseRole.PrimaryLift, PrescriptionJson.Read(undeclared).Single(e => e.ExerciseId == "hack-squat").Role);
    }

    // The effect of declaring a lift --------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(TrainingExperience.Intermediate)]
    [InlineData(TrainingExperience.Advanced)]
    public void DeclaringALiftInAHypertrophyPlanNeverGivesItFewerExposuresOrSets_NorTakesAMovementOutOfASession(TrainingExperience experience)
    {
        var lifts = new Dictionary<TrainingMovementPattern, string> { [Squat] = "squat", [Hinge] = "deadlift", [Bench] = "bench-press", [Press] = "ohp" };
        foreach (var days in new[] { 3, 4 })
        foreach (var minutes in new[] { 45, 75 })
        foreach (var family in lifts.Keys)
        {
            var with = Generate(TrainingGoal.Hypertrophy, days, [family], experience, minutes: minutes);
            var without = Generate(TrainingGoal.Hypertrophy, days, null, experience, minutes: minutes);
            var declared = Week(with, 3).SelectMany(Exercises).Where(e => e.ExerciseId == lifts[family]).ToList();
            var usual = Week(without, 3).SelectMany(Exercises).Where(e => e.ExerciseId == lifts[family]).ToList();
            Assert.True(declared.Count >= Math.Max(1, usual.Count), $"{family} {days}d {minutes}m: {declared.Count} exposures, {usual.Count} without");
            Assert.True(declared.Sum(e => e.Sets) >= usual.Sum(e => e.Sets), $"{family} {days}d {minutes}m: fewer sets than without it");
            // Twice a week it stops at four sets each time; once, it keeps the ceiling of any exercise.
            var leads = Leads(with, 3).Select(l => l.Lead).ToList();
            Assert.All(leads, l => Assert.InRange(l.Sets, 3, leads.Count > 1 ? 4 : 5));
            foreach (var (a, b) in Week(with, 3).Zip(Week(without, 3)))
                Assert.Empty(Exercises(b).Select(e => PatternOf(e.ExerciseId)).Except(Exercises(a).Select(e => PatternOf(e.ExerciseId))));
        }
    }

    [Theory]
    [InlineData("Squat", "Reference", true)]
    [InlineData("Hinge", "Variation", true)]
    [InlineData("Squat", "", true)]
    [InlineData("HorizontalPull", "Reference", false)]
    [InlineData("Squat", "Main", false)]
    public void TheCatalogAcceptsASpecificityOnlyWhereItMeansSomething(string pattern, string specificity, bool valid)
    {
        var entry = Trazo.Infrastructure.Seeding.ExerciseSeed.LoadAsync(SeedDirectory()).GetAwaiter().GetResult().Entries.Single(e => e.Id == "squat");
        var result = Trazo.Application.Catalog.ExerciseMetadataValidator.Validate(entry.Metadata() with { MovementPattern = pattern, LiftSpecificity = specificity });
        Assert.Equal(valid, !result.Errors.ContainsKey("liftSpecificity"));
    }

    private static string SeedDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Trazo.sln"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src", "Trazo.Infrastructure", "Seeds");
    }

    [Fact]
    public void DeclaringALiftInAStrengthPlanNeverGivesItFewerWeeklySets()
    {
        // With the real catalog: the hinge leads once a week, and the other hinge slot used to move to another exercise "for variety".
        var lifts = new Dictionary<TrainingMovementPattern, string> { [Squat] = "squat", [Hinge] = "deadlift", [Bench] = "bench-press", [Press] = "ohp" };
        var catalog = RealCatalog.Candidates();
        foreach (var seed in new[] { 1, 7, 23 })
        foreach (var days in new[] { 3, 4 })
        foreach (var minutes in new[] { 45, 60, 75 })
        foreach (var family in lifts.Keys)
        {
            var profile = PlanTestCatalog.Profile(TrainingGoal.Strength, TrainingExperience.Intermediate, days, [], null, null, 12, minutes);
            int Sets(TrainingMovementPattern[]? declared) => MesocycleGenerator.Generate(profile with { PriorityLifts = declared }, seed,
                    new MesocycleSlot(1, 1, "accumulation", 1, 4), catalog)
                .Sessions.Where(x => x.WeekNumber == 3).SelectMany(Exercises).Where(e => e.ExerciseId == lifts[family]).Sum(e => e.Sets);
            var with = Sets([family]);
            var without = Sets(null);
            Assert.True(with >= without, $"seed {seed} {days}d {minutes}m {family}: {with} sets, {without} without it");
        }
    }

    [Theory]
    [InlineData(TrainingExperience.Intermediate, 45, 120)]
    [InlineData(TrainingExperience.Intermediate, 60, 120)]
    [InlineData(TrainingExperience.Intermediate, 75, 180)]
    [InlineData(TrainingExperience.Beginner, 60, 120)]
    [InlineData(TrainingExperience.Beginner, 75, 150)]
    public void TheDeclaredLiftOfAHypertrophyPlanRestsLongOnlyWhereSessionsHaveRoomForIt(TrainingExperience experience, int minutes, int rest)
    {
        var block = Generate(TrainingGoal.Hypertrophy, 3, [Bench], experience, minutes: minutes);
        Assert.NotEmpty(Leads(block, 3));
        Assert.All(Leads(block, 3), l => Assert.Equal(rest, l.Lead.RestSeconds));
    }

    // The deadlift and the hamstring rules of the hinge (INC-084) --------------------------------------------------------------------

    // Every hinge of the library that can be the lift of the family, the lift itself first.
    private static readonly string[] Deadlifts = ["deadlift", "sumo-deadlift", "hex-bar-deadlift", "romanian-deadlift", "deficit-deadlift"];

    private static MesocycleGeneration Deadlifting(
        TrainingGoal goal, string[] equipment, string[]? excluded = null, string[]? limitations = null, int days = 3, int minutes = 75,
        TrainingExperience experience = TrainingExperience.Intermediate)
    {
        var profile = PlanTestCatalog.Profile(goal, experience, days, equipment, excluded, limitations, 12, minutes) with { PriorityLifts = [Hinge] };
        var result = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), Catalog);
        Assert.True(result.Succeeded, string.Join(" || ", result.Errors));
        return result;
    }

    private static string[] HingeWarnings(MesocycleGeneration block) =>
        block.Quality!.Warnings.Where(w => w.StartsWith("Prioridad del peso muerto")).ToArray();

    [Theory]
    [InlineData("barbell")]
    [InlineData("barbell,squat-rack,bench,dumbbell")]
    [InlineData("barbell,squat-rack,bench,dumbbell,cable,pull-up-bar")]
    [InlineData("barbell,squat-rack,bench,dumbbell,leg-curl-machine")]
    public void ADeclaredDeadliftLeadsWhereverItCanBeDone_WithOrWithoutHamstringAccessories(string equipment)
    {
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        foreach (var experience in new[] { TrainingExperience.Intermediate, TrainingExperience.Advanced })
        foreach (var days in new[] { 2, 3, 4 })
        foreach (var minutes in new[] { 45, 60, 75 })
        {
            var block = Deadlifting(goal, equipment.Split(','), days: days, minutes: minutes, experience: experience);
            var label = $"{goal} {experience} {days}d {minutes}m";
            Assert.Empty(HingeWarnings(block));
            foreach (var week in new[] { 1, 2, 3, 4 })
            {
                var leads = Leads(block, week).Where(l => PatternOf(l.Lead.ExerciseId) == Hinge).ToList();
                // A strength session with nothing else heavy to be built around (a lone barbell) takes the deadlift again.
                if (goal == TrainingGoal.Hypertrophy) Assert.True(leads.Count == 1, $"{label} week {week}: {leads.Count} hinge leads");
                else Assert.True(leads.Count >= 1, $"{label} week {week}: no hinge lead");
                Assert.All(leads, l => Assert.True(l.Lead.ExerciseId == "deadlift", $"{label} week {week}: {l.Lead.ExerciseId}"));
            }
        }
    }

    [Fact]
    public void WithoutHamstringAccessories_TheOtherHingeOfAHypertrophyWeekStillTrainsTheHamstringsDirectly()
    {
        var block = Deadlifting(TrainingGoal.Hypertrophy, ["barbell", "squat-rack", "bench", "dumbbell"], days: 3);
        var others = Week(block, 3).SelectMany(Exercises)
            .Where(e => PatternOf(e.ExerciseId) == Hinge && e.Role != ExerciseRole.PrimaryLift).ToList();
        Assert.NotEmpty(others);
        Assert.All(others, e => Assert.Contains(TrainingMuscleGroup.Hamstrings, Catalog.Single(c => c.ExerciseId == e.ExerciseId).PrimaryMuscleGroups));
    }

    [Theory]
    [InlineData(TrainingGoal.Hypertrophy, "trap-bar,dumbbell,bench", "deadlift", "hex-bar-deadlift")]
    [InlineData(TrainingGoal.Hypertrophy, "barbell,squat-rack,bench,dumbbell", "deadlift,romanian-deadlift,deficit-deadlift,hex-bar-deadlift", "sumo-deadlift")]
    [InlineData(TrainingGoal.Strength, "barbell,squat-rack,bench,dumbbell", "deadlift,romanian-deadlift,deficit-deadlift,hex-bar-deadlift", "sumo-deadlift")]
    public void WhenTheDeadliftCannotBeDone_TheOnlyVariationLeadsEvenIfItTrainsTheHamstringsLess(
        TrainingGoal goal, string equipment, string excluded, string expected)
    {
        var block = Deadlifting(goal, equipment.Split(','), excluded.Split(','));
        Assert.Contains(HingeWarnings(block), w => w.Contains("se trabaja con una variante suya"));
        var lead = Assert.Single(Leads(block, 3), l => PatternOf(l.Lead.ExerciseId) == Hinge);
        Assert.Equal(expected, lead.Lead.ExerciseId);
    }

    [Theory]
    [InlineData("every-variant-excluded", TrainingExperience.Intermediate, "barbell,squat-rack,bench,dumbbell")]
    [InlineData("no-barbell", TrainingExperience.Intermediate, "dumbbell,bench,cable")]
    [InlineData("beginner", TrainingExperience.Beginner, "barbell,squat-rack,bench,dumbbell")]
    [InlineData("lower-back", TrainingExperience.Intermediate, "barbell,squat-rack,bench,dumbbell")]
    public void WhenNothingCanBeTheLift_ThePlanSaysSoAndNoOtherHingeLeads(string reason, TrainingExperience experience, string equipment)
    {
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        {
            var block = Deadlifting(goal, equipment.Split(','), reason == "every-variant-excluded" ? Deadlifts : null,
                reason == "lower-back" ? ["LowerBack"] : null, experience: experience);
            Assert.Contains(HingeWarnings(block), w => w.Contains("ni el levantamiento ni una variante"));
            var leads = block.Sessions.SelectMany(Exercises).Where(e => e.Role == ExerciseRole.PrimaryLift && PatternOf(e.ExerciseId) == Hinge);
            if (goal == TrainingGoal.Hypertrophy) Assert.False(leads.Any(), reason);
            else Assert.All(leads, e => Assert.DoesNotContain(e.ExerciseId, Deadlifts));
        }
    }
}
