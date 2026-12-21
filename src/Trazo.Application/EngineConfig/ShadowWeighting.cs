using System.Globalization;
using System.Text;

namespace Trazo.Application.EngineConfig;

// F5.6, stage 0: weighting of the offline shadow grid. PURE ANALYSIS over a report that already exists: it reads no database, clock, file or network,
// persists nothing, collects nothing, decides no rule and is called by no route or job. It takes the per-gap differences of an offline run (F5.4/F5.5)
// and re-reads them under a set of weights over the scenarios of the grid.
//
// What a weight is: a share of the grid's scenarios. It is NOT a measurement of how users train unless the marginals fed to it come from an existing,
// documented aggregate (basis Aggregate). Every other basis says so in its name: Reference (equal weights, the original grid) and Hypothetical (a
// scenario invented to test how much the conclusions depend on the mix). A dimension without a source is "not covered" and is spread neutrally: the
// absence of data is never read as a frequency of zero.

/// <summary>The dimensions of the grid that a weighting may cover. The seed is a replicate of a context, not a context: it never carries weight of its own.</summary>
public enum WeightDimension { Goal, Level, Schedule, Equipment }

/// <summary>Where a weighting comes from. Only <see cref="Aggregate"/> claims to describe something real, and only as far as its source says.</summary>
public enum WeightingBasis { Reference, Aggregate, Hypothetical }

/// <summary>The context of one scenario of the grid, read from its stable name (<c>goal-level-days-equipment-sN</c>).</summary>
public sealed record ShadowContext(string Name, string Goal, string Level, string Schedule, string Equipment, int Seed)
{
    public string Get(WeightDimension dimension) => dimension switch
    {
        WeightDimension.Goal => Goal, WeightDimension.Level => Level, WeightDimension.Schedule => Schedule, WeightDimension.Equipment => Equipment,
        _ => throw new ArgumentOutOfRangeException(nameof(dimension))
    };

    public static ShadowContext FromScenarioName(string name)
    {
        var parts = (name ?? throw new ArgumentNullException(nameof(name))).Split('-');
        if (parts.Length != 5 || parts.Any(string.IsNullOrWhiteSpace) || !parts[4].StartsWith('s') || !int.TryParse(parts[4].AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var seed))
            throw new ArgumentException($"not a grid scenario name: {name}", nameof(name));
        return new(name, parts[0], parts[1], parts[2], parts[3], seed);
    }
}

/// <summary>
/// One weighting: per covered dimension, the relative frequency of each category. A dimension that is absent is not covered. Marginals are combined
/// under independence, which is itself an assumption: no joint distribution is available or invented.
/// </summary>
public sealed record WeightingScenario(
    string Id, string Label, WeightingBasis Basis, string Provenance,
    IReadOnlyDictionary<WeightDimension, IReadOnlyDictionary<string, double>> Marginals);

/// <summary>What a set of weights could and could not say about the dimensions: stated, never inferred.</summary>
public sealed record WeightingCoverage(
    IReadOnlyList<WeightDimension> Covered, IReadOnlyList<WeightDimension> NotCovered,
    IReadOnlyList<string> ExplicitZeroCategories, double OutOfGridMass);

/// <summary>One gap of an offline run, reduced to what the weighting needs. It carries no user, plan or date: only a scenario, a pattern and a class.</summary>
public sealed record WeightedGap(string Scenario, string Pattern, DifferenceKind Kind, bool FirstCandidateChanged);

public sealed record ShadowWeightingInput(IReadOnlyList<ShadowContext> Scenarios, IReadOnlyList<WeightedGap> Gaps)
{
    /// <summary>The offline runner names a gap after its scenario and its block (<c>scenario/b1</c>): the weight belongs to the scenario, whose two blocks share it.</summary>
    public static string ScenarioOf(string caseName) => caseName.Split('/')[0];

    /// <summary>Reads the scenarios and the per-gap classification of an offline report. A report without a comparison has no gaps.</summary>
    public static ShadowWeightingInput FromReport(OfflineShadowReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var scenarios = report.Scenarios.Select(s => ShadowContext.FromScenarioName(s.Name)).OrderBy(s => s.Name, StringComparer.Ordinal).ToList();
        var gaps = (report.Run?.Comparison.Differences ?? [])
            .Select(d => new WeightedGap(ScenarioOf(d.Gap.CaseName), d.Gap.Pattern, d.Kind, d.FirstCandidateChanged))
            .OrderBy(g => g.Scenario, StringComparer.Ordinal).ThenBy(g => g.Pattern, StringComparer.Ordinal).ToList();
        return new(scenarios, gaps);
    }
}

public static class ShadowWeights
{
    public static readonly WeightDimension[] Dimensions = Enum.GetValues<WeightDimension>();

    /// <summary>
    /// Weights of the scenarios under a weighting, summing to 1. The weight of a scenario is the product of the marginals of the dimensions that are
    /// covered, divided by the number of scenarios of the grid that share that combination of categories, so that replicates (seeds) and uncovered
    /// dimensions split a context's weight instead of multiplying it. Equivalent scenarios are never counted twice.
    /// Invalid input is refused, never repaired: a negative, non-finite or all-zero marginal, or a covered dimension that leaves a category of the grid
    /// without an entry (which would read as a frequency of zero) throws <see cref="ArgumentException"/>. A zero that is written is allowed and reported.
    /// </summary>
    public static (double[] Weights, WeightingCoverage Coverage) Compute(IReadOnlyList<ShadowContext> scenarios, WeightingScenario weighting)
    {
        ArgumentNullException.ThrowIfNull(scenarios);
        ArgumentNullException.ThrowIfNull(weighting);
        if (scenarios.Count == 0) throw new ArgumentException("no scenarios", nameof(scenarios));
        if (scenarios.Select(s => s.Name).Distinct(StringComparer.Ordinal).Count() != scenarios.Count) throw new ArgumentException("duplicated scenario", nameof(scenarios));

        var covered = Dimensions.Where(d => weighting.Marginals.ContainsKey(d)).ToList();
        var shares = new Dictionary<WeightDimension, Dictionary<string, double>>();
        var zeros = new List<string>();
        var outOfGrid = 0.0;
        foreach (var dimension in covered)
        {
            var marginal = weighting.Marginals[dimension];
            if (marginal.Count == 0 || marginal.Any(p => double.IsNaN(p.Value) || double.IsInfinity(p.Value) || p.Value < 0))
                throw new ArgumentException($"invalid marginal for {dimension}", nameof(weighting));
            var categories = scenarios.Select(s => s.Get(dimension)).Distinct(StringComparer.Ordinal).OrderBy(c => c, StringComparer.Ordinal).ToList();
            foreach (var category in categories)
                if (!marginal.ContainsKey(category)) throw new ArgumentException($"unrepresented category {dimension}:{category}", nameof(weighting));
            var total = marginal.Values.Sum();
            var inGrid = categories.Sum(c => marginal[c]);
            if (total <= 0 || inGrid <= 0) throw new ArgumentException($"marginal for {dimension} has no weight", nameof(weighting));
            outOfGrid = Math.Max(outOfGrid, (total - inGrid) / total);
            shares[dimension] = categories.ToDictionary(c => c, c => marginal[c] / inGrid, StringComparer.Ordinal);
            zeros.AddRange(categories.Where(c => marginal[c] == 0).Select(c => $"{dimension}:{c}"));
        }

        string Key(ShadowContext s) => string.Join('|', covered.Select(d => s.Get(d)));
        var groupSize = scenarios.GroupBy(Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var raw = scenarios.Select(s => covered.Aggregate(1.0, (acc, d) => acc * shares[d][s.Get(d)]) / groupSize[Key(s)]).ToArray();
        var sum = raw.Sum();
        if (sum <= 0) throw new ArgumentException("the weighting leaves no scenario with weight", nameof(weighting));
        var weights = raw.Select(v => v / sum).ToArray();
        return (weights, new(covered, Dimensions.Except(covered).ToList(), zeros.OrderBy(z => z, StringComparer.Ordinal).ToList(), outOfGrid));
    }
}

public sealed record BreakdownRow(string Dimension, string Category, double WeightShare, double ChangedWithin, double ContributionToChanged);
public sealed record LeaveOneOutRow(string Dimension, string Category, double ChangedWithout, double Shift);

/// <summary>The class distribution of the gaps of an offline run under one weighting. Shares are of weighted gaps; each scenario carries its weight split equally among its gaps.</summary>
public sealed record WeightedShadowResult(
    string Id, string Label, WeightingBasis Basis, string Provenance, WeightingCoverage Coverage,
    int Gaps, double UnobservedMass, double EffectiveScenarios, double TopScenarioWeight, double Top5ScenarioWeight, double Top3ChangedContribution,
    IReadOnlyDictionary<DifferenceKind, double> KindShare, double Changed, double FirstCandidateChanged, double Unexplained, double TechnicalError,
    IReadOnlyList<BreakdownRow> Breakdown, IReadOnlyList<LeaveOneOutRow> LeaveOneOut)
{
    public BreakdownRow? TopChangedContributor => Breakdown.Where(r => r.Dimension != "Pattern").OrderByDescending(r => r.ContributionToChanged).ThenBy(r => r.Dimension, StringComparer.Ordinal).ThenBy(r => r.Category, StringComparer.Ordinal).FirstOrDefault();

    static string F(double v) => v.ToString("0.0000", CultureInfo.InvariantCulture);

    public string ToText()
    {
        var t = new StringBuilder();
        void L(string s) => t.Append(s).Append('\n');
        L($"weighting {Id} basis={Basis} label={Label}");
        L($"provenance={Provenance}");
        L($"covered={string.Join(',', Coverage.Covered)} not-covered={string.Join(',', Coverage.NotCovered)}+Pattern explicit-zero={string.Join(',', Coverage.ExplicitZeroCategories)} out-of-grid-mass={F(Coverage.OutOfGridMass)}");
        L($"gaps={Gaps} unobserved-mass={F(UnobservedMass)} effective-scenarios={F(EffectiveScenarios)} top-scenario={F(TopScenarioWeight)} top5-scenarios={F(Top5ScenarioWeight)} top3-changed-contribution={F(Top3ChangedContribution)}");
        L($"changed={F(Changed)} first-candidate-changed={F(FirstCandidateChanged)} unexplained={F(Unexplained)} technical-error={F(TechnicalError)}");
        foreach (var kind in Enum.GetValues<DifferenceKind>()) L($"kind.{kind}={F(KindShare.GetValueOrDefault(kind))}");
        foreach (var r in Breakdown) L($"by.{r.Dimension}.{r.Category} weight={F(r.WeightShare)} changed-within={F(r.ChangedWithin)} contribution={F(r.ContributionToChanged)}");
        foreach (var r in LeaveOneOut) L($"without.{r.Dimension}.{r.Category} changed={F(r.ChangedWithout)} shift={F(r.Shift)}");
        return t.ToString();
    }
}

public static class ShadowWeightedAnalysis
{
    public static WeightedShadowResult Analyze(ShadowWeightingInput input, WeightingScenario weighting)
    {
        ArgumentNullException.ThrowIfNull(input);
        var contexts = input.Scenarios.OrderBy(s => s.Name, StringComparer.Ordinal).ToList();
        var byName = contexts.ToDictionary(c => c.Name, StringComparer.Ordinal);
        foreach (var gap in input.Gaps)
            if (!byName.ContainsKey(gap.Scenario)) throw new ArgumentException($"gap of an unknown scenario {gap.Scenario}", nameof(input));
        var (weights, coverage) = ShadowWeights.Compute(contexts, weighting);
        var weightOf = contexts.Select((c, i) => (c.Name, w: weights[i])).ToDictionary(x => x.Name, x => x.w, StringComparer.Ordinal);
        var gapsOf = input.Gaps.GroupBy(g => g.Scenario, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        // Only scenarios with gaps can speak. The weight of the others is reported and the rest is renormalised, never read as "no difference".
        var observed = contexts.Where(c => gapsOf.ContainsKey(c.Name)).ToList();
        var unobserved = contexts.Where(c => !gapsOf.ContainsKey(c.Name)).Sum(c => weightOf[c.Name]);
        var observedTotal = observed.Sum(c => weightOf[c.Name]);
        if (observed.Count == 0 || observedTotal <= 0) throw new ArgumentException("no observed scenario carries weight", nameof(input));

        var cells = new List<(ShadowContext Context, WeightedGap Gap, double Weight)>();
        foreach (var c in observed)
            foreach (var g in gapsOf[c.Name])
                cells.Add((c, g, weightOf[c.Name] / observedTotal / gapsOf[c.Name].Count));

        static bool IsChanged(WeightedGap g) => g.Kind != DifferenceKind.NoDifference && g.Kind != DifferenceKind.NotComparable;
        double Share(IEnumerable<(ShadowContext Context, WeightedGap Gap, double Weight)> set, Func<WeightedGap, bool> predicate)
        {
            var list = set.ToList();
            var total = list.Sum(x => x.Weight);
            return total <= 0 ? 0 : list.Where(x => predicate(x.Gap)).Sum(x => x.Weight) / total;
        }

        var kindShare = Enum.GetValues<DifferenceKind>().ToDictionary(k => k, k => Share(cells, g => g.Kind == k));
        var changed = Share(cells, IsChanged);
        var scenarioWeights = observed.Select(c => weightOf[c.Name] / observedTotal).OrderByDescending(w => w).ToList();
        var changedMassByScenario = observed.Select(c => cells.Where(x => x.Context.Name == c.Name && IsChanged(x.Gap)).Sum(x => x.Weight)).OrderByDescending(m => m).ToList();

        var breakdown = new List<BreakdownRow>();
        foreach (var dimension in ShadowWeights.Dimensions)
            foreach (var category in observed.Select(c => c.Get(dimension)).Distinct(StringComparer.Ordinal).OrderBy(c => c, StringComparer.Ordinal))
            {
                var inside = cells.Where(x => x.Context.Get(dimension) == category).ToList();
                breakdown.Add(new(dimension.ToString(), category, inside.Sum(x => x.Weight), Share(inside, IsChanged), inside.Where(x => IsChanged(x.Gap)).Sum(x => x.Weight)));
            }
        // The pattern is not a dimension of the grid's weighting and has no source: it is described, never weighted by a frequency of its own.
        foreach (var pattern in cells.Select(x => x.Gap.Pattern).Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal))
        {
            var inside = cells.Where(x => x.Gap.Pattern == pattern).ToList();
            breakdown.Add(new("Pattern", pattern, inside.Sum(x => x.Weight), Share(inside, IsChanged), inside.Where(x => IsChanged(x.Gap)).Sum(x => x.Weight)));
        }

        var leave = new List<LeaveOneOutRow>();
        foreach (var dimension in ShadowWeights.Dimensions)
            foreach (var category in observed.Select(c => c.Get(dimension)).Distinct(StringComparer.Ordinal).OrderBy(c => c, StringComparer.Ordinal))
            {
                var rest = cells.Where(x => x.Context.Get(dimension) != category).ToList();
                if (rest.Count == 0) continue;
                var without = Share(rest, IsChanged);
                leave.Add(new(dimension.ToString(), category, without, without - changed));
            }

        return new(weighting.Id, weighting.Label, weighting.Basis, weighting.Provenance, coverage,
            input.Gaps.Count, unobserved, 1.0 / scenarioWeights.Sum(w => w * w), scenarioWeights[0], scenarioWeights.Take(5).Sum(),
            changed <= 0 ? 0 : changedMassByScenario.Take(3).Sum() / changedMassByScenario.Sum(),
            kindShare, changed, Share(cells, g => g.FirstCandidateChanged && g.Kind != DifferenceKind.NotComparable),
            kindShare[DifferenceKind.Unexplained], kindShare[DifferenceKind.TechnicalError], breakdown, leave);
    }

    /// <summary>Counts of the gaps with no weighting at all: the exact original result, to compare with the weighted ones.</summary>
    public static IReadOnlyDictionary<DifferenceKind, int> Unweighted(ShadowWeightingInput input) =>
        Enum.GetValues<DifferenceKind>().ToDictionary(k => k, k => input.Gaps.Count(g => g.Kind == k));
}
