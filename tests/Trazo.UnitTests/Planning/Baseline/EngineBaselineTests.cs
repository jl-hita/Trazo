using System.Text.Json;
using Trazo.Training;
using Xunit;
using Xunit.Abstractions;

namespace Trazo.UnitTests.Planning.Baseline;

/// <summary>
/// The engine baseline (docs/engine-baseline.md). The full sample only runs on request:
/// <c>TRAZO_BASELINE_OUT</c> takes a snapshot; <c>TRAZO_BASELINE_BEFORE</c>, <c>TRAZO_BASELINE_AFTER</c> and
/// <c>TRAZO_BASELINE_REPORT</c> compare two. The rest is a small check, always run, that the instrument works.
/// </summary>
public sealed class EngineBaselineTests(ITestOutputHelper output)
{
    private static readonly string[] SmokeIds = ["C01", "C05", "C07", "C08"];

    private static List<BaselineProfile> SmokeProfiles() => BaselineMatrix.Profiles
        .Where(p => SmokeIds.Contains(p.Id) || p.Id == "C03").ToList();

    private static BaselineSnapshot Smoke(IReadOnlyCollection<TrainingExerciseCandidate>? catalog = null) =>
        BaselineSnapshot.Capture(SmokeProfiles(), [7, 1], catalog);

    private static string Lines(BaselineSnapshot snapshot) =>
        string.Join('\n', snapshot.Runs.Select(r => JsonSerializer.Serialize(r, BaselineSnapshot.Json)));

    [Fact]
    public void TheSampleIsTheAgreedOne()
    {
        Assert.Equal(770, BaselineMatrix.Profiles.Count);
        Assert.Equal(770, BaselineMatrix.Profiles.Select(p => p.Id).Distinct().Count());
        Assert.Equal([1, 2, 3, 7, 42], BaselineMatrix.Seeds);
        Assert.Equal(58, BaselineMatrix.Subset.Count);
        Assert.All(BaselineMatrix.Profiles.Where(p => p.TwinId is not null),
            p => Assert.Contains(BaselineMatrix.Profiles, twin => twin.Id == p.TwinId && twin.Priorities is null));
    }

    [Fact]
    public void TheSameInputGivesTheSameRoutines() => Assert.Equal(Lines(Smoke()), Lines(Smoke()));

    [Fact]
    public void TheSmokeSampleRespectsTheTechnicalLimits()
    {
        var snapshot = Smoke();
        var profiles = snapshot.Profiles.ToDictionary(p => p.Id);
        // The editing routes are measured, not judged here: how they must close a session is decided later.
        var violations = snapshot.Runs.Where(r => r.Kind is "plan" or "sequence")
            .SelectMany(r => BaselineMetrics.Of(r, profiles[r.Profile], snapshot.Catalog, snapshot.Catalog)
                .Where(m => m.Key.StartsWith(BaselineMetrics.Technical, StringComparison.Ordinal) && m.Value > 0)
                .Select(m => $"{r.Key}: {m.Key}={m.Value}"))
            .ToList();
        Assert.True(violations.Count == 0, string.Join('\n', violations));
    }

    private static readonly string[] AdaptationRoutes =
        ["adapt-reduce-sets", "adapt-restore-sets", "adapt-deload", "adapt-raise-reserve", "adapt-add-set"];

    private static int TotalSets(BaselineRun run) => run.Sessions.Sum(s => s.Exercises.Sum(e => e.Sets));

    private static decimal TotalReserve(BaselineRun run) => run.Sessions.Sum(s => s.Exercises.Sum(e => e.Rir ?? 0m));

    [Fact]
    public void TheAdaptationRoutesAreInTheSampleAndEachMovesThePrescriptionAsItsName()
    {
        var snapshot = Smoke();
        foreach (var route in AdaptationRoutes)
            Assert.Equal(SmokeProfiles().Count * 2, snapshot.Runs.Count(r => r.Kind == "route:" + route));

        // Each adaptation is compared with the plan it starts from: the first week of the accumulation block of the same profile and seed.
        var moved = AdaptationRoutes.ToDictionary(route => route, _ => 0);
        foreach (var plan in snapshot.Runs.Where(r => r.Kind == "plan" && r.Phase == "accumulation" && BaselineMatrix.Subset.Any(p => p.Id == r.Profile)))
        {
            var week = plan with { Sessions = plan.Sessions.Where(s => s.Week == 1).ToList() };
            BaselineRun Route(string name) => snapshot.Runs.Single(r => r.Kind == "route:" + name && r.Profile == plan.Profile && r.Seed == plan.Seed);

            var reduced = Route("adapt-reduce-sets");
            Assert.True(TotalSets(reduced) <= TotalSets(week), plan.Key);
            Assert.Equal(week.Sessions.Count, reduced.Sessions.Count);
            if (TotalSets(reduced) < TotalSets(week)) moved["adapt-reduce-sets"]++;

            // Giving back what was taken away returns the dose the plan had.
            Assert.Equal(TotalSets(week), TotalSets(Route("adapt-restore-sets")));

            var light = Route("adapt-deload");
            Assert.True(TotalSets(light) < TotalSets(week), plan.Key);
            Assert.True(TotalReserve(light) > TotalReserve(week), plan.Key);
            moved["adapt-deload"]++;

            var reserve = Route("adapt-raise-reserve");
            Assert.Equal(TotalSets(week), TotalSets(reserve));
            Assert.True(TotalReserve(reserve) >= TotalReserve(week), plan.Key);
            if (TotalReserve(reserve) > TotalReserve(week)) moved["adapt-raise-reserve"]++;

            var more = Route("adapt-add-set");
            Assert.True(TotalSets(more) >= TotalSets(week), plan.Key);
            if (TotalSets(more) > TotalSets(week)) moved["adapt-add-set"]++;
        }
        // A route that never changed anything would measure nothing.
        Assert.All(moved.Where(m => m.Key != "adapt-restore-sets"), m => Assert.True(m.Value > 0, m.Key));
    }

    [Fact]
    public void ASnapshotTakenBeforeTheAdaptationRoutesStillComparesAndReportsThemAsOnlyAfter()
    {
        var after = Smoke();
        var before = after with { Runs = after.Runs.Where(r => !AdaptationRoutes.Any(route => r.Kind == "route:" + route)).ToList() };
        var comparison = BaselineComparer.Compare(before, after);
        Assert.Empty(comparison.OnlyBefore);
        Assert.Equal(after.Runs.Count - before.Runs.Count, comparison.OnlyAfter.Count);
        Assert.Empty(comparison.Changes);
        Assert.All(comparison.Profiles, p => Assert.Equal(BaselineComparison.Same, p.Verdict));
    }

    [Fact]
    public void NoGeneratedPlanLeavesAHeavyLowerBodyLiftWithoutApproachSets()
    {
        var snapshot = Smoke();
        var profiles = snapshot.Profiles.ToDictionary(p => p.Id);
        var withoutApproach = snapshot.Runs.Where(r => r.Kind is "plan" or "sequence" or "route:adjust-add" or "route:swap-first" or "route:swap-last")
            .Where(r => BaselineMetrics.Of(r, profiles[r.Profile], snapshot.Catalog, snapshot.Catalog)["defect.heavyLowerWithoutApproach"] > 0)
            .Select(r => r.Key).ToList();
        Assert.True(withoutApproach.Count == 0, string.Join((char)10, withoutApproach));
    }

    [Fact]
    public void TheComparerSaysNothingChangedWhenNothingDid()
    {
        var comparison = BaselineComparer.Compare(Smoke(), Smoke());
        Assert.Empty(comparison.Changes);
        Assert.All(comparison.Profiles, p => Assert.Equal(BaselineComparison.Same, p.Verdict));
    }

    [Fact]
    public void AProvokedHarmIsReportedAndAnImprovementElsewhereDoesNotHideIt()
    {
        // Since the approach sets follow one rule no profile has the defect, so it is provoked on both sides: C05 has it before and
        // not after (an improvement); C08 does not have it before and loses its approach sets on heavy lower body lifts after (a harm).
        var clean = Smoke();
        static BaselineSnapshot Without(BaselineSnapshot snapshot, string profile) => snapshot with
        {
            Runs = snapshot.Runs.Select(run => run.Kind != "plan" || run.Phase != "accumulation" || run.Profile != profile ? run : run with
            {
                Sessions = run.Sessions.Select(s => s with
                {
                    Exercises = s.Exercises.Select(e => e with { Warmup = 0, Ramp = false }).ToList()
                }).ToList()
            }).ToList()
        };
        var before = Without(clean, "C05");
        var after = Without(clean, "C08");

        var comparison = BaselineComparer.Compare(before, after);
        const string metric = "defect.heavyLowerWithoutApproach";
        Assert.Contains(comparison.Changes, c => c.Profile == "C08" && c.Metric == metric && c.Verdict == BaselineComparison.Worsened);
        Assert.Contains(comparison.Changes, c => c.Profile == "C05" && c.Metric == metric && c.Verdict == BaselineComparison.Improved);
        Assert.Contains(comparison.Profiles, p => p.Profile == "C08" && p.Phase == "accumulation" && p.Worse.Contains(metric));
        Assert.Contains(comparison.Profiles, p => p.Profile == "C01" && p.Phase == "accumulation" && p.Verdict == BaselineComparison.Same);
    }

    [Fact]
    public void AProvokedCatalogChangeIsDetectedWithoutBeingCountedAsMoreWork()
    {
        var catalog = RealCatalog.Candidates().Select(c => c.MovementPattern != TrainingMovementPattern.Squat ? c : c with
        {
            MuscleContributions = c.Contributions().ToDictionary(p => p.Key, p => p.Key == TrainingMuscleGroup.Glutes ? 0.5m : p.Value)
        }).ToList();
        var comparison = BaselineComparer.Compare(Smoke(), Smoke(catalog));
        Assert.Contains(comparison.Profiles, p => p.Verdict != BaselineComparison.Same);
        // Nominal sets fall with the coefficient even where the same exercises and sets are prescribed.
        Assert.Contains(comparison.Changes, c => c.Metric == "nominalSets.Glutes" && c.Verdict != "up");
    }

    [Fact]
    public void ASnapshotCannotBeOverwrittenOrAlteredUnnoticed()
    {
        var folder = Directory.CreateTempSubdirectory("trazo-baseline-").FullName;
        try
        {
            var snapshot = BaselineSnapshot.Capture(SmokeProfiles().Take(1).ToList(), [7]);
            snapshot.Write(folder);
            Assert.Equal(Lines(snapshot), Lines(BaselineSnapshot.Read(folder)));
            Assert.Throws<InvalidOperationException>(() => snapshot.Write(folder));
            File.AppendAllText(Path.Combine(folder, "profiles.json"), " ");
            Assert.Throws<InvalidDataException>(() => BaselineSnapshot.Read(folder));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void TakeSnapshot()
    {
        if (Environment.GetEnvironmentVariable("TRAZO_BASELINE_OUT") is not { Length: > 0 } folder) return;
        var snapshot = BaselineSnapshot.Capture();
        snapshot.Write(folder);
        var stored = BaselineSnapshot.Read(folder);
        File.WriteAllText(Path.Combine(folder, "summary.md"), BaselineComparer.Summary(stored));
        File.WriteAllText(Path.Combine(folder, "rutinas-C01-C08.md"), BaselineComparer.BlindRoutines(stored));
        output.WriteLine($"{stored.Runs.Count} runs written to {folder}");
    }

    [Fact]
    public void CompareSnapshots()
    {
        var before = Environment.GetEnvironmentVariable("TRAZO_BASELINE_BEFORE");
        var after = Environment.GetEnvironmentVariable("TRAZO_BASELINE_AFTER");
        var report = Environment.GetEnvironmentVariable("TRAZO_BASELINE_REPORT");
        if (before is not { Length: > 0 } || after is not { Length: > 0 } || report is not { Length: > 0 }) return;
        var old = BaselineSnapshot.Read(before);
        var current = BaselineSnapshot.Read(after);
        var comparison = BaselineComparer.Compare(old, current);
        BaselineComparer.Write(comparison, old, current, report);
        output.WriteLine($"{comparison.Changes.Count} indicator changes written to {report}");
    }
}
