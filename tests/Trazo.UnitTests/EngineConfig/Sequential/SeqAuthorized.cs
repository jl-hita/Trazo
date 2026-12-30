using System.Globalization;
using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Domain.Training;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.Sequential;

/// <summary>
/// D-35, owner-authorised additions: the dumbbell pullover and the seated dumbbell overhead triceps extension. The seed holds both; the extension is selectable, the pullover is
/// held back (not active) because activating it exceeds the reviewed ceiling of lost direct rear-deltoid work between blocks (see <see cref="ActivationProbe"/>).
/// This file evaluates the original catalog, each addition alone and both together with the sequential walks, without touching the production set or configuration.
/// </summary>
internal static class AuthorizedAdditions
{
    public const string Pullover = "dumbbell-pullover";
    public const string SeatedTriceps = "seated-dumbbell-overhead-tricep-extension";
    public static readonly HypertrophyCell PulloverCell = new(Pullover, "Lats", HypertrophyTier.Medium, EvidenceBasis.ReasonableInference, CellConfidence.Low, "ISOLATION");

    public sealed record World(string Name, IReadOnlyList<ExerciseCatalogItem> Catalog, IReadOnlyCollection<TrainingExerciseCandidate> Candidates, IReadOnlyDictionary<string, StimulusDescriptor> Descriptors, PriorityCandidateSet Set);

    /// <summary>The catalog and set exactly as they were before the two additions: what the historical D-35 report was built on.</summary>
    public static (IReadOnlyList<ExerciseCatalogItem> Catalog, PriorityCandidateSet Set) Original()
    {
        var catalog = PriorityCandidateFixture.Catalog.Where(i => i.Id != SeatedTriceps).ToList();
        // The report is historical: it predates D-43 (two pairs equalised), so those two cells are put back as they were.
        var set = PreEqualisation.Of(PriorityCandidateFixture.Set);
        return (catalog, new PriorityCandidateSet(set.Hypertrophy.Where(c => c.ExerciseId != SeatedTriceps).ToList(), set.Lifts.Where(c => c.ExerciseId != SeatedTriceps).ToList()));
    }

    public static IReadOnlyList<ExerciseCatalogItem> Items(bool pullover, bool seated)
    {
        var items = RealCatalog.AllItems().Select(HypotheticalAlternatives.Clone).ToList();
        foreach (var i in items.Where(i => i.Id == Pullover)) i.IsActive = pullover;
        return items.Where(i => i.IsActive && (seated || i.Id != SeatedTriceps)).ToList();
    }

    public static World Build(string name, bool pullover, bool seated)
    {
        var items = Items(pullover, seated);
        var patternOf = items.ToDictionary(i => i.Id, i => i.MovementPattern, StringComparer.Ordinal);
        var groups = items.Where(i => i.Id != Pullover).ToDictionary(i => i.Id, i => (IReadOnlyList<string>)i.MuscleContributions.Where(c => c.Value == 1m).Select(c => c.Key).OrderBy(g => g, StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        var cells = PriorityCandidateData.HypertrophyCells(groups).ToList();
        if (pullover) cells.Add(PulloverCell);
        var set = new PriorityCandidateSet(cells, PriorityCandidateData.LiftCells(patternOf));
        return new World(name, items, ExerciseCandidateMapper.MapCatalogFacts(items).Candidates, items.ToDictionary(i => i.Id, StimulusDescriptor.Of, StringComparer.Ordinal), set);
    }
}

internal static class SeqAuthorizedReport
{
    private static string P(int a, int b) => b == 0 ? "n/a" : (100.0 * a / b).ToString("0.0", CultureInfo.InvariantCulture) + " %";
    private static string N(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Build(IReadOnlyList<SeqScenario> scenarios, string startSha)
    {
        var worlds = new[]
        {
            AuthorizedAdditions.Build("O-original", false, false), AuthorizedAdditions.Build("P-pullover", true, false),
            AuthorizedAdditions.Build("T-seated-triceps", false, true), AuthorizedAdditions.Build("PT-both", true, true),
        };
        var sb = new StringBuilder();
        sb.AppendLine("D-35 AUTHORISED ADDITIONS - sequential evaluation (same scenarios, seeds and histories; strict F5.7 rule; four blocks of the real generator)");
        sb.AppendLine($"start={startSha} scenarios={scenarios.Count} original-set={worlds[0].Set.Hash()} both-set={worlds[3].Set.Hash()}");
        sb.AppendLine("O = the catalog before the additions. P = O plus the dumbbell pullover, ACTIVATED IN THIS TEST COPY ONLY (it is not active in the seed) with the cell Lats=Medium/ReasonableInference/Low/ISOLATION. T = O plus the seated dumbbell overhead triceps extension (Triceps=Medium/Indirect/Low/OVERHEAD-ANALOGY; active in the seed). PT = both.");
        sb.AppendLine("This report does not replace the historical D-35 report (evaluacion-alternativas.txt); it is a later, separate evaluation of the two additions the owner authorised.");
        var walks = worlds.ToDictionary(w => w.Name, w => scenarios.Select(s => SeqStudyRunner.Walk(s, StudyPolicy.Strict, w.Set, w.Candidates, w.Descriptors)).ToList());
        var byIdOf = worlds.ToDictionary(w => w.Name, w => w.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal));
        string[] added = [AuthorizedAdditions.Pullover, AuthorizedAdditions.SeatedTriceps];
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
        {
            sb.AppendLine().AppendLine($"== {goal}");
            foreach (var w in worlds)
            {
                var ws = walks[w.Name].Where(x => x.Scenario.Profile.Goal == goal).ToList();
                var r = SeqStudyReport.Measure(ws, w.Descriptors, byIdOf[w.Name]);
                sb.AppendLine($"{w.Name,-17} walks={r.Walks} accessory-holes={r.Holes} exact-repeat={P(r.Repeats, r.Holes)} distinct={N((double)r.Distinct / r.Walks)} families={N((double)r.Families / r.Walks)} groups={N((double)r.Groups / r.Walks)} stated-functions={N((double)r.Functions / r.Walks)}");
                var blocks = ws.SelectMany(x => x.Blocks).ToList();
                string Cov(string f) => P(blocks.Count(b => b.Block.Exercises.Any(id => w.Descriptors.TryGetValue(id, out var d) && d.Functions.TryGetValue(f, out var v) && v == "Direct")), blocks.Count);
                sb.AppendLine($"{"",-17} direct portion coverage per block: anterior={Cov("AnteriorDeltoid")} lateral={Cov("LateralDeltoid")} posterior={Cov("PosteriorDeltoid")}");
                sb.AppendLine($"{"",-17} changed-slot relation: " + string.Join(" ", r.Change.OrderBy(k => k.Key.ToString(), StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value}")));
                int lost = 0, followed = 0;
                foreach (var x in ws)
                    for (var b = 1; b < x.Blocks.Count; b++)
                    {
                        bool Rear(StudyBlock s) => s.Block.Exercises.Any(id => w.Descriptors.TryGetValue(id, out var d) && d.Functions.TryGetValue("PosteriorDeltoid", out var v) && v == "Direct");
                        if (Rear(x.Blocks[b - 1])) { followed++; if (!Rear(x.Blocks[b])) lost++; }
                    }
                sb.AppendLine($"{"",-17} direct rear-deltoid work present in a block and absent in the next: {lost}/{followed} ({P(lost, followed)})");
                var used = ws.SelectMany(x => x.Blocks.SelectMany(b => b.Block.Holes.Select(h => h.Selected))).Where(s => s is not null).GroupBy(s => s!).ToDictionary(g => g.Key, g => g.Count());
                sb.AppendLine($"{"",-17} uses of the additions: " + string.Join(" ", added.Select(a => $"{a}={used.GetValueOrDefault(a)}")));
                foreach (var axis in new[] { "Lats", "Triceps" })
                {
                    int holes = 0, single = 0, repeat = 0;
                    foreach (var x in ws)
                        for (var b = 1; b < x.Blocks.Count; b++)
                        {
                            var previous = x.Blocks[b - 1].Block.Holes.Where(h => h.Kind != GapKind.Main).Select(h => h.Selected!).ToHashSet();
                            foreach (var h in x.Blocks[b].Block.Holes.Where(h => h.Kind != GapKind.Main && x.Blocks[b].Notes.TryGetValue(h.GapId, out var n) && n.Axis == "group:" + axis))
                            { holes++; if (x.Blocks[b].Notes[h.GapId].SetSize == 1) single++; if (previous.Contains(h.Selected!)) repeat++; }
                        }
                    sb.AppendLine($"{"",-17} axis {axis,-8} accessory holes={holes,5} single-member best tier={P(single, holes),7} exact repeat={P(repeat, holes),7}");
                }
            }
        }
        sb.AppendLine().AppendLine("== What each addition replaces where it is chosen (same scenario, block and hole in the original walk), hypertrophy and strength together");
        foreach (var w in worlds.Skip(1))
            foreach (var id in added.Where(a => w.Catalog.Any(i => i.Id == a)))
            {
                var tally = new SortedDictionary<string, int>(StringComparer.Ordinal); int chosen = 0, noCounterpart = 0;
                for (var i = 0; i < scenarios.Count; i++)
                    for (var b = 0; b < Math.Min(walks[w.Name][i].Blocks.Count, walks["O-original"][i].Blocks.Count); b++)
                    {
                        var original = walks["O-original"][i].Blocks[b].Block.Holes.ToDictionary(h => h.GapId, h => h.Selected, StringComparer.Ordinal);
                        foreach (var h in walks[w.Name][i].Blocks[b].Block.Holes.Where(h => h.Selected == id))
                        {
                            chosen++;
                            if (original.TryGetValue(h.GapId, out var o) && o is not null) tally[o] = tally.GetValueOrDefault(o) + 1; else noCounterpart++;
                        }
                    }
                var rel = new List<string>();
                foreach (var (o, n) in tally.OrderByDescending(t => t.Value).ThenBy(t => t.Key, StringComparer.Ordinal).Take(6))
                    if (w.Descriptors.TryGetValue(o, out var d0) && w.Descriptors.TryGetValue(id, out var d1)) rel.Add($"{o}={n} ({StimulusRedundancy.Judge(d1, d0).Relation})");
                sb.AppendLine($"{w.Name,-17} {id}: chosen in {chosen} holes; no counterpart hole in the original walk={noCounterpart}; replaces: {(rel.Count == 0 ? "-" : string.Join(", ", rel))}");
            }
        sb.AppendLine().AppendLine("== Blocks whose exercise set differs from the original (same scenario, same block)");
        foreach (var w in worlds.Skip(1))
            foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength })
            {
                int blocks = 0, differ = 0;
                for (var i = 0; i < scenarios.Count; i++)
                {
                    if (scenarios[i].Profile.Goal != goal) continue;
                    var a = walks["O-original"][i].Blocks; var b = walks[w.Name][i].Blocks;
                    for (var k = 0; k < Math.Min(a.Count, b.Count); k++) { blocks++; if (!a[k].Block.Set.SetEquals(b[k].Block.Set)) differ++; }
                }
                sb.AppendLine($"{w.Name,-17} {goal,-12} blocks differing={differ}/{blocks} ({P(differ, blocks)})");
            }
        sb.AppendLine().AppendLine("== What the redundancy judgement says (it reads patterns, mechanics and stated functions only; resistance profile, range and muscle length are NOT read)");
        var pt = worlds[3];
        foreach (var (a, b) in new[] { (AuthorizedAdditions.Pullover, "straight-arm-pulldown"), (AuthorizedAdditions.Pullover, "lat-pulldown"), (AuthorizedAdditions.Pullover, "single-arm-db-row"),
                     (AuthorizedAdditions.SeatedTriceps, "overhead-tricep-extension"), (AuthorizedAdditions.SeatedTriceps, "cable-overhead-tricep-extension"), (AuthorizedAdditions.SeatedTriceps, "skull-crusher") })
        {
            var j = StimulusRedundancy.Judge(pt.Descriptors[a], pt.Descriptors[b]);
            sb.AppendLine($"{a} vs {b}: {j.Relation} [{string.Join(",", j.Reasons)}]; not evaluated: {string.Join(",", j.NotEvaluated)}");
        }
        sb.AppendLine().AppendLine("Limits: synthetic profiles are not evidence of real behaviour; a lower repetition is not a better stimulus; the model has no attribute for shoulder position, resistance profile or muscle length, so pullover vs pulldown and seated vs standing overhead extension are judged only by pattern, mechanic and stated functions.");
        return sb.ToString();
    }
}

/// <summary>Why the pullover is not active: what activating it does to the productive generator's block-to-block continuity of direct rear-deltoid work.</summary>
internal static class ActivationProbe
{
    private static readonly DayOfWeek[] Week = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday];

    public static (int Pairs, int Lost) RearLosses(IReadOnlyCollection<TrainingExerciseCandidate> catalog)
    {
        int pairs = 0, lost = 0;
        foreach (var tokens in new[] { Array.Empty<string>(), new[] { "dumbbell", "bench", "pull-up-bar", "resistance-band" } })
        foreach (var goal in new[] { TrainingGoal.Hypertrophy, TrainingGoal.Strength, TrainingGoal.GeneralFitness })
        foreach (var level in Enum.GetValues<TrainingExperience>())
        foreach (var days in new[] { 3, 4, 5 })
        foreach (var seed in new[] { 3, 11, 29 })
        {
            var profile = new PlanProfile(goal, level, new DateOnly(2026, 11, 16), 12, Week.Take(days).ToList(), 60, tokens, [], [],
                TrainingProgramSplit.Automatic, true, 4, PlanSchedulingMode.Calendar, 0, null, TrainingReadiness.Regular, 0);
            var first = MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), catalog, rulesBeforeSpecificity: true);
            if (!first.Succeeded) continue;
            var previous = first.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson).Select(e => e.ExerciseId)).Distinct().ToArray();
            var second = MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(2, 1, "accumulation", 5, 4), catalog, previous, continuesPreviousBlock: true, rulesBeforeSpecificity: true);
            if (!second.Succeeded) continue;
            pairs++;
            int Direct(MesocycleGeneration g) => g.Quality!.FunctionCoverage!.Single(c => c.WeekNumber == 3).Coverage.Functions.Where(f => f.Function.ToString() == "PosteriorDeltoid").Sum(f => f.DirectSets);
            if (Direct(first) > 0 && Direct(second) == 0) lost++;
        }
        return (pairs, lost);
    }
}

public sealed class AuthorizedAdditionsTests
{
    private const string HistoricalHash = "4afdce75b66f37588434ac56733776f9e6c968ed81e54cf68e319470ef5c45d2";
    private const string HistoricalStart = "d787f0290ac0db682af2f02bf7c28c0168acbf44";
    private static readonly Lazy<string> Report = new(() => SeqAuthorizedReport.Build(SeqRunner.Battery(), Environment.GetEnvironmentVariable("TRAZO_D35_START_SHA") ?? "unrecorded"));

    [Fact]
    public void TheHistoricalD35ReportIsReproducedFromTheCatalogBeforeTheAdditions()
    {
        var (catalog, current) = AuthorizedAdditions.Original();
        // D-38 changed one cell: the seated calf raise passed from indirect evidence (SHORT-LENGTH) to direct (SEATED-CALF). The historical report was taken before that,
        // so it is rebuilt with that one cell put back, and the test shows that the two sets differ in that cell and nothing else.
        var before = new HypertrophyCell("seated-calf-raise", "Calves", HypertrophyTier.Medium, EvidenceBasis.IndirectEvidence, CellConfidence.Low, "SHORT-LENGTH");
        var changed = current.Hypertrophy.Where(c => c.ExerciseId == "seated-calf-raise").ToList();
        Assert.Equal([new HypertrophyCell("seated-calf-raise", "Calves", HypertrophyTier.Medium, EvidenceBasis.DirectEvidence, CellConfidence.Low, "SEATED-CALF")], changed);
        var set = new PriorityCandidateSet(current.Hypertrophy.Select(c => c.ExerciseId == "seated-calf-raise" ? before : c).ToList(), current.Lifts);
        Assert.Equal("513a9784b2197c764390f0e7e375ff6273673cc99f9bc017818a495903ad606c", set.Hash());
        Assert.Equal("2d3079ad243ff57edbe39f268947638efe46d21bf80a37e355ac18e2ba032312", current.Hash());
        Assert.Equal(152, catalog.Count);
        // The historical hash was taken on Windows, where AppendLine writes CRLF; the content is the same on any platform, so it is hashed with CRLF.
        var text = SeqAlternativesReport.Build(SeqRunner.Battery(), set, catalog, HistoricalStart).Replace("\r\n", "\n").Replace("\n", "\r\n");
        Assert.Equal(HistoricalHash, SeqReport.Sha(text));
    }

    [Fact]
    public void TheAuthorisedAdditionsReportIsDeterministicAndWrittenWhenAFolderIsGiven()
    {
        var text = Report.Value;
        Assert.Equal(text, SeqAuthorizedReport.Build(SeqRunner.Battery(), Environment.GetEnvironmentVariable("TRAZO_D35_START_SHA") ?? "unrecorded"));
        var dir = Environment.GetEnvironmentVariable("TRAZO_D35_REPORT_DIR");
        if (!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "evaluacion-incorporaciones.txt"), text); File.WriteAllText(Path.Combine(dir, "evaluacion-incorporaciones.sha256"), SeqReport.Sha(text)); }
        Assert.Contains("== Hypertrophy", text);
        Assert.Contains("== Strength", text);
    }

    [Fact]
    public void ActivatingThePulloverExceedsTheReviewedCeilingOfLostRearDeltoidWorkAndTheSeatedExtensionDoesNot()
    {
        var (_, lostOriginal) = ActivationProbe.RearLosses(ExerciseCandidateMapper.MapCatalogFacts(AuthorizedAdditions.Items(false, true)).Candidates);
        var (_, lostWithPullover) = ActivationProbe.RearLosses(ExerciseCandidateMapper.MapCatalogFacts(AuthorizedAdditions.Items(true, true)).Candidates);
        Assert.True(lostOriginal <= FunctionContinuityRule.MaxDirectLosses, $"{lostOriginal} losses without the pullover");
        Assert.True(lostWithPullover > FunctionContinuityRule.MaxDirectLosses, $"{lostWithPullover} losses with the pullover: if this now passes, the pullover can be activated");
    }

    [Fact]
    public void TheSeedHoldsBothExercisesAndOnlyTheSeatedExtensionIsSelectable()
    {
        var all = RealCatalog.AllItems();
        var pullover = all.Single(i => i.Id == AuthorizedAdditions.Pullover);
        var seated = all.Single(i => i.Id == AuthorizedAdditions.SeatedTriceps);
        Assert.False(pullover.IsActive);
        Assert.True(seated.IsActive);
        Assert.Equal(["dumbbell", "bench"], pullover.RequiredEquipment);
        Assert.Equal(["dumbbell", "bench"], seated.RequiredEquipment);
        Assert.Equal(["Lats"], pullover.PrimaryMuscles);
        Assert.Equal(["Triceps"], seated.PrimaryMuscles);
        Assert.Equal("Accessory", pullover.MovementPattern);
        Assert.Equal("Accessory", seated.MovementPattern);
        // No invented coefficients: only the target muscle counts as a set, the other muscles are listed at 0.
        Assert.Equal(new Dictionary<string, decimal> { ["Lats"] = 1m, ["Chest"] = 0m, ["Triceps"] = 0m }, pullover.MuscleContributions);
        Assert.Equal(new Dictionary<string, decimal> { ["Triceps"] = 1m }, seated.MuscleContributions);
        Assert.Empty(pullover.MuscleFunctions); Assert.Empty(seated.MuscleFunctions);
        // Neither is above the exercises it sits beside.
        Assert.True(pullover.SelectionPriority <= all.Single(i => i.Id == "straight-arm-pulldown").SelectionPriority);
        Assert.True(seated.SelectionPriority <= all.Single(i => i.Id == "overhead-tricep-extension").SelectionPriority);
        Assert.Equal(all.Count, all.Select(i => i.Id).Distinct().Count());
        Assert.Equal(all.Count, all.Select(i => i.NameEn.ToLowerInvariant()).Distinct().Count());
        // The seated extension is classified Medium out of prudence and the key says it is indirect and not a cited result.
        var cell = PriorityCandidateFixture.Set.Hypertrophy.Single(c => c.ExerciseId == AuthorizedAdditions.SeatedTriceps);
        Assert.Equal((HypertrophyTier.Medium, EvidenceBasis.IndirectEvidence, CellConfidence.Low, "OVERHEAD-ANALOGY"), (cell.Tier, cell.Basis, cell.Confidence, cell.RationaleKey));
        Assert.DoesNotContain("OVERHEAD-ANALOGY", PriorityCandidateData.CitedKeys);
        Assert.Empty(PriorityCandidateFixture.Set.Hypertrophy.Where(c => c.ExerciseId == AuthorizedAdditions.Pullover));
    }

    [Fact]
    public void TheWorldWithBothAdditionsIsAValidCandidateSetAndTheExistingCellsAreUntouched()
    {
        var world = AuthorizedAdditions.Build("PT", true, true);
        var pairs = world.Catalog.SelectMany(i => i.MuscleContributions.Where(c => c.Value == 1m).Select(c => (i.Id, c.Key))).ToArray();
        Assert.Empty(PriorityCandidateValidator.Validate(world.Set, pairs, world.Catalog.Select(i => i.Id).ToArray(), world.Catalog.ToDictionary(i => i.Id, i => i.MovementPattern)));
        var (_, original) = AuthorizedAdditions.Original();
        var before = original.Hypertrophy.ToDictionary(c => (c.ExerciseId, c.Group));
        foreach (var c in world.Set.Hypertrophy.Where(c => c.ExerciseId is not (AuthorizedAdditions.Pullover or AuthorizedAdditions.SeatedTriceps) && PreEqualisation.PreviousCells.All(p => p.ExerciseId != c.ExerciseId)))   // the two D-43 cells are the only ones that differ from the historical set
            Assert.Equal(before[(c.ExerciseId, c.Group)], c);
        Assert.Equal(before.Count + 2, world.Set.Hypertrophy.Count);
    }

    [Fact]
    public void NothingInTheProductNamesTheEvaluationClasses()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !Directory.Exists(Path.Combine(root, "src"))) root = Path.GetDirectoryName(root);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root!, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
            foreach (var name in new[] { "AuthorizedAdditions", "SeqAuthorizedReport", "ActivationProbe", "HypotheticalAlternatives" })
                Assert.DoesNotContain(name, File.ReadAllText(file));
    }
}
