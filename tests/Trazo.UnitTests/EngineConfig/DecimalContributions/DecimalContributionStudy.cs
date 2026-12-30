using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Trazo.Application.Catalog;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Trazo.Infrastructure.Seeding;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig.Sequential;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// Isolated, reproducible study of what changes when muscle contributions may take any of the eleven values 0.0, 0.1 ... 1.0.
///
/// It is a study and nothing else: it reads the production seed catalog, builds in-memory copies with HYPOTHETICAL coefficients, runs the pure engine on synthetic
/// scenarios and prints counts. It changes no catalog row, no sealed set, no configuration, no file of the product, and the hypothetical values are placeholders chosen to
/// exercise the code, never scientific proposals. Everything is deterministic (ordinal order, no dates, no paths, no timings); the last line of the report is the SHA-256
/// of everything above it, so two independent runs can be compared byte for byte.
///
/// Worlds (the question each answers):
///   A   the catalog as it is (values 0, 0.5, 1).
///   B   the same values carried through the decimal representation (integer tenths, canonical JSON, parse) : only the REPRESENTATION changes.
///   D   only the change the F12.3 rule proposes (seated-calf-raise / Calves 1.0 to 0.7) : the only change of COEFFICIENT that is documented.
///   Sx  every 0.5 becomes x (x = 0.1 ... 0.9 except 0.5) : a uniform sweep that isolates how the engine reacts to each tenth.
///   M   the 0.5 relations alternate 0.4 and 0.6 inside every exercise : an intermediate, non-uniform mixture.
///   P9  every principal 1.0 becomes 0.9 : tests the role semantics and the quantity consumers together.
///   Z   zero relations of listed secondary muscles become 0.1 in the SET only; ZC the same plus the catalog's effective-secondary list : shows which of the two layers decides
///       that a relation takes part.
/// </summary>
internal static class DecimalContributionStudy
{
    private static string N(decimal v) => v.ToString("0.0###", CultureInfo.InvariantCulture);
    private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string Pc(int part, int whole) => whole == 0 ? "0.0 %" : (100.0 * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + " %";

    // ------------------------------------------------------------------------------------------------------------------------ worlds

    internal sealed record World(string Name, string Meaning, IReadOnlyList<ExerciseCatalogItem> Items, IReadOnlyCollection<TrainingExerciseCandidate> Candidates)
    {
        public ContributionSetContent Set() => ContributionSetOf(Items);
    }

    internal static ContributionSetContent ContributionSetOf(IEnumerable<ExerciseCatalogItem> items) =>
        new(items.ToDictionary(i => i.Id, i => (IReadOnlyDictionary<string, decimal>)new Dictionary<string, decimal>(i.MuscleContributions), StringComparer.Ordinal));

    internal static IReadOnlyDictionary<string, CatalogEntry> CatalogEntries(IEnumerable<ExerciseCatalogItem> items) =>
        items.ToDictionary(i => i.Id, i => new CatalogEntry(i.MovementPattern, i.IsActive, 0, i.PrimaryMuscles), StringComparer.Ordinal);

    internal static List<ExerciseCatalogItem> Copy() => RealCatalog.Items().Select(HypotheticalAlternatives.Clone).ToList();

    internal static World Make(string name, string meaning, List<ExerciseCatalogItem> items) =>
        new(name, meaning, items, ExerciseCandidateMapper.MapCatalogFacts(items).Candidates);

    /// <summary>Integer tenths: the representation proposed for a contribution. A value that is not a multiple of 0.1 has no representation (null).</summary>
    internal static int? Tenths(decimal value) => value is >= 0m and <= 1m && decimal.Round(value, 1) == value ? (int)(value * 10m) : null;

    internal static decimal FromTenths(int tenths) => tenths / 10m;

    private static World Representation()
    {
        var items = Copy();
        var json = ContributionSetOf(items).ToCanonicalJson();
        var parsed = ContributionSetContent.Parse(json, out _);
        foreach (var item in items)
            foreach (var group in item.MuscleContributions.Keys.ToList())
                item.MuscleContributions[group] = FromTenths(Tenths(parsed.Exercises[item.Id][group])!.Value);
        return Make("B representation only", "values carried through integer tenths and canonical JSON", items);
    }

    private static World Changed(string name, string meaning, Func<ExerciseCatalogItem, string, decimal, decimal?> change, bool completeEffectiveList = false)
    {
        var items = Copy();
        foreach (var item in items)
            foreach (var group in item.MuscleContributions.Keys.OrderBy(g => g, StringComparer.Ordinal).ToList())
            {
                var after = change(item, group, item.MuscleContributions[group]);
                if (after is null) continue;
                item.MuscleContributions[group] = after.Value;
                if (completeEffectiveList && after.Value > 0m && item.SecondaryMuscles.Contains(group) && !item.EffectiveSecondaryMuscles.Contains(group))
                    item.EffectiveSecondaryMuscles = [.. item.EffectiveSecondaryMuscles, group];
            }
        return Make(name, meaning, items);
    }

    internal static IReadOnlyList<World> Worlds()
    {
        var worlds = new List<World>
        {
            Make("A current", "the catalog as it is (0, 0.5, 1)", Copy()),
            Representation(),
            Changed("D F12.3 only", "seated-calf-raise / Calves 1.0 to 0.7, the only documented proposal", (i, g, v) => i.Id == "seated-calf-raise" && g == "Calves" ? 0.7m : null)
        };
        foreach (var x in new[] { 0.1m, 0.2m, 0.3m, 0.4m, 0.6m, 0.7m, 0.8m, 0.9m })
            worlds.Add(Changed($"S{N(x)} secondaries", $"every 0.5 becomes {N(x)} (hypothetical)", (i, g, v) => v == 0.5m ? x : null));
        worlds.Add(Changed("M mixture", "the 0.5 relations alternate 0.4 and 0.6 by group order inside each exercise (hypothetical)",
            (i, g, v) => v == 0.5m ? (i.MuscleContributions.Where(c => c.Value == 0.5m).Select(c => c.Key).OrderBy(k => k, StringComparer.Ordinal).ToList().IndexOf(g) % 2 == 0 ? 0.4m : 0.6m) : null));
        worlds.Add(Changed("P9 principals", "every principal 1.0 becomes 0.9 (hypothetical)", (i, g, v) => v == 1m && i.PrimaryMuscles.Contains(g) ? 0.9m : null));
        worlds.Add(Changed("Z set only", "zero relations of listed secondary muscles become 0.1 in the set only", (i, g, v) => v == 0m && i.SecondaryMuscles.Contains(g) ? 0.1m : null));
        worlds.Add(Changed("ZC set and list", "the same, and the catalog's effective-secondary list follows", (i, g, v) => v == 0m && i.SecondaryMuscles.Contains(g) ? 0.1m : null, completeEffectiveList: true));
        return worlds;
    }

    // ------------------------------------------------------------------------------------------------------------------------ generation

    internal sealed record Plan(string Scenario, IReadOnlyList<(int Week, IReadOnlyList<TrainingExercisePrescription> Exercises)> Sessions)
    {
        public string Key => string.Join("|", Sessions.Select(s => s.Week + ":" + string.Join(",", s.Exercises.Select(e => e.ExerciseId + "x" + e.Sets))));
        public string ExerciseKey => string.Join("|", Sessions.Select(s => string.Join(",", s.Exercises.Select(e => e.ExerciseId))));
    }

    internal static Plan? Generate(SeqScenario scenario, IReadOnlyCollection<TrainingExerciseCandidate> candidates)
    {
        var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
        var generation = MesocycleGenerator.Generate(scenario.Profile, scenario.Seed, slot, candidates, rulesBeforeSpecificity: true);
        if (!generation.Succeeded) return null;
        return new Plan(scenario.Name, generation.Sessions.Select(s => (s.WeekNumber, PrescriptionJson.Read(s.PrescriptionJson))).ToList());
    }

    /// <summary>Effective sets per week and muscle of a plan, read with the coefficients of a world (the plan's own, or another world's: a pure re-reading).</summary>
    internal static Dictionary<string, decimal> WeeklyVolume(Plan plan, IReadOnlyDictionary<string, IReadOnlyDictionary<TrainingMuscleGroup, decimal>> coefficients)
    {
        var total = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var (_, exercises) in plan.Sessions)
            foreach (var e in exercises)
                foreach (var (muscle, c) in coefficients[e.ExerciseId])
                    total[muscle.ToString()] = total.GetValueOrDefault(muscle.ToString()) + e.Sets * c;
        var weeks = Math.Max(1, plan.Sessions.Select(s => s.Week).Distinct().Count());
        return total.ToDictionary(p => p.Key, p => p.Value / weeks, StringComparer.Ordinal);
    }

    internal static IReadOnlyDictionary<string, IReadOnlyDictionary<TrainingMuscleGroup, decimal>> Coefficients(World world) =>
        world.Candidates.ToDictionary(c => c.ExerciseId, c => c.Contributions(), StringComparer.Ordinal);

    // ------------------------------------------------------------------------------------------------------------------------ report

    public static string Report()
    {
        var sb = new StringBuilder();
        var worlds = Worlds();
        var a = worlds[0];
        var scenarios = SeqRunner.Battery().ToList();

        sb.AppendLine("DECIMAL MUSCLE CONTRIBUTIONS: isolated evaluation (hypothetical coefficients, synthetic scenarios, pure engine; nothing here is a proposal of a value)");
        sb.AppendLine($"catalog: active exercises={a.Items.Count} relations={a.Items.Sum(i => i.MuscleContributions.Count)} scenarios={scenarios.Count} (one block each, week 1 to 4)");
        sb.AppendLine();

        Section1(sb);
        Section2(sb);
        Section3(sb, worlds, scenarios);
        Section4(sb, worlds);
        Section5(sb, worlds);

        var body = sb.ToString().ReplaceLineEndings("\n");
        return body + "sha256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant() + "\n";
    }

    // 1. representation ---------------------------------------------------------------------------------------------------------------------

    private static void Section1(StringBuilder sb)
    {
        sb.AppendLine("1. REPRESENTATION OF A CONTRIBUTION");
        var grid = Enumerable.Range(0, 11).Select(t => t / 10m).ToList();
        // Exactness of the eleven values and of weekly sums in each candidate representation (sets 1 to 40 per value, plus a sum of ten different values).
        int decimalBad = 0, doubleBad = 0, floatBad = 0, intBad = 0, cases = 0;
        foreach (var t in Enumerable.Range(0, 11))
            for (var sets = 1; sets <= 40; sets++)
            {
                cases++;
                var exact = t * sets;                                   // in tenths: the reference, an integer
                if ((decimal)(t / 10m * sets) * 10m != exact) decimalBad++;
                if (Math.Round((double)t / 10.0 * sets * 10.0) != exact || (t / 10.0) * sets != exact / 10.0) doubleBad++;
                if ((t / 10f) * sets != exact / 10f) floatBad++;
                if (t * sets != exact) intBad++;
            }
        sb.AppendLine($"   weekly sum value*sets equal to the exact figure, over {cases} cases (11 values x 40 set counts):");
        sb.AppendLine($"   decimal differs in {decimalBad}, scaled integer differs in {intBad}, double differs in {doubleBad}, float differs in {floatBad}");
        // Canonical spelling (what a hash reads): the same number written one way only.
        var forms = new[] { "0.3", "0.30", "0.300", ".3e0", "3E-1" };
        var canonical = forms.Select(f => EngineCanonical.Number(decimal.Parse(f, NumberStyles.Float, CultureInfo.InvariantCulture))).Distinct().ToList();
        sb.AppendLine($"   five written forms of 0.3 give {canonical.Count} canonical spelling(s) as decimal: {string.Join(",", canonical)}");
        var doubleForms = new[] { 0.1 + 0.2, 0.3, 0.1 * 3, 3.0 / 10.0 }.Select(d => d.ToString("R", CultureInfo.InvariantCulture)).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
        sb.AppendLine($"   four ways of computing 0.3 as double give {doubleForms.Count} different shortest spellings: {string.Join(",", doubleForms)}");
        // Round trip of the whole grid.
        var trip = grid.All(v => JsonSerializer.Deserialize<decimal>(JsonSerializer.Serialize(v)) == v && Tenths(v) is { } t && FromTenths(t) == v);
        sb.AppendLine($"   round trip of the 11 values through JSON and through integer tenths is exact: {trip.ToString().ToLowerInvariant()}");
        sb.AppendLine("   input checks (decimal read from text, then the tenth scale of the configuration validator V-C04 and the catalog's quarter list as it was before delivery 3):");
        sb.AppendLine("   text           V-C04 tenth scale   catalog list {0,.25,.5,.75,1}   integer tenths");
        foreach (var text in new[] { "0", "0.05", "0.1", "0.15", "0.2", "0.25", "0.3", "0.5", "0.7", "0.75", "0.9", "1", "1.0", "1.1", "-0.1", "0.30000000000000004" })
        {
            var v = decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            sb.AppendLine($"   {text,-14} {(EngineConfigValidator.OnContributionScale(v) ? "accepted" : "refused"),-19} {(new[] { 0m, 0.25m, 0.5m, 0.75m, 1m }.Contains(v) ? "accepted" : "refused"),-30} {(Tenths(v) is { } t ? t.ToString(CultureInfo.InvariantCulture) : "no representation")}");
        }
        sb.AppendLine("   input that is not a number:");
        foreach (var (label, json) in new[] { ("NaN literal", "{\"exercises\":{\"x\":{\"Chest\":NaN}}}"), ("Infinity literal", "{\"exercises\":{\"x\":{\"Chest\":Infinity}}}"),
                     ("string \"0.3\"", "{\"exercises\":{\"x\":{\"Chest\":\"0.3\"}}}"), ("1e400", "{\"exercises\":{\"x\":{\"Chest\":1e400}}}") })
        {
            string outcome;
            try { outcome = "read as " + N(ContributionSetContent.Parse(json, out _).Exercises["x"]["Chest"]); }
            catch (Exception e) { outcome = "refused (" + e.GetType().Name + ")"; }
            sb.AppendLine($"   {label,-18} {outcome}");
        }
        sb.AppendLine("   a double that reaches a decimal: (decimal)(0.1+0.2) = " + N((decimal)(0.1 + 0.2)) + " (the cast rounds to 15 digits, so a double hides the defect instead of refusing it)");
        sb.AppendLine();
    }

    // 2. what the catalog validator says -----------------------------------------------------------------------------------------------------

    private static void Section2(StringBuilder sb)
    {
        sb.AppendLine("2. WHAT THE CATALOG VALIDATOR (ExerciseMetadataValidator) ACCEPTS TODAY, on bench-press with one stated coefficient changed");
        // The seed entry as the production catalog stores it (a complete, valid exercise), not the reduced fixture.
        var entry = ExerciseSeed.LoadAsync(EngineConfigTestSupport.SeedFolder()).GetAwaiter().GetResult().Entries.Single(e => e.Id == "bench-press");
        var baseMetadata = entry.Metadata();
        var item = (PrimaryMuscles: entry.PrimaryMuscles, SecondaryMuscles: entry.SecondaryMuscles, MuscleContributions: entry.MuscleContributions!);
        var primary = item.PrimaryMuscles.First();
        var secondary = item.SecondaryMuscles.First(m => item.MuscleContributions.GetValueOrDefault(m) == 0.5m);
        sb.AppendLine($"   baseline entry valid as stored: {ExerciseMetadataValidator.Validate(baseMetadata).IsValid.ToString().ToLowerInvariant()}");
        sb.AppendLine($"   primary muscle used: {primary}; secondary muscle used: {secondary} (stated 0.5 in the catalog)");
        sb.AppendLine("   value   as primary                                   as secondary");
        foreach (var value in new[] { 1m, 0.9m, 0.8m, 0.7m, 0.5m, 0.25m })
        {
            string Verdict(string muscle)
            {
                var stated = new Dictionary<string, decimal>(item.MuscleContributions) { [muscle] = value };
                var v = ExerciseMetadataValidator.Validate(baseMetadata with { MuscleContributions = stated, EffectiveSecondaryMuscles = null });
                return Said(v);
            }
            sb.AppendLine($"   {N(value),-7} {Verdict(primary),-44} {Verdict(secondary)}");
        }
        foreach (var value in new[] { 0.3m, 0.1m, 0.05m })
        {
            var stated = new Dictionary<string, decimal>(item.MuscleContributions) { [secondary] = value };
            var v = ExerciseMetadataValidator.Validate(baseMetadata with { MuscleContributions = stated, EffectiveSecondaryMuscles = null });
            sb.AppendLine($"   {N(value),-7} {"-",-44} {Said(v)}");
        }
        sb.AppendLine("   so, as this study found it, the catalog layer refused every principal below 1.0 and every tenth that is not a quarter while the engine-configuration layer (V-C04) already accepted the tenths; delivery 3 removed that restriction (see delivery-3/EVALUATION-DELIVERY-3.txt).");
        sb.AppendLine();
    }

    private static string Said(ExerciseValidation v) =>
        v.IsValid ? "accepted" : "refused: " + string.Join(" ", v.Errors.Where(e => e.Key is "muscleContributions" or "effectiveSecondaryMuscles").SelectMany(e => e.Value));

    // 3. the engine -------------------------------------------------------------------------------------------------------------------------

    private static void Section3(StringBuilder sb, IReadOnlyList<World> worlds, IReadOnlyList<SeqScenario> scenarios)
    {
        sb.AppendLine("3. THE ENGINE ON EACH WORLD (one four-week block per scenario; the plan is generated with the world's own coefficients)");
        sb.AppendLine("   same-lists = sessions hold the same exercises in the same order as in A; same-plan = the same exercises and the same set counts;");
        sb.AppendLine("   eff = mean over scenarios of the effective sets per week summed over all muscles, read with the world's coefficients; A-plan reread = the plan of A read with the world's coefficients (no re-planning).");
        var plans = worlds.ToDictionary(w => w.Name, w => scenarios.Select(s => Generate(s, w.Candidates)).ToList());
        var baseline = plans[worlds[0].Name];
        var coefficients = worlds.ToDictionary(w => w.Name, Coefficients);
        sb.AppendLine($"   {"world",-18}{"plans",6} {"same-lists",11} {"same-plan",10} {"sets/wk",8} {"eff/wk",8} {"A-plan reread",14} {"role/size notes",16}");
        foreach (var w in worlds)
        {
            var list = plans[w.Name];
            int sameLists = 0, samePlan = 0, count = 0;
            double sets = 0, eff = 0, reread = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                var plan = list[i]; var original = baseline[i];
                if (plan is null || original is null) continue;
                count++;
                if (plan.ExerciseKey == original.ExerciseKey) sameLists++;
                if (plan.Key == original.Key) samePlan++;
                var weeks = Math.Max(1, plan.Sessions.Select(s => s.Week).Distinct().Count());
                sets += (double)plan.Sessions.SelectMany(s => s.Exercises).Sum(e => e.Sets) / weeks;
                eff += (double)WeeklyVolume(plan, coefficients[w.Name]).Values.Sum();
                reread += (double)WeeklyVolume(original, coefficients[w.Name]).Values.Sum();
            }
            var problems = PrimaryMuscleRole.Observations(w.Set(), CatalogEntries(w.Items)).Count;
            sb.AppendLine($"   {w.Name,-18}{count,6} {sameLists,11} {samePlan,10} {F(sets / count),8} {F(eff / count),8} {F(reread / count),14} {problems,16}");
        }
        sb.AppendLine();

        // Two readings separate the cause: the representation (B) must equal A in everything; a coefficient change shows its own effect.
        var a = worlds[0]; var b = worlds[1];
        bool SamePlans() => plans[a.Name].Zip(plans[b.Name]).All(p => p.First?.Key == p.Second?.Key);
        sb.AppendLine($"   representation only (B against A): same hash of the contribution set = {(a.Set().Hash() == b.Set().Hash()).ToString().ToLowerInvariant()} ({a.Set().Hash()[..16]}), every plan identical = {SamePlans().ToString().ToLowerInvariant()}");
        sb.AppendLine();

        sb.AppendLine("   volume by muscle, mean weekly effective sets over the scenarios, A-plan reread with each world (the pure effect of the coefficient on what is counted):");
        var muscles = Enum.GetNames<TrainingMuscleGroup>().OrderBy(m => m, StringComparer.Ordinal).ToList();
        var shown = new[] { "A current", "D F12.3 only", "S0.3 secondaries", "S0.7 secondaries", "P9 principals" };
        sb.AppendLine($"   {"muscle",-14}" + string.Concat(shown.Select(s => $"{s.Split(' ')[0],10}")));
        var perMuscle = shown.ToDictionary(n => n, n =>
        {
            var w = worlds.Single(x => x.Name == n);
            var total = new Dictionary<string, decimal>(StringComparer.Ordinal); var used = 0;
            foreach (var plan in baseline.Where(p => p is not null)) { used++; foreach (var (m, v) in WeeklyVolume(plan!, coefficients[w.Name])) total[m] = total.GetValueOrDefault(m) + v; }
            return total.ToDictionary(p => p.Key, p => p.Value / used, StringComparer.Ordinal);
        });
        foreach (var m in muscles.Where(m => shown.Any(s => perMuscle[s].GetValueOrDefault(m) > 0m)))
            sb.AppendLine($"   {m,-14}" + string.Concat(shown.Select(s => $"{F((double)perMuscle[s].GetValueOrDefault(m)),10}")));
        sb.AppendLine();

        // Which contribution the engine takes into account: the participation is decided by the catalog lists, the value by the set.
        var zSet = worlds.Single(w => w.Name == "Z set only"); var zFull = worlds.Single(w => w.Name == "ZC set and list");
        int Relations(World w) => w.Candidates.Sum(c => c.Contributions().Count(p => p.Value > 0m));
        sb.AppendLine($"   participating relations (value above zero as the engine reads it): A={Relations(a)}  Z set only={Relations(zSet)}  ZC set and list={Relations(zFull)}");
        var written = a.Items.Sum(i => i.MuscleContributions.Count(c => c.Value > 0m));
        sb.AppendLine($"   in A the set writes {written} relations with a value above zero and the engine reads {Relations(a)}: the difference ({written - Relations(a)}) is the relations whose muscle the catalog lists do not count (candidate rule V-X would report them)");
        sb.AppendLine($"   zero relations that Z writes as 0.1: {zSet.Items.Sum(i => i.MuscleContributions.Count(c => c.Value == 0.1m))}; the engine reads {Relations(zSet) - Relations(a)} of them (a relation whose muscle is not in EffectiveSecondaryMuscles is ignored whatever the set says)");
        sb.AppendLine();

        // Threshold consumers: the code compares a coefficient with a constant. Count what each comparison selects in each world.
        sb.AppendLine("   consumers that COMPARE a coefficient with a constant (what each selects in each world; A is the reference):");
        sb.AppendLine($"   {"world",-18}{"hinge ham>=1",13} {"hinge ham>=.5",14} {"superset pairs",15} {"mean counted muscles",21}");
        foreach (var w in worlds)
        {
            var candidates = w.Candidates.OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ToList();
            var hinges = candidates.Where(c => c.MovementPattern == TrainingMovementPattern.Hinge).ToList();
            var pairs = 0;
            for (var i = 0; i < candidates.Count; i++)
                for (var j = i + 1; j < candidates.Count; j++)
                    if (TrainingSupersetPairing.Rank(candidates[i], candidates[j]) is not null) pairs++;
            sb.AppendLine($"   {w.Name,-18}{hinges.Count(c => c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings) >= 1m),13} " +
                          $"{hinges.Count(c => c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings) >= TrainingStimulus.Indirect),14} {pairs,15} {F(candidates.Average(c => c.Contributions().Count)),21}");
        }
        sb.AppendLine("   (hinge ham>=1 is TrainingProgramGenerator's rule for a hinge that works the hamstrings fully; ham>=.5 is its glute-only filter; superset pairs use TrainingSupersetPairing.Rank, whose overlap test is >= 0.5 on both sides.)");
        sb.AppendLine();
    }

    // 4. one value at a time ----------------------------------------------------------------------------------------------------------------

    private static void Section4(StringBuilder sb, IReadOnlyList<World> worlds)
    {
        sb.AppendLine("4. WHAT EACH TENTH MEANS TO THE CODE THAT COMPARES IT (a relation of value v on a muscle that is not the primary)");
        sb.AppendLine($"   {"v",-5}{"sets counted per 10",20} {"blocks a superset (>=.5)",25} {"full hinge hamstring (>=1)",27} {"principal band (>=.7)",22} {"role note if not primary",26}");
        foreach (var t in Enumerable.Range(1, 10))
        {
            var v = t / 10m;
            sb.AppendLine($"   {N(v),-5}{N(10m * v),20} {(v >= TrainingStimulus.Indirect ? "yes" : "no"),25} {(v >= 1m ? "yes" : "no"),27} {(v >= PrimaryMuscleRole.PrincipalMinimum ? "yes" : "no"),22} {(v >= PrimaryMuscleRole.PrincipalMinimum ? "noted, accepted" : "accepted"),26}");
        }
        sb.AppendLine("   quantity consumers (volume, delivery, ceilings, balance, alternatives, time fit, statistics, recovery, dose) multiply by v and are continuous in it; only the four columns above compare it.");
        sb.AppendLine();
    }

    // 5. history ---------------------------------------------------------------------------------------------------------------------------

    private static void Section5(StringBuilder sb, IReadOnlyList<World> worlds)
    {
        sb.AppendLine("5. HISTORY: the same logged workouts read three ways (ProgressCalculator, the code the progress tab runs)");
        var a = worlds[0]; var later = worlds.Single(w => w.Name == "M mixture");
        var scenario = SeqRunner.Battery().First(s => s.Name.StartsWith("hypertrophy-intermediate-4d-gym", StringComparison.Ordinal));
        var plan = Generate(scenario, a.Candidates)!;
        var rows = new List<ProgressSetRow>(); var oldLogs = new HashSet<Guid>(); var logNumber = 0;
        var day = new DateTimeOffset(2026, 11, 2, 10, 0, 0, TimeSpan.Zero);
        foreach (var (week, exercises) in plan.Sessions.OrderBy(s => s.Week).Take(24))
        {
            var id = new Guid(logNumber++, 0, 0, new byte[8]);
            if (logNumber <= 12) oldLogs.Add(id);
            foreach (var e in exercises) for (var s = 1; s <= e.Sets; s++) rows.Add(new ProgressSetRow(e.ExerciseId, id, day.AddDays(logNumber), 50m, 8, s));
        }
        ProgressExerciseInfo Info(World w, ExerciseCatalogItem i) => new(i.NameEs, i.PrimaryMuscles, i.EffectiveSecondaryMuscles, w.Candidates.Single(c => c.ExerciseId == i.Id).Contributions().ToDictionary(p => p.Key.ToString(), p => p.Value, StringComparer.Ordinal));
        IReadOnlyDictionary<string, ProgressExerciseInfo> Infos(World w) =>
            a.Items.Where(i => w.Candidates.Any(c => c.ExerciseId == i.Id)).ToDictionary(i => i.Id, i => Info(w, i), StringComparer.Ordinal);
        var today = new DateOnly(2026, 12, 20);
        var infoA = Infos(a); var infoLater = Infos(later);
        var own = ProgressCalculator.Build(rows, infoLater, TimeZoneInfo.Utc, today, 4, null, log => oldLogs.Contains(log) ? infoA : infoLater);
        var naive = ProgressCalculator.Build(rows, infoLater, TimeZoneInfo.Utc, today, 4);
        var allOld = ProgressCalculator.Build(rows, infoA, TimeZoneInfo.Utc, today, 4);
        decimal Total(ProgressView v) => v.Muscles.Sum(m => m.SetsByWeek.Sum());
        sb.AppendLine($"   workouts={logNumber} (the first 12 made under A, the rest under the M mixture), logged sets={rows.Count}");
        sb.AppendLine($"   effective sets over the weeks shown: each workout with its own set = {N(Total(own))}; every workout with the later set (a silent recalculation) = {N(Total(naive))}; every workout with A = {N(Total(allOld))}");
        sb.AppendLine($"   the silent recalculation moves the history by {N(Total(naive) - Total(own))} effective sets; reading each workout with its own set moves it by 0 by construction");
        sb.AppendLine("   the prescription of a generated block stores the coefficients it was planned with (TrainingExercisePrescription.MuscleContributions), so a block already planned keeps them whatever is published later.");
        sb.AppendLine();
        sb.AppendLine("Limits: a simulation of the selector and of the volume counting on synthetic scenarios, not a physiological outcome. Hypothetical values are placeholders. No catalog row, set or configuration is read or written.");
    }
}

public sealed class DecimalContributionStudyTests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "EVALUATION-V1.txt");

    [Fact]
    public void TheEvaluationIsDeterministicAndTheCommittedCopyIsTheOneARunProduces()
    {
        var first = DecimalContributionStudy.Report();
        // A second, independent process writes its own copy to TRAZO_DECIMAL_OUT so the two can be compared byte for byte.
        var other = Environment.GetEnvironmentVariable("TRAZO_DECIMAL_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_DECIMAL_WRITE") == "1") { Directory.CreateDirectory(Path.GetDirectoryName(Path_)!); File.WriteAllText(Path_, first); return; }
        Assert.True(File.Exists(Path_), "EVALUATION-V1.txt is missing: run once with TRAZO_DECIMAL_WRITE=1");
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void RepresentingTheCurrentValuesInTenthsChangesNeitherTheSetNorTheHash()
    {
        var items = RealCatalog.Items();
        var set = DecimalContributionStudy.ContributionSetOf(items);
        var parsed = ContributionSetContent.Parse(set.ToCanonicalJson(), out var duplicates);
        Assert.Empty(duplicates);
        Assert.Equal(set.Hash(), parsed.Hash());
        foreach (var item in items)
            foreach (var (group, value) in item.MuscleContributions)
                Assert.Equal(value, DecimalContributionStudy.FromTenths(DecimalContributionStudy.Tenths(value)!.Value));
    }

    [Theory]
    [InlineData("0.15")] [InlineData("0.05")] [InlineData("1.1")] [InlineData("-0.1")] [InlineData("0.30000000000000004")]
    public void ANumberThatIsNotATenthHasNoRepresentationAndIsRefusedByTheConfigurationValidator(string text)
    {
        var value = decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
        Assert.Null(DecimalContributionStudy.Tenths(value));
        Assert.False(EngineConfigValidator.OnContributionScale(value));
    }

    // ---- how a sealed decimal set reaches the engine: through the provider, never through the catalog validator ----

    private static (IReadOnlyList<ExerciseCatalogItem> Items, CandidateMappingResult Result) Mapped(Action<Dictionary<string, Dictionary<string, decimal>>> edit)
    {
        var items = RealCatalog.Items();
        var values = items.ToDictionary(i => i.Id, i => new Dictionary<string, decimal>(i.MuscleContributions), StringComparer.Ordinal);
        edit(values);
        var set = new ContributionSetContent(values.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, decimal>)p.Value, StringComparer.Ordinal));
        var priorities = new PriorityModelContent(items.ToDictionary(i => i.Id, i => i.SelectionPriority, StringComparer.Ordinal), items.ToDictionary(i => i.Id, i => i.LiftSpecificity ?? "", StringComparer.Ordinal));
        var context = new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(priorities));
        return (items, ExerciseCandidateMapper.Map(items, context));
    }

    [Fact]
    public void ASealedDecimalSetGivesTheEngineItsOwnValuesWithoutPassingTheCatalogValidator()
    {
        var (_, result) = Mapped(v => { v["bench-press"]["Chest"] = 0.8m; v["bench-press"]["Triceps"] = 0.3m; });
        var bench = result.Candidates.Single(c => c.ExerciseId == "bench-press");
        Assert.Equal(0.8m, bench.Contributions()[TrainingMuscleGroup.Chest]);
        Assert.Equal(0.3m, bench.Contributions()[TrainingMuscleGroup.Triceps]);
        // A principal at 0.8 still counts as the exercise's primary muscle for the role, and its sets are counted at 0.8.
        Assert.Contains(TrainingMuscleGroup.Chest, bench.PrimaryMuscleGroups);
        Assert.Equal(8m, 10 * bench.Contributions()[TrainingMuscleGroup.Chest]);   // ten sets count as eight effective sets
    }

    [Fact]
    public void ASetRelationOutsideTheCatalogListsNowCountsAndAZeroStillRemovesOne()
    {
        var item = RealCatalog.Items().Single(i => i.Id == "bench-press");
        Assert.DoesNotContain("Biceps", item.EffectiveSecondaryMuscles);
        var (_, result) = Mapped(v => { v["bench-press"]["Biceps"] = 0.2m; v["bench-press"]["Triceps"] = 0m; });
        var counted = result.Candidates.Single(c => c.ExerciseId == "bench-press").Contributions();
        Assert.Equal(0.2m, counted[TrainingMuscleGroup.Biceps]);          // V-X (delivery 2): a value the set states for a muscle outside the lists counts; it is no longer ignored without a word
        Assert.False(counted.ContainsKey(TrainingMuscleGroup.Triceps));   // a stated zero wins over the default: the relation is removed
    }

    [Fact]
    public void TheStudyNeverTouchesTheCatalogRowsOrTheSealedLegacySet()
    {
        var before = DecimalContributionStudy.ContributionSetOf(RealCatalog.Items()).Hash();
        _ = DecimalContributionStudy.Report();
        Assert.Equal(before, DecimalContributionStudy.ContributionSetOf(RealCatalog.Items()).Hash());
        Assert.Equal(0.5m, RealCatalog.Items().First(i => i.MuscleContributions.ContainsValue(0.5m)).MuscleContributions.Values.First(v => v == 0.5m));
    }
}
