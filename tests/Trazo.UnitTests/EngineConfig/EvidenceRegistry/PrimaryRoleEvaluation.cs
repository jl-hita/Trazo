using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Training;
using Trazo.UnitTests.EngineConfig.F9;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.EvidenceRegistry;

/// <summary>
/// F12.6 evaluation of the primary-muscle role over the whole catalog: by group, by exercise, by participation class, against the reading the engine had before (a coefficient of exactly 1.0),
/// and with isolated decimal scenarios. Deterministic: ordinal order everywhere, no dates, no paths, no environment; the last line is the SHA-256 of everything above it. It reports and
/// classifies; it corrects nothing and recommends no coefficient.
/// </summary>
internal static class PrimaryRoleEvaluation
{
    private static string N(decimal v) => v.ToString("0.0#", CultureInfo.InvariantCulture);
    private static readonly string[] Classes = EvidenceRegistryData.Classes;

    /// <summary>The band of coefficients a class allows (the F12.3 bands); null when the class says nothing about a value.</summary>
    internal static (decimal Low, decimal High)? Band(string cls) => cls switch
    {
        "Principal" => (0.7m, 1.0m), "RelevantSynergist" => (0.5m, 0.6m), "Marginal" => (0.1m, 0.4m), "NotInvolved" => (0m, 0m), _ => null
    };

    /// <summary>Why a class and a coefficient disagree, in the categories the owner asked for. No disagreement is repaired here.</summary>
    internal static string Classify(RegistryInference inf)
    {
        if (inf.Class == "Unknown") return "InferencePending";
        if (inf.Foundation is "Weak" or "Insufficient") return "EvidenceInsufficient";
        return "ReviewNeeded(catalog error or justified exception)";
    }

    public static string Report(EvidenceRegistryData reg)
    {
        var all = RealCatalog.AllItems().OrderBy(i => i.Id, StringComparer.Ordinal).ToList();
        var active = all.Where(i => i.IsActive).ToList();
        var catalog = F9ContentTests.CatalogOf;   // active entries with their primary list
        var contributions = F9ContentTests.Contributions;
        var role = PrimaryMuscleRole.OfCatalog(contributions, catalog);
        var infer = reg.Inferences.Where(i => i.CatalogStatus == "InCatalog").ToDictionary(i => (i.ExerciseId, i.Group));
        var sb = new StringBuilder();
        void L(string text = "") => sb.Append(text).Append('\n');

        L("F12.6 PRIMARY-ROLE EVALUATION v1 (research; catalog, set 1 and registry as committed; nothing is applied, approved or activated)");
        L($"registry-version={reg.Manifest.RegistryVersion} rule={PriorityCandidateRules.RuleVersion} engine={Trazo.Application.EngineConfig.EngineConfigManifest.LegacyEngineVersion}");
        L($"catalog-identity={ObjectiveCatalogIdentity.Of(catalog)}");
        L($"contribution-set={contributions.Hash()}");
        L($"candidate-set={PriorityCandidateFixture.Set.Hash()}");
        var relations = all.Sum(i => i.MuscleContributions.Count);
        var groups = all.SelectMany(i => i.MuscleContributions.Keys).Distinct(StringComparer.Ordinal).OrderBy(g => g, StringComparer.Ordinal).ToList();
        L($"exercises={all.Count} active={active.Count} inactive={all.Count - active.Count} relations={relations} muscle-groups={groups.Count}");
        L();

        // 1. Against the reading before F12.6.
        var differences = new List<string>();
        foreach (var (id, found) in role.OrderBy(r => r.Key, StringComparer.Ordinal))
        {
            var before = contributions.Exercises[id].Where(c => c.Value == 1m).Select(c => c.Key).OrderBy(g => g, StringComparer.Ordinal).ToArray();
            if (!before.SequenceEqual(found)) differences.Add($"{id}: before=[{string.Join(',', before)}] now=[{string.Join(',', found)}]");
        }
        L("1. SET 1: primary groups under the reading before F12.6 (coefficient exactly 1.0) and under the role semantics");
        L($"   active exercises compared={role.Count} primary relations before={role.Sum(r => contributions.Exercises[r.Key].Count(c => c.Value == 1m))} now={role.Sum(r => r.Value.Count)} differences={differences.Count}");
        foreach (var d in differences) L("   DIFF " + d);
        L($"   consistency problems of the role against set 1 (V-O10)={PrimaryMuscleRole.Consistency(contributions, catalog).Count}");
        L();

        // 2. By group.
        L("2. BY MUSCLE GROUP (relations are catalog relations of ACTIVE exercises; registry columns use the inference of each relation)");
        L("   group | primary-exercises | positive-relations | coefficients(0.5/1.0/other) | classes P/S/M/N/U | foundation solid+reasonable / weak+insufficient | no-evidence-located | primary-changes-vs-1.0");
        foreach (var g in groups)
        {
            var rel = active.Where(i => i.MuscleContributions.ContainsKey(g)).Select(i => (i, v: i.MuscleContributions[g])).ToList();
            var primaryN = role.Count(r => r.Value.Contains(g));
            var positive = rel.Count(r => r.v > 0m);
            var infs = rel.Select(r => infer.GetValueOrDefault((r.i.Id, g))).Where(x => x is not null).Select(x => x!).ToList();
            var cls = Classes.Select(c => infs.Count(x => x.Class == c)).ToArray();
            var strong = infs.Count(x => x.Foundation is "Solid" or "Reasonable");
            var weak = infs.Count(x => x.Foundation is "Weak" or "Insufficient");
            var missing = infs.Count(x => x.EvidenceState == "AbsentNotLocated");
            var changed = role.Count(r => r.Value.Contains(g) != (contributions.Exercises[r.Key].GetValueOrDefault(g) == 1m));
            var note = primaryN <= 3 ? "  [reduced primary coverage]" : positive >= 3 * Math.Max(1, primaryN) ? "  [many quantitative relations, few primary]" : "";
            L($"   {g} | {primaryN} | {positive} | {rel.Count(r => r.v == 0.5m)}/{rel.Count(r => r.v == 1m)}/{rel.Count(r => r.v > 0m && r.v != 0.5m && r.v != 1m)} | {string.Join('/', cls)} | {strong} / {weak} | {missing} | {changed}{note}");
        }
        L("   Primary coverage is the number of exercises that declare the group primary: it is not volume and not the direct coverage of the selector. A reduced count is information, not a recommendation to change a coefficient.");
        L();

        // 3. By participation class.
        L("3. BY PARTICIPATION CLASS (registry class of each relation of the catalog; Unknown keeps its hint and is never read as zero)");
        var inCat = reg.Inferences.Where(i => i.CatalogStatus == "InCatalog" && all.Any(a => a.Id == i.ExerciseId)).OrderBy(i => i.Id, StringComparer.Ordinal).ToList();
        var contradictions = new List<(RegistryInference Inf, decimal Value, bool Primary, string Why)>();
        foreach (var c in Classes)
        {
            var set = inCat.Where(i => i.Class == c).ToList();
            var values = set.Select(i => all.First(a => a.Id == i.ExerciseId).MuscleContributions.GetValueOrDefault(i.Group, -1m)).ToList();
            var dist = string.Join(' ', values.GroupBy(v => v).OrderBy(v => v.Key).Select(v => $"{(v.Key < 0 ? "none" : N(v.Key))}x{v.Count()}"));
            L($"   {c}: relations={set.Count} coefficients=[{dist}] foundation S/R/W/I={string.Join('/', new[] { "Solid", "Reasonable", "Weak", "Insufficient" }.Select(f => set.Count(i => i.Foundation == f)))} evidence-state={string.Join(' ', set.GroupBy(i => i.EvidenceState).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}x{g.Count()}"))} read-differently-without-1.0={set.Count(i => role.TryGetValue(i.ExerciseId, out var p) && p.Contains(i.Group) != (contributions.Exercises[i.ExerciseId].GetValueOrDefault(i.Group) == 1m))}");
        }
        foreach (var inf in inCat)
        {
            var item = all.First(a => a.Id == inf.ExerciseId);
            if (!item.MuscleContributions.TryGetValue(inf.Group, out var v)) continue;
            var primary = item.PrimaryMuscles.Contains(inf.Group);
            var band = Band(inf.Class);
            string? why = null;
            if (band is { } b && (v < b.Low || v > b.High)) why = $"coefficient {N(v)} outside the {inf.Class} band";
            else if (inf.Class == "Principal" && !primary) why = "Principal but not declared primary";
            else if (inf.Class is "Marginal" or "NotInvolved" && primary && v > 0m) why = $"{inf.Class} but declared primary";
            if (why is not null) contradictions.Add((inf, v, primary, why));
        }
        L($"   Principal may take less than 1.0 (bands: Principal 0.7-1.0, Synergist 0.5-0.6, Marginal 0.1-0.4, NotInvolved 0.0); a synergist never becomes primary by value; Unknown is not NotInvolved.");
        L($"   Unknown relations holding a coefficient of exactly 0 in the catalog={inCat.Count(i => i.Class == "Unknown" && all.First(a => a.Id == i.ExerciseId).MuscleContributions.GetValueOrDefault(i.Group, -1m) == 0m)} (kept as legacy; this evaluation assigns none)");
        L($"   NotInvolved relations whose evidence state is AbsentNotLocated={inCat.Count(i => i.Class == "NotInvolved" && i.EvidenceState == "AbsentNotLocated")} (absence of evidence is never read as absence of participation)");
        L($"   contradictions between class and catalog value/role={contradictions.Count}: " + string.Join(", ", contradictions.GroupBy(c => Classify(c.Inf)).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}={g.Count()}")));
        foreach (var c in contradictions.Where(c => Classify(c.Inf).StartsWith("ReviewNeeded", StringComparison.Ordinal))) L($"   REVIEW {c.Inf.ExerciseId}/{c.Inf.Group}: {c.Why} (foundation {c.Inf.Foundation}, class {c.Inf.Class})");
        L("   Contradictions are classified, never corrected here. Implementation errors (a role that disagrees with set 1) are the differences of section 1.");
        L();

        // 4. By exercise.
        L("4. BY EXERCISE (active and inactive; primary = role under the catalog list; relations as group=coefficient[class/foundation/evidence-state])");
        foreach (var i in all)
        {
            var parts = i.MuscleContributions.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c =>
            {
                var inf = infer.GetValueOrDefault((i.Id, c.Key));
                return $"{c.Key}={N(c.Value)}" + (inf is null ? "[no-inference]" : $"[{inf.Class}/{inf.Foundation}/{inf.EvidenceState}]");
            });
            var primary = i.IsActive ? string.Join(',', role[i.Id]) : "(inactive: not selectable)";
            L($"   {i.Id} | {i.NameEn} | declared=[{string.Join(',', i.PrimaryMuscles.OrderBy(x => x, StringComparer.Ordinal))}] | role={primary} | {string.Join(' ', parts)}");
        }
        L();

        // 5. Structural checks.
        L("5. CHECKS");
        var ids = all.Select(i => i.Id).ToList();
        var noRelation = all.SelectMany(i => i.PrimaryMuscles.Where(m => !i.MuscleContributions.ContainsKey(m)).Select(m => $"{i.Id}/{m}")).ToList();
        var noPrimary = all.Where(i => i.PrimaryMuscles.Length == 0).Select(i => i.Id).ToList();
        var noRole = active.Where(i => role[i.Id].Count == 0).Select(i => i.Id).ToList();
        var orphanInf = reg.Inferences.Where(i => i.CatalogStatus == "InCatalog" && !ids.Contains(i.ExerciseId)).Select(i => i.Id).ToList();
        var orphanEv = reg.Evidence.Where(e => reg.Sources.All(s => s.Id != e.SourceId) || reg.Inferences.All(i => !i.EvidenceIds.Contains(e.Id))).Select(e => e.Id).ToList();
        var cells = PriorityCandidateFixture.Set.Hypertrophy.Select(c => c.ExerciseId).Distinct().ToList();
        var inactiveInCells = cells.Where(c => all.Any(a => a.Id == c && !a.IsActive)).ToList();
        L($"   duplicate exercise ids={ids.Count - ids.Distinct().Count()}  primary muscles without a relation={noRelation.Count}  exercises declaring no primary muscle={noPrimary.Count} [{string.Join(',', noPrimary)}]");
        L($"   active exercises whose role is empty={noRole.Count} [{string.Join(',', noRole)}] (cardio is the one pattern whose primary muscles may count nothing)");
        L($"   inferences of catalog relations whose exercise is not in the catalog={orphanInf.Count}  evidence links without source or inference={orphanEv.Count}");
        L($"   inactive exercises with a cell in set 1={inactiveInCells.Count}; inactive exercises in the role map={all.Count(i => !i.IsActive && role.ContainsKey(i.Id))} (inactive exercises are never selectable) [{string.Join(',', all.Where(i => !i.IsActive).Select(i => i.Id))}]");
        var synPrimary = inCat.Where(i => i.Class == "RelevantSynergist" && role.TryGetValue(i.ExerciseId, out var p) && p.Contains(i.Group)).ToList();
        var synPrimaryBefore = synPrimary.Count(i => contributions.Exercises[i.ExerciseId].GetValueOrDefault(i.Group) == 1m);
        L($"   relations the registry classes RelevantSynergist that the catalog declares primary={synPrimary.Count} (also primary under the reading before F12.6={synPrimaryBefore}; foundation solid or reasonable={synPrimary.Count(i => i.Foundation is "Solid" or "Reasonable")}): catalog-versus-registry contradictions listed in section 3, not created by the role semantics and not repaired here");
        L($"   inference of a catalog relation whose exercise is not in the catalog: [{string.Join(',', orphanInf)}]");
        L();

        // 6. Isolated decimal scenarios.
        L("6. DECIMAL SCENARIOS (isolated fixtures; set 1 is not touched). Role from the list, coefficient kept as the quantity, validator and role/size observation shown");
        foreach (var (name, cls, value, listed) in Scenarios)
        {
            var set = new ContributionSetContent(new Dictionary<string, IReadOnlyDictionary<string, decimal>> { ["x"] = new Dictionary<string, decimal> { ["Chest"] = value } });
            var entry = new Dictionary<string, CatalogEntry> { ["x"] = new("Push", true, 0, listed ? ["Chest"] : ["Triceps"]) };
            var isPrimary = PrimaryMuscleRole.OfCatalog(set, entry)["x"].Contains("Chest");
            var issues = PrimaryMuscleRole.Consistency(set, entry); var notes = PrimaryMuscleRole.Observations(set, entry);
            L($"   {name}: class={cls} listed-primary={listed} coefficient={N(value)} role-primary={isPrimary} quantity-read={N(set.Exercises["x"]["Chest"])} validator={(issues.Count == 0 ? "ok" : "V-O10 " + issues[0].Split(':')[0])} observation={(notes.Count == 0 ? "none" : notes[0].Split(':')[0])}");
        }
        L("   H (Unknown without an inferred coefficient): no relation is created, no value is assigned and the role is not primary; the engine reads an absent relation as not taking part, which is the pre-existing behaviour for relations the catalog lacks.");
        L();
        L("Limits: a catalog and registry evaluation, not a physiological result. Quantity consumers (volume, delivery, the half-set relevance threshold) read the coefficient by design and are not changed.");
        var body = sb.ToString();
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }

    /// <summary>The eight scenarios of F12.6 section 7: name, class, coefficient, whether the catalog lists the group as primary.</summary>
    internal static readonly (string Name, string Class, decimal Value, bool Listed)[] Scenarios =
    [
        ("A principal 0.7", "Principal", 0.7m, true), ("B principal 0.8", "Principal", 0.8m, true), ("C principal 0.9", "Principal", 0.9m, true),
        ("D synergist 0.7", "RelevantSynergist", 0.7m, false), ("E synergist 0.9", "RelevantSynergist", 0.9m, false),
        ("F marginal 0.7", "Marginal", 0.7m, false), ("G not-involved 0.0", "NotInvolved", 0m, false)
    ];
}

public sealed class PrimaryRoleEvaluationTests
{
    private static string Path_ => Path.Combine(EvidenceRegistryData.Folder(), "primary-role", "EVALUATION-V1.txt");

    [Fact]
    public void TheEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var reg = EvidenceRegistryData.Load();
        var first = PrimaryRoleEvaluation.Report(reg);
        Assert.Equal(first, PrimaryRoleEvaluation.Report(reg));
        // A second, independent process writes its own copy to TRAZO_F126_OUT so the two can be compared byte for byte.
        var other = Environment.GetEnvironmentVariable("TRAZO_F126_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_F126_WRITE") == "1") { Directory.CreateDirectory(Path.GetDirectoryName(Path_)!); File.WriteAllText(Path_, first); return; }
        Assert.True(File.Exists(Path_), "EVALUATION-V1.txt is missing: run once with TRAZO_F126_WRITE=1");
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void SetOneReadsTheSamePrimaryRelationsAsBeforeAndNoStructuralCheckFails()
    {
        var text = PrimaryRoleEvaluation.Report(EvidenceRegistryData.Load());
        Assert.Contains("differences=0", text);
        Assert.Contains("(V-O10)=0", text);
        Assert.Contains("duplicate exercise ids=0", text);
        Assert.Contains("primary muscles without a relation=0", text);
        Assert.Contains("evidence links without source or inference=0", text);
        Assert.Contains("inactive exercises with a cell in set 1=0; inactive exercises in the role map=0", text);
        Assert.Contains("(also primary under the reading before F12.6=10;", text);   // every one of them is primary under the numeric reading too: the semantics promotes none
        Assert.Contains("AbsentNotLocated=0", text);
    }

    [Fact]
    public void NoDecimalScenarioPromotesARoleAndTheSizeRoleDivergenceIsOnlyNoted()
    {
        var text = PrimaryRoleEvaluation.Report(EvidenceRegistryData.Load());
        foreach (var l in text.Split('\n').Where(l => l.StartsWith("   A ") || l.StartsWith("   B ") || l.StartsWith("   C ")))
            Assert.Contains("role-primary=True", l);
        foreach (var l in text.Split('\n').Where(l => l.StartsWith("   D ") || l.StartsWith("   E ") || l.StartsWith("   F ")))
        {
            Assert.Contains("role-primary=False", l);
            Assert.Contains("validator=ok", l);            // a non-primary at 0.7 or more is a legitimate decimal relation (delivery 2), no longer an error
            Assert.Contains("observation=x/Chest", l);     // ...but it is noted, never absorbed into the role
        }
        Assert.Contains("   G not-involved 0.0: class=NotInvolved listed-primary=False coefficient=0.0 role-primary=False", text);
    }
}
