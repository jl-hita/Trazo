using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Trazo.UnitTests.Planning.Baseline;

/// <summary>
/// How one indicator of one profile (in one kind of run and phase) moved across its seeds. Any seed that gets worse is kept
/// visible: a profile that improves in some seeds and worsens in others is "mixed", never netted out.
/// </summary>
internal sealed record MetricChange(
    string Profile, string Group, string Kind, string Phase, string Metric, string Verdict, int SeedsBetterOrUp, int SeedsWorseOrDown,
    decimal Before, decimal After);

internal sealed record ProfileVerdict(
    string Profile, string Group, string Kind, string Phase, string Verdict, List<string> Better, List<string> Worse, bool RoutineChanged);

internal sealed record BaselineComparison(
    List<MetricChange> Changes, List<ProfileVerdict> Profiles, List<string> OnlyBefore, List<string> OnlyAfter,
    List<string> NoLongerSelected, List<string> NewlySelected)
{
    public const string Improved = "improved";
    public const string Worsened = "worsened";
    public const string Mixed = "mixed";
    public const string Same = "same";
    /// <summary>Something changed that has no better or worse reading.</summary>
    public const string Changed = "changed";
}

internal static class BaselineComparer
{
    public static BaselineComparison Compare(BaselineSnapshot before, BaselineSnapshot after)
    {
        var profiles = before.Profiles.Concat(after.Profiles).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        var oldRuns = before.Runs.ToDictionary(r => r.Key);
        var newRuns = after.Runs.ToDictionary(r => r.Key);
        var shared = oldRuns.Keys.Where(newRuns.ContainsKey).Order(StringComparer.Ordinal).ToList();

        var changes = new List<MetricChange>();
        var verdicts = new List<ProfileVerdict>();
        foreach (var group in shared.GroupBy(k => (oldRuns[k].Profile, oldRuns[k].Kind, oldRuns[k].Phase)))
        {
            var profile = profiles[group.Key.Profile];
            var pairs = group.Select(key => (
                Before: Metrics(oldRuns[key], profile, before, before, oldRuns),
                After: Metrics(newRuns[key], profile, after, before, newRuns),
                RoutineChanged: Routine(oldRuns[key]) != Routine(newRuns[key]))).ToList();
            var better = new List<string>();
            var worse = new List<string>();
            var neutral = false;
            foreach (var metric in pairs.SelectMany(p => p.Before.Keys.Concat(p.After.Keys)).Distinct().Order(StringComparer.Ordinal))
            {
                var direction = BaselineMetrics.DirectionOf(metric);
                var sign = direction == MetricDirection.LowerIsBetter ? -1 : 1;
                // An indicator absent on one side (a failed generation) is not compared; the failure itself is an indicator.
                var values = pairs.Where(p => p.Before.ContainsKey(metric) && p.After.ContainsKey(metric))
                    .Select(p => (Old: p.Before[metric], New: p.After[metric])).ToList();
                var up = values.Count(v => (v.New - v.Old) * sign > 0);
                var down = values.Count(v => (v.New - v.Old) * sign < 0);
                if (up == 0 && down == 0) continue;
                string verdict;
                if (up > 0 && down > 0) verdict = BaselineComparison.Mixed;
                else if (direction == MetricDirection.Neutral) verdict = up > 0 ? "up" : "down";
                else verdict = up > 0 ? BaselineComparison.Improved : BaselineComparison.Worsened;
                changes.Add(new(profile.Id, profile.Group, group.Key.Kind, group.Key.Phase, metric, verdict, up, down,
                    Math.Round(values.Average(v => v.Old), 3), Math.Round(values.Average(v => v.New), 3)));
                if (direction == MetricDirection.Neutral) neutral = true;
                else
                {
                    if (up > 0) better.Add(metric);
                    if (down > 0) worse.Add(metric);
                }
            }
            var routine = pairs.Any(p => p.RoutineChanged);
            verdicts.Add(new(profile.Id, profile.Group, group.Key.Kind, group.Key.Phase,
                better.Count > 0 && worse.Count > 0 ? BaselineComparison.Mixed
                : worse.Count > 0 ? BaselineComparison.Worsened
                : better.Count > 0 ? BaselineComparison.Improved
                : routine || neutral ? BaselineComparison.Changed
                : BaselineComparison.Same,
                better, worse, routine));
        }

        var oldUsed = Used(before);
        var newUsed = Used(after);
        return new(changes, verdicts,
            oldRuns.Keys.Except(newRuns.Keys).Order(StringComparer.Ordinal).ToList(),
            newRuns.Keys.Except(oldRuns.Keys).Order(StringComparer.Ordinal).ToList(),
            oldUsed.Except(newUsed).Order(StringComparer.Ordinal).ToList(),
            newUsed.Except(oldUsed).Order(StringComparer.Ordinal).ToList());
    }

    private static HashSet<string> Used(BaselineSnapshot snapshot) => snapshot.Runs.Where(r => r.Kind == "plan")
        .SelectMany(r => r.Sessions).SelectMany(s => s.Exercises).Select(e => e.Id).ToHashSet();

    private static string Routine(BaselineRun run) => JsonSerializer.Serialize(new { run.Ok, run.Sessions }, BaselineSnapshot.Json);

    private static SortedDictionary<string, decimal> Metrics(
        BaselineRun run, BaselineProfile profile, BaselineSnapshot own, BaselineSnapshot reference,
        IReadOnlyDictionary<string, BaselineRun> runs)
    {
        var twin = profile.TwinId is { } id && run.Kind is "plan" or "sequence"
            ? runs.GetValueOrDefault($"{run.Kind}#{id}#{run.Phase}#{run.Seed}")
            : null;
        // An exercise the reference does not know (added since) is counted with its own coefficients.
        var coefficients = own == reference ? own.Catalog : own.Catalog.ToDictionary(
            p => p.Key, p => reference.Catalog.GetValueOrDefault(p.Key) ?? p.Value);
        return BaselineMetrics.Of(run, profile, own.Catalog, coefficients, twin);
    }

    // ---------------------------------------------------------------- reports

    private static string Number(decimal value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Writes the summary and the full lists. There is deliberately no overall score.</summary>
    public static void Write(BaselineComparison comparison, BaselineSnapshot before, BaselineSnapshot after, string folder)
    {
        Directory.CreateDirectory(folder);
        var text = new StringBuilder("# Engine baseline comparison\n\n");
        string Describe(BaselineSnapshot s) => s.Manifest is { } m
            ? $"engine {m.EngineVersion}, commit {m.Commit}{(m.CommitHasLocalChanges ? " (with local changes)" : "")}, catalog {m.CatalogSha256[..12]}, matrix {m.MatrixVersion}"
            : "not archived";
        text.Append($"- Before: {Describe(before)}\n- After: {Describe(after)}\n");
        text.Append($"- Runs only before: {comparison.OnlyBefore.Count}; only after: {comparison.OnlyAfter.Count}\n");
        text.Append($"- Exercises no longer selected: {string.Join(", ", comparison.NoLongerSelected.DefaultIfEmpty("none"))}\n");
        text.Append($"- Exercises newly selected: {string.Join(", ", comparison.NewlySelected.DefaultIfEmpty("none"))}\n\n");
        text.Append("Indicators are informative. There is no overall score: improvements in one group never offset harm in another.\n\n");

        text.Append("## Profiles by verdict\n\nA profile counts once per kind of run and phase.\n\n| Group | Kind | Phase | Same | Changed (no direction) | Improved | Worsened | Mixed |\n|---|---|---|---|---|---|---|---|\n");
        foreach (var g in comparison.Profiles.GroupBy(p => (p.Group, p.Kind, p.Phase)).OrderBy(g => g.Key.ToString(), StringComparer.Ordinal))
        {
            int Count(string verdict) => g.Count(p => p.Verdict == verdict);
            text.Append($"| {g.Key.Group} | {g.Key.Kind} | {g.Key.Phase} | {Count(BaselineComparison.Same)} | {Count(BaselineComparison.Changed)} | {Count(BaselineComparison.Improved)} | {Count(BaselineComparison.Worsened)} | {Count(BaselineComparison.Mixed)} |\n");
        }

        void Table(string title, Func<MetricChange, bool> wanted)
        {
            text.Append($"\n## {title}\n\n| Indicator | Group | Kind | Phase | Verdict | Profiles |\n|---|---|---|---|---|---|\n");
            foreach (var g in comparison.Changes.Where(wanted).GroupBy(c => (c.Metric, c.Group, c.Kind, c.Phase, c.Verdict))
                         .OrderBy(g => g.Key.ToString(), StringComparer.Ordinal))
                text.Append($"| {g.Key.Metric} | {g.Key.Group} | {g.Key.Kind} | {g.Key.Phase} | {g.Key.Verdict} | {g.Count()} |\n");
        }
        Table("Worse (all of it, including mixed)",
            c => BaselineMetrics.DirectionOf(c.Metric) != MetricDirection.Neutral && c.Verdict is BaselineComparison.Worsened or BaselineComparison.Mixed);
        Table("Better", c => c.Verdict == BaselineComparison.Improved);
        Table("Changes without a better or worse reading", c => BaselineMetrics.DirectionOf(c.Metric) == MetricDirection.Neutral);
        File.WriteAllText(Path.Combine(folder, "comparison.md"), text.ToString());

        var csv = new StringBuilder("profile,group,kind,phase,metric,verdict,seeds_better_or_up,seeds_worse_or_down,before,after\n");
        foreach (var c in comparison.Changes)
            csv.Append($"{c.Profile},{c.Group},{c.Kind},{c.Phase},{c.Metric},{c.Verdict},{c.SeedsBetterOrUp},{c.SeedsWorseOrDown},{Number(c.Before)},{Number(c.After)}\n");
        File.WriteAllText(Path.Combine(folder, "changes.csv"), csv.ToString());

        var list = new StringBuilder("profile,group,kind,phase,verdict,routine_changed,better,worse\n");
        foreach (var p in comparison.Profiles)
            list.Append($"{p.Profile},{p.Group},{p.Kind},{p.Phase},{p.Verdict},{p.RoutineChanged},{string.Join(';', p.Better)},{string.Join(';', p.Worse)}\n");
        File.WriteAllText(Path.Combine(folder, "profiles.csv"), list.ToString());
    }

    /// <summary>The indicators of one snapshot, by group: how many runs, and the median and range of each.</summary>
    public static string Summary(BaselineSnapshot snapshot)
    {
        var profiles = snapshot.Profiles.ToDictionary(p => p.Id);
        var runs = snapshot.Runs.ToDictionary(r => r.Key);
        var rows = snapshot.Runs.Select(r => (Run: r, profiles[r.Profile].Group,
            Metrics: Metrics(r, profiles[r.Profile], snapshot, snapshot, runs))).ToList();
        var text = new StringBuilder("# Engine baseline\n\nInformative indicators; none is a target or an acceptance criterion.\n");
        foreach (var kind in rows.GroupBy(r => (r.Run.Kind, r.Run.Phase, r.Group)).OrderBy(g => g.Key.ToString(), StringComparer.Ordinal))
        {
            text.Append($"\n## {kind.Key.Kind} / {kind.Key.Phase} / {kind.Key.Group} ({kind.Count()} runs)\n\n| Indicator | Runs above 0 | Median | Min | Max |\n|---|---|---|---|---|\n");
            foreach (var metric in kind.SelectMany(r => r.Metrics.Keys).Distinct().Order(StringComparer.Ordinal))
            {
                var values = kind.Where(r => r.Metrics.ContainsKey(metric)).Select(r => r.Metrics[metric]).Order().ToList();
                var median = (values[(values.Count - 1) / 2] + values[values.Count / 2]) / 2m;
                text.Append($"| {metric} | {values.Count(v => v > 0)} | {Number(median)} | {Number(values[0])} | {Number(values[^1])} |\n");
            }
        }

        var plans = snapshot.Runs.Where(r => r.Kind == "plan").ToList();
        text.Append("\n## Dependence on the seed\n\n| Phase | Profiles whose exercises change with the seed | Profiles |\n|---|---|---|\n");
        foreach (var phase in plans.GroupBy(r => r.Phase).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var byProfile = phase.GroupBy(r => r.Profile).ToList();
            var dependent = byProfile.Count(g => g.Select(r => string.Join('/', r.Sessions.Select(s => string.Join(',', s.Exercises.Select(e => e.Id)))))
                .Distinct().Count() > 1);
            text.Append($"| {phase.Key} | {dependent} | {byProfile.Count} |\n");
        }
        var used = Used(snapshot);
        var never = snapshot.Catalog.Keys.Where(id => !used.Contains(id)).Order(StringComparer.Ordinal).ToList();
        text.Append($"\n## Exercises never selected ({never.Count} of {snapshot.Catalog.Count})\n\n{string.Join(", ", never)}\n");
        return text.ToString();
    }

    /// <summary>The routines of C01-C08 as they are today, with nothing that says who wrote them, for a later blind review.</summary>
    public static string BlindRoutines(BaselineSnapshot snapshot, int seed = 7)
    {
        var text = new StringBuilder("# Rutinas C01-C08\n");
        foreach (var run in snapshot.Runs.Where(r => r.Kind == "plan" && r.Phase == "accumulation" && r.Seed == seed
                     && snapshot.Profiles.Single(p => p.Id == r.Profile).Group == "cases").OrderBy(r => r.Profile, StringComparer.Ordinal))
        {
            text.Append($"\n## {run.Profile}\n");
            foreach (var session in run.Sessions.Where(s => s.Week == 3))
            {
                text.Append($"\n**{session.Title}** (unos {session.Minutes} min)\n\n| Ejercicio | Series | Repeticiones | RIR | Descanso | Aproximaciones |\n|---|---|---|---|---|---|\n");
                foreach (var e in session.Exercises)
                    text.Append($"| {snapshot.Catalog[e.Id].Name} | {e.Sets} | {e.Min}-{e.Max} | {(e.Rir is { } rir ? Number(rir) : "")} | {e.Rest} s | {e.Warmup} |\n");
            }
        }
        return text.ToString();
    }
}
