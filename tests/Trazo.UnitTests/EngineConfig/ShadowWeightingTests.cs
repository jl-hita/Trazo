using System.Globalization;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Domain.Engine;
using Trazo.Domain.Training;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>Weightings used by the stage-0 experiment. NONE of them is a measurement of how people train: the reference is the grid as it is and every other one is hypothetical, named as such.</summary>
internal static class WeightingScenarios
{
    private static IReadOnlyDictionary<string, double> M(params (string Category, double Value)[] values) => values.ToDictionary(v => v.Category, v => v.Value, StringComparer.Ordinal);
    private static WeightingScenario H(string id, string label, params (WeightDimension, IReadOnlyDictionary<string, double>)[] marginals) =>
        new(id, label, WeightingBasis.Hypothetical, "hypothetical scenario invented to test sensitivity; not a frequency of anything real",
            marginals.ToDictionary(m => m.Item1, m => m.Item2));

    public static readonly WeightingScenario Reference = new("reference", "the grid as it is: every scenario with the same weight", WeightingBasis.Reference, "none (no data used)", new Dictionary<WeightDimension, IReadOnlyDictionary<string, double>>());

    public static IReadOnlyList<WeightingScenario> Hypothetical { get; } =
    [
        H("h01-beginner-heavy", "60% beginner, 30% intermediate, 10% advanced", (WeightDimension.Level, M(("beginner", 6), ("intermediate", 3), ("advanced", 1)))),
        H("h02-advanced-heavy", "10% beginner, 30% intermediate, 60% advanced", (WeightDimension.Level, M(("beginner", 1), ("intermediate", 3), ("advanced", 6)))),
        H("h03-gym-heavy", "80% full gym, 10% dumbbells, 10% no material", (WeightDimension.Equipment, M(("gym", 8), ("dumbbells", 1), ("none", 1)))),
        H("h04-home-heavy", "10% full gym, 45% dumbbells, 45% no material", (WeightDimension.Equipment, M(("gym", 1), ("dumbbells", 4.5), ("none", 4.5)))),
        H("h05-hypertrophy-heavy", "80% hypertrophy, 20% strength", (WeightDimension.Goal, M(("hypertrophy", 8), ("strength", 2)))),
        H("h06-strength-heavy", "20% hypertrophy, 80% strength", (WeightDimension.Goal, M(("hypertrophy", 2), ("strength", 8)))),
        H("h07-three-days-heavy", "80% three days, 20% four days", (WeightDimension.Schedule, M(("3d", 8), ("4d", 2)))),
        H("h08-four-days-heavy", "20% three days, 80% four days", (WeightDimension.Schedule, M(("3d", 2), ("4d", 8)))),
        H("h09-mixed-plausible", "an invented mix across the four dimensions (independence assumed)",
            (WeightDimension.Level, M(("beginner", 5), ("intermediate", 3.5), ("advanced", 1.5))), (WeightDimension.Goal, M(("hypertrophy", 7), ("strength", 3))),
            (WeightDimension.Schedule, M(("3d", 6), ("4d", 4))), (WeightDimension.Equipment, M(("gym", 5), ("dumbbells", 2.5), ("none", 2.5)))),
        H("h10-extreme-concentration", "90% on one category of each dimension (stress test, not a scenario anyone expects)",
            (WeightDimension.Level, M(("beginner", 9), ("intermediate", 0.5), ("advanced", 0.5))), (WeightDimension.Goal, M(("hypertrophy", 9), ("strength", 1))),
            (WeightDimension.Schedule, M(("3d", 9), ("4d", 1))), (WeightDimension.Equipment, M(("none", 9), ("gym", 0.5), ("dumbbells", 0.5))))
    ];

    public static IReadOnlyList<WeightingScenario> All => [Reference, .. Hypothetical];
}

/// <summary>
/// F5.6 stage 0: the weighting of the offline shadow grid. Pure analysis over an existing report; no data is collected and nothing is persisted.
/// </summary>
public sealed class ShadowWeightingTests
{
    private static readonly IReadOnlyList<ShadowContext> Grid = ShadowGrid.Standard().Select(s => ShadowContext.FromScenarioName(s.Name)).ToList();
    private static double SumWhere(double[] weights, Func<ShadowContext, bool> predicate) => Grid.Select((c, i) => (c, w: weights[i])).Where(x => predicate(x.c)).Sum(x => x.w);

    /// <summary>A synthetic input: the same list of classes for every scenario of the grid (or uneven when asked).</summary>
    private static ShadowWeightingInput Input(Func<ShadowContext, IReadOnlyList<DifferenceKind>> kindsOf)
    {
        var gaps = new List<WeightedGap>();
        foreach (var c in Grid)
        {
            var kinds = kindsOf(c);
            for (var i = 0; i < kinds.Count; i++) gaps.Add(new(c.Name, $"pattern-{i % 3}", kinds[i], kinds[i] is not (DifferenceKind.NoDifference or DifferenceKind.NotComparable)));
        }
        return new(Grid, gaps);
    }

    private static readonly DifferenceKind[] Mix = [DifferenceKind.NoDifference, DifferenceKind.NoDifference, DifferenceKind.IntrinsicPriority, DifferenceKind.Unexplained];

    // ---- correspondence between the grid and the dimensions

    [Fact]
    public void EveryScenarioNameOfTheGridMapsToItsFourDimensionsAndASeed()
    {
        Assert.Equal(72, Grid.Count);
        Assert.Equal(["hypertrophy", "strength"], Grid.Select(c => c.Goal).Distinct().OrderBy(x => x).ToArray());
        Assert.Equal(["advanced", "beginner", "intermediate"], Grid.Select(c => c.Level).Distinct().OrderBy(x => x).ToArray());
        Assert.Equal(["3d", "4d"], Grid.Select(c => c.Schedule).Distinct().OrderBy(x => x).ToArray());
        Assert.Equal(["dumbbells", "gym", "none"], Grid.Select(c => c.Equipment).Distinct().OrderBy(x => x).ToArray());
        Assert.Equal([1, 2], Grid.Select(c => c.Seed).Distinct().OrderBy(x => x).ToArray());
        Assert.Equal(72, Grid.Select(c => (c.Goal, c.Level, c.Schedule, c.Equipment, c.Seed)).Distinct().Count());
    }

    [Theory]
    [InlineData("")]
    [InlineData("hypertrophy-beginner-3d-gym")]
    [InlineData("hypertrophy-beginner-3d-gym-1")]
    [InlineData("hypertrophy-beginner-3d-gym-sx")]
    [InlineData("hypertrophy--3d-gym-s1")]
    [InlineData("a-b-c-d-e-f")]
    public void ANameThatIsNotAGridScenarioIsRefused(string name) => Assert.Throws<ArgumentException>(() => ShadowContext.FromScenarioName(name));

    // ---- normalisation, even and uneven shares

    [Fact]
    public void TheReferenceWeightsEveryScenarioEquallyAndSumToOne()
    {
        var (w, coverage) = ShadowWeights.Compute(Grid, WeightingScenarios.Reference);
        Assert.Equal(72, w.Length);
        Assert.All(w, x => Assert.Equal(1.0 / 72, x, 12));
        Assert.Equal(1.0, w.Sum(), 12);
        Assert.Empty(coverage.Covered);
        Assert.Equal(4, coverage.NotCovered.Count);
    }

    [Fact]
    public void EveryWeightingSumsToOneAndAMarginalNotSummingToOneIsNormalised()
    {
        foreach (var weighting in WeightingScenarios.All) Assert.Equal(1.0, ShadowWeights.Compute(Grid, weighting).Weights.Sum(), 12);
        var (w, _) = ShadowWeights.Compute(Grid, WeightingScenarios.Hypothetical.Single(h => h.Id == "h01-beginner-heavy"));
        Assert.Equal(0.6, SumWhere(w, c => c.Level == "beginner"), 12);
        Assert.Equal(0.3, SumWhere(w, c => c.Level == "intermediate"), 12);
        Assert.Equal(0.1, SumWhere(w, c => c.Level == "advanced"), 12);
    }

    [Fact]
    public void UnevenSharesAreReproducedPerDimensionAndNotMultipliedByTheOtherDimensions()
    {
        var (w, _) = ShadowWeights.Compute(Grid, WeightingScenarios.Hypothetical.Single(h => h.Id == "h09-mixed-plausible"));
        Assert.Equal(0.7, SumWhere(w, c => c.Goal == "hypertrophy"), 12);
        Assert.Equal(0.6, SumWhere(w, c => c.Schedule == "3d"), 12);
        Assert.Equal(0.25, SumWhere(w, c => c.Equipment == "dumbbells"), 12);
        Assert.Equal(0.5 * 0.7 * 0.6 * 0.5, SumWhere(w, c => c.Level == "beginner" && c.Goal == "hypertrophy" && c.Schedule == "3d" && c.Equipment == "gym"), 12);
    }

    // ---- uncovered dimensions, unrepresented contexts, invalid weights

    [Fact]
    public void ADimensionWithoutASourceIsSpreadNeutrallyAndNeverReadAsZero()
    {
        var (w, coverage) = ShadowWeights.Compute(Grid, WeightingScenarios.Hypothetical.Single(h => h.Id == "h03-gym-heavy"));
        Assert.Equal([WeightDimension.Equipment], coverage.Covered);
        Assert.Equal([WeightDimension.Goal, WeightDimension.Level, WeightDimension.Schedule], coverage.NotCovered);
        Assert.Equal(0.5, SumWhere(w, c => c.Goal == "strength"), 12);
        Assert.Equal(1.0 / 3, SumWhere(w, c => c.Level == "advanced"), 12);
        Assert.All(w, x => Assert.True(x > 0));
    }

    [Fact]
    public void ACoveredDimensionThatLeavesACategoryOfTheGridOutIsRefusedNotReadAsZero()
    {
        var incomplete = new WeightingScenario("x", "x", WeightingBasis.Hypothetical, "x", new Dictionary<WeightDimension, IReadOnlyDictionary<string, double>>
        { [WeightDimension.Equipment] = new Dictionary<string, double> { ["gym"] = 1, ["dumbbells"] = 1 } });
        var error = Assert.Throws<ArgumentException>(() => ShadowWeights.Compute(Grid, incomplete));
        Assert.Contains("unrepresented category Equipment:none", error.Message);
    }

    [Fact]
    public void AnExplicitZeroIsAllowedButReportedAndACategoryOutsideTheGridIsCountedAndDropped()
    {
        var weighting = new WeightingScenario("x", "x", WeightingBasis.Hypothetical, "x", new Dictionary<WeightDimension, IReadOnlyDictionary<string, double>>
        { [WeightDimension.Equipment] = new Dictionary<string, double> { ["gym"] = 1, ["dumbbells"] = 1, ["none"] = 0, ["barefoot"] = 2 } });
        var (w, coverage) = ShadowWeights.Compute(Grid, weighting);
        Assert.Equal(["Equipment:none"], coverage.ExplicitZeroCategories);
        Assert.Equal(0.5, coverage.OutOfGridMass, 12);
        Assert.Equal(0.0, SumWhere(w, c => c.Equipment == "none"), 12);
        Assert.Equal(0.5, SumWhere(w, c => c.Equipment == "gym"), 12);
        Assert.Equal(1.0, w.Sum(), 12);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidWeightsAreRefused(double bad)
    {
        var weighting = new WeightingScenario("x", "x", WeightingBasis.Hypothetical, "x", new Dictionary<WeightDimension, IReadOnlyDictionary<string, double>>
        { [WeightDimension.Goal] = new Dictionary<string, double> { ["hypertrophy"] = bad, ["strength"] = 1 } });
        Assert.Throws<ArgumentException>(() => ShadowWeights.Compute(Grid, weighting));
    }

    [Fact]
    public void AllZeroEmptyOrDuplicatedInputIsRefused()
    {
        WeightingScenario With(Dictionary<string, double> goal) => new("x", "x", WeightingBasis.Hypothetical, "x", new Dictionary<WeightDimension, IReadOnlyDictionary<string, double>> { [WeightDimension.Goal] = goal });
        Assert.Throws<ArgumentException>(() => ShadowWeights.Compute(Grid, With(new() { ["hypertrophy"] = 0, ["strength"] = 0 })));
        Assert.Throws<ArgumentException>(() => ShadowWeights.Compute(Grid, With([])));
        Assert.Throws<ArgumentException>(() => ShadowWeights.Compute([], WeightingScenarios.Reference));
        Assert.Throws<ArgumentException>(() => ShadowWeights.Compute([Grid[0], Grid[0]], WeightingScenarios.Reference));
    }

    // ---- no duplication

    [Fact]
    public void ReplicatesSplitTheWeightOfTheirContextInsteadOfMultiplyingIt()
    {
        var oneSeed = Grid.Where(c => c.Seed == 1).ToList();
        var weighting = WeightingScenarios.Hypothetical.Single(h => h.Id == "h09-mixed-plausible");
        var (wTwo, _) = ShadowWeights.Compute(Grid, weighting);
        var (wOne, _) = ShadowWeights.Compute(oneSeed, weighting);
        foreach (var goal in new[] { "hypertrophy", "strength" })
            foreach (var equipment in new[] { "gym", "dumbbells", "none" })
                Assert.Equal(SumWhere(wTwo, c => c.Goal == goal && c.Equipment == equipment),
                    oneSeed.Select((c, i) => (c, w: wOne[i])).Where(x => x.c.Goal == goal && x.c.Equipment == equipment).Sum(x => x.w), 12);
    }

    // ---- analysis: determinism, conservation, partial observation

    [Fact]
    public void TheAnalysisIsDeterministicAndIndependentOfTheOrderOfTheInput()
    {
        var input = Input(c => Mix);
        var shuffled = new ShadowWeightingInput(input.Scenarios.AsEnumerable().Reverse().ToList(), input.Gaps.AsEnumerable().Reverse().ToList());
        foreach (var weighting in WeightingScenarios.All)
        {
            var a = ShadowWeightedAnalysis.Analyze(input, weighting).ToText();
            Assert.Equal(a, ShadowWeightedAnalysis.Analyze(input, weighting).ToText());
            Assert.Equal(a, ShadowWeightedAnalysis.Analyze(shuffled, weighting).ToText());
        }
        Assert.NotEqual(ShadowWeightedAnalysis.Analyze(input, WeightingScenarios.Reference).ToText(), ShadowWeightedAnalysis.Analyze(input, WeightingScenarios.Hypothetical[0]).ToText());
    }

    [Fact]
    public void WithEqualGapsPerScenarioTheReferenceReproducesTheUnweightedCountsExactly()
    {
        var input = Input(c => Mix);
        var counts = ShadowWeightedAnalysis.Unweighted(input);
        Assert.Equal(72 * 2, counts[DifferenceKind.NoDifference]);
        var result = ShadowWeightedAnalysis.Analyze(input, WeightingScenarios.Reference);
        foreach (var kind in Enum.GetValues<DifferenceKind>())
            Assert.Equal(counts[kind] / (double)input.Gaps.Count, result.KindShare[kind], 12);
        Assert.Equal(0.5, result.Changed, 12);
        Assert.Equal(0.25, result.Unexplained, 12);
        Assert.Equal(72.0, result.EffectiveScenarios, 9);
        Assert.Equal(1.0, result.KindShare.Values.Sum(), 12);
    }

    [Fact]
    public void WithUnevenGapsEveryScenarioStillCountsOnceNotOncePerGap()
    {
        // One scenario has many changed gaps, every other has one unchanged gap: per-gap counting would call it dominant, per-scenario weighting does not.
        var loud = Grid[0].Name;
        var gaps = Grid.Select(c => c.Name == loud ? Enumerable.Repeat(DifferenceKind.IntrinsicPriority, 100) : [DifferenceKind.NoDifference])
            .SelectMany((kinds, i) => kinds.Select(k => new WeightedGap(Grid[i].Name, "p", k, k != DifferenceKind.NoDifference))).ToList();
        var input = new ShadowWeightingInput(Grid, gaps);
        var micro = ShadowWeightedAnalysis.Unweighted(input)[DifferenceKind.IntrinsicPriority] / (double)gaps.Count;
        var macro = ShadowWeightedAnalysis.Analyze(input, WeightingScenarios.Reference).Changed;
        Assert.True(micro > 0.5);
        Assert.Equal(1.0 / 72, macro, 12);
    }

    [Fact]
    public void ScenariosWithoutGapsReportTheirMassAndTheRestIsRenormalisedNeverReadAsNoDifference()
    {
        var input = Input(c => Mix);
        var silent = Grid.Where(c => c.Level == "advanced").Select(c => c.Name).ToHashSet();
        var partial = new ShadowWeightingInput(Grid, input.Gaps.Where(g => !silent.Contains(g.Scenario)).ToList());
        var result = ShadowWeightedAnalysis.Analyze(partial, WeightingScenarios.Reference);
        Assert.Equal(1.0 / 3, result.UnobservedMass, 12);
        Assert.Equal(0.5, result.Changed, 12);
        Assert.Equal(1.0, result.KindShare.Values.Sum(), 12);
    }

    [Fact]
    public void AGapOfAnUnknownScenarioOrAnInputWithoutGapsIsRefused()
    {
        Assert.Throws<ArgumentException>(() => ShadowWeightedAnalysis.Analyze(new(Grid, [new("strength-beginner-9d-gym-s1", "p", DifferenceKind.NoDifference, false)]), WeightingScenarios.Reference));
        Assert.Throws<ArgumentException>(() => ShadowWeightedAnalysis.Analyze(new(Grid, []), WeightingScenarios.Reference));
    }

    [Fact]
    public void TheBreakdownAddsUpToTheTotalAndLeavingOneContextOutMovesTheResultByTheDeclaredShift()
    {
        var input = Input(c => c.Level == "advanced" ? [DifferenceKind.Tolerance, DifferenceKind.Tolerance] : [DifferenceKind.NoDifference, DifferenceKind.NoDifference]);
        var result = ShadowWeightedAnalysis.Analyze(input, WeightingScenarios.Reference);
        Assert.Equal(1.0 / 3, result.Changed, 12);
        foreach (var dimension in new[] { "Goal", "Level", "Schedule", "Equipment", "Pattern" })
        {
            Assert.Equal(1.0, result.Breakdown.Where(r => r.Dimension == dimension).Sum(r => r.WeightShare), 12);
            Assert.Equal(result.Changed, result.Breakdown.Where(r => r.Dimension == dimension).Sum(r => r.ContributionToChanged), 12);
        }
        Assert.Equal(("Level", "advanced"), (result.TopChangedContributor!.Dimension, result.TopChangedContributor.Category));
        var without = result.LeaveOneOut.Single(r => r is { Dimension: "Level", Category: "advanced" });
        Assert.Equal(0.0, without.ChangedWithout, 12);
        Assert.Equal(-1.0 / 3, without.Shift, 12);
    }

    [Fact]
    public void ConcentrationShowsInTheEffectiveNumberOfScenariosAndInTheTopWeights()
    {
        var input = Input(c => Mix);
        var reference = ShadowWeightedAnalysis.Analyze(input, WeightingScenarios.Reference);
        var extreme = ShadowWeightedAnalysis.Analyze(input, WeightingScenarios.Hypothetical.Single(h => h.Id == "h10-extreme-concentration"));
        Assert.True(extreme.EffectiveScenarios < reference.EffectiveScenarios / 4);
        Assert.True(extreme.TopScenarioWeight > reference.TopScenarioWeight * 5);
        Assert.True(extreme.Top5ScenarioWeight > reference.Top5ScenarioWeight);
    }

    // ---- the real engine, the real seed catalog: the original result is conserved and nothing is changed

    private static async Task<OfflineShadowReport> RealRunAsync(bool inverted)
    {
        var seed = await Trazo.Infrastructure.Seeding.ExerciseSeed.LoadAsync(EngineConfigTestSupport.SeedFolder());
        var (set, model, _) = EngineConfigPublisher.LegacyContent(seed.Entries);
        EngineSnapshot Make(PriorityModelContent m, int id, string source) => new(
            new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(m)),
            new EngineConfigStamp(id, 1, id == 1 ? 0 : 1, 0, new string(id == 1 ? 'a' : 'b', 64), source), new ConfigResolution(id, source == nameof(ConfigSource.Shadow) ? ConfigSource.Shadow : ConfigSource.Activation));
        var invertedModel = new PriorityModelContent(model.LegacyPriority.ToDictionary(p => p.Key, p => 100 - p.Value, StringComparer.Ordinal), model.LiftSpecificity);
        var pair = new ShadowSnapshotPair(Make(model, 1, nameof(ConfigSource.Activation)), inverted ? Make(invertedModel, 2, nameof(ConfigSource.Shadow)) : Make(model, 1, nameof(ConfigSource.Shadow)));
        return OfflineShadowEvaluator.Run(pair, Trazo.UnitTests.Planning.RealCatalog.Items(), ShadowGrid.Standard(), inverted ? "weighting-inverted" : "weighting-legacy");
    }

    [Fact]
    public async Task OverTheRealEngineTheReferenceKeepsTheOriginalCountsAndWeightingChangesNeitherTheReportNorTheEngine()
    {
        Assert.Equal("0.42.0", TrainingProgramGenerator.EngineVersion);
        var report = await RealRunAsync(inverted: true);
        var hashBefore = report.Hash();
        var input = ShadowWeightingInput.FromReport(report);
        Assert.Equal(72, input.Scenarios.Count);
        Assert.Equal(report.Run!.Comparison.Summary.Gaps, input.Gaps.Count);
        foreach (var kind in Enum.GetValues<DifferenceKind>())
            Assert.Equal(report.Run.Comparison.Summary.ByKind[kind], ShadowWeightedAnalysis.Unweighted(input)[kind]);
        foreach (var weighting in WeightingScenarios.All) _ = ShadowWeightedAnalysis.Analyze(input, weighting);
        Assert.Equal(hashBefore, report.Hash());
        Assert.Equal(hashBefore, (await RealRunAsync(inverted: true)).Hash());
    }

    [Fact]
    public async Task AConfigurationAgainstItselfStaysAtZeroUnderEveryWeighting()
    {
        var input = ShadowWeightingInput.FromReport(await RealRunAsync(inverted: false));
        foreach (var weighting in WeightingScenarios.All)
        {
            var result = ShadowWeightedAnalysis.Analyze(input, weighting);
            Assert.Equal(0.0, result.Changed, 12);
            Assert.Equal(1.0, result.KindShare[DifferenceKind.NoDifference], 12);
        }
    }

    // ---- reach and purity

    [Fact]
    public void NothingOutsideTheTestsUsesTheWeightingAndItsFileIsPure()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var own = Path.Combine(root, "src", "Trazo.Application", "EngineConfig", "ShadowWeighting.cs");
        var source = File.ReadAllText(own);
        foreach (var forbidden in new[] { "DateTime.", "DateTimeOffset.", "Random", "File.", "Directory.", "HttpClient", "Environment.", "SaveChanges", "DbContext", "Task.Run", "Guid.NewGuid", "ILogger" })
            Assert.DoesNotContain(forbidden, source);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
                     .Where(f => f != own && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("ShadowWeightedAnalysis", text);
            Assert.DoesNotContain("ShadowWeights.", text);
        }
    }

    // ---- the experiment's report (only when asked; a normal run writes nothing anywhere)

    [Fact]
    public async Task WritesTheStageZeroReportsWhenAskedTo()
    {
        var directory = Environment.GetEnvironmentVariable("TRAZO_F56S0_REPORT_DIR");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        var report = await RealRunAsync(inverted: true);
        var input = ShadowWeightingInput.FromReport(report);
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"source-report hash={report.Hash()} gaps={input.Gaps.Count} scenarios={input.Scenarios.Count}\n");
        text.Append("unweighted-counts ").Append(string.Join(' ', ShadowWeightedAnalysis.Unweighted(input).Select(p => $"{p.Key}={p.Value}"))).Append('\n');
        var results = WeightingScenarios.All.Select(w => ShadowWeightedAnalysis.Analyze(input, w)).ToList();
        foreach (var r in results) text.Append("---\n").Append(r.ToText());
        text.Append(CultureInfo.InvariantCulture, $"hash={Trazo.Application.EngineConfig.EngineCanonical.Sha256Hex(text.ToString())}\n");
        File.WriteAllText(Path.Combine(directory, "ponderacion-prioridades-invertidas.txt"), text.ToString());
    }
}
