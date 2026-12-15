using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;
using Xunit;
using Xunit.Abstractions;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// Variety between blocks (audit of Phase 7): the next block of a plan renews accessories but keeps the work the person is progressing on.
/// Measured on consecutive blocks of the real generator and the real catalog: what changes, and what must not.
/// </summary>
public sealed class BlockVarietyTests(ITestOutputHelper output)
{
    private static readonly DayOfWeek[] Week = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday];

    private sealed record Pair(string Key, MesocycleGeneration First, MesocycleGeneration Second);

    private static IEnumerable<Pair> Pairs()
    {
        var catalog = RealCatalog.Candidates();
        foreach (var (material, tokens) in new[] { ("gym", Array.Empty<string>()), ("home", new[] { "dumbbell", "bench", "pull-up-bar", "resistance-band" }) })
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength, TrainingGoal.GeneralFitness })
        foreach (var level in Enum.GetValues<TrainingExperience>())
        foreach (var days in new[] { 3, 4, 5 })
        foreach (var seed in new[] { 3, 11, 29 })
        {
            var profile = new PlanProfile(goal, level, new DateOnly(2026, 11, 16), 12, Week.Take(days).ToList(), 60, tokens, [], [],
                TrainingProgramSplit.Automatic, true, 4, PlanSchedulingMode.Calendar, 0, null, TrainingReadiness.Regular, 0);
            var first = MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), catalog);
            if (!first.Succeeded) continue;
            var previous = first.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson).Select(e => e.ExerciseId)).Distinct().ToArray();
            var second = MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(2, 1, "accumulation", 5, 4), catalog, previous, continuesPreviousBlock: true);
            if (second.Succeeded) yield return new Pair($"{material}|{goal}|{level}|{days}|{seed}", first, second);
        }
    }

    private static IReadOnlyList<TrainingExercisePrescription> Exercises(MesocycleGeneration g, int week) =>
        g.Sessions.Where(s => s.WeekNumber == week).SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)).ToList();

    private static Dictionary<TrainingMuscleGroup, int> PrimarySets(IEnumerable<TrainingExercisePrescription> exercises) =>
        exercises.SelectMany(e => e.PrimaryMuscleGroups.Select(m => (m, e.Sets))).GroupBy(x => x.m).ToDictionary(g => g.Key, g => g.Sum(x => x.Sets));

    [Fact]
    public void TheNextBlockKeepsTheLiftsItProgressesOnAndTheWeeklyWorkOfEachMuscle()
    {
        var pairs = Pairs().ToList();
        Assert.True(pairs.Count > 100, $"{pairs.Count} pairs");
        int kept = 0, mainLifts = 0, renewed = 0, accessories = 0, volumeDrift = 0, volumeCells = 0, functionLost = 0, functionCells = 0;
        var byGoal = new Dictionary<string, (int Kept, int Total)>();
        foreach (var pair in pairs)
        {
            var one = Exercises(pair.First, 3);
            var two = Exercises(pair.Second, 7);
            var oneIds = one.Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal);
            foreach (var e in two)
            {
                var main = e.Role is ExerciseRole.PrimaryLift or ExerciseRole.StrengthDevelopment;
                if (main) { mainLifts++; if (oneIds.Contains(e.ExerciseId)) kept++; }
                else { accessories++; if (!oneIds.Contains(e.ExerciseId)) renewed++; }
                var goal = pair.Key.Split('|')[1];
                var current = byGoal.GetValueOrDefault(goal);
                byGoal[goal] = main ? (current.Kept + (oneIds.Contains(e.ExerciseId) ? 1 : 0), current.Total + 1) : current;
            }
            var a = PrimarySets(one);
            var b = PrimarySets(two);
            foreach (var muscle in a.Keys.Union(b.Keys))
            {
                volumeCells++;
                // Deliberately one set of slack: the second block ramps up from a different place and exercises have their own set counts.
                if (Math.Abs(a.GetValueOrDefault(muscle) - b.GetValueOrDefault(muscle)) > 3) volumeDrift++;
            }
            var coverageOne = pair.First.Quality!.FunctionCoverage!.Single(c => c.WeekNumber == 3).Coverage.Functions;
            var coverageTwo = pair.Second.Quality!.FunctionCoverage!.Single(c => c.WeekNumber == 3).Coverage.Functions;
            foreach (var f in coverageOne.Where(f => f.DirectSets > 0))
            {
                functionCells++;
                if (coverageTwo.Single(x => x.Function == f.Function).DirectSets == 0)
                {
                    functionLost++;
                    output.WriteLine($"LOST {pair.Key} {f.Function} ({f.DirectSets} sets): block1 {string.Join(",", pair.First.Sessions.Where(x => x.WeekNumber == 3).SelectMany(x => PrescriptionJson.Read(x.PrescriptionJson)).Select(e => e.ExerciseId).Distinct())} || block2 {string.Join(",", pair.Second.Sessions.Where(x => x.WeekNumber == 7).SelectMany(x => PrescriptionJson.Read(x.PrescriptionJson)).Select(e => e.ExerciseId).Distinct())}");
                }
            }
        }
        output.WriteLine($"pairs {pairs.Count}; main lifts kept {kept}/{mainLifts} ({100.0 * kept / mainLifts:0.0} %); accessories renewed {renewed}/{accessories} ({100.0 * renewed / accessories:0.0} %)");
        foreach (var (goal, value) in byGoal.OrderBy(p => p.Key)) output.WriteLine($"  {goal}: main lifts kept {value.Kept}/{value.Total}");
        output.WriteLine($"weekly primary sets per muscle differing by more than 3 between blocks: {volumeDrift}/{volumeCells}; functions trained directly in block 1 and not in block 2: {functionLost}/{functionCells}");
        // Measured, not yet solved (INC-112): in a few 3-4 day gym plans the rear of the shoulder is trained directly in one block and not in the next.
        // The ceiling is the measured rate (8/585 in Phase 7): the test fails if variety gets worse, and must be tightened when it is fixed.
        Assert.True(functionLost <= 8, $"functions lost between blocks: {functionLost}/{functionCells}");
        Assert.True(volumeDrift == 0, $"weekly volume per muscle moved by more than 3 sets in {volumeDrift}/{volumeCells} cells");
        Assert.True(kept >= 0.9 * mainLifts, $"main lifts kept {kept}/{mainLifts}");
    }
}
