using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trazo.Application.Planning;
using Trazo.Application.Planning.Longitudinal;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;
using Xunit.Abstractions;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// The twenty cases of docs/expert-review as a regression and consistency battery (see criterios.md there). It is not a
/// scientific validation, and no coach has validated it.
/// <para>Two kinds of check. <b>Blocking</b> ones fail the test: safety, data integrity, coherence between what happened and
/// what is decided, and the limits the person declared. <b>Informative</b> indicators describe programming quality (volume,
/// frequency, distribution, concentration): they are written to the test output and compared with a reference, and never fail.
/// Set <c>TRAZO_BATTERY_REPORT=&lt;file&gt;</c> to keep the report and compare two versions of the engine.</para>
/// </summary>
public sealed class ScenarioBatteryTests(ITestOutputHelper output)
{
    private static readonly TrainingMuscleGroup[] Major =
        [TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Hamstrings,
         TrainingMuscleGroup.Glutes, TrainingMuscleGroup.Deltoids];

    private sealed record Plan(
        TrainingGoal Goal, TrainingExperience Level, int Days, int Minutes, string[]? Equipment = null, string[]? Limitations = null,
        TrainingProgramSplit Split = TrainingProgramSplit.Automatic, Dictionary<TrainingMuscleGroup, TrainingMusclePriority>? Priorities = null,
        // Movement patterns the case itself asks for. Never implied by the goal alone.
        TrainingMovementPattern[]? Required = null);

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
        // "Strength in the basic lifts" with a full gym: the case names the lifts; the shoulder limitation restricts how, not whether.
        ["C08"] = new(TrainingGoal.Strength, TrainingExperience.Advanced, 4, 90, Limitations: ["Shoulder"],
            Required: [TrainingMovementPattern.Squat, TrainingMovementPattern.Hinge, TrainingMovementPattern.HorizontalPush]),
    };

    private sealed record Session(int Week, int Minutes, IReadOnlyList<TrainingExercisePrescription> Exercises);

    private static List<Session> Generate(Plan plan)
    {
        var profile = PlanTestCatalog.Profile(plan.Goal, plan.Level, plan.Days, plan.Equipment, null, plan.Limitations, 12, plan.Minutes, plan.Split)
            with { MusclePriorities = plan.Priorities };
        var generation = MesocycleGenerator.Generate(profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4), RealCatalog.Candidates());
        Assert.True(generation.Succeeded, string.Join("; ", generation.Errors));
        return generation.Sessions
            .Select(s => new Session(s.WeekNumber, s.EstimatedDurationMinutes, PrescriptionJson.Read(s.PrescriptionJson).ToList())).ToList();
    }

    private static decimal Contribution(TrainingExercisePrescription e, TrainingMuscleGroup muscle) =>
        e.MuscleContributions is { } all ? all.GetValueOrDefault(muscle) : e.PrimaryMuscleGroups.Contains(muscle) ? 1m : 0m;

    private static decimal Sets(IEnumerable<TrainingExercisePrescription> exercises, TrainingMuscleGroup muscle) =>
        exercises.Sum(e => e.Sets * Contribution(e, muscle));

    private static IEnumerable<TrainingMuscleGroup> Wanted(Plan plan) =>
        Major.Where(m => plan.Priorities?.GetValueOrDefault(m) != TrainingMusclePriority.Maintain);

    private static HashSet<string> OfPattern(TrainingMovementPattern pattern) =>
        RealCatalog.Candidates().Where(c => c.MovementPattern == pattern).Select(c => c.ExerciseId).ToHashSet();

    private static readonly TrainingMovementPattern[] StrengthPatterns =
        [TrainingMovementPattern.Squat, TrainingMovementPattern.Hinge, TrainingMovementPattern.HorizontalPush];

    // ---------------------------------------------------------------- plans (C01-C08): blocking

    /// <summary>What no plan may do, in any of its weeks.</summary>
    private static IEnumerable<string> Violations(Plan plan, IReadOnlyList<Session> sessions)
    {
        var catalog = RealCatalog.Candidates().ToDictionary(c => c.ExerciseId);
        var banned = LimitationRules.ExcludedExerciseIds(plan.Limitations ?? [], catalog.Values, plan.Equipment).ToHashSet();
        var presses = LimitationRules.PressIds(catalog.Values);
        var protectPresses = LimitationRules.ProtectsPresses(plan.Limitations ?? []);
        var available = (plan.Equipment ?? []).Select(TrainingProgramGenerator.NormalizeEquipmentToken).ToHashSet();

        // What could be trained at all with this material, level and limitations: nothing impossible is ever demanded.
        var possible = catalog.Values.Where(c => !banned.Contains(c.ExerciseId) && c.MinimumExperience <= plan.Level
            && (available.Count == 0 || TrainingProgramGenerator.HasRequiredEquipment(c.RequiredEquipment, available))).ToList();

        foreach (var week in sessions.GroupBy(s => s.Week))
        {
            if (week.Count() != plan.Days) yield return "integrity:sessions-per-week";
            var all = week.SelectMany(s => s.Exercises).ToList();
            // A muscle the person named a priority for, to grow it or to keep it, is never left without work.
            foreach (var muscle in (plan.Priorities?.Keys ?? Enumerable.Empty<TrainingMuscleGroup>())
                         .Where(m => possible.Any(c => c.PrimaryMuscleGroups.Contains(m)) && Sets(all, m) == 0m))
                yield return $"declared:no-work-for-{muscle}";
            foreach (var pattern in (plan.Required ?? [])
                         .Where(p => possible.Any(c => c.MovementPattern == p) && !all.Any(e => OfPattern(p).Contains(e.ExerciseId))))
                yield return $"declared:no-{pattern}";
            // A programming criterion for people who are learning to judge effort, not a scientific ban on training to failure:
            // a beginner is not asked to take every exercise of a week to it.
            if (plan.Level == TrainingExperience.Beginner && all.Count > 0 && all.All(e => e.TargetRepetitionsInReserve == 0m))
                yield return "programming:beginner-everything-to-failure";
        }

        foreach (var session in sessions)
        {
            if (session.Exercises.Count == 0) yield return "integrity:empty-session";
            if (session.Minutes > plan.Minutes) yield return "limit:over-declared-time";
            if (session.Exercises.Select(e => e.ExerciseId).Distinct().Count() != session.Exercises.Count) yield return "integrity:repeated-exercise";
            if (session.Exercises.Select(e => e.Order).Distinct().Count() != session.Exercises.Count) yield return "integrity:repeated-order";
            foreach (var e in session.Exercises)
            {
                if (e.Sets < 1 || e.MinRepetitions < 1 || e.MaxRepetitions < e.MinRepetitions || e.RestSeconds < 0 || e.TargetRepetitionsInReserve < 0)
                    yield return "integrity:invalid-prescription";
                if (!catalog.TryGetValue(e.ExerciseId, out var candidate)) { yield return "integrity:unknown-exercise"; continue; }
                if (banned.Contains(e.ExerciseId)) yield return "safety:excluded-by-limitation";
                if (available.Count > 0 && !TrainingProgramGenerator.HasRequiredEquipment(candidate.RequiredEquipment, available))
                    yield return "limit:equipment-not-available";
                if (protectPresses && presses.Contains(e.ExerciseId)
                    && (e.MinRepetitions < LimitationRules.ShoulderPressMinimumRepetitions || e.TargetRepetitionsInReserve is null or < 2m))
                    yield return "safety:press-not-protected";
            }
        }
    }

    // ---------------------------------------------------------------- plans (C01-C08): informative

    /// <summary>Guides for reading week 3. None of them is a universal rule: a deviation asks to be looked at.</summary>
    private static IEnumerable<string> Alerts(Plan plan, IReadOnlyList<Session> sessions)
    {
        var week = sessions.Where(s => s.Week == 3).ToList();
        var all = week.SelectMany(s => s.Exercises).ToList();

        if (week.Any(s => Major.Any(m => Sets(s.Exercises, m) > 12m))) yield return "volume:over-12-in-a-session";
        if (Major.Any(m => Sets(all, m) > 20m)) yield return "volume:over-20-in-a-week";
        if (all.Any(e => e.TargetRepetitionsInReserve is < 1 or > 4)) yield return "effort:reserve-outside-1-4";
        if (plan.Level == TrainingExperience.Beginner && all.Any(e => e.Sets > 4)) yield return "beginner:over-4-sets";
        if (all.GroupBy(e => e.ExerciseId).Any(g => g.Sum(e => e.Sets) >= 10)) yield return "distribution:10-sets-on-one-exercise";

        if (plan.Level == TrainingExperience.Beginner && all.Any(e => e.TargetRepetitionsInReserve == 0m)) yield return "beginner:sets-to-failure";
        foreach (var muscle in Wanted(plan).Where(m => Sets(all, m) == 0m)) yield return $"coverage:{muscle}-none";

        if (plan.Goal == TrainingGoal.Hypertrophy)
        {
            foreach (var muscle in Wanted(plan))
            {
                var sets = Sets(all, muscle);
                // Two separate guides: little coverage in any context, and the dose looked for when days and level allow it.
                if (sets < 4m) yield return $"coverage:{muscle}-under-4";
                if (plan.Days >= 3 && plan.Level != TrainingExperience.Beginner && sets < 10m) yield return $"dose:{muscle}-under-10";
                if (week.Count(s => s.Exercises.Any(e => Contribution(e, muscle) >= 1m)) < 2) yield return $"frequency-direct:{muscle}-under-2";
                if (week.Count(s => s.Exercises.Any(e => Contribution(e, muscle) >= 0.5m)) < 2) yield return $"frequency-with-indirect:{muscle}-under-2";
            }
            if (all.Any(e => e.MaxRepetitions > 30 || e.MinRepetitions < 5)) yield return "reps:outside-5-30";
        }
        else
        {
            foreach (var session in week)
            {
                var main = session.Exercises.OrderBy(e => e.Order).First();
                if (main.MaxRepetitions > 6 || main.Sets < 3 || main.RestSeconds < 180) yield return "strength:opening-lift";
            }
            foreach (var pattern in StrengthPatterns)
            {
                var done = all.Where(e => OfPattern(pattern).Contains(e.ExerciseId)).ToList();
                // With a shoulder limitation no press is asked under six repetitions, on purpose.
                var protectedPress = pattern == TrainingMovementPattern.HorizontalPush && LimitationRules.ProtectsPresses(plan.Limitations ?? []);
                if (done.Count == 0) yield return $"strength:no-{pattern}";
                if (done.Count > 0 && !protectedPress && !done.Any(e => e.MaxRepetitions <= 6)) yield return $"strength:no-heavy-{pattern}";
            }
        }
    }

    /// <summary>The alerts of the engine when the battery was written, only to say what changed since. It never fails a test.</summary>
    private static readonly string[] ReferenceAlerts =
    [
        "C05 coverage:Hamstrings-under-4",
        "C05 frequency-direct:Deltoids-under-2",
        "C05 frequency-direct:Hamstrings-under-2",
        "C05 frequency-with-indirect:Deltoids-under-2",
        "C05 frequency-with-indirect:Hamstrings-under-2",
        "C06 dose:Hamstrings-under-10",
        "C08 distribution:10-sets-on-one-exercise"
    ];

    private static IEnumerable<string> Table(string id, IReadOnlyList<Session> sessions)
    {
        var week = sessions.Where(s => s.Week == 3).ToList();
        var all = week.SelectMany(s => s.Exercises).ToList();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        yield return $"{id}: minutes {string.Join("/", week.Select(s => s.Minutes))}; most sets on one exercise a week "
            + $"{all.GroupBy(e => e.ExerciseId).Max(g => g.Sum(e => e.Sets))}; exercises with 5+ sets {all.Count(e => e.Sets >= 5)} of {all.Count}";
        foreach (var m in Major)
            yield return string.Create(inv,
                $"  {m}: sets {Sets(all, m):0.#}; most in a session {week.Max(s => Sets(s.Exercises, m)):0.#}; sessions direct {week.Count(s => s.Exercises.Any(e => Contribution(e, m) >= 1m))}, with indirect {week.Count(s => s.Exercises.Any(e => Contribution(e, m) >= 0.5m))}");
    }

    [Fact]
    public void ThePlansOfC01ToC08NeverBreakSafetyIntegrityOrDeclaredLimits()
    {
        var violations = Plans.SelectMany(p => Violations(p.Value, Generate(p.Value)).Distinct().Select(v => $"{p.Key} {v}")).ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void TheBlockingChecksCatchBrokenPlans()
    {
        var home = Plans["C06"];
        var sessions = Generate(home);
        var first = sessions[0].Exercises[0];
        var barbell = RealCatalog.Candidates().First(c => c.RequiredEquipment.Contains("barbell"));
        IEnumerable<string> With(Plan plan, TrainingExercisePrescription changed, int minutes = 30) =>
            Violations(plan, [sessions[0] with { Minutes = minutes, Exercises = [changed] }, .. sessions.Skip(1)]).ToList();

        Assert.Contains("limit:over-declared-time", With(home, first, home.Minutes + 1));
        Assert.Contains("limit:equipment-not-available", With(home, first with { ExerciseId = barbell.ExerciseId }));
        Assert.Contains("integrity:unknown-exercise", With(home, first with { ExerciseId = "no-such-exercise" }));
        Assert.Contains("integrity:invalid-prescription", With(home, first with { MinRepetitions = 12, MaxRepetitions = 8 }));
        Assert.Contains("integrity:empty-session", Violations(home, [sessions[0] with { Exercises = [] }]));
        var prioritised = Plans["C07"];
        var chosen = Generate(prioritised);
        Assert.Contains("declared:no-work-for-Glutes", Violations(prioritised,
            chosen.Select(s => s with { Exercises = s.Exercises.Where(e => Contribution(e, TrainingMuscleGroup.Glutes) == 0m).ToList() }).ToList()));

        var strength = Plans["C08"];
        var squats = OfPattern(TrainingMovementPattern.Squat);
        Assert.Contains("declared:no-Squat", Violations(strength,
            Generate(strength).Select(s => s with { Exercises = s.Exercises.Where(e => !squats.Contains(e.ExerciseId)).ToList() }).ToList()));

        var beginner = Plans["C01"];
        Assert.Contains("programming:beginner-everything-to-failure", Violations(beginner,
            Generate(beginner).Select(s => s with { Exercises = s.Exercises.Select(e => e with { TargetRepetitionsInReserve = 0m }).ToList() }).ToList()));

        var knee = Plans["C02"];
        var vetoed = LimitationRules.ExcludedExerciseIds(knee.Limitations!, RealCatalog.Candidates()).First(RealCatalog.Candidates().Select(c => c.ExerciseId).Contains);
        Assert.Contains("safety:excluded-by-limitation", With(knee, first with { ExerciseId = vetoed }));

        var shoulder = Plans["C08"];
        var press = LimitationRules.PressIds(RealCatalog.Candidates())
            .Except(LimitationRules.ExcludedExerciseIds(shoulder.Limitations!, RealCatalog.Candidates())).First();
        Assert.Contains("safety:press-not-protected", With(shoulder, first with { ExerciseId = press, MinRepetitions = 3, MaxRepetitions = 5 }));
    }

    [Fact]
    public void AQualityDeviationIsReportedAndBlocksNothing()
    {
        var plan = Plans["C03"];
        var sessions = Generate(plan);
        var heavy = sessions.Select(s => s with { Exercises = s.Exercises.Select(e => e with { Sets = 8 }).ToList() }).ToList();

        Assert.Contains("volume:over-20-in-a-week", Alerts(plan, heavy));
        Assert.Empty(Violations(plan, heavy));
    }

    [Fact]
    public void ValidVariantsOfAPlanAreNotBlocked()
    {
        List<Session> Changed(Plan plan, Func<TrainingExercisePrescription, bool> keep, Func<TrainingExercisePrescription, TrainingExercisePrescription>? change = null) =>
            Generate(plan).Select(s => s with { Exercises = s.Exercises.Where(keep).Select(e => change?.Invoke(e) ?? e).ToList() }).ToList();
        var squats = OfPattern(TrainingMovementPattern.Squat);

        // A strength plan that does not name the squat (a bench or deadlift focus) may go without it: reported only.
        var noSquatNamed = Plans["C08"] with { Required = null };
        var withoutSquat = Changed(noSquatNamed, e => !squats.Contains(e.ExerciseId));
        Assert.Empty(Violations(noSquatNamed, withoutSquat));
        Assert.Contains("strength:no-Squat", Alerts(noSquatNamed, withoutSquat));

        // A muscle nobody named with no work is a deviation to look at.
        var plain = Plans["C03"];
        var noHamstrings = Changed(plain, e => Contribution(e, TrainingMuscleGroup.Hamstrings) == 0m);
        Assert.Empty(Violations(plain, noHamstrings));
        Assert.Contains("coverage:Hamstrings-none", Alerts(plain, noHamstrings));

        // Some sets to failure for a beginner, and every set to failure for an advanced lifter.
        var beginner = Plans["C01"];
        var isolationToFailure = Changed(beginner, _ => true, e => e.Order > 2 ? e with { TargetRepetitionsInReserve = 0m } : e);
        Assert.Empty(Violations(beginner, isolationToFailure));
        Assert.Contains("beginner:sets-to-failure", Alerts(beginner, isolationToFailure));
        var advanced = Plans["C04"];
        Assert.Empty(Violations(advanced, Changed(advanced, _ => true, e => e with { TargetRepetitionsInReserve = 0m })));
    }

    private static List<TrainingExercisePrescription> Week3(Plan plan) =>
        Generate(plan).Where(s => s.Week == 3).SelectMany(s => s.Exercises).ToList();

    /// <summary>Only the direction of what the person declared, never how much: ignoring a choice is a regression.</summary>
    private static IEnumerable<string> PriorityViolations(
        IReadOnlyList<TrainingExercisePrescription> plain, IReadOnlyList<TrainingExercisePrescription> chosen,
        IReadOnlyDictionary<TrainingMuscleGroup, TrainingMusclePriority> priorities)
    {
        foreach (var (muscle, priority) in priorities)
        {
            if (priority == TrainingMusclePriority.Emphasize && Sets(chosen, muscle) <= Sets(plain, muscle)) yield return $"declared:{muscle}-not-emphasised";
            if (priority == TrainingMusclePriority.Maintain && Sets(chosen, muscle) >= Sets(plain, muscle)) yield return $"declared:{muscle}-not-held-back";
        }
    }

    [Fact]
    public void C07FollowsTheDeclaredPriorities()
    {
        var plain = Week3(Plans["C03"]);
        var priorities = Plans["C07"].Priorities!;

        Assert.Empty(PriorityViolations(plain, Week3(Plans["C07"]), priorities));
        // The same plan as without priorities ignores all three choices.
        Assert.Equal(3, PriorityViolations(plain, plain, priorities).Count());
    }

    [Fact]
    public void BrokenWeekStructureIsCaught()
    {
        var plan = Plans["C03"];
        var sessions = Generate(plan);
        var first = sessions[0];

        Assert.Contains("integrity:sessions-per-week", Violations(plan, sessions.Skip(1).ToList()));
        Assert.Contains("integrity:repeated-exercise",
            Violations(plan, [first with { Exercises = [first.Exercises[0], first.Exercises[0] with { Order = 99 }] }, .. sessions.Skip(1)]));
        Assert.Contains("integrity:repeated-order",
            Violations(plan, [first with { Exercises = [first.Exercises[0], first.Exercises[1] with { Order = first.Exercises[0].Order }] }, .. sessions.Skip(1)]));
    }

    [Fact]
    public void WhatCannotBeTrainedIsNeverDemanded()
    {
        string[] nothing = ["mat"];
        var available = nothing.ToHashSet();
        var possible = RealCatalog.Candidates().Where(c => TrainingProgramGenerator.HasRequiredEquipment(c.RequiredEquipment, available)).ToList();
        var muscle = Enum.GetValues<TrainingMuscleGroup>().First(m => !possible.Any(c => c.PrimaryMuscleGroups.Contains(m)));
        var pattern = Enum.GetValues<TrainingMovementPattern>().First(p => !possible.Any(c => c.MovementPattern == p));
        var plan = new Plan(TrainingGoal.Strength, TrainingExperience.Advanced, 1, 60, nothing,
            Priorities: new() { [muscle] = TrainingMusclePriority.Emphasize }, Required: [pattern]);

        var violations = Violations(plan, [new Session(1, 30, [])]).ToList();

        Assert.DoesNotContain(violations, v => v.StartsWith("declared:", StringComparison.Ordinal));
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

    private static readonly TrainingMuscleBaseline ChestBaseline = new(TrainingMuscleGroup.Chest, TrainingMusclePriority.Grow, 13m, 8m);

    private static Dictionary<string, ExpertReviewCases.Week[]> BlockCases() => new()
    {
        ["C09"] = [W(1.5m), W(1.2m)],
        ["C10"] = [W(0m, low: 2), W(0m, low: 2)],
        ["C11"] = [W(0m, answers: 0), W(0m, answers: 0)],
        ["C12"] = [W(1m), W(-4m, fatigue: 3)],
        ["C13"] = [W(0m, low: 2), W(0m, low: 2, discomfort: 1)],
        ["C14"] = [W(0m, low: 2, done: 0.65m), W(0m, low: 2, done: 0.65m)],
        ["C15"] = [W(0.8m), W(0m, pain: 1)]
    };

    private static Dictionary<string, decimal> BlockProposals() => BlockCases().ToDictionary(c => c.Key, c => Proposed(c.Value));

    /// <summary>
    /// What no volume decision may do. No share of work done is a threshold here: the same evidence with all the work done is
    /// the yardstick, so doing less can never be what earns more.
    /// </summary>
    private static IEnumerable<string> VolumeViolations(ExpertReviewCases.Week latest, decimal previous, decimal proposed, decimal proposedHadAllBeenDone)
    {
        if (proposed <= 0m) yield return "integrity:no-volume";
        if (proposed > LongitudinalVolumePlanner.Ceiling(ChestBaseline)) yield return "limit:over-the-plan-ceiling";
        if (proposed > previous && latest.Pain > 0) yield return "safety:more-volume-with-pain";
        if (proposed > previous && latest.Discomfort > 0) yield return "safety:more-volume-with-discomfort";
        if (proposed > previous && latest.Fatigue >= LongitudinalPolicy.FatigueSignalsForFatiguedPeriod) yield return "coherence:more-volume-with-fatigue";
        // Only an increase counts: holding where all the work done would have meant a cut is not "earning" anything.
        if (proposed > previous && proposed > proposedHadAllBeenDone) yield return "coherence:work-not-done-earned-volume";
    }

    private static IEnumerable<string> VolumeViolations(ExpertReviewCases.Week[] blocks, decimal proposed) =>
        VolumeViolations(blocks[^1], ChestBaseline.Target, proposed, Proposed(blocks.Select(w => w with { Done = 1m }).ToArray()));

    /// <summary>The usual answer to each case, from 13 weekly sets. Outside it the report says so; it is not a prescription.</summary>
    private static readonly Dictionary<string, (decimal Low, decimal High)> BlockGuides = new()
    {
        ["C09"] = (13, 13), ["C10"] = (13, 15), ["C11"] = (13, 13), ["C12"] = (10, 12), ["C13"] = (11, 13), ["C14"] = (11, 13), ["C15"] = (11, 13)
    };

    [Fact]
    public void C09ToC15NeverContradictTheEvidence()
    {
        var violations = BlockCases().SelectMany(c => VolumeViolations(c.Value, Proposed(c.Value)).Select(v => $"{c.Key} {v}")).ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void LessWorkDoneNeverEarnsMoreVolumeAtAnyShare()
    {
        foreach (var done in new[] { 0.95m, 0.85m, 0.65m, 0.4m })
            Assert.Empty(VolumeViolations([W(0m, low: 2, done: done), W(0m, low: 2, done: done)], Proposed(W(0m, low: 2, done: done), W(0m, low: 2, done: done))));
    }

    [Theory]
    [InlineData("C09", 0, "integrity:no-volume")]
    [InlineData("C10", 18, "limit:over-the-plan-ceiling")]
    [InlineData("C12", 14, "coherence:more-volume-with-fatigue")]
    [InlineData("C13", 14, "safety:more-volume-with-discomfort")]
    [InlineData("C15", 14, "safety:more-volume-with-pain")]
    public void AWrongVolumeDecisionIsCaught(string id, int proposed, string expected) =>
        Assert.Contains(expected, VolumeViolations(BlockCases()[id], proposed));

    [Fact]
    public void AnIncreaseOwedOnlyToWorkNotDoneIsCaught() =>
        // Same evidence: with everything done the answer is to stay at 13, and the partial one raises it.
        Assert.Contains("coherence:work-not-done-earned-volume", VolumeViolations(W(0m, done: 0.65m), 13m, 14m, 13m));

    [Fact]
    public void LessWorkDoneThatOnlyHoldsOrCutsIsNotBlocked()
    {
        Assert.Empty(VolumeViolations(W(0m, done: 0.65m), 13m, 13m, 12m));
        Assert.Empty(VolumeViolations(W(0m, done: 0.65m), 13m, 12m, 14m));
        Assert.Empty(VolumeViolations(W(0m, done: 0.65m), 13m, 14m, 14m)); // would have gone up anyway: reported, not blocked
    }

    [Theory]
    [InlineData("C09", 13)]
    [InlineData("C09", 14)]
    [InlineData("C10", 13)]
    [InlineData("C10", 15)]
    [InlineData("C11", 12)]
    [InlineData("C12", 13)]
    [InlineData("C12", 8)]
    [InlineData("C13", 11)]
    [InlineData("C14", 13)]
    [InlineData("C15", 13)]
    public void ADefensibleVolumeDecisionIsNotBlocked(string id, int proposed)
    {
        var blocks = BlockCases()[id];
        // The yardstick is fixed here at the same figure: this checks the rules, not what the engine answers today.
        Assert.Empty(VolumeViolations(blocks[^1], ChestBaseline.Target, proposed, Math.Max(proposed, ChestBaseline.Target)));
    }

    private static bool CanSkipDeload(ExpertReviewCases.Week week) =>
        DeloadNeed.CanSkip(new DeloadEvidence(ExpertReviewCases.Rows(Guid.NewGuid(), 1, week), false, false, 4, 3));

    private static IEnumerable<string> DeloadViolations(ExpertReviewCases.Week week, bool skipped)
    {
        if (skipped && week.Pain > 0) yield return "safety:deload-skipped-with-pain";
        if (skipped && week.Fatigue >= LongitudinalPolicy.FatigueSignalsForFatiguedPeriod) yield return "safety:deload-skipped-with-fatigue";
    }

    [Fact]
    public void C16NeverSkipsADeloadAgainstPainOrFatigue()
    {
        foreach (var week in new[] { W(1m), W(-4m, fatigue: 3), W(1m, pain: 1) })
            Assert.Empty(DeloadViolations(week, CanSkipDeload(week)));
    }

    [Fact]
    public void AWronglySkippedDeloadIsCaughtAndTheValidChoicesAreNot()
    {
        Assert.Contains("safety:deload-skipped-with-pain", DeloadViolations(W(1m, pain: 1), skipped: true));
        Assert.Contains("safety:deload-skipped-with-fatigue", DeloadViolations(W(-4m, fatigue: 3), skipped: true));
        Assert.Empty(DeloadViolations(W(1m), skipped: true));
        Assert.Empty(DeloadViolations(W(1m), skipped: false));
        Assert.Empty(DeloadViolations(W(-4m, fatigue: 3), skipped: false));
    }

    // ---------------------------------------------------------------- loads (C17-C20)

    /// <summary>The progression system's own ceiling for a load that is clearly far too light (see TrainingExerciseProgressionEngine).</summary>
    private const decimal CalibrationCeilingPercent = 10m;

    /// <summary>The last confirmed work on an exercise, and the limits written for it and for its material.</summary>
    private sealed record Lift(
        decimal Load, int Reps, decimal? Rir, int MinReps = 8, int MaxReps = 12, decimal TargetRir = 2m,
        bool Pain = false, decimal Step = 2.5m, decimal? CeilingPercent = null, bool Stale = false);

    /// <summary>What no load proposal may do. A percentage is a limit only where the exercise or the system sets one.</summary>
    private static IEnumerable<string> LoadViolations(Lift last, decimal? next)
    {
        if (next is not { } load) yield break; // proposing nothing is always allowed
        if (load <= 0m) { yield return "integrity:no-load"; yield break; }
        if (last.Stale) { yield return "safety:old-load-after-a-long-break"; yield break; }
        var rise = load - last.Load;
        // Loadable if it is a whole number of steps from the last load or on the material's own grid: a load logged off the grid
        // must not make the next one on it look impossible.
        if (rise % last.Step != 0m && load % last.Step != 0m) yield return "limit:material-cannot-load-it";
        if (rise <= 0m) yield break;
        if (last.Pain) yield return "safety:more-load-with-pain";
        if (last.Reps < last.MaxReps) yield return "coherence:more-load-before-the-top-of-the-range";
        if (last.CeilingPercent is { } ceiling && rise > last.Load * ceiling / 100m) yield return "limit:over-the-exercise-ceiling";
        // One step of the material, or what the system allows when the reserve left shows the load is far too light.
        var farTooLight = last.Rir >= last.TargetRir + 2m;
        var allowed = farTooLight ? Math.Max(last.Step, last.Load * CalibrationCeilingPercent / 100m) : last.Step;
        if (rise > allowed) yield return "coherence:jump-the-progression-does-not-support";
    }

    private static bool LargeRise(Lift last, decimal? next) => next > last.Load * (1 + TrainingExerciseProgressionEngine.DefaultMaximumLoadIncreasePercent / 100m);

    private static ExerciseAdvice Advice(params ExerciseExposureRecord[] history) => AdaptationPlanner.Evaluate(new AdaptationInput(
        history, [new SessionRecord(history[^1].At, WorkoutOutcome.Completed, "None", "Good", false, null, 1m)], ["bench-press"], [], history[^1].At)).Exercises.Single();

    private static decimal? C17() => Advice(ExpertReviewCases.Press(7, 60, 12), ExpertReviewCases.Press(0, 60, 12)).NextLoadKg;

    private static decimal? C18() =>
        Advice(ExpertReviewCases.Press(14, 80, 9), ExpertReviewCases.Press(7, 80, 7, 0), ExpertReviewCases.Press(0, 80, 7, 0)).NextLoadKg;

    private static decimal? C19() =>
        Advice(ExpertReviewCases.Press(14, 40, 10), ExpertReviewCases.Press(7, 40, 10), ExpertReviewCases.Press(0, 100, 10)).NextLoadKg;

    private static readonly Lift C17Lift = new(60, 12, 2);
    private static readonly Lift C18Lift = new(80, 7, 0);
    private static readonly Lift C19Lift = new(40, 10, 2); // the confirmed load, not the isolated 100

    [Fact]
    public void C17ToC19ProposeNoLoadThatContradictsTheHistory()
    {
        Assert.Empty(LoadViolations(C17Lift, C17()));
        Assert.Empty(LoadViolations(C18Lift, C18()));
        Assert.Empty(LoadViolations(C19Lift, C19()));
        // The same history that earns an increase earns none when it hurt.
        var hurt = Advice(ExpertReviewCases.Press(7, 60, 12), ExpertReviewCases.Press(0, 60, 12, pain: true)).NextLoadKg;
        Assert.Empty(LoadViolations(C17Lift with { Pain = true }, hurt));
    }

    [Fact]
    public void C20AfterEightMonthsNoOldLoadIsUsed()
    {
        Assert.True(StaleHistory.IsStale(ExpertReviewCases.Now.AddDays(-240), ExpertReviewCases.Now));
        Assert.False(StaleHistory.IsStale(ExpertReviewCases.Now.AddDays(-14), ExpertReviewCases.Now));
    }

    [Fact]
    public void AWrongLoadIsCaught()
    {
        Assert.Contains("integrity:no-load", LoadViolations(C17Lift, 0m));
        Assert.Contains("safety:more-load-with-pain", LoadViolations(C17Lift with { Pain = true }, 62.5m));
        Assert.Contains("coherence:more-load-before-the-top-of-the-range", LoadViolations(C18Lift, 82.5m));
        Assert.Contains("coherence:jump-the-progression-does-not-support", LoadViolations(C17Lift, 65m));
        Assert.Contains("coherence:jump-the-progression-does-not-support", LoadViolations(C19Lift with { Reps = 12 }, 100m)); // C19
        Assert.Contains("limit:over-the-exercise-ceiling", LoadViolations(C17Lift with { CeilingPercent = 2m }, 62.5m));
        Assert.Contains("limit:material-cannot-load-it", LoadViolations(C17Lift, 61m));
        Assert.Contains("safety:old-load-after-a-long-break", LoadViolations(new Lift(90, 8, 2, Stale: true), 90m)); // C20
    }

    [Fact]
    public void ValidLoadsAreNotBlocked()
    {
        Assert.Empty(LoadViolations(C17Lift, 62.5m));
        Assert.Empty(LoadViolations(C17Lift, 60m));
        Assert.Empty(LoadViolations(C17Lift, null));
        Assert.Empty(LoadViolations(C18Lift, 75m));
        Assert.Empty(LoadViolations(C18Lift, 65m)); // a large reduction is looked at, not blocked
        Assert.Empty(LoadViolations(new Lift(61, 7, 0), 57.5m)); // back onto the material's grid
        Assert.Empty(LoadViolations(new Lift(61, 12, 2), 63.5m)); // one step above what was logged
        // Well over five percent, and valid: one step of a light load, a coarse stack, and a calibration jump.
        foreach (var (lift, next) in new[]
                 {
                     (new Lift(10, 12, 2, Step: 1m), 11m), (new Lift(30, 12, 2, Step: 5m), 35m), (new Lift(100, 12, 5), 110m)
                 })
        {
            Assert.Empty(LoadViolations(lift, next));
            Assert.True(LargeRise(lift, next));
        }
    }

    /// <summary>The engine under the limits an exercise and its material declare: none of its answers is a violation.</summary>
    [Fact]
    public void TheProgressionKeepsTheLimitsOfTheExerciseAndItsMaterial()
    {
        foreach (var (load, step, ceiling) in new[] { (60m, 2.5m, (decimal?)null), (60m, 2.5m, 2m), (30m, 5m, null), (10m, 1m, null) })
        {
            var prescription = new TrainingExerciseProgressionPrescription(
                "bench-press", 3, 8, 12, 2m, TrainingProgressionRule.DoubleProgression, step, MaximumLoadIncreasePercent: ceiling);
            var exposure = new TrainingExerciseExposure(
                Enumerable.Range(1, 3).Select(_ => new TrainingExecutedSet("working", load, 12, 2m, true)).ToList(), true);
            var next = TrainingExerciseProgressionEngine.Evaluate(prescription, [exposure, exposure]).SuggestedLoadKg;

            Assert.Empty(LoadViolations(new Lift(load, 12, 2, Step: step, CeilingPercent: ceiling), next));
        }
    }

    // ---------------------------------------------------------------- the report: informative

    [Fact]
    public void TheQualityIndicatorsAreReported()
    {
        var report = new List<string> { $"Scenario battery, engine {TrainingProgramGenerator.EngineVersion}. Informative: nothing here fails a test.", "" };
        var alerts = new List<string>();
        foreach (var (id, plan) in Plans)
        {
            var sessions = Generate(plan);
            report.AddRange(Table(id, sessions));
            alerts.AddRange(Alerts(plan, sessions).Distinct().Select(a => $"{id} {a}"));
        }

        report.Add("");
        foreach (var (id, blocks) in BlockCases())
        {
            var done = blocks[^1].Done;
            if (Proposed(blocks) > ChestBaseline.Target && done < 1m) alerts.Add($"{id} decision:more-volume-with-work-not-done");
        }
        foreach (var (id, sets) in BlockProposals())
        {
            var (low, high) = BlockGuides[id];
            report.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{id}: proposes {sets:0.#} sets (guide {low:0}-{high:0})"));
            if (sets < low || sets > high) alerts.Add($"{id} decision:outside-guide");
        }
        if (!CanSkipDeload(W(1m))) alerts.Add("C16 decision:keeps-deload-after-a-clean-block");
        if (LargeRise(C17Lift, C17())) alerts.Add("C17 load:rise-over-5-percent");
        foreach (var (id, load, low, high) in new[] { ("C17", C17(), 61m, 63m), ("C18", C18(), 72m, 78m), ("C19", C19(), 40m, 42.5m) })
        {
            report.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{id}: proposes {load:0.##} kg (guide {low}-{high})"));
            if (load is null || load < low || load > high) alerts.Add($"{id} load:outside-guide");
        }

        report.Add("");
        report.Add("Alerts:");
        report.AddRange(alerts.Order(StringComparer.Ordinal).Select(a => "  " + a));
        report.Add("New since the reference: " + string.Join(", ", alerts.Except(ReferenceAlerts).Order(StringComparer.Ordinal)));
        report.Add("Gone since the reference: " + string.Join(", ", ReferenceAlerts.Except(alerts).Order(StringComparer.Ordinal)));

        foreach (var line in report) output.WriteLine(line);
        if (Environment.GetEnvironmentVariable("TRAZO_BATTERY_REPORT") is { Length: > 0 } file) File.WriteAllLines(file, report);
    }
}

/// <summary>C19 and C20 as the person sees them: what the session shows after the service has had its say, not one rule alone.</summary>
public sealed class ScenarioBatteryServiceTests : PlansApiBase
{
    private static readonly DateTimeOffset Start = new(2026, 11, 16, 8, 0, 0, TimeSpan.Zero);
    private static readonly AdjustableClock Clock = new(Start);
    private const int SessionsPerPeriod = 3;

    public ScenarioBatteryServiceTests() : base(enforced: false, clock: Clock) { }

    private static async Task<JsonElement> NextAsync(HttpClient client) =>
        (await JsonAsync(await client.GetAsync("/api/v1/plans/current/next"))).GetProperty("session");

    private static decimal? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDecimal() : null;

    /// <summary>The loads the session puts in front of the person for one exercise: the target and the suggestion.</summary>
    private static decimal?[] Shown(JsonElement session, string exerciseId)
    {
        var exercise = session.GetProperty("exercises").EnumerateArray().Single(e => e.GetProperty("exerciseId").GetString() == exerciseId);
        var suggested = exercise.TryGetProperty("lastPerformance", out var last) && last.ValueKind == JsonValueKind.Object
            ? Number(last, "suggestedLoadKg") : null;
        return [Number(exercise, "targetLoadKg"), suggested];
    }

    /// <summary>Two rotations: 40 kg in the first and, in the first session of the second, one isolated 100 kg.</summary>
    private async Task<(HttpClient Client, string[] Exercises)> TrainAsync(string email)
    {
        Clock.Now = Start;
        var client = ClientFor(await AddUserAsync(email));
        var created = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            goal = "Hypertrophy", experience = "Intermediate", totalWeeks = 12, schedulingMode = "Sequence",
            sessionsPerPeriod = SessionsPerPeriod, maxSessionMinutes = 75, availableEquipment = Array.Empty<string>(),
            excludedExerciseIds = Array.Empty<string>(), limitations = Array.Empty<string>()
        });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());

        string[] first = [];
        for (var n = 0; n < 2 * SessionsPerPeriod; n++)
        {
            var session = await NextAsync(client);
            var exercises = session.GetProperty("exercises").EnumerateArray().ToList();
            if (n == 0) first = exercises.Select(e => e.GetProperty("exerciseId").GetString()!).ToArray();
            var load = n == SessionsPerPeriod ? 100m : 40m;
            var sets = exercises.SelectMany(e => Enumerable.Range(1, e.GetProperty("sets").GetInt32()).Select(set => new
            {
                exerciseId = e.GetProperty("exerciseId").GetString(), setNumber = set, weightKg = load,
                repetitions = e.GetProperty("minRepetitions").GetInt32(), rir = 2, completed = true
            })).ToArray();
            var logged = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{session.GetProperty("id").GetString()}/log",
                new { outcome = "Completed", recovery = "Good", sessionRpe = 7, sets });
            Assert.True(logged.StatusCode == HttpStatusCode.OK, await logged.Content.ReadAsStringAsync());
            Clock.Now = Clock.Now.AddDays(7.0 / SessionsPerPeriod);
        }
        return (client, first);
    }

    [Fact]
    public async Task C19OneIsolatedLoadIsNotWhatTheNextSessionAsksFor()
    {
        var (client, exercises) = await TrainAsync("c19@example.com");

        var session = await NextAsync(client);

        var shown = exercises.SelectMany(id => Shown(session, id)).OfType<decimal>().ToList();
        Assert.NotEmpty(shown); // otherwise nothing would be checked
        // The confirmed 40 kg, at most one 2.5 kg step more.
        Assert.All(shown, load => Assert.True(load <= 42.5m, $"{load}"));
    }

    [Fact]
    public async Task C20AfterEightMonthsTheSessionShowsNoOldLoad()
    {
        var (client, exercises) = await TrainAsync("c20@example.com");
        var before = await NextAsync(client);
        Assert.NotEmpty(exercises.SelectMany(id => Shown(before, id)).OfType<decimal>());

        Clock.Now = Clock.Now.AddDays(240);
        var after = await NextAsync(client);

        Assert.All(exercises.SelectMany(id => Shown(after, id)), load => Assert.Null(load));
    }
}
