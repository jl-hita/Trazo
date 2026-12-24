using System.Security.Cryptography;
using System.Text;
using Trazo.Application.Planning;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.Sequential;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// Review of V-X on the one world that exercises it: the 187 relations that the #429 study writes as 0.1 in the set while no catalog list names them ("Z set only").
/// Per relation: whether the engine reads it now, and if not, why. Per world pair: whether 'Z set only' (set only) and 'ZC set and list' (set and lists) give the same plan in every scenario.
/// Hypothetical values are placeholders, never proposals. Nothing here touches a database, a sealed set or a configuration.
/// </summary>
internal static class VxReviewEvaluation
{
    public static string Report()
    {
        var worlds = DecimalContributionStudy.Worlds();
        var a = worlds.Single(w => w.Name == "A current");
        var z = worlds.Single(w => w.Name == "Z set only");
        var zc = worlds.Single(w => w.Name == "ZC set and list");
        var scenarios = SeqRunner.Battery().ToList();
        var sb = new StringBuilder();
        sb.AppendLine("V-X REVIEW: the 187 relations of 'Z set only' (hypothetical 0.1 in the set, no catalog list names them)");
        sb.AppendLine();

        var candidates = z.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var skipped = ExerciseCandidateMapper.MapCatalogFacts(z.Items).Skipped.ToDictionary(s => s.ExerciseId, s => s.Reason, StringComparer.Ordinal);
        var aItems = a.Items.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var relations = new List<(string Exercise, string Muscle, bool Read, string Why)>();
        foreach (var item in z.Items)
            foreach (var (muscle, value) in item.MuscleContributions.OrderBy(c => c.Key, StringComparer.Ordinal))
                if (value > 0m && aItems[item.Id].MuscleContributions.GetValueOrDefault(muscle) == 0m)
                {
                    if (candidates.TryGetValue(item.Id, out var candidate))
                    {
                        var read = Enum.TryParse<TrainingMuscleGroup>(muscle, out var group) && candidate.Contributions().GetValueOrDefault(group) == value;
                        relations.Add((item.Id, muscle, read, read ? "read" : "the muscle name is not in the engine vocabulary"));
                    }
                    else relations.Add((item.Id, muscle, false, "the exercise is not a candidate: " + (skipped.GetValueOrDefault(item.Id) ?? "unknown")));
                }
        sb.AppendLine($"relations written above zero in the set that were 0 in set 1: {relations.Count}");
        sb.AppendLine($"  read by the engine with V-X: {relations.Count(r => r.Read)}");
        sb.AppendLine($"  not read: {relations.Count(r => !r.Read)}");
        foreach (var group in relations.Where(r => !r.Read).GroupBy(r => r.Why).OrderBy(g => g.Key, StringComparer.Ordinal))
            sb.AppendLine($"    {group.Count(),3}  {group.Key}  [{string.Join(", ", group.Select(r => r.Exercise + "/" + r.Muscle))}]");
        sb.AppendLine("  before V-X the engine read 0 of the relations no list names (the lists decided which muscle took part); the relations the lists did name are not in this count because they were already read.");
        sb.AppendLine();
        sb.AppendLine("by muscle (relations read with V-X):");
        foreach (var g in relations.Where(r => r.Read).GroupBy(r => r.Muscle).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal))
            sb.AppendLine($"  {g.Key,-16}{g.Count(),4}");
        sb.AppendLine();

        // Consumers: what each one reads now. The role and the clinical areas read the lists and so do not move; the quantity and the participation read the set.
        int perExerciseMoved = z.Candidates.Count(c => c.Contributions().Count != a.Candidates.Single(x => x.ExerciseId == c.ExerciseId).Contributions().Count);
        decimal volumeA = a.Candidates.Sum(c => c.Contributions().Values.Sum());
        decimal volumeZ = z.Candidates.Sum(c => c.Contributions().Values.Sum());
        sb.AppendLine("consumers (candidate exercises, per set of each exercise):");
        sb.AppendLine($"  exercises whose counted muscles change (participation, quantity, feedback by muscle, selection breadth): {perExerciseMoved} of {z.Candidates.Count}");
        sb.AppendLine($"  sum over exercises of the contribution of one set: A={volumeA.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} Z={volumeZ.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}");
        int roleMoved = z.Candidates.Count(c => !c.PrimaryMuscleGroups.SequenceEqual(a.Candidates.Single(x => x.ExerciseId == c.ExerciseId).PrimaryMuscleGroups));
        sb.AppendLine($"  exercises whose primary list (the role) changes: {roleMoved} (the role is read from the list and never from a coefficient)");
        int effMoved = z.Candidates.Count(c => !(c.EffectiveSecondaryMuscleGroups ?? []).SequenceEqual(a.Candidates.Single(x => x.ExerciseId == c.ExerciseId).EffectiveSecondaryMuscleGroups ?? []));
        sb.AppendLine($"  exercises whose effective-secondary list changes in 'Z set only' (the list is not what V-X reads): {effMoved}; in 'ZC set and list': {zc.Candidates.Count(c => !(c.EffectiveSecondaryMuscleGroups ?? []).SequenceEqual(a.Candidates.Single(x => x.ExerciseId == c.ExerciseId).EffectiveSecondaryMuscleGroups ?? []))}");
        sb.AppendLine("  consumers that read the lists on purpose (role or classification, not participation): slots of the selection, primary muscle role, limitation areas, quality-analyzer raw counts, stored stimulus of old prescriptions.");
        sb.AppendLine("  consumers that read the quantity or the participation of the set: volume allocator, weekly balance, recovery, load metrics, progress statistics, muscle feedback, selection breadth.");
        sb.AppendLine();

        // Plans.
        int zVsZc = 0, aVsZ = 0, aVsZexercises = 0, setsOnly = 0, unexplained = 0;
        foreach (var scenario in scenarios)
        {
            var planA = DecimalContributionStudy.Generate(scenario, a.Candidates);
            var planZ = DecimalContributionStudy.Generate(scenario, z.Candidates);
            var planZc = DecimalContributionStudy.Generate(scenario, zc.Candidates);
            if ((planZ?.Key ?? "none") != (planZc?.Key ?? "none")) { zVsZc++; unexplained++; }
            if ((planA?.Key ?? "none") != (planZ?.Key ?? "none"))
            {
                aVsZ++;
                if ((planA?.ExerciseKey ?? "none") != (planZ?.ExerciseKey ?? "none")) aVsZexercises++; else setsOnly++;
            }
        }
        sb.AppendLine($"plans: scenarios={scenarios.Count}");
        sb.AppendLine($"  'Z set only' differs from 'A current': {aVsZ} (selection of exercises changes in {aVsZexercises}; only the number of sets in {setsOnly})");
        sb.AppendLine($"  'Z set only' differs from 'ZC set and list' (the same relations declared in the lists too): {zVsZc}");
        sb.AppendLine($"  unexplained differences (a plan that moves although its relations are all read the same way as in ZC): {unexplained}");
        sb.AppendLine("reading: V-X makes the set and the lists agree on participation, so the same 187 relations give the same plan whether or not the catalog lists follow. That more muscles are covered is a property of the hypothetical values, not evidence of more hypertrophy.");
        sb.AppendLine("Limits: a simulation of the selector and of the counting on synthetic scenarios; the 0.1 values are placeholders chosen to exercise the code and are not proposals.");
        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }
}

public sealed class VxReviewEvaluationTests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "review", "EVALUATION-VX-RELATIONS.txt");

    [Fact]
    public void TheEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var first = VxReviewEvaluation.Report();
        var other = Environment.GetEnvironmentVariable("TRAZO_REVIEW_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_REVIEW_WRITE") == "1") { Directory.CreateDirectory(Path.GetDirectoryName(Path_)!); File.WriteAllText(Path_, first); return; }
        Assert.True(File.Exists(Path_), "EVALUATION-VX-RELATIONS.txt is missing: run once with TRAZO_REVIEW_WRITE=1");
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void NoPlanMovesForAReasonOtherThanTheRelationsTheSetStates()
    {
        Assert.Contains("unexplained differences (a plan that moves although its relations are all read the same way as in ZC): 0", VxReviewEvaluation.Report());
    }
}
