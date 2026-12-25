using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Trazo.UnitTests.EngineConfig.Sequential;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// Sensitivity of the plans to a change of ONE tenth in a relation (and in all the relations of a muscle), measured with the real generator on the 134 scenarios against the legacy set. It says where a tenth
/// matters to the engine and where the evidence could not tell it anyway; it approves nothing and reads no production data. The scale stays at eleven values: nothing here shows a recurring need for more.
/// </summary>
internal static class ProposalSensitivity
{
    internal sealed record Row(string Exercise, string Group, decimal Legacy, string Foundation, decimal? RangeWidth, int Exposed, (int Plans, int Selection)? Down, (int Plans, int Selection)? Up);

    private static string D(decimal v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    private static TrainingExerciseCandidate With(TrainingExerciseCandidate c, IReadOnlyDictionary<TrainingMuscleGroup, decimal> changed) =>
        c with { MuscleContributions = changed };

    private static (int Plans, int Selection) Measure(IReadOnlyList<SeqScenario> scenarios, IReadOnlyList<ProposalEvaluation.PlanFacts?> baseline,
        IReadOnlyCollection<TrainingExerciseCandidate> candidates, IReadOnlyDictionary<string, TrainingExerciseCandidate> byId)
    {
        int plans = 0, selection = 0;
        for (var i = 0; i < scenarios.Count; i++)
        {
            var facts = ProposalEvaluation.Facts(scenarios[i], candidates, byId);
            if ((facts?.Key ?? "none") != (baseline[i]?.Key ?? "none")) plans++;
            if ((facts?.ExerciseKey ?? "none") != (baseline[i]?.ExerciseKey ?? "none")) selection++;
        }
        return (plans, selection);
    }

    internal sealed record Context(IReadOnlyList<SeqScenario> Scenarios, IReadOnlyList<ProposalEvaluation.PlanFacts?> Baseline, IReadOnlyList<TrainingExerciseCandidate> Candidates,
        IReadOnlyDictionary<string, TrainingExerciseCandidate> ById, IReadOnlyList<RelationRecord> Records);

    internal static Context Prepare()
    {
        var (records, variants) = ProposalEvaluation.Load();
        var a = ProposalEvaluation.Build(variants[0]);
        var byId = a.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var scenarios = SeqRunner.Battery().ToList();
        return new Context(scenarios, scenarios.Select(s => ProposalEvaluation.Facts(s, a.Candidates, byId)).ToList(), a.Candidates.OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ToList(), byId, records);
    }

    internal static (int Plans, int Selection)? Shift(Context ctx, string exercise, IReadOnlyCollection<(string Group, decimal Value)> shifts)
    {
        // One exercise (or several, for a muscle) read with its relation(s) moved: the other candidates are the ones of A.
        var changed = ctx.Candidates.Select(c =>
        {
            var mine = shifts.Where(s => exercise == "*" || c.ExerciseId == exercise).ToList();
            if (c.MuscleContributions is null || mine.Count == 0) return c;
            var map = c.MuscleContributions.ToDictionary(p => p.Key, p => p.Value);
            foreach (var (group, value) in mine) if (Enum.TryParse<TrainingMuscleGroup>(group, out var g) && map.ContainsKey(g)) map[g] = value;
            return With(c, map);
        }).ToList();
        return Measure(ctx.Scenarios, ctx.Baseline, changed, changed.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal));
    }

    internal static Row RowOf(Context ctx, RelationRecord r)
    {
        var legacy = r.LegacyValue!.Value;
        (int, int)? down = legacy - 0.1m >= 0.1m ? Shift(ctx, r.ExerciseId, [(r.Group, legacy - 0.1m)]) : null;
        (int, int)? up = legacy + 0.1m <= 1.0m ? Shift(ctx, r.ExerciseId, [(r.Group, legacy + 0.1m)]) : null;
        var exposed = ctx.Baseline.Count(f => f is not null && f.Exercises.Any(e => e.ExerciseId == r.ExerciseId));
        return new Row(r.ExerciseId, r.Group, legacy, r.Foundation, r.PlausibleRange is { Length: 2 } p ? p[1] - p[0] : null, exposed, down, up);
    }

    internal static List<RelationRecord> Relations(Context ctx) => ctx.Records
        .Where(r => r.Status != nameof(RelationStatus.NotEvaluable) && r.LegacyValue is > 0m && ctx.ById.TryGetValue(r.ExerciseId, out var c) && c.MuscleContributions is not null
            && Enum.TryParse<TrainingMuscleGroup>(r.Group, out var g) && c.MuscleContributions.ContainsKey(g))
        .OrderBy(r => r.ExerciseId, StringComparer.Ordinal).ThenBy(r => r.Group, StringComparer.Ordinal).ToList();

    private static string Cell((int Plans, int Selection)? m) => m is { } x ? $"{x.Plans}/{x.Selection}" : "-";

    private static string RowText(Row r) =>
        $"{r.Exercise + "/" + r.Group,-52}{D(r.Legacy),7} {r.Foundation,-13}{(r.RangeWidth is { } w ? D(w) : "-"),6}{r.Exposed,8}{Cell(r.Down),9}{Cell(r.Up),9}";

    private static int Worst(Row r) => Math.Max(r.Down?.Plans ?? 0, r.Up?.Plans ?? 0);

    public static string Report(bool sample = false)
    {
        var ctx = Prepare();
        var relations = Relations(ctx);
        var rows = new ConcurrentBag<Row>();
        var selected = sample ? Sample(relations) : relations;
        Parallel.ForEach(selected, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, r => rows.Add(RowOf(ctx, r)));
        var ordered = rows.OrderBy(r => r.Exercise, StringComparer.Ordinal).ThenBy(r => r.Group, StringComparer.Ordinal).ToList();
        if (sample) return string.Join("\n", ordered.Select(RowText)) + "\n";

        var sb = new StringBuilder();
        sb.AppendLine("DECIMAL COEFFICIENT PROPOSAL: sensitivity to one tenth (real generator, 134 scenarios, against the legacy set; experimental, nothing approved)");
        sb.AppendLine($"relations measured={ordered.Count} (legacy value above zero, exercise planned by the engine); each is moved down and up by 0.1 where the result stays on the scale and above zero; the other relations stay at their legacy value");
        sb.AppendLine("columns: legacy value, foundation, width of the plausible range, scenarios (of 134) whose plan contains the exercise, plans that change when the value goes down / up (plans/selection of exercises changed)");
        sb.AppendLine();
        sb.AppendLine($"{"relation",-52}{"legacy",7} {"foundation",-13}{"range",6}{"exposed",8}{"-0.1",9}{"+0.1",9}");
        foreach (var r in ordered) sb.AppendLine(RowText(r));
        sb.AppendLine();

        string Bucket(Row r) => Worst(r) switch { 0 => "0 plans", <= 5 => "1 to 5", <= 20 => "6 to 20", _ => "more than 20" };
        sb.AppendLine("DISTRIBUTION (worst direction, plans of 134 that change)");
        sb.AppendLine($"{"effect",-16}{"sufficient foundation",24}{"below the threshold",22}");
        foreach (var b in new[] { "0 plans", "1 to 5", "6 to 20", "more than 20" })
            sb.AppendLine($"{b,-16}{ordered.Count(r => Bucket(r) == b && r.Foundation is "Solid" or "Reasonable"),24}{ordered.Count(r => Bucket(r) == b && r.Foundation is not ("Solid" or "Reasonable")),22}");
        sb.AppendLine();
        sb.AppendLine("MOST SENSITIVE RELATIONS (plans of 134 changed by one tenth)");
        foreach (var r in ordered.OrderByDescending(Worst).ThenBy(r => r.Exercise, StringComparer.Ordinal).ThenBy(r => r.Group, StringComparer.Ordinal).Take(15)) sb.AppendLine(RowText(r));
        sb.AppendLine();
        var disproportion = ordered.Where(r => Worst(r) > 20 && r.Foundation is not ("Solid" or "Reasonable")).ToList();
        sb.AppendLine($"DISPROPORTIONATE: relations whose tenth moves more than 20 plans although the foundation is below the threshold: {disproportion.Count}");
        foreach (var r in disproportion.OrderByDescending(Worst).ThenBy(r => r.Exercise, StringComparer.Ordinal).Take(15)) sb.AppendLine(RowText(r));
        var littleUse = ordered.Where(r => r.Foundation is "Solid" or "Reasonable" && r.RangeWidth is >= 0.3m && Worst(r) > 0).ToList();
        sb.AppendLine();
        sb.AppendLine($"A DECIMAL THE EVIDENCE CANNOT RESOLVE: sufficiently founded relations whose plausible range is 0.3 or wider and whose tenth does move plans: {littleUse.Count}");
        foreach (var r in littleUse.OrderByDescending(Worst).ThenBy(r => r.Exercise, StringComparer.Ordinal).Take(15)) sb.AppendLine(RowText(r));
        var idle = ordered.Where(r => Worst(r) == 0).ToList();
        sb.AppendLine();
        sb.AppendLine($"WHERE A TENTH BARELY MATTERS: {idle.Count} of {ordered.Count} relations move no plan in either direction; {idle.Count(r => r.Exposed == 0)} of them because no plan of the 134 contains the exercise, {idle.Count(r => r.Exposed > 0)} although plans contain it (the counting absorbs the tenth).");
        sb.AppendLine();

        sb.AppendLine("MUSCLE BY MUSCLE (every relation of the muscle moved by one tenth at once; plans of 134 that change / selection changed)");
        sb.AppendLine($"{"muscle",-16}{"relations",10}{"-0.1",10}{"+0.1",10}");
        var byMuscle = ordered.GroupBy(r => r.Group).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
        var groupRows = new ConcurrentDictionary<string, ((int, int)? Down, (int, int)? Up)>();
        Parallel.ForEach(byMuscle, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, g =>
        {
            (int, int)? Run(int sign)
            {
                var shifts = g.Where(r => sign < 0 ? r.Legacy - 0.1m >= 0.1m : r.Legacy + 0.1m <= 1.0m).Select(r => (r.Exercise, r.Group, Value: r.Legacy + sign * 0.1m)).ToList();
                if (shifts.Count == 0) return null;
                var changed = ctx.Candidates.Select(c =>
                {
                    var mine = shifts.Where(s => s.Exercise == c.ExerciseId).ToList();
                    if (c.MuscleContributions is null || mine.Count == 0) return c;
                    var map = c.MuscleContributions.ToDictionary(p => p.Key, p => p.Value);
                    foreach (var s in mine) map[Enum.Parse<TrainingMuscleGroup>(s.Group)] = s.Value;
                    return With(c, map);
                }).ToList();
                return Measure(ctx.Scenarios, ctx.Baseline, changed, changed.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal));
            }
            groupRows[g.Key] = (Run(-1), Run(1));
        });
        foreach (var g in byMuscle) sb.AppendLine($"{g.Key,-16}{g.Count(),10}{Cell(groupRows[g.Key].Down),10}{Cell(groupRows[g.Key].Up),10}");
        sb.AppendLine();
        sb.AppendLine("reading: the engine counts sets in proportion to the value and compares it with a few thresholds (0.5 for a superset or a glute-only hinge, 1.0 for a full hamstring hinge, 0.7 for a principal role); a tenth that crosses none of them only shifts the volume, which the 20 % plan ceilings and the rounding of sets often absorb.");
        sb.AppendLine("A relation that moves many plans although its foundation is below the threshold is where the engine needs better information before a tenth is trusted; a relation whose plausible range is wide is where one decimal promises more precision than the evidence has. The scale stays at eleven values: no relation shows a need for a finer one.");
        sb.AppendLine("Limits: a simulation of the selector and of the counting on synthetic scenarios; a plan that changes is not a plan that improves; nothing here is an approval.");
        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }

    /// <summary>First, middle and last relation of the list: a cheap check that the committed report still says what the code says.</summary>
    internal static List<RelationRecord> Sample(List<RelationRecord> relations) => [relations[0], relations[relations.Count / 3], relations[relations.Count / 2], relations[^1]];
}

public sealed class ProposalSensitivityTests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "proposal", "SENSITIVITY.txt");

    [Fact]
    public void TheCommittedReportStillSaysWhatTheCodeSaysForASampleOfRelations()
    {
        // The full report takes minutes; CI recomputes four relations and compares them with the committed lines. TRAZO_SENSITIVITY_VERIFY=1 recomputes everything.
        if (Environment.GetEnvironmentVariable("TRAZO_SENSITIVITY_WRITE") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path_)!);
            File.WriteAllText(Path_, ProposalSensitivity.Report());
            return;
        }
        var other = Environment.GetEnvironmentVariable("TRAZO_SENSITIVITY_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, ProposalSensitivity.Report()); return; }
        var committed = File.ReadAllText(Path_).ReplaceLineEndings("\n");
        if (Environment.GetEnvironmentVariable("TRAZO_SENSITIVITY_VERIFY") == "1") { Assert.Equal(ProposalSensitivity.Report(), committed); return; }
        foreach (var line in ProposalSensitivity.Report(sample: true).Split('\n', StringSplitOptions.RemoveEmptyEntries))
            Assert.Contains(line + "\n", committed);
    }

    [Fact]
    public void MeasuringInParallelGivesTheSameRowsAsMeasuringOneByOne()
    {
        var ctx = ProposalSensitivity.Prepare();
        var picks = ProposalSensitivity.Relations(ctx).Where(r => r.ExerciseId is "seated-dumbbell-lateral-raise" or "dumbbell-romanian-deadlift").Take(2).ToList();
        Assert.Equal(2, picks.Count);
        var sequential = picks.Select(r => ProposalSensitivity.RowOf(ctx, r)).ToList();
        var parallel = new System.Collections.Concurrent.ConcurrentBag<ProposalSensitivity.Row>();
        Parallel.ForEach(picks, new ParallelOptions { MaxDegreeOfParallelism = 2 }, r => parallel.Add(ProposalSensitivity.RowOf(ctx, r)));
        Assert.Equal(sequential.OrderBy(r => r.Exercise, StringComparer.Ordinal).ThenBy(r => r.Group, StringComparer.Ordinal), parallel.OrderBy(r => r.Exercise, StringComparer.Ordinal).ThenBy(r => r.Group, StringComparer.Ordinal));
    }

    [Fact]
    public void AMeasuredRelationNeverChangesAPlanItIsNotIn()
    {
        var ctx = ProposalSensitivity.Prepare();
        var relation = ProposalSensitivity.Relations(ctx).First(r => ctx.Baseline.All(f => f is null || f.Exercises.All(e => e.ExerciseId != r.ExerciseId)));
        var row = ProposalSensitivity.RowOf(ctx, relation);
        Assert.Equal(0, row.Exposed);
        Assert.Equal(0, row.Down?.Plans ?? 0);
        Assert.Equal(0, row.Up?.Plans ?? 0);
    }
}
