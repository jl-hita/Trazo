using System.Globalization;
using System.Text;
using Trazo.Application.Planning;
using Trazo.Training;
using Trazo.Training.Calibration;
using Trazo.UnitTests.EngineConfig.Sequential;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The twelfth round (F12.19). The 134 scenarios of the sequential battery (kept for comparability) plus 14 new ones for the situations the round names (arm work mostly secondary, abundant arm isolation,
/// uneven goals, limited material, a relation with no estimable magnitude), read with the breakdown into direct sets, credited secondary volume, total equivalent and sets that take part without a
/// number. The states are carried to the engine as states, not as removed numbers; the report proves that the two ways of saying the same thing give the same plans, that the breakdown reconciles with the
/// engine's one definition of volume for every plan, and what a swap changes, by author, measured on the prescriptions really recorded. Nothing here is a proposal: lower or higher volume is not better.
/// </summary>
internal static class ProposalEvaluationV13
{
    private static string? cached;
    public static string Report() => cached ??= Invariant(Core);

    private static string Invariant(Func<string> build)
    {
        var previous = CultureInfo.CurrentCulture; CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try { return build(); } finally { CultureInfo.CurrentCulture = previous; }
    }

    private static readonly string[] FullGym = ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"];
    private static string F(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string P(int part, int whole) => whole == 0 ? "n/a" : (100.0 * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + " %";

    internal static IReadOnlyList<SeqScenario> NewScenarios()
    {
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        PlanProfile Base(TrainingGoal goal) => new(goal, TrainingExperience.Intermediate, new DateOnly(2026, 11, 16), 12, days, 75, FullGym, [], [], TrainingProgramSplit.UpperLower, true, 4);
        string[] armIsolation = ["dumbbell-curl", "barbell-curl", "hammer-curl", "cable-curl", "preacher-curl", "incline-dumbbell-curl", "triceps-pushdown", "overhead-triceps-extension", "skull-crusher", "cable-triceps-kickback"];
        var list = new List<SeqScenario>();
        foreach (var seed in new[] { 1, 2 })
        {
            list.Add(new($"v13-hypertrophy-multijoint-only-s{seed}", "v13-multijoint-only", Base(TrainingGoal.Hypertrophy) with { ExcludedExerciseIds = armIsolation }, seed));
            list.Add(new($"v13-hypertrophy-arm-emphasis-s{seed}", "v13-arm-isolation-abundant", Base(TrainingGoal.Hypertrophy) with
            { MusclePriorities = new Dictionary<TrainingMuscleGroup, TrainingMusclePriority> { [TrainingMuscleGroup.Biceps] = TrainingMusclePriority.Emphasize, [TrainingMuscleGroup.Triceps] = TrainingMusclePriority.Emphasize } }, seed));
            list.Add(new($"v13-hypertrophy-arm-maintain-s{seed}", "v13-uneven-goals", Base(TrainingGoal.Hypertrophy) with
            { MusclePriorities = new Dictionary<TrainingMuscleGroup, TrainingMusclePriority> { [TrainingMuscleGroup.Biceps] = TrainingMusclePriority.Maintain, [TrainingMuscleGroup.Triceps] = TrainingMusclePriority.Maintain, [TrainingMuscleGroup.Chest] = TrainingMusclePriority.Emphasize } }, seed));
            list.Add(new($"v13-hypertrophy-dumbbell-bench-s{seed}", "v13-limited-material", Base(TrainingGoal.Hypertrophy) with { AvailableEquipment = ["dumbbell", "bench"] }, seed));
            list.Add(new($"v13-strength-multijoint-only-s{seed}", "v13-multijoint-only", Base(TrainingGoal.Strength) with { ExcludedExerciseIds = armIsolation }, seed));
            list.Add(new($"v13-hypertrophy-deltoid-emphasis-s{seed}", "v13-no-estimable-magnitude", Base(TrainingGoal.Hypertrophy) with
            { MusclePriorities = new Dictionary<TrainingMuscleGroup, TrainingMusclePriority> { [TrainingMuscleGroup.Deltoids] = TrainingMusclePriority.Emphasize } }, seed));
            list.Add(new($"v13-hypertrophy-beginner-3d-s{seed}", "v13-mixed", new PlanProfile(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, new DateOnly(2026, 11, 16), 12,
                [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday], 60, FullGym, [], [], TrainingProgramSplit.Automatic, true, 4), seed));
        }
        return list;
    }

    private sealed class StateProvider(Dictionary<string, IReadOnlyList<string>> states) : Trazo.Application.EngineConfig.IMuscleContributionProvider
    {
        public Dictionary<string, IReadOnlyList<string>> States { get; } = states;
        public bool Covers(string exerciseId) => true;
        public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue) => catalogValue;
        public IReadOnlyList<string> ParticipatingWithoutMagnitude(string exerciseId) => States.GetValueOrDefault(exerciseId) ?? [];
    }

    private static Trazo.Application.Catalog.ExerciseMetadata KeeperMeta(Trazo.Domain.Training.ExerciseCatalogItem i) => new(i.Id, i.NameEs, i.NameEn, "d", [], [], "Static", "Isolation", "Beginner", null, "Core", 3.0, false, false, i.MovementPattern,
        i.PrimaryMuscles.ToArray(), i.SecondaryMuscles.ToArray(), "Beginner", ["Hypertrophy"], [], 50, i.EffectiveSecondaryMuscles.ToArray(), null, null, true, null, i.MuscleContributions);

    private sealed record Plan(string Key, string ExerciseKey, IReadOnlyList<TrainingExercisePrescription> Exercises);

    private static Plan? Generate(SeqScenario s, IReadOnlyCollection<TrainingExerciseCandidate> candidates)
    {
        var g = MesocycleGenerator.Generate(s.Profile, s.Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), candidates, rulesBeforeSpecificity: true);
        if (!g.Succeeded) return null;
        var sessions = g.Sessions.Select(x => (x.WeekNumber, Exercises: PrescriptionJson.Read(x.PrescriptionJson))).ToList();
        return new Plan(string.Join("|", sessions.Select(x => x.WeekNumber + ":" + string.Join(",", x.Exercises.Select(e => e.ExerciseId + "x" + e.Sets)))),
            string.Join("|", sessions.Select(x => string.Join(",", x.Exercises.Select(e => e.ExerciseId)))), sessions.SelectMany(x => x.Exercises).ToList());
    }

    /// <summary>The candidate as a configuration that does not estimate the magnitude of the relation hands it to the engine: no number and the state.</summary>
    private static TrainingExerciseCandidate WithState(TrainingExerciseCandidate c, IReadOnlyList<TrainingMuscleGroup> muscles) => c with
    {
        MuscleContributions = c.MuscleContributions?.Where(p => !muscles.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
        ParticipatingWithoutMagnitude = muscles
    };

    private static string Core()
    {
        var w = ManifestFixture.Get(); var fx = w.Shadow;
        var scenarios = SeqRunner.Battery().Concat(NewScenarios()).ToList();
        var legacy = fx.Legacy with { Name = "A legacy", Meaning = "set 1 as the study reads it" };
        var runA = ProposalEvaluation.Build(legacy);
        var covered = fx.Model.Relations.Select(r => r.ExerciseId).ToHashSet(StringComparer.Ordinal);

        // B by removal (F12.18's way: the number is simply not there) and B by state (F12.19: the number is not there AND the engine is told the muscle takes part).
        var bRemoval = ProposalEvaluation.Build(ProposalEvaluationV10.FromProjection(legacy, "B", "the relations without a magnitude carry no number", fx.Input.Companion.Projection(), covered));
        var noMagnitude = fx.Model.Relations.Where(r => r.Resolution == MagnitudeResolution.ParticipationOnlyMagnitudeNotEstimable && r.Magnitude is null && Enum.TryParse<TrainingMuscleGroup>(r.Muscle, out _))
            .GroupBy(r => r.ExerciseId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => (IReadOnlyList<TrainingMuscleGroup>)g.Select(r => Enum.Parse<TrainingMuscleGroup>(r.Muscle)).Distinct().Order().ToList(), StringComparer.Ordinal);
        var relationCount = noMagnitude.Sum(p => p.Value.Count);
        // the state is applied on the catalogue of B-by-removal, which is where the number is already absent: the same engine inputs, said with the state
        var bStateCandidates = bRemoval.Candidates.Select(c => noMagnitude.TryGetValue(c.ExerciseId, out var m) ? WithState(c, m) : c).ToList();
        // C: the numbers of A (fallback), the 11 marked: A's plans by construction.
        var pulldown = legacy.Values.ToDictionary(p => p.Key, p => p.Key.Group == "Biceps" && ProposalEvaluationV12.PulldownDirect.Contains(p.Key.Exercise) ? 1.0m : p.Value);
        var runD = ProposalEvaluation.Build(new ProposalEvaluation.Variant("D", "pulldown at trial ratio", pulldown));

        var variants = new (string Name, string Meaning, IReadOnlyCollection<TrainingExerciseCandidate> Candidates)[]
        {
            ("A legacy", "the numbers of configuration 1 read by the one accounting", runA.Candidates),
            ("C transition", "A's numbers with the relations marked as fallback (the state is not read)", runA.Candidates),
            ("B by removal", "F12.18: the relations without a magnitude carry no number", bRemoval.Candidates),
            ("B by state", "F12.19: no number AND the state ParticipatesMagnitudeNotEstimated reaches the engine", bStateCandidates),
            ("D pulldown 1.0", "A with the biceps credit of the lat pulldown at the ratio its direct trial found: a candidate under review, not adopted", runD.Candidates)
        };

        var sb = new StringBuilder();
        sb.AppendLine("EVALUATION V13 (twelfth research round, F12.19)");
        sb.AppendLine("Volume coherence: direct sets, credited secondary volume, total equivalent and sets that take part with no estimable magnitude, over the same plans.");
        sb.AppendLine($"Scenarios: {scenarios.Count} (134 of the sequential battery kept for comparability + {NewScenarios().Count} new ones of F12.19).");
        sb.AppendLine($"Relations without an estimable magnitude carried as a state in B by state: {relationCount} in {noMagnitude.Count} exercises.");
        sb.AppendLine("Muscles of those relations: " + string.Join(", ", noMagnitude.SelectMany(p => p.Value).GroupBy(m => m).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
        sb.AppendLine("The total equivalent is a counting convention of the model (sets x coefficient), not a measurement of the stimulus; lower or higher is not better.");
        sb.AppendLine();

        var plansOf = new List<List<Plan?>>();
        foreach (var v in variants) plansOf.Add(scenarios.Select(s => Generate(s, v.Candidates)).ToList());
        var armMuscles = new[] { TrainingMuscleGroup.Biceps, TrainingMuscleGroup.Triceps };

        sb.AppendLine("## 1. Plans per variant against A (all scenarios)");
        sb.AppendLine("variant\tplans\tfailed\tchanged plans\tchanged selection\texercises added\texercises removed\tbreakdown!=volume\tsets without magnitude (sum)");
        for (var vi = 0; vi < variants.Length; vi++)
        {
            int failed = 0, changed = 0, selection = 0, added = 0, removed = 0, mismatch = 0, notEstimated = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                var plan = plansOf[vi][i]; var baseline = plansOf[0][i];
                if (plan is null) { failed++; continue; }
                if (baseline is not null && plan.Key != baseline.Key) changed++;
                if (baseline is not null && plan.ExerciseKey != baseline.ExerciseKey) selection++;
                if (baseline is not null)
                {
                    var a = baseline.Exercises.Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal); var b = plan.Exercises.Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal);
                    added += b.Except(a).Count(); removed += a.Except(b).Count();
                }
                var breakdown = TrainingVolumeBreakdown.Of(plan.Exercises); var volume = TrainingStimulus.Volume(plan.Exercises);
                if (breakdown.Count(p => p.Value.TotalEquivalent > 0m) != volume.Count || volume.Any(p => !breakdown.TryGetValue(p.Key, out var m) || m.TotalEquivalent != p.Value)) mismatch++;
                notEstimated += breakdown.Values.Sum(m => m.SetsParticipatingNotEstimated);
            }
            sb.AppendLine($"{variants[vi].Name}\t{scenarios.Count}\t{failed}\t{changed}\t{selection}\t{added}\t{removed}\t{mismatch}\t{notEstimated}");
        }
        sb.AppendLine("scenarios with no plan under A: " + (plansOf[0].Select((p, i) => (p, i)).Where(t => t.p is null).Select(t => scenarios[t.i].Name).DefaultIfEmpty("none").Aggregate((x, y) => x + ", " + y)));
        for (var vi = 0; vi < variants.Length; vi++) sb.AppendLine($"  {variants[vi].Name}: {variants[vi].Meaning}");
        sb.AppendLine();

        sb.AppendLine("## 2. B by state equals B by removal");
        var equal = 0; var different = new List<string>();
        for (var i = 0; i < scenarios.Count; i++)
            if (plansOf[3][i]?.Key == plansOf[2][i]?.Key) equal++; else different.Add(scenarios[i].Name);
        sb.AppendLine($"identical plans: {equal} of {scenarios.Count}; differences: {(different.Count == 0 ? "none" : string.Join(", ", different))}");
        sb.AppendLine($"C transition equals A: {Enumerable.Range(0, scenarios.Count).Count(i => plansOf[1][i]?.Key == plansOf[0][i]?.Key)} of {scenarios.Count}");
        sb.AppendLine();

        sb.AppendLine("## 3. Volume model per variant: weekly average over the scenarios that produced a plan (direct sets / credited direct / credited secondary / total equivalent / sets without magnitude)");
        sb.AppendLine("variant\tmuscle\tdirect sets\tdirect credited\tsecondary credited\ttotal equivalent\tsecondary share\tsets without magnitude\tmuscle-plans with no direct set");
        for (var vi = 0; vi < variants.Length; vi++)
        {
            foreach (var muscle in armMuscles.Append(TrainingMuscleGroup.Deltoids).Append(TrainingMuscleGroup.UpperBack))
            {
                decimal ds = 0, dc = 0, sc = 0, ne = 0; var n = 0; var noDirect = 0;
                for (var i = 0; i < scenarios.Count; i++)
                {
                    var plan = plansOf[vi][i]; if (plan is null) continue; n++;
                    var m = TrainingVolumeBreakdown.Of(plan.Exercises).GetValueOrDefault(muscle);
                    if (m is null) { noDirect++; continue; }
                    ds += m.DirectSets; dc += m.DirectCredited; sc += m.SecondaryCredited; ne += m.SetsParticipatingNotEstimated;
                    if (m.DirectSets == 0) noDirect++;
                }
                if (n == 0) { sb.AppendLine($"{variants[vi].Name}\t{muscle}\tno plans"); continue; }
                var total = dc + sc;
                sb.AppendLine($"{variants[vi].Name}\t{muscle}\t{F(ds / n)}\t{F(dc / n)}\t{F(sc / n)}\t{F(total / n)}\t{(total == 0m ? "n/a" : (100m * sc / total).ToString("0.0", CultureInfo.InvariantCulture) + " %")}\t{F(ne / n)}\t{noDirect}");
            }
        }
        sb.AppendLine("(figures are over every mesocycle week of a plan, divided by the number of plans: they compare variants, they are not a weekly dose)");
        sb.AppendLine();

        sb.AppendLine("## 4. New scenarios by family (A legacy): arm volume parts");
        sb.AppendLine("family\tplans\tbiceps direct sets\tbiceps secondary credited\ttriceps direct sets\ttriceps secondary credited\tarm muscle-plans without a direct set");
        foreach (var family in scenarios.Select(s => s.Family).Distinct().Where(f => f.StartsWith("v13-", StringComparison.Ordinal)))
        {
            decimal bd = 0, bs = 0, td = 0, ts = 0; var n = 0; var noDirect = 0;
            for (var i = 0; i < scenarios.Count; i++)
            {
                if (scenarios[i].Family != family || plansOf[0][i] is not { } plan) continue; n++;
                var b = TrainingVolumeBreakdown.Of(plan.Exercises);
                var bi = b.GetValueOrDefault(TrainingMuscleGroup.Biceps); var tr = b.GetValueOrDefault(TrainingMuscleGroup.Triceps);
                bd += bi?.DirectSets ?? 0; bs += bi?.SecondaryCredited ?? 0; td += tr?.DirectSets ?? 0; ts += tr?.SecondaryCredited ?? 0;
                if ((bi?.DirectSets ?? 0) == 0) noDirect++; if ((tr?.DirectSets ?? 0) == 0) noDirect++;
            }
            sb.AppendLine($"{family}\t{n}\t{F(bd / Math.Max(1, n))}\t{F(bs / Math.Max(1, n))}\t{F(td / Math.Max(1, n))}\t{F(ts / Math.Max(1, n))}\t{noDirect}");
        }
        sb.AppendLine();

        // ---- substitutions: the same plans, one exercise of the first session replaced by a candidate of the same pattern, through the real adjuster
        sb.AppendLine("## 5. Substitutions through the real adjuster (A legacy plans, first session of the first week, first exercise replaced by the first other candidate of its pattern)");
        var byId = runA.Candidates.ToDictionary(c => c.ExerciseId, StringComparer.Ordinal);
        int swaps = 0, noSwap = 0, reconciles = 0, authorIndependent = 0, replacedLabelled = 0, stateInherited = 0, secondaryOnlyArmChange = 0, armChanges = 0;
        decimal armTotalDelta = 0;
        for (var i = 0; i < scenarios.Count; i++)
        {
            var g = MesocycleGenerator.Generate(scenarios[i].Profile, scenarios[i].Seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), runA.Candidates, rulesBeforeSpecificity: true);
            if (!g.Succeeded || g.Sessions.Count == 0) continue;
            var session = g.Sessions.OrderBy(x => x.WeekNumber).First();
            var exercises = PrescriptionJson.Read(session.PrescriptionJson);
            var present = exercises.Select(e => e.ExerciseId).ToHashSet(StringComparer.Ordinal);
            TrainingExerciseCandidate? replacement = null; string? current = null;
            foreach (var e in exercises)
            {
                if (!byId.TryGetValue(e.ExerciseId, out var original)) continue;
                replacement = runA.Candidates.Where(c => c.MovementPattern == original.MovementPattern && !present.Contains(c.ExerciseId) && c.RequiredEquipment.All(q => scenarios[i].Profile.AvailableEquipment.Contains(q, StringComparer.OrdinalIgnoreCase)))
                    .OrderBy(c => c.ExerciseId, StringComparer.Ordinal).FirstOrDefault();
                if (replacement is not null) { current = e.ExerciseId; break; }
            }
            if (replacement is null || current is null || !TrainingAdaptationPrescriptionAdjuster.TrySwapExercise(session.PrescriptionJson, current, replacement, out var swapped, out _)) { noSwap++; continue; }
            swaps++;
            var stored = PrescriptionChangeTrace.Serialize([new SessionChange("modified", Guid.NewGuid(), Guid.NewGuid(), session.WeekNumber, 0, session.PrescriptionJson, swapped)], PrescriptionChangeTrace.SessionScope);
            var byUser = PrescriptionVolumeChange.Of(stored, "user"); var byEngine = PrescriptionVolumeChange.Of(stored, "engine");
            var before = PrescriptionJson.Read(session.PrescriptionJson); var after = PrescriptionJson.Read(swapped);
            var volumeBefore = TrainingStimulus.Volume(before); var volumeAfter = TrainingStimulus.Volume(after);
            var ok = true;
            foreach (var muscle in byUser.Muscles)
            {
                var delta = volumeAfter.GetValueOrDefault(muscle.Muscle) - volumeBefore.GetValueOrDefault(muscle.Muscle);
                if (muscle.TotalDelta != delta || muscle.Exercises.Sum(e => e.TotalDelta) != delta || muscle.DirectCreditedDelta + muscle.SecondaryCreditedDelta != delta) ok = false;
                if (armMuscles.Contains(muscle.Muscle)) { armChanges++; armTotalDelta += muscle.TotalDelta; if (muscle.DirectSetsDelta == 0) secondaryOnlyArmChange++; }
            }
            foreach (var muscle in volumeBefore.Keys.Concat(volumeAfter.Keys).Distinct())
                if (volumeAfter.GetValueOrDefault(muscle) != volumeBefore.GetValueOrDefault(muscle) && byUser.Muscles.All(m => m.Muscle != muscle)) ok = false;
            if (ok) reconciles++;
            if (byUser.Muscles.Select(m => (m.Muscle, m.TotalDelta)).SequenceEqual(byEngine.Muscles.Select(m => (m.Muscle, m.TotalDelta))) && byUser.Author == "user" && byEngine.Author == "engine") authorIndependent++;
            if (byUser.Muscles.SelectMany(m => m.Exercises).Any(e => e.ExerciseId == replacement.ExerciseId && e.ReplacedExerciseId == current)) replacedLabelled++;
            if (after.Single(e => e.ExerciseId == replacement.ExerciseId).ParticipatingWithoutMagnitude is { Count: > 0 }) stateInherited++;
        }
        sb.AppendLine($"swaps made: {swaps}; scenarios with no valid replacement: {noSwap}");
        sb.AppendLine($"recorded before/after reconciles with the engine's volume (every muscle, parts sum to the change): {reconciles} of {swaps}");
        sb.AppendLine($"figures independent of the author, author kept as given (user vs engine): {authorIndependent} of {swaps}");
        sb.AppendLine($"replacement labelled with the exercise it replaced: {replacedLabelled} of {swaps}");
        sb.AppendLine($"replacement that inherited a state of the original (must be 0): {stateInherited}");
        sb.AppendLine($"arm-muscle changes caused by swaps: {armChanges}; of them with no direct set added or removed (credit only): {secondaryOnlyArmChange}; sum of the arm change: {F(armTotalDelta)}");
        sb.AppendLine();

        // ---- the eight consumers, behaviourally: each is given a prescription / candidate that carries the state and must count nothing for that muscle, invent no number and leave every other muscle as before
        sb.AppendLine("## 7. The eight consumers read the state (behavioural contract; replaces the text search of F12.18)");
        var statePlans = plansOf[3].Where(p => p is not null).Select(p => p!).ToList();
        var withState = statePlans.SelectMany(p => p.Exercises).Where(e => e.ParticipatingWithoutMagnitude is { Count: > 0 }).GroupBy(e => e.ExerciseId).Select(g => g.First()).OrderBy(e => e.ExerciseId, StringComparer.Ordinal).ToList();
        var checks = new List<(string Consumer, bool Passes, string Basis)>();
        var generatorOk = plansOf[3].All(p => p is not null) && withState.Count > 0 && Enumerable.Range(0, scenarios.Count).All(i => plansOf[3][i]?.Key == plansOf[2][i]?.Key);
        checks.Add(("generation (selection and series)", generatorOk, $"{statePlans.Count} plans generated with the state; the same plans as the numberless catalogue; {withState.Count} distinct exercises carry the state into the prescription"));
        var slotsOk = bStateCandidates.Where(c => c.ParticipatingWithoutMagnitude is { Count: > 0 }).All(c => c.ParticipatingWithoutMagnitude!.All(m => !c.Contributions().ContainsKey(m)));
        checks.Add(("generation (need slots)", slotsOk, "every candidate that carries the state yields no contribution for that muscle (the slots read candidate.Contributions())"));
        var allocatorOk = statePlans.All(p =>
        {
            var session = new TrainingSessionPrescription(1, DayOfWeek.Monday, "x", 60, p.Exercises);
            var effective = TrainingProgramVolumeAllocator.CalculateEffectiveVolume([session]); var primary = TrainingProgramVolumeAllocator.CalculatePrimaryVolume([session]);
            return TrainingVolumeBreakdown.Of(p.Exercises).All(m => m.Value.TotalEquivalent == effective.GetValueOrDefault(m.Key))
                && p.Exercises.Where(e => e.ParticipatingWithoutMagnitude is { Count: > 0 }).All(e => e.ParticipatingWithoutMagnitude!.All(m => primary.GetValueOrDefault(m) == p.Exercises.Where(x => x.PrimaryMuscleGroups.Contains(m) && x.ParticipatingWithoutMagnitude?.Contains(m) != true).Sum(x => x.Sets)));
        });
        checks.Add(("weekly targets and balancing", allocatorOk, "effective volume equals the breakdown total and the direct (primary) volume leaves out sets that take part with no magnitude, for every plan"));
        var feedbackOk = statePlans.Take(40).All(p =>
        {
            var one = p.Exercises.GroupBy(e => e.ExerciseId).Select(g => g.First()).ToList();          // one session lists an exercise once
            var counted = TrainingMuscleFeedbackMapper.CountPlannedEffectiveSets([PrescriptionJson.Serialize(one)]);
            var expected = TrainingStimulus.Volume(one);
            return expected.All(m => counted.GetValueOrDefault(m.Key.ToString()) == m.Value) && counted.Keys.All(k => expected.Keys.Any(m => m.ToString() == k));
        });
        checks.Add(("adaptation and learning from feedback", feedbackOk, "the stored JSON of the prescriptions is read with the state: planned effective sets equal the engine's volume"));
        var item = withState.First(); var stateMuscle = item.ParticipatingWithoutMagnitude![0].ToString(); string[] primaryNames = item.PrimaryMuscleGroups.Select(m => m.ToString()).ToArray();
        var now = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);
        RecoveryExposure Exposure(IReadOnlyList<string>? state) => new(now.AddHours(-1), [new RecoveryExercise([stateMuscle], [], 12m, 1m, true, "x", null, state)], "Normal", 7m, false);
        var plannedState = new RecoveryCandidate(Guid.Empty, 0, "t", [new RecoveryPlannedExercise([stateMuscle], [], 6, "x", null, [stateMuscle])]);
        var plannedNumber = new RecoveryCandidate(Guid.Empty, 0, "t", [new RecoveryPlannedExercise([stateMuscle], [], 6, "x")]);
        var recoveryOk = RecoveryAdvisor.Assess(plannedState, [Exposure([stateMuscle])], now, TrainingExperience.Intermediate).State == RecoveryState.Ready
            && RecoveryAdvisor.Assess(plannedNumber, [Exposure(null)], now, TrainingExperience.Intermediate).State != RecoveryState.Ready;
        checks.Add(("recovery", recoveryOk, "sets with no estimable magnitude neither tire the muscle nor limit a pending session; the same sets with a number do"));
        var loadOk = LoadMetrics.Direct([new DoseExercise("x", [stateMuscle], [], 4m, null, [stateMuscle])]).All(p => p.Key != stateMuscle) && LoadMetrics.Direct([new DoseExercise("x", [stateMuscle], [], 4m)]).Any(p => p.Key == stateMuscle);
        checks.Add(("statistics (load metrics)", loadOk, "the muscle is not given a volume it does not have; without the state it is as before"));
        var provider = new StateProvider(withState.ToDictionary(e => e.ExerciseId, e => (IReadOnlyList<string>)e.ParticipatingWithoutMagnitude!.Select(m => m.ToString()).ToList(), StringComparer.Ordinal));
        var mapped = Trazo.Application.Planning.ExerciseCandidateMapper.Map(runA.Items, new Trazo.Application.EngineConfig.EngineContext(provider, Trazo.Application.EngineConfig.CatalogFactsProvider.Instance)).Candidates;
        var mapperOk = mapped.Where(c => provider.States.ContainsKey(c.ExerciseId)).All(c => c.ParticipatingWithoutMagnitude is { Count: > 0 }) && mapped.Where(c => !provider.States.ContainsKey(c.ExerciseId)).All(c => c.ParticipatingWithoutMagnitude is null);
        checks.Add(("catalogue to candidate mapping", mapperOk, "a configuration that states the relation reaches the candidate; one that does not states none (no configuration in force states any today)"));
        var keeperItem = runA.Items.First(i => i.Id == item.ExerciseId);
        checks.Add(("contribution keeper", Trazo.Application.Catalog.ExerciseContributionKeeper.Keep(KeeperMeta(keeperItem), KeeperMeta(keeperItem), [stateMuscle]).ContainsKey(stateMuscle) == false, "no number is written for a muscle whose magnitude is not estimated (no default of 1 or 0.5)"));
        foreach (var (consumer, passes, basis) in checks) sb.AppendLine($"{consumer}\t{(passes ? "reads the state" : "DOES NOT")}\t{basis}");
        var consumersReady = checks.All(c => c.Passes);
        sb.AppendLine();
        sb.AppendLine("## 8. Transition from C to B (T1-T7), with the consumers read behaviourally");
        var criteria = TransitionAssessment.Evaluate(checks.Select(c => new ConsumerReadiness(c.Consumer, "a number per muscle plus the state", c.Passes, true, c.Basis)).ToList(),
            false, ProposalEvaluationV12.TransitionFacts(w).Reproducible, false, ProposalEvaluationV12.TransitionFacts(w).HistoricalCompatible, true, false);
        foreach (var c in criteria) sb.AppendLine($"{c.Id}  {c.State,-12}{c.Description}: {c.Evidence}");
        sb.AppendLine($"transition complete: {TransitionAssessment.Complete(criteria)}");
        sb.AppendLine($"all eight consumers read the state: {consumersReady}");
        sb.AppendLine();

        // ---- determinism: the same scenario generated twice gives the same plan
        var again = scenarios.Count(s => Generate(s, runA.Candidates)?.Key == Generate(s, runA.Candidates)?.Key);
        sb.AppendLine("## 9. Regeneration");
        sb.AppendLine($"scenarios whose plan is identical when generated twice with the same inputs: {again} of {scenarios.Count}");
        return sb.ToString().ReplaceLineEndings("\n");
    }
}
