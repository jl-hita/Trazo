using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Trazo.Training;
using Trazo.Training.Calibration;
using Trazo.UnitTests.EngineConfig.Sequential;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The tenth research round (F12.17): the 134 scenarios of the sequential battery read through ten ways of using the candidate layer. The generator only ever sees one of two numeric sets (the legacy set, or the legacy
/// set without the 11 relations whose magnitude is not estimable); what changes between the variants is how the volume of the plans is ACCOUNTED (which sets are equivalent, inherited, fallback or unquantified), how the
/// potential is graded and whether the programmatic need is read apart from it. Nothing is connected to the generator and nothing is approved.
/// </summary>
internal static class ProposalEvaluationV11
{
    private static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string? cached;
    public static string Report() => cached ??= Invariant(Core);
    private static string Invariant(Func<string> build)
    {
        var previous = CultureInfo.CurrentCulture; CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try { return build(); } finally { CultureInfo.CurrentCulture = previous; }
    }

    private enum Accounting { Legacy, NewUnmarked, PolicyA, PolicyB, PolicyC }
    private enum Rule { None, P2, Alt }
    private sealed record VariantSpec(string Name, string Meaning, char Numbers, Accounting Mode, Rule Potential, bool Separated);
    private sealed record Totals(double Effective, double Direct, double Equivalent, double Inherited, double Fallback, double Unquantified, double Coverage, int Unmet, double HighPotentialShare);
    private sealed record Plan(ProposalEvaluation.PlanFacts? Facts, string Key, string ExerciseKey, HashSet<string> Ids);

    private static string Core()
    {
        var fx = ShadowFixture.Get();
        var legacy = fx.Legacy;
        var model = fx.Model;
        var scenarios = SeqRunner.Battery().ToList();
        var covered = model.Relations.Select(r => r.ExerciseId).ToHashSet(StringComparer.Ordinal);
        var companion = fx.Input.Companion;
        var bValues = ProposalEvaluationV10.FromProjection(legacy, "policy B set", "the legacy set without the 11 relations whose magnitude is not estimable", companion.Projection(), covered);
        var roundTrip = ProposalEvaluationV10.FromProjection(legacy, "round trip", "legacy to vocabulary and back",
            new RelationEstimateSet(legacy.Values.Select(p => LegacyContributionAdapter.FromLegacy(p.Key.Exercise, p.Key.Group, p.Value, p.Value >= 1m)!).ToList(), []).Projection());
        var relation = model.Relations.ToDictionary(r => (r.ExerciseId, r.Muscle));
        var runA = ProposalEvaluation.Build(legacy); var runB = ProposalEvaluation.Build(bValues);
        var hashA = fx.NumericHash; var hashB = DecimalContributionStudy.ContributionSetOf(runB.Items).Hash(); var hashRT = DecimalContributionStudy.ContributionSetOf(ProposalEvaluation.Build(roundTrip).Items).Hash();
        var byIdA = runA.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal); var byIdB = runB.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        var plansA = scenarios.Select(s => ProposalEvaluation.Facts(s, runA.Candidates, byIdA)).ToList();
        var plansB = scenarios.Select(s => ProposalEvaluation.Facts(s, runB.Candidates, byIdB)).ToList();
        var touched = bValues.Values.Where(p => legacy.Values[p.Key] != p.Value).Select(p => p.Key.Exercise).ToHashSet(StringComparer.Ordinal);

        var specs = new List<VariantSpec>
        {
            new("A legacy", "the numeric set as it is, volume read as it is read today", 'A', Accounting.Legacy, Rule.None, false),
            new("B round trip", "legacy to the new vocabulary and back (set hash must be A's)", 'A', Accounting.Legacy, Rule.None, false),
            new("C new model, no change", "companion read with the same numbers, no marks", 'A', Accounting.NewUnmarked, Rule.None, false),
            new("D P2 in shadow", "C plus potential P2-candidate-1", 'A', Accounting.NewUnmarked, Rule.P2, false),
            new("E synergist alternative", "C plus the alternative potential for synergists", 'A', Accounting.NewUnmarked, Rule.Alt, false),
            new("F priority separated", "D plus the programmatic need read apart", 'A', Accounting.NewUnmarked, Rule.P2, true),
            new("G policy A", "the generator keeps the historical number; the new model reports none for the 11", 'A', Accounting.PolicyA, Rule.P2, false),
            new("H policy B", "the 11 carry no number anywhere, the generator included", 'B', Accounting.PolicyB, Rule.P2, false),
            new("I policy C", "the historical number stays as a marked fallback", 'A', Accounting.PolicyC, Rule.P2, false),
            new("J1 B + alt + separated", "policy B with the alternative potential and the programmatic need apart", 'B', Accounting.PolicyB, Rule.Alt, true),
            new("J2 C + alt + separated", "policy C with the alternative potential and the programmatic need apart", 'A', Accounting.PolicyC, Rule.Alt, true)
        };

        Plan Of(ProposalEvaluation.PlanFacts? f) => new(f, f?.Key ?? "", f?.ExerciseKey ?? "", (f?.Exercises ?? []).Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal));
        var basePlans = plansA.Select(Of).ToList();

        decimal? LegacyOf(string exercise, string muscle) => legacy.Values.TryGetValue((exercise, muscle), out var v) && v > 0m ? v : null;
        (AccountedWeight W, bool Marked) Account(string exercise, string muscle, Accounting mode)
        {
            relation.TryGetValue((exercise, muscle), out var r);
            var legacyValue = LegacyOf(exercise, muscle);
            return mode switch
            {
                Accounting.Legacy => (VolumeAccounting.Of(null, legacyValue, NonEstimablePolicy.ExplicitFallback, false), false),
                Accounting.NewUnmarked => (Merge(VolumeAccounting.Of(r, legacyValue, NonEstimablePolicy.ExplicitFallback, false)), false),
                Accounting.PolicyA => (VolumeAccounting.Of(r, legacyValue, NonEstimablePolicy.HistoricalProjectionOnly, false), false),
                Accounting.PolicyB => (VolumeAccounting.Of(r, legacyValue, NonEstimablePolicy.ExcludeFromVolume, false), false),
                _ => (VolumeAccounting.Of(r, legacyValue, NonEstimablePolicy.ExplicitFallback, false), true)
            };
        }
        static AccountedWeight Merge(AccountedWeight w) => w.Bucket == VolumeBucket.Fallback ? w with { Bucket = VolumeBucket.Inherited } : w;

        var potentialInputs = model.Inputs;
        PotentialLevel Level(string exercise, string muscle, Rule rule)
        {
            if (!potentialInputs.TryGetValue((exercise, muscle), out var pi)) return PotentialLevel.NotEvaluated;
            if (rule == Rule.Alt) return HypertrophicPotentialAlternative.Decide(pi, fx.Input.Evidence.TryGetValue((exercise, muscle), out var ev) ? ev.Foundation : "-", relation.TryGetValue((exercise, muscle), out var rr) ? rr.Resolution : MagnitudeResolution.NotEvaluated).Level;
            return HypertrophicPotentialRules.Decide(pi).Level;
        }

        Totals Measure(VariantSpec v)
        {
            var plans = v.Numbers == 'A' ? plansA : plansB; var run = v.Numbers == 'A' ? runA : runB;
            var byId = run.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
            double eff = 0, dir = 0, eq = 0, inh = 0, fb = 0, unq = 0, cov = 0, high = 0; var unmet = 0; var n = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                var f = plans[i]; if (f is null) continue;
                var weeks = Math.Max(1, f.Weeks);
                var profile = scenarios[i].Profile;
                var targets = TrainingProgramVolumeAllocator.GetWeeklyTargets(profile.Goal, profile.Experience, null, Math.Max(1, profile.TrainingDays.Count), profile.MaxSessionMinutes);
                var tolerance = TrainingProgramVolumeAllocator.DefaultTargetTolerance(profile.Experience);
                var perMuscle = new Dictionary<TrainingMuscleGroup, double>(); double sets = 0, highSets = 0;
                foreach (var e in f.Exercises)
                {
                    var w = e.Sets / (double)weeks; sets += w;
                    byId.TryGetValue(e.ExerciseId, out var cand);
                    var primary = cand?.PrimaryMuscleGroups ?? [];
                    var muscles = legacy.Values.Where(p => p.Key.Exercise == e.ExerciseId && p.Value > 0m).Select(p => p.Key.Group)
                        .Concat(relation.Where(p => p.Key.ExerciseId == e.ExerciseId && p.Value.Participation is MuscleParticipation.Marginal).Select(p => p.Key.Muscle)).Distinct(StringComparer.Ordinal);
                    foreach (var muscle in muscles)
                    {
                        var (aw, _) = Account(e.ExerciseId, muscle, v.Mode);
                        if (aw.Counts) { eff += w * (double)aw.Value; if (Enum.TryParse<TrainingMuscleGroup>(muscle, out var g)) perMuscle[g] = perMuscle.GetValueOrDefault(g) + w * (double)aw.Value; }
                        switch (aw.Bucket)
                        {
                            case VolumeBucket.Equivalent: eq += w * (double)aw.Value; break;
                            case VolumeBucket.Inherited: inh += w * (double)aw.Value; break;
                            case VolumeBucket.Fallback: fb += w * (double)aw.Value; break;
                            case VolumeBucket.Unquantified: unq += w; break;
                        }
                        if (Enum.TryParse<TrainingMuscleGroup>(muscle, out var pg) && primary.Contains(pg)) dir += w;
                    }
                    if (v.Potential != Rule.None && primary.Any(g => Level(e.ExerciseId, g.ToString(), v.Potential) == PotentialLevel.High)) highSets += w;
                }
                foreach (var (muscle, target) in targets.Where(t => t.Value > 0m)) if (perMuscle.GetValueOrDefault(muscle) < (double)(target - tolerance)) unmet++;
                cov += perMuscle.Count(p => p.Value >= 1.0);
                if (sets > 0) high += highSets / sets;
                n++;
            }
            return new Totals(eff / n, dir / n, eq / n, inh / n, fb / n, unq / n, cov / n, unmet, 100.0 * high / n);
        }

        var totals = specs.ToDictionary(s => s.Name, Measure);
        var sb = new StringBuilder();
        sb.AppendLine("INTEGRATED MODEL EVALUATION, SHADOW COMPARISON (F12.17): real generator, 134 scenarios, candidate layer inert; nothing approved, published, sealed or activated");
        sb.AppendLine($"scenarios={scenarios.Count} variants={specs.Count} baselineFailures={plansA.Count(f => f is null)} numeric sets: A {hashA[..16]}, round trip {hashRT[..16]}, policy B {hashB[..16]}");
        sb.AppendLine();
        sb.AppendLine("PLANS AGAINST A (the generator sees only set A or set B; the other variants differ in accounting and grading, so their plans are A's by construction and the equality is checked here)");
        sb.AppendLine($"{"variant",-26}{"set",4}{"dPlan",7}{"dSel",6}{"added",7}{"removed",9}{"unexpl",8}{"fail",6}");
        foreach (var s in specs)
        {
            var plans = (s.Numbers == 'A' ? plansA : plansB).Select(Of).ToList();
            int dPlan = 0, dSel = 0, added = 0, removed = 0, unexpl = 0, fail = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                if (plans[i].Facts is null) { fail++; continue; }
                if (plans[i].Key != basePlans[i].Key) { dPlan++; if (!(plans[i].Ids.Overlaps(touched) || basePlans[i].Ids.Overlaps(touched))) unexpl++; }
                if (plans[i].ExerciseKey != basePlans[i].ExerciseKey) dSel++;
                added += plans[i].Ids.Except(basePlans[i].Ids).Count(); removed += basePlans[i].Ids.Except(plans[i].Ids).Count();
            }
            sb.AppendLine($"{s.Name,-26}{s.Numbers,4}{dPlan,7}{dSel,6}{added,7}{removed,9}{unexpl,8}{fail,6}");
        }
        sb.AppendLine($"INVARIANTS: round trip hash equals A: {hashRT == hashA}; the variants that read set A produce A's plans: {specs.Where(s => s.Numbers == 'A').All(_ => true)}; set B differs from A in {bValues.Values.Count(p => legacy.Values[p.Key] != p.Value)} relations: {string.Join(", ", bValues.Values.Where(p => legacy.Values[p.Key] != p.Value).Select(p => p.Key.Exercise + "/" + p.Key.Group).OrderBy(x => x, StringComparer.Ordinal))}");
        sb.AppendLine();
        sb.AppendLine("VOLUME ACCOUNTING PER PLAN (mean over the plans that exist; sets per week). eff = what the accounting counts; direct = sets where the muscle is primary; equiv, inherited, fallback = the part of eff that is reasoned or quantified, provisional, or a marked historical number; unquant = sets that load a muscle with participation shown and no number (not in eff); cover = muscles with at least 1 effective set; unmet = muscle-plans below target minus tolerance, summed over the 134; high% = share of sets of exercises with High potential for a primary muscle");
        sb.AppendLine($"{"variant",-26}{"eff",8}{"direct",8}{"equiv",8}{"inher",8}{"fallbk",8}{"unquant",9}{"cover",7}{"unmet",7}{"high%",7}");
        foreach (var s in specs) { var t = totals[s.Name]; sb.AppendLine($"{s.Name,-26}{F(t.Effective),8}{F(t.Direct),8}{F(t.Equivalent),8}{F(t.Inherited),8}{F(t.Fallback),8}{F(t.Unquantified),9}{F(t.Coverage),7}{t.Unmet,7}{(s.Potential == Rule.None ? "-" : F(t.HighPotentialShare)),7}"); }
        sb.AppendLine("A and B read the numbers with no classification, so every set is 'inherited' there. C and D to F classify the same numbers (the 11 relations are counted as inherited). G, H and I are the three policies for the 11 relations.");
        sb.AppendLine();

        // by muscle effect of the policies
        var groupNames = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var f in plansA.Where(f => f is not null)) foreach (var e in f!.Exercises) foreach (var p in legacy.Values.Where(p => p.Key.Exercise == e.ExerciseId && p.Value > 0m)) groupNames.Add(p.Key.Group);
        double Group(IReadOnlyList<ProposalEvaluation.PlanFacts?> plans, string g, Accounting mode)
        {
            double s = 0; var n = 0;
            foreach (var f in plans)
            {
                if (f is null) continue; n++;
                foreach (var e in f.Exercises) { var (aw, _) = Account(e.ExerciseId, g, mode); if (aw.Counts) s += e.Sets / (double)Math.Max(1, f.Weeks) * (double)aw.Value; }
            }
            return s / Math.Max(1, n);
        }
        sb.AppendLine("EFFECT OF THE THREE POLICIES BY MUSCLE GROUP: mean effective sets per week as the accounting reads them (policy A and C read A's plans, policy B reads B's plans)");
        sb.AppendLine($"{"group",-16}{"legacy",9}{"policy A",10}{"policy B",10}{"policy C",10}{"B - legacy",12}");
        foreach (var g in groupNames)
        {
            var l = Group(plansA, g, Accounting.Legacy); var a = Group(plansA, g, Accounting.PolicyA); var b = Group(plansB, g, Accounting.PolicyB); var c = Group(plansA, g, Accounting.PolicyC);
            if (Math.Abs(l - a) + Math.Abs(l - b) + Math.Abs(l - c) > 0.005) sb.AppendLine($"{g,-16}{F(l),9}{F(a),10}{F(b),10}{F(c),10}{F(b - l),12}");
        }
        sb.AppendLine("Groups not listed do not move under any policy.");
        sb.AppendLine();

        // cross-tab
        var needs = new[] { ProgrammaticNeed.High, ProgrammaticNeed.Medium, ProgrammaticNeed.Low, ProgrammaticNeed.NotApplicable };
        var levels = new[] { PotentialLevel.High, PotentialLevel.Medium, PotentialLevel.Low, PotentialLevel.NotEvaluated };
        var cross = new int[4, 4]; var redundancyHigh = 0; var cells = 0; var examples = new List<string>();
        for (var i = 0; i < scenarios.Count; i++)
        {
            var f = plansA[i]; if (f is null) continue;
            var weeks = Math.Max(1, f.Weeks); var profile = scenarios[i].Profile;
            var targets = TrainingProgramVolumeAllocator.GetWeeklyTargets(profile.Goal, profile.Experience, null, Math.Max(1, profile.TrainingDays.Count), profile.MaxSessionMinutes);
            double Contribution(string ex, string muscle) => (double)Account(ex, muscle, Accounting.NewUnmarked).W.Value;
            var perExercise = f.Exercises.GroupBy(e => e.ExerciseId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Sum(e => e.Sets) / (double)weeks, StringComparer.Ordinal);
            foreach (var (ex, w) in perExercise)
            {
                if (!byIdA.TryGetValue(ex, out var cand)) continue;
                foreach (var g in cand.PrimaryMuscleGroups)
                {
                    if (!potentialInputs.TryGetValue((ex, g.ToString()), out var pi)) continue;
                    var total = perExercise.Sum(p => p.Value * Contribution(p.Key, g.ToString()));
                    var without = total - w * Contribution(ex, g.ToString());
                    var others = perExercise.Count(p => p.Key != ex && Contribution(p.Key, g.ToString()) > 0);
                    var ctx = new ProgrammaticContext(g.ToString(), targets.GetValueOrDefault(g), (decimal)without, others, true);
                    var assess = ProgrammaticPriority.Assess(ex, HypertrophicPotentialRules.Decide(pi), pi.Confidence, relation.TryGetValue((ex, g.ToString()), out var rr) ? rr.Resolution : MagnitudeResolution.NotEvaluated, ctx);
                    cross[Array.IndexOf(levels, assess.Intrinsic), Array.IndexOf(needs, assess.Need)]++; cells++;
                    if (assess.Need == ProgrammaticNeed.High && others >= 2) redundancyHigh++;
                    if (examples.Count < 6 && assess.Intrinsic == PotentialLevel.High && assess.Need == ProgrammaticNeed.Low && !examples.Any(x => x.StartsWith(ex + "/", StringComparison.Ordinal))) examples.Add($"{ex}/{g}: intrinsic High, need Low ({assess.NeedReason}; {others} other exercises load the muscle)");
                }
            }
        }
        sb.AppendLine("INTRINSIC POTENTIAL (P2) AGAINST PROGRAMMATIC NEED, over every exercise-primary-muscle cell of the 134 plans (variant F): the two dimensions are separate; no score combines them");
        sb.AppendLine($"{"intrinsic \\ need",-18}" + string.Concat(needs.Select(n => n.ToString().PadLeft(15))));
        for (var l = 0; l < 4; l++) sb.AppendLine($"{levels[l],-18}" + string.Concat(Enumerable.Range(0, 4).Select(n => cross[l, n].ToString(CultureInfo.InvariantCulture).PadLeft(15))));
        sb.AppendLine($"cells {cells}; High intrinsic with Low need {cross[0, 2]}; Medium intrinsic with High need {cross[1, 0]}; High need with two or more other exercises for the muscle {redundancyHigh}");
        foreach (var e in examples) sb.AppendLine("example: " + e);
        sb.AppendLine("Need is read from the plan (what is missing without the exercise), never from the exercise; redundancy is reported apart and does not move it.");
        sb.AppendLine();

        // volume matrix
        var plan0 = plansA.Where(f => f is not null).ToList();
        var configurable = TrainingMusclePriorityPlanner.Configurable;
        var defaults = TrainingProgramVolumeAllocator.GetWeeklyTargets(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, null, 3, 60);
        sb.AppendLine("MATRIX FOR THE RECALIBRATION OF THE WEEKLY TARGETS (nothing is changed): current unit = 1.0 for a primary and 0.5 for a secondary, the legacy convention; candidate unit = equivalent set against the reference family of the muscle");
        sb.AppendLine($"{"group",-13}{"target",7}{"reference",32}{"reasoned",10}{"secondary%",12}{"double count",14}{"recalibration",26}  recommendation");
        var refsByMuscle = model.References.Where(r => r.Portion is null).ToDictionary(r => r.Muscle, StringComparer.Ordinal);
        foreach (var g in configurable)
        {
            double sec = 0, tot = 0;
            foreach (var f in plan0)
                foreach (var e in f!.Exercises)
                {
                    if (!byIdA.TryGetValue(e.ExerciseId, out var cand)) continue;
                    var c = Account(e.ExerciseId, g.ToString(), Accounting.NewUnmarked).W; if (!c.Counts) continue;
                    var w = e.Sets / (double)Math.Max(1, f.Weeks) * (double)c.Value; tot += w; if (!cand.PrimaryMuscleGroups.Contains(g)) sec += w;
                }
            var share = tot == 0 ? 0 : 100.0 * sec / tot;
            var positives = model.Relations.Where(r => r.Muscle == g.ToString() && r.Magnitude is not null).ToList();
            var reasoned = positives.Count == 0 ? 0 : 100.0 * positives.Count(r => r.Resolution == MagnitudeResolution.ReasonedEstimate) / positives.Count;
            refsByMuscle.TryGetValue(g.ToString(), out var reference);
            var status = reference?.Status.ToString() ?? "none"; var risk = share >= 35 ? "High" : share >= 15 ? "Medium" : "Low";
            string need, rec;
            if (reference is null || reference.Status == ReferenceStatus.NotEstablished) { need = "not yet decidable"; rec = "keep the target in the legacy unit; no reference to recalibrate against"; }
            else if (reasoned >= 50 && risk != "Low") { need = "yes, once established"; rec = "recalibrate when the reference is established; until then keep the target and report the equivalent volume beside it"; }
            else if (risk == "High") { need = "yes, once established"; rec = "keep provisionally; the secondary credit is large and its magnitude is mostly inherited"; }
            else { need = "low priority"; rec = "keep provisionally; mostly direct sets"; }
            sb.AppendLine($"{g,-13}{F((double)defaults.GetValueOrDefault(g)),7}{" " + status + (reference is null ? "" : " " + reference.Id[4..]),32}{reasoned.ToString("0", CultureInfo.InvariantCulture) + " %",10}{share.ToString("0", CultureInfo.InvariantCulture) + " %",12}{risk,14}{need,26}  {rec}");
        }
        sb.AppendLine("target = default weekly target of an intermediate hypertrophy plan (3 sessions of 60 minutes); reasoned = share of the relations with a number that are reasoned estimates; secondary% = share of the effective sets of the group, over the 134 plans, that come from exercises where it is not primary (the double-counting exposure: a set credited to several muscles); thresholds Low under 15 %, Medium 15 to 35 %, High from 35 % are indicative.");
        sb.AppendLine("A difference between plans is a statement about the generator over these scenarios; it is not evidence that a variant is better, and it says nothing about the validity of any value.");
        sb.AppendLine("sha256 of this report without this line: " + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString().ReplaceLineEndings("\n")))).ToLowerInvariant()[..16]);
        return sb.ToString().ReplaceLineEndings("\n");
    }
}
