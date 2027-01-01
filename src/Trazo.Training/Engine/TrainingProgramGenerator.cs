namespace Trazo.Training;

/// <summary>
/// First deterministic draft generator. It only selects from explicitly supplied, reviewed catalog metadata.
/// It does not infer exercise properties from names or automatically publish/apply the generated plan.
///
/// Flow of <see cref="Generate"/> (one call produces ONE block/mesocycle of 1–52 weeks):
///  1. Validate the request and the catalog (structural errors are returned, never thrown).
///  2. Pick the split (a week, or a continuous rotation of sessions) (<see cref="TrainingSessionRotation"/>) and, per session, one exercise per movement
///     pattern from the reviewed catalog (goal, level, equipment, exclusions; best SelectionPriority,
///     optionally rotated within a small curated pool, see <see cref="RotateCuratedPool"/>).
///  3. Add 1–4 accessory exercises per session according to the session time budget and the
///     weekly muscle deficit (<see cref="AddOptionalAccessoryExercises"/>).
///  4. <see cref="TrainingProgramVolumeAllocator"/> distributes working sets towards weekly targets
///     under time and per-exercise limits.
///  5. Warm-up guidance, then either the explicit deload or the intra-block progression
///     (introductory week). A deload is never applied automatically.
///  6. Quality report (non-blocking warnings) and structural validation of the final plan.
/// Every threshold in this file is an internal product heuristic unless a comment says otherwise;
/// none is a figure prescribed by ACSM. Macrocycle phases are NOT built here (see
/// <see cref="TrainingMacrocycleDraftBuilder"/>); the professional decides how blocks are chained.
/// </summary>
public static partial class TrainingProgramGenerator
{
    private const decimal SecondsPerRepEstimate = 2.5m;
    private const int TransitionSecondsPerExercise = 45;
    private const int WarmupAndTransitionsMinutes = 5;
    private const decimal QuadAccessoryGluteTargetBufferSets = 6m;
    internal const string NoPullingWarning = "Con el material marcado no hay ningún ejercicio de tirón, así que este programa no incluye tracción y la espalda y los bíceps quedan poco trabajados. Bandas elásticas, mancuernas, una barra de dominadas o una barra con soporte permitirían añadirla. Sin tirón, un plan nuevo usa como máximo tres días por semana.";

    public const string EngineVersion = "0.44.0";
    // The main lift of a strength session is raised above three sets only while the session's compound lifts stay
    // within this share of the time offered.
    private const decimal StrengthMainLiftTimeShare = 0.85m;

    /// <param name="observer">
    /// Optional, passive (F5.1, see <see cref="ISelectionObserver"/>): it is told how the exercises were chosen and can neither change nor
    /// see back into the generation. Null, the default, observes nothing.
    /// </param>
    public static TrainingProgramGenerationResult Generate(
        TrainingProgramGenerationRequest request,
        IReadOnlyCollection<TrainingExerciseCandidate> catalog,
        ISelectionObserver? observer = null)
    {
        // Generate may build the plan up to four times; the observation numbers the builds and says which one is returned.
        // One observed run: its numbering, limit and counters live in this object and nowhere else (see SelectionRun).
        var run = SelectionRun.Start(observer);
        run?.Declare(request, catalog);
        var attempts = 0;
        var attemptOf = run is null ? null : new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        TrainingProgramGenerationResult Run(TrainingProgramGenerationRequest built, bool preferDirectHinge, out bool dropped)
        {
            var watch = run is null ? null : new SelectionWatch(run, ++attempts);
            watch?.Emit(a => new BuildStarted(a, preferDirectHinge, built.RulesBeforeWeeklyVolume, built.SelectionSeed, built.Goal.ToString(), built.Experience.ToString()));
            var outcome = Build(built, catalog, preferDirectHinge, out dropped, watch);
            var attempt = attempts;
            watch?.Emit(a => new BuildFinished(a, outcome.Succeeded,
                outcome.Prescription?.Sessions.SelectMany(session => session.Exercises).Select(e => e.ExerciseId).ToArray() ?? [], outcome.Errors.ToArray()));
            attemptOf?.TryAdd(outcome, attempt);
            return outcome;
        }
        TrainingProgramGenerationResult Return(TrainingProgramGenerationResult returned)
        {
            if (run is not null)
            {
                var returnedAttempt = attemptOf!.TryGetValue(returned, out var attempt) ? attempt : 0;
                if (returnedAttempt > 0) new SelectionWatch(run, returnedAttempt).Emit(a => new ResultReturned(a));
                run.Finish(returned.Succeeded, returnedAttempt);
            }
            return returned;
        }

        var result = Run(request, preferDirectHinge: true, out var droppedQuadricepsWork);
        if (!droppedQuadricepsWork || !result.Succeeded) return Return(result);
        // Better hamstring work is not bought with the quadriceps: when taking out the deadlift that also trains them would
        // cost them sets that no other exercise gives back, the plan keeps it. Decided on the allocation alone: an exercise added
        // afterwards for a shortfall does not change which hinge leads.
        var alone = request with { RulesBeforeWeeklyVolume = true };
        var preferred = request.RulesBeforeWeeklyVolume ? result : Run(alone, preferDirectHinge: true, out _);
        var kept = Run(alone, preferDirectHinge: false, out _);
        if (!kept.Succeeded || !preferred.Succeeded) return Return(result);
        var keptSets = QuadricepsSets(kept, catalog);
        var preferredSets = QuadricepsSets(preferred, catalog);
        var keepsTheDeadlift = keptSets - preferredSets >= QuadricepsSetsWorthKeeping;
        if (run is not null) new SelectionWatch(run, attempts).Emit(a => new AttemptsCompared(a, preferredSets, keptSets, QuadricepsSetsWorthKeeping, keepsTheDeadlift));
        if (!keepsTheDeadlift) return Return(result);
        return Return(request.RulesBeforeWeeklyVolume ? kept : Run(request, preferDirectHinge: false, out _));
    }

    /// <summary>
    /// Someone who asked for more shoulder gets rear-delt work too, and the allocator, which counts the shoulder as one
    /// muscle, then gives the lateral raise fewer sets. The raise keeps its direct dose when the session has the time.
    /// </summary>
    private static IReadOnlyList<TrainingSessionPrescription> KeepAskedLateralDose(
        TrainingProgramGenerationRequest request, IReadOnlyCollection<TrainingExerciseCandidate> catalog,
        IReadOnlyList<TrainingSessionPrescription> sessions)
    {
        if (request.Density is not null || request.RulesBeforeRoles || request.RulesBeforeWeeklyVolume ||
            request.Goal != TrainingGoal.Hypertrophy ||
            !(request.MuscleVolumeTargets ?? []).Any(t =>
                t.MuscleGroup == TrainingMuscleGroup.Deltoids && t.Priority > 0 && !t.Maintenance && !t.Learned))
            return sessions;
        var lateralIds = catalog
            .Where(c => c.MovementPattern == TrainingMovementPattern.Accessory && Direct(c, TrainingMuscleFunction.LateralDeltoid))
            .Select(c => c.ExerciseId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return sessions.Select(session =>
        {
            var raised = session with
            {
                Exercises = session.Exercises
                    .Select(e => lateralIds.Contains(e.ExerciseId) && e.Sets < DirectLateralDeltoidSets ? e with { Sets = DirectLateralDeltoidSets } : e)
                    .ToArray()
            };
            var seconds = TrainingProgramVolumeAllocator.EstimateDurationSeconds(raised);
            return seconds <= request.MaximumSessionDurationMinutes * 60m && !raised.Exercises.SequenceEqual(session.Exercises)
                ? raised with { EstimatedDurationMinutes = (int)Math.Ceiling(seconds / 60m) }
                : session;
        }).ToArray();
    }

    /// <summary>
    /// The lateral raises cost time, and in a short session the allocator can take it from the hip hinge. A week left under
    /// its minimum of hamstring work gets the set back on a lift that already trains them; where the time does not allow it,
    /// another accessory of that session (never a lateral raise) gives up a set.
    /// </summary>
    private static IReadOnlyList<TrainingSessionPrescription> KeepHamstringFloor(
        TrainingProgramGenerationRequest request, IReadOnlyCollection<TrainingExerciseCandidate> catalog,
        IReadOnlyList<TrainingSessionPrescription> sessions, decimal weeksPerUnit)
    {
        if (request.Density is not null || request.RulesBeforeRoles || request.RulesBeforeWeeklyVolume ||
            request.Goal != TrainingGoal.Hypertrophy)
            return sessions;
        var result = sessions.ToArray();
        var hinges = FullHamstringHinges(catalog);
        var givingUp = catalog
            .Where(c => c.MovementPattern == TrainingMovementPattern.Accessory && !Direct(c, TrainingMuscleFunction.LateralDeltoid) &&
                !c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings))
            .Select(c => c.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var limit = request.MaximumSessionDurationMinutes * 60m;
        foreach (var week in result.Select(s => s.WeekNumber).Distinct().ToArray())
        {
            decimal Hamstrings() => TrainingProgramVolumeAllocator.CalculateEffectiveVolume(result.Where(s => s.WeekNumber == week))
                .GetValueOrDefault(TrainingMuscleGroup.Hamstrings);
            for (var index = 0; index < result.Length && Hamstrings() < MinimumWeeklyHamstringSets * weeksPerUnit; index++)
            {
                var session = result[index];
                if (session.WeekNumber != week) continue;
                var hinge = session.Exercises.FirstOrDefault(e => hinges.Contains(e.ExerciseId) &&
                    e.Sets < TrainingProgramVolumeAllocator.MaximumSetsPerExerciseForBeginners &&
                    !TrainingProgramVolumeAllocator.ExceedsSessionDose(session, e));
                if (hinge is null) continue;
                var exercises = session.Exercises.Select(e => e.Order == hinge.Order ? e with { Sets = e.Sets + 1 } : e).ToArray();
                var changed = session with { Exercises = exercises };
                while (TrainingProgramVolumeAllocator.EstimateDurationSeconds(changed) > limit &&
                    changed.Exercises.LastOrDefault(e => e.Sets > 1 && givingUp.Contains(e.ExerciseId)) is { } extra)
                    changed = changed with { Exercises = changed.Exercises.Select(e => e.Order == extra.Order ? e with { Sets = e.Sets - 1 } : e).ToArray() };
                var seconds = TrainingProgramVolumeAllocator.EstimateDurationSeconds(changed);
                if (seconds <= limit)
                    result[index] = changed with { EstimatedDurationMinutes = (int)Math.Ceiling(seconds / 60m) };
            }
        }
        return result;
    }

    /// <summary>
    /// The hinges whose set counts as direct hamstring work: where the week's missing hamstring set is given back. It asks how much the hinge counts for the
    /// hamstrings, so it is the principal contribution (0.7 or more; 1.0 for every hinge of the legacy set), not the exercise's primary-muscle role.
    /// </summary>
    internal static IReadOnlySet<string> FullHamstringHinges(IEnumerable<TrainingExerciseCandidate> catalog) => catalog
        .Where(c => c.MovementPattern == TrainingMovementPattern.Hinge && MuscleContribution.IsPrincipal(c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings)))
        .Select(c => c.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a hinge counts for the hamstrings in a way that matters: a relevant contribution (0.5 or more), which keeps a deadlift or a Romanian deadlift and leaves out the
    /// glute-only and upper-back variants. A hamstring contribution that is merely present (a small one) does not make a hinge a hamstring hinge.
    /// </summary>
    internal static bool HingeTrainsHamstrings(TrainingExerciseCandidate candidate) =>
        MuscleContribution.IsRelevant(candidate.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings));

    private const decimal QuadricepsSetsWorthKeeping = 3m;
    private const decimal MinimumWeeklyHamstringSets = 4m;
    private const int MinimumMinutesForRearSlot = 60;

    private static decimal QuadricepsSets(TrainingProgramGenerationResult result, IReadOnlyCollection<TrainingExerciseCandidate> catalog)
    {
        var work = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in catalog)
            work[candidate.ExerciseId] = candidate.Contributions().GetValueOrDefault(TrainingMuscleGroup.Quadriceps);
        var sessions = result.Prescription!.Sessions;
        var firstWeek = sessions.Min(s => s.WeekNumber);
        return sessions.Where(s => s.WeekNumber == firstWeek).SelectMany(s => s.Exercises)
            .Sum(e => e.Sets * work.GetValueOrDefault(e.ExerciseId));
    }

    private static TrainingProgramGenerationResult Build(
        TrainingProgramGenerationRequest request,
        IReadOnlyCollection<TrainingExerciseCandidate> catalog,
        bool preferDirectHinge,
        out bool droppedQuadricepsWork,
        SelectionWatch? watch = null)
    {
        droppedQuadricepsWork = false;
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(catalog);

        var inputErrors = ValidateRequest(request, out var inputCodes);
        if (inputErrors.Count > 0)
        {
            watch?.Emit(a => new RunRejected(a, RunRejectionGate.Request, inputErrors.Count) { Codes = inputCodes });
            return new(null, inputErrors);
        }

        var candidateErrors = ValidateCatalog(catalog, out var catalogCodes);
        if (candidateErrors.Count > 0)
        {
            watch?.Emit(a => new RunRejected(a, RunRejectionGate.Catalog, candidateErrors.Count) { Codes = catalogCodes });
            return new(null, candidateErrors);
        }

        var unit = GenerationUnit.For(request);
        var excluded = new HashSet<string>(request.ExcludedExerciseIds, StringComparer.OrdinalIgnoreCase);
        var equipment = new HashSet<string>(
            request.AvailableEquipment
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(NormalizeEquipmentToken),
            StringComparer.OrdinalIgnoreCase);
        var selectionWarnings = new List<string>();
        var notices = new SortedSet<string>(StringComparer.Ordinal);
        int Score(TrainingExerciseCandidate candidate) =>
            TrainingExerciseSelection.Score(candidate, request.Goal, request.Experience);
        // Candidates of a pattern that fit the profile, best first. Ties are broken with the plan seed, never by id.
        var compatibleByPattern = new Dictionary<TrainingMovementPattern, TrainingExerciseCandidate[]>();
        bool HasHamstringAccessory() => catalog.Any(x => x.MovementPattern == TrainingMovementPattern.Accessory
            && x.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings) && (x.IsReviewed || x.IsOwnedByCurrentProfessional)
            && IsAccessoryGoalCompatible(x, request.Goal) && (int)x.MinimumExperience <= (int)request.Experience
            // A curl done with nothing at all is hard to load: it adds knee flexion but does not stand in for the
            // hamstring work of the loaded hinge.
            && x.RequiredEquipment.Count > 0
            && (equipment.Count == 0 || HasRequiredEquipment(x.RequiredEquipment, equipment)) && !excluded.Contains(x.ExerciseId));
        // What a pattern can be trained with: what the profile can do, preferably marked for its goal, best first. The lift a
        // person declared is looked for here, before the preferences that shape the ordinary slots (see Compatible).
        var fittingByPattern = new Dictionary<TrainingMovementPattern, TrainingExerciseCandidate[]>();
        // The first hard filter that rules an exercise out of its pattern's pool; null when it can be used. The pool is built with it,
        // so what the observation reports as discarded is exactly what the generator discards.
        string? PoolDiscard(TrainingExerciseCandidate x) =>
            !(x.IsReviewed || x.IsOwnedByCurrentProfessional) ? "NotReviewed"
            : (int)x.MinimumExperience > (int)request.Experience ? "ExperienceTooHigh"
            : !(equipment.Count == 0 || HasRequiredEquipment(x.RequiredEquipment, equipment)) ? "MissingEquipment"
            : excluded.Contains(x.ExerciseId) ? "Excluded"
            : null;
        // The finer cause of a discard, for the trace only: it names what the predicate above already failed on (the first required token the profile lacks,
        // the level the exercise asks for). It never decides anything.
        string? PoolDiscardDetail(TrainingExerciseCandidate x, string why) => why switch
        {
            "MissingEquipment" => x.RequiredEquipment.Select(NormalizeEquipmentToken).FirstOrDefault(token => !equipment.Contains(token)),
            "ExperienceTooHigh" => x.MinimumExperience.ToString(),
            _ => null
        };
        TrainingExerciseCandidate[] Fitting(TrainingMovementPattern pattern)
        {
            if (fittingByPattern.TryGetValue(pattern, out var cached)) return cached;
            var usable = catalog
                .Where(x => x.MovementPattern == pattern && PoolDiscard(x) is null)
                .ToArray();
            var goalFallback = false;
            var fitting = usable.Where(x => x.SuitableGoals.Contains(request.Goal)).ToArray();
            // With little material nothing of a pattern may be marked for the goal (a bodyweight squat in a strength plan).
            // The pattern is then trained with what there is, and the plan says so, instead of not being generated at all.
            if (fitting.Length == 0 && usable.Length > 0)
            {
                fitting = usable;
                goalFallback = true;
                notices.Add(TrainingPlanNotices.MovementUnsuited);
                selectionWarnings.Add($"Ningún ejercicio de patrón {pattern} pensado para este objetivo es compatible con el material y las limitaciones indicadas; se usa el mejor disponible, que puede no admitir mucha carga.");
            }
            var ranked = fitting
                .OrderByDescending(Score)
                .ThenBy(x => TrainingExerciseSelection.TieBreak(request.SelectionSeed, x.ExerciseId))
                .ThenBy(x => x.ExerciseId, StringComparer.Ordinal)
                .ToArray();
            watch?.Emit(a => new PatternPoolObserved(a, pattern, goalFallback, catalog.Where(x => x.MovementPattern == pattern).Select(x =>
            {
                if (PoolDiscard(x) is { } why) return new PoolEntry(x.ExerciseId, why, null, null, null) { DetailCode = PoolDiscardDetail(x, why) };
                var rank = Array.FindIndex(ranked, y => ReferenceEquals(y, x));
                return rank < 0
                    ? new PoolEntry(x.ExerciseId, "GoalMismatch", null, null, null)
                    : new PoolEntry(x.ExerciseId, null, Score(x), TrainingExerciseSelection.TieBreak(request.SelectionSeed, x.ExerciseId), rank);
            }).ToArray()));
            return fittingByPattern[pattern] = ranked;
        }
        bool LacksOnlyTheMaterial(TrainingMovementPattern pattern) => equipment.Count > 0 && catalog.Any(x =>
            (x.IsReviewed || x.IsOwnedByCurrentProfessional) && x.MovementPattern == pattern &&
            (int)x.MinimumExperience <= (int)request.Experience && !excluded.Contains(x.ExerciseId));
        TrainingExerciseCandidate[] Compatible(TrainingMovementPattern pattern)
        {
            if (compatibleByPattern.TryGetValue(pattern, out var cached)) return cached;
            var fitting = Fitting(pattern);
            // The hinge is the only compound slot that trains the hamstrings. Whenever the profile has a hinge
            // that counts for them (a deadlift or a Romanian deadlift), the glute-only and upper-back variants (bridge, hip
            // thrust, rack pull) are left out of the slot.
            static bool TrainsHamstrings(TrainingExerciseCandidate x) => HingeTrainsHamstrings(x);
            if (pattern == TrainingMovementPattern.Hinge && fitting.Any(TrainsHamstrings))
            {
                var before = fitting;
                fitting = fitting.Where(TrainsHamstrings).ToArray();
                watch?.Emit(a => new PatternNarrowed(a, pattern, "HingeThatTrainsHamstrings", SelectionWatch.Ids(before.Except(fitting))));
            }
            // Without a hamstring accessory (a garage with no leg curl) the hinge is the only direct work they can get, so
            // outside strength plans it is one that counts them whole (a Romanian deadlift) when there is one.
            static bool TrainsHamstringsDirectly(TrainingExerciseCandidate x) =>
                x.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings);
            if (pattern == TrainingMovementPattern.Hinge && request.Goal != TrainingGoal.Strength &&
                fitting.Any(TrainsHamstringsDirectly) && !HasHamstringAccessory())
            {
                var before = fitting;
                fitting = fitting.Where(TrainsHamstringsDirectly).ToArray();
                watch?.Emit(a => new PatternNarrowed(a, pattern, "HingeDirectHamstringsWithoutAccessory", SelectionWatch.Ids(before.Except(fitting))));
            }
            return compatibleByPattern[pattern] = fitting;
        }

        // Nothing to pull with (no equipment, or only things that cannot be rowed or hung from) is no reason to refuse a plan:
        // it is built without pulling and says so, with a week of its own (see WithoutPulling).
        var cannotPull = new[] { TrainingMovementPattern.HorizontalPull, TrainingMovementPattern.VerticalPull }
            .All(pattern => Compatible(pattern).Length == 0 && LacksOnlyTheMaterial(pattern) && !catalog.Any(x =>
                // Exercises the person excluded do not count as missing material: that still fails and says so.
                (x.IsReviewed || x.IsOwnedByCurrentProfessional) && x.MovementPattern == pattern &&
                (int)x.MinimumExperience <= (int)request.Experience && HasRequiredEquipment(x.RequiredEquipment, equipment)));
        if (cannotPull)
        {
            unit = request.KeepsWeekWithoutPulling
                ? unit with { Templates = TrainingSessionRotation.WithoutPullDays(unit.Templates) }
                : TrainingSessionRotation.WithoutPulling(unit);
            selectionWarnings.Add(NoPullingWarning);
        }
        var (sessionPatterns, liftPriorities) = PlanSessionPatterns(unit.Templates, request, Compatible, Fitting);
        selectionWarnings.AddRange(liftPriorities.Warnings);
        if (liftPriorities.Warnings.Count > 0) notices.Add(TrainingPlanNotices.LiftPriority);
        // Who leads each session and with which pattern it opens (the warnings are localised text and are not carried).
        watch?.Emit(a => new PlanLeadsDeclared(a, Enumerable.Range(0, unit.Templates.Count)
            .Select(i => new SessionLead(i, liftPriorities.Lead[i]?.ToString(), sessionPatterns[i].Count > 0 ? sessionPatterns[i][0].ToString() : null, [])).ToArray()));
        var supersetPairs = SupersetPairing(request, catalog);
        var sessions = new List<TrainingSessionPrescription>();
        // Hip extensions added as accessory work for emphasized glutes: of the hinge pattern, but not compound lifts.
        var addedAsAccessory = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // The sessions of ONE unit (a week of a calendar plan, one pass through the cycle of a sequence plan) are chosen here. Their
        // selection does not depend on the week: it is stable across weeks to support measurable progression, and variety is managed
        // within the unit, not across the mesocycle. The unit is allocated once and then laid out over the weeks of the block.
        const int week = 1;
        var selectedThisWeek = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var dayIndex = 0; dayIndex < unit.Templates.Count; dayIndex++)
        {
            var sessionTemplate = unit.Templates[dayIndex];
            var requiredPatterns = sessionPatterns[dayIndex];
            var prescriptions = new List<TrainingExercisePrescription>();
            for (var patternIndex = 0; patternIndex < requiredPatterns.Count; patternIndex++)
            {
                var pattern = requiredPatterns[patternIndex];
                // A session given to a declared family is built around its lift, whatever the slot would prefer otherwise: the
                // deadlift is not left out of the plan of someone with no leg curl because a Romanian deadlift trains the hamstrings more.
                var fromFitting = liftPriorities.Lead[dayIndex] == pattern;
                var compatibleCandidates = fromFitting ? Fitting(pattern) : Compatible(pattern);
                watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "Initial", SelectionWatch.Ids(compatibleCandidates)));
                // What the slot is built around (declared before the narrowing steps so that the trace can say it when the gap opens; the expressions are the ones
                // the slot always used, moved up).
                var isFirstExercise = prescriptions.Count == 0;
                var strength = request.Goal == TrainingGoal.Strength;
                var leads = strength ? isFirstExercise : liftPriorities.Lead[dayIndex] == pattern;
                // The gap of this slot, as the trace names it (see SelectionIds), and what ended it. Passive: they only describe what the slot does.
                string GapOf(int a) => SelectionIds.MainGap(a, 0, dayIndex, patternIndex);
                string? substitutedBy = null;
                watch?.Emit(a => new GapOpened(a, GapOf(a), GapKind.Main, dayIndex, sessionTemplate.Title, patternIndex, pattern.ToString(), null, null, null,
                    fromFitting ? "Fitting" : "Compatible", compatibleCandidates.Length, leads, null));
                void Resolved(GapOutcome outcome, string reason, string rule) => watch?.Emit(a =>
                    new GapResolved(a, GapOf(a), outcome, null, null, ObservationState.NotApplicable, rule, null, [], [], reason));
                // A narrowing step that took candidates out of the slot: one event per step that removed something.
                void Reduced(IReadOnlyList<TrainingExerciseCandidate> before, IReadOnlyList<TrainingExerciseCandidate> after, string rule, SelectionDisposition disposition)
                {
                    if (watch is null) return;
                    var kept = new HashSet<TrainingExerciseCandidate>(after, ReferenceEqualityComparer.Instance);
                    var removed = before.Where(x => !kept.Contains(x)).Select(x => new RemovedCandidate(x.ExerciseId, disposition, rule, null)).ToArray();
                    if (removed.Length > 0) watch.Emit(a => new CandidatesEvaluated(a, GapOf(a), rule, SelectionWatch.Ids(after), removed));
                }

                if (pattern == TrainingMovementPattern.Core)
                {
                    // Core is optional work: a profile without a compatible core exercise still gets its plan.
                    var direct = compatibleCandidates.Where(IsDirectCoreExercise).ToArray();
                    var beforeCore = compatibleCandidates;
                    if (direct.Length > 0) compatibleCandidates = direct;
                    if (compatibleCandidates.Length == 0)
                    {
                        watch?.Emit(a => new SlotSkipped(a, dayIndex, sessionTemplate.Title, pattern, "CoreWithoutCandidate"));
                        Resolved(GapOutcome.Skipped, "CoreWithoutCandidate", "M-02");
                        continue;
                    }
                    watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "CoreDirectOnly", SelectionWatch.Ids(compatibleCandidates)));
                    Reduced(beforeCore, compatibleCandidates, "M-02", SelectionDisposition.ExcludedByReduction);

                }

                // Vertical and horizontal pulling both train the lats/upper back. Do not
                // reject an otherwise complete beginner plan merely because a limited
                // equipment profile cannot perform a vertical pull (e.g. no cable or
                // assisted-pull-up machine). Substitute a horizontal row when this session
                // has no horizontal pull; if it already has one, retain that exposure and
                // omit the unavailable direction rather than duplicate the same pattern.
                if (compatibleCandidates.Length == 0 && pattern == TrainingMovementPattern.VerticalPull)
                {
                    var hasHorizontalPull = requiredPatterns.Take(patternIndex)
                        .Contains(TrainingMovementPattern.HorizontalPull);
                    if (hasHorizontalPull)
                    {
                        watch?.Emit(a => new SlotSkipped(a, dayIndex, sessionTemplate.Title, pattern, "VerticalPullOmittedHasHorizontalPull"));
                        Resolved(GapOutcome.Skipped, "VerticalPullOmittedHasHorizontalPull", "M-03");
                        continue;
                    }

                    compatibleCandidates = Compatible(TrainingMovementPattern.HorizontalPull);
                    substitutedBy = "SubstitutedByHorizontalPull";
                    watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "SubstitutedByHorizontalPull", SelectionWatch.Ids(compatibleCandidates)));

                }

                if (cannotPull && pattern is TrainingMovementPattern.HorizontalPull or TrainingMovementPattern.VerticalPull)
                {
                    watch?.Emit(a => new SlotSkipped(a, dayIndex, sessionTemplate.Title, pattern, "NoMaterialToPull"));
                    Resolved(GapOutcome.Skipped, "NoMaterialToPull", "M-04");
                    continue;
                }

                // The same idea for the two patterns a limitation or a small home gym can leave empty: overhead
                // pressing (shoulder) and single-leg work (knee). The session keeps its sibling pattern when it
                // has one (horizontal press, hinge) and receives it as a substitute when it does not. The
                // omission is reported in the plan's warnings. When it is the material that rules out every row, a
                // vertical pull takes its place if there is one (a pull-up bar and nothing else). Squat, hinge
                // and horizontal press are never dropped: without them it fails, explained below.
                if (compatibleCandidates.Length == 0 &&
                    (pattern is TrainingMovementPattern.VerticalPush or TrainingMovementPattern.SingleLeg ||
                        (pattern == TrainingMovementPattern.HorizontalPull && LacksOnlyTheMaterial(pattern) &&
                            Compatible(TrainingMovementPattern.VerticalPull).Length > 0)))
                {
                    var sibling = pattern switch
                    {
                        TrainingMovementPattern.VerticalPush => TrainingMovementPattern.HorizontalPush,
                        TrainingMovementPattern.HorizontalPull => TrainingMovementPattern.VerticalPull,
                        _ => TrainingMovementPattern.Hinge
                    };
                    var substitutes = Compatible(sibling);
                    if (requiredPatterns.Contains(sibling) || substitutes.Length == 0)
                    {
                        if (requiredPatterns.Contains(sibling))
                        {
                            watch?.Emit(a => new SlotSkipped(a, dayIndex, sessionTemplate.Title, pattern, "PatternMissingSiblingRequired"));
                            Resolved(GapOutcome.Skipped, "PatternMissingSiblingRequired", "M-05");
                            notices.Add(TrainingPlanNotices.MovementMissing);
                            selectionWarnings.Add($"'{sessionTemplate.Title}': ningún ejercicio de patrón {pattern} es compatible con el material, el nivel y las exclusiones o limitaciones indicadas; la sesión lo omite y conserva el patrón {sibling}.");
                            continue;
                        }
                    }
                    else
                    {
                        notices.Add(TrainingPlanNotices.MovementMissing);
                        selectionWarnings.Add($"'{sessionTemplate.Title}': ningún ejercicio de patrón {pattern} es compatible con el material, el nivel y las exclusiones o limitaciones indicadas; se sustituye por un ejercicio de patrón {sibling}.");
                        compatibleCandidates = substitutes;
                        substitutedBy = "SubstitutedBySibling";
                        watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "SubstitutedBySibling", SelectionWatch.Ids(compatibleCandidates)));
                    }
                }

                // TRAZO: an exercise never appears twice in one session. When the only exercise that fits this pattern is
                // already in the session (typical with little equipment: one row serves both pulling patterns), the
                // pattern is covered and is skipped instead of repeating the exercise.
                var notYetInSession = compatibleCandidates
                    .Where(x => !prescriptions.Any(p => string.Equals(p.ExerciseId, x.ExerciseId, StringComparison.OrdinalIgnoreCase)))
                    .ToArray();
                if (compatibleCandidates.Length > 0 && notYetInSession.Length == 0)
                {
                    watch?.Emit(a => new SlotSkipped(a, dayIndex, sessionTemplate.Title, pattern, "OnlyCandidatesAlreadyInSession"));
                    Resolved(GapOutcome.Skipped, "OnlyCandidatesAlreadyInSession", "M-06");
                    continue;
                }
                Reduced(compatibleCandidates, notYetInSession, "M-06", SelectionDisposition.ExcludedByReduction);
                compatibleCandidates = notYetInSession;
                watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "NotYetInSession", SelectionWatch.Ids(compatibleCandidates)));

                if (compatibleCandidates.Length == 0)
                {
                    watch?.Emit(a => new SlotSkipped(a, dayIndex, sessionTemplate.Title, pattern, "NoCandidateFailure"));
                    Resolved(GapOutcome.Failed, "NoCandidateFailure", "M-07");
                    return Failure(BuildCandidateDiagnostic(pattern, request, catalog, equipment, excluded));
                }

                // The main lift of a strength session must accept high loads: a barbell or a guided machine,
                // never a goblet squat, a dumbbell squat or a push-up, whenever the profile has one.
                // The lift a session is built around (leads, above): in a strength plan the one the slot planner put first; in a hypertrophy plan only
                // the family the person asked to get stronger at, in the sessions chosen for it (never by position).
                if (leads)
                {
                    var heavy = compatibleCandidates.Where(StrengthAptitudes.IsHigh).ToArray();
                    if (heavy.Length > 0)
                    {
                        Reduced(compatibleCandidates, heavy, "M-08", SelectionDisposition.ExcludedByReduction);
                        compatibleCandidates = heavy;
                        watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "HighLoadAptitudeOnly", SelectionWatch.Ids(compatibleCandidates)));
                    }
                    // A family the person declared is trained through the lift itself, or a variation of it when the profile does not
                    // have it: getting stronger at the squat is not done with a leg press, nor at the deadlift with a hip thrust.
                    // In a strength plan the session is built around the lift itself whether it was declared or not: with several heavy
                    // lifts tied on score, the plan seed used to decide between the squat, the deadlift or the bench press and a variation.
                    if (liftPriorities.Lead[dayIndex] == pattern || (strength && !request.BeforeSpecificity))
                    {
                        var beforeSpecific = compatibleCandidates;
                        compatibleCandidates = TrainingLiftPriorities.MostSpecific(compatibleCandidates);
                        Reduced(beforeSpecific, compatibleCandidates, "M-09", SelectionDisposition.ExcludedByReduction);
                        watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "MostSpecificToDeclaredLift", SelectionWatch.Ids(compatibleCandidates)));
                    }
                }

                // Without a declaration, the squat and the bench press are still practised with the lift itself wherever the week
                // trains them again: one exposure a week of the lift is little practice for getting stronger at it. The deadlift
                // is left out, since a second heavy exposure of it costs the most to recover from.
                if (!leads && strength && !request.BeforeSpecificity &&
                    pattern is TrainingMovementPattern.Squat or TrainingMovementPattern.HorizontalPush &&
                    liftPriorities.Lead.Count(family => family == pattern) != 1)   // a lift declared once keeps its own branch below
                {
                    var lifts = TrainingLiftPriorities.MostSpecific(compatibleCandidates.Where(StrengthAptitudes.IsHigh).ToArray());
                    if (lifts.Any(x => x.LiftSpecificity is not null))
                    {
                        Reduced(compatibleCandidates, lifts, "M-09", SelectionDisposition.ExcludedByReduction);
                        compatibleCandidates = lifts;
                        watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "MostSpecificToDeclaredLift", SelectionWatch.Ids(compatibleCandidates)));
                    }
                }

                // A dense session prefers, among the exercises about as good as the best one, those it can alternate.
                if (request.Density is { Supersets: true, PreferPairableExercises: true })
                {
                    var best = compatibleCandidates.Max(Score);
                    var pairable = compatibleCandidates
                        .Where(x => best - Score(x) <= PoolPriorityWindow && TrainingSupersetPairing.IsEligible(x)).ToArray();
                    if (pairable.Length > 0)
                    {
                        Reduced(compatibleCandidates, pairable, "M-10", SelectionDisposition.RemovedByPreference);
                        compatibleCandidates = pairable;
                        watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "PairableForSupersets", SelectionWatch.Ids(compatibleCandidates)));
                    }
                }

                // Deadlifts that also extend the knee count only part of their work for the hamstrings and no study measures
                // their growth; a Romanian deadlift or a good morning trains them directly. A hypertrophy unit that has no such
                // hinge yet takes one first; later hinges are free. A lift the person declared is not touched, and a running
                // plan keeps the compound it was using, so that its loads go on progressing.
                if (preferDirectHinge && request.Goal == TrainingGoal.Hypertrophy && pattern == TrainingMovementPattern.Hinge && !leads)
                {
                    var preferred = PreferDirectHamstringHinge(
                        compatibleCandidates, Score, catalog, sessions.SelectMany(x => x.Exercises).Concat(prescriptions), request.PreviousBlockExerciseIds);
                    droppedQuadricepsWork |= compatibleCandidates.Except(preferred)
                        .Any(c => MuscleContribution.HasAny(c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Quadriceps)));
                    Reduced(compatibleCandidates, preferred, "M-11", SelectionDisposition.RemovedByPreference);
                    compatibleCandidates = preferred;
                    watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "PreferDirectHamstringHinge", SelectionWatch.Ids(compatibleCandidates)));
                }

                // Strength progresses by adding load to the same lifts, so its selection depends only on the
                // profile and the plan seed: every block of the plan trains the same exercises on the same days.
                // The other goals rotate among the few best exercises from block to block.
                // The list as the slot holds it when it is about to be ordered: the pool order (P-07, T-02, P-08), shown with the values it was built from.
                watch?.Emit(a => new OrderingApplied(a, GapOf(a), SelectionOrderingIds.Pool,
                    TrainingSelectionRows.Pool(compatibleCandidates, Score, id => TrainingExerciseSelection.TieBreak(request.SelectionSeed, id))));
                var rotationMode = RotationMode.None;
                Action<RotationTrace>? traceRotation = watch is null ? null : t =>
                {
                    rotationMode = t.Mode;
                    watch.Emit(a => new RotationApplied(a, GapOf(a), t.Mode, t.Group, t.Families, t.Offset, t.PreviousUsed));
                };
                var ordered = strength || leads
                    ? compatibleCandidates
                    : RotateCuratedPool(compatibleCandidates, Score, request.RotationIndex ?? 0, request.PreviousBlockExerciseIds, request.IsDeload, traceRotation);
                watch?.Emit(a => new SlotNarrowed(a, dayIndex, sessionTemplate.Title, pattern, "OrderedOrRotated", SelectionWatch.Ids(ordered)));

                // Prefer the exercise used least elsewhere in this week's plan, but only among candidates about
                // as good as the best one: repeating a good exercise on two days is better than reaching for a
                // clearly worse one (a regression far below the user's level) just to add variety.
                // Never penalize an exercise for being selected in previous weeks: continuity
                // across a mesocycle supports progression and performance tracking.
                var bestScore = compatibleCandidates.Max(Score);
                // The main lift of a strength session is always the best heavy lift of its pattern.
                // A declared lift that leads only once a week keeps the other exposure of its family: variety must not leave a person with
                // less of the very lift they asked to get stronger at.
                var declaredPool = !leads && strength && liftPriorities.Lead.Count(family => family == pattern) == 1
                    ? TrainingLiftPriorities.MostSpecific(Fitting(pattern)
                            .Where(x => StrengthAptitudes.IsHigh(x) && !prescriptions.Any(p => string.Equals(p.ExerciseId, x.ExerciseId, StringComparison.OrdinalIgnoreCase)))
                            .ToArray())
                    : null;
                var declaredLift = declaredPool?.FirstOrDefault(x => x.LiftSpecificity is not null);
                // The candidates inside the priority window: the contest of the weekly-use rule. Held in a variable so the trace shows the list the choice used.
                var inWindow = leads || declaredLift is not null ? null : ordered.Where(x => bestScore - Score(x) <= PoolPriorityWindow).ToArray();
                // The weekly counters as the choice sees them (before this choice raises one), kept only when somebody observes.
                var usesBefore = watch is null ? null : new Dictionary<string, int>(selectedThisWeek, StringComparer.OrdinalIgnoreCase);
                if (inWindow is not null)
                {
                    watch?.Emit(a => new WindowApplied(a, GapOf(a), "M-13", bestScore, PoolPriorityWindow, SelectionWatch.Ids(inWindow),
                        SelectionWatch.Ids(ordered.Where(x => !inWindow.Any(w => ReferenceEquals(w, x))))));
                    watch?.Emit(a => new WeeklyUseObserved(a, GapOf(a), inWindow.Select(x => new WeeklyUse(x.ExerciseId, usesBefore!.GetValueOrDefault(x.ExerciseId))).ToArray()));
                }
                var candidate = leads
                    ? ordered[0]
                    : declaredLift ?? inWindow!.MinBy(x => selectedThisWeek.GetValueOrDefault(x.ExerciseId))!;
                // F5.9: an observer that also steers may name another of the eligible candidates; without one nothing changes.
                if (watch?.Steer(a => new SteeringPoint(a, GapOf(a), GapKind.Main, leads, SelectionWatch.Ids(ordered))) is { } steeredMain)
                    candidate = ordered.First(x => string.Equals(x.ExerciseId, steeredMain, StringComparison.Ordinal));

                selectedThisWeek[candidate.ExerciseId] = selectedThisWeek.GetValueOrDefault(candidate.ExerciseId) + 1;
                watch?.Emit(a => new SlotChosen(a, dayIndex, sessionTemplate.Title, pattern, candidate.ExerciseId,
                    leads ? "LeadsSession" : declaredLift is not null ? "DeclaredLiftSecondExposure" : "LeastUsedThisWeekWithinWindow", leads,
                    SelectionWatch.Ids(leads || declaredLift is not null ? (IEnumerable<TrainingExerciseCandidate>)ordered : ordered.Where(x => bestScore - Score(x) <= PoolPriorityWindow))));
                watch?.Emit(a => TrainingSelectionRows.MainSlotResolved(a, GapOf(a),
                    leads ? "LeadsSession" : declaredLift is not null ? "DeclaredLiftSecondExposure" : "LeastUsedThisWeekWithinWindow", substitutedBy,
                    new MainSlotFacts(ordered, compatibleCandidates, declaredLift is not null ? declaredPool : null, inWindow, candidate, leads, usesBefore, rotationMode),
                    Score, id => TrainingExerciseSelection.TieBreak(request.SelectionSeed, id)));

                // The slot planner puts the lift the session is built around first. From here on it is told apart by its role.
                var role = ExerciseRoles.For(request.Goal, pattern, leads);
                var (sets, minReps, maxReps, rir, rest, progression) = PrescriptionFor(
                    request.Goal, request.Experience, pattern, role,
                    highAptitude: StrengthAptitudes.IsHigh(candidate),
                    opensWithHeavyLift: isFirstExercise && TrainingExerciseSelection.IsHeavy(candidate),
                    rulesBeforeRoles: request.RulesBeforeRoles);
                // The long rest of a declared lift takes the time of other work. Where sessions are short, that work is a muscle's
                // weekly minimum, so the lift rests like the other heavy compounds of a hypertrophy plan.
                if (role == ExerciseRole.PrimaryLift && !strength && request.MaximumSessionDurationMinutes < MinutesForTheLongLiftRest)
                    rest = Math.Min(rest, ShortSessionLiftRestSeconds);
                (minReps, maxReps) = role == ExerciseRole.PrimaryLift
                    ? (minReps, maxReps)
                    : RepetitionsFor(request.Goal, request.Experience, candidate, minReps, maxReps);
                prescriptions.Add(new TrainingExercisePrescription(
                    candidate.ExerciseId,
                    candidate.CatalogVersion,
                    candidate.Name,
                    prescriptions.Count + 1,
                    sets,
                    minReps,
                    maxReps,
                    rir,
                    rest,
                    progression,
                    $"Patrón {pattern}; metadatos {(candidate.IsReviewed ? "revisados" : "aportados por el profesional propietario")}; compatible con objetivo, experiencia, material y exclusiones.",
                    candidate.PrimaryMuscleGroups.ToArray(),
                    candidate.SecondaryMuscleGroups.ToArray(),
                    EffectiveSecondaryMuscleGroups: candidate.EffectiveSecondaryMuscleGroups ?? [],
                    MuscleContributions: candidate.MuscleContributions, ParticipatingWithoutMagnitude: candidate.ParticipatingWithoutMagnitude, ParticipationUnknown: candidate.ParticipationUnknown,
                    Role: request.RulesBeforeRoles ? null : role));
            }

            // The main lift of a strength session gets its dose from the lift, not from the weekly muscle
            // accounting: three sets for beginners, four for intermediates and five for advanced lifters, as
            // long as the session keeps a margin inside the time offered. It is set before the accessories are
            // chosen so they see what the session already trains.
            if (request.Goal == TrainingGoal.Strength && prescriptions.Count > 0)
            {
                var mainLiftSets = request.Experience switch
                {
                    TrainingExperience.Beginner => 3,
                    TrainingExperience.Intermediate => 4,
                    _ => 5
                };
                var lead = Math.Max(0, prescriptions.FindIndex(ExerciseRoles.IsLeadLift));
                for (var mainSets = mainLiftSets; mainSets > prescriptions[lead].Sets; mainSets--)
                {
                    var raised = prescriptions.Select((exercise, index) => index == lead ? exercise with { Sets = mainSets } : exercise).ToArray();
                    var raisedSession = new TrainingSessionPrescription(
                        week, unit.Days[dayIndex], sessionTemplate.Title, WarmupAndTransitionsMinutes, raised);
                    if (TrainingProgramVolumeAllocator.EstimateDurationSeconds(raisedSession) >
                        request.MaximumSessionDurationMinutes * 60m * StrengthMainLiftTimeShare)
                        continue;
                    prescriptions[lead] = raised[lead];
                    break;
                }
            }

            AddOptionalAccessoryExercises(
                request, catalog, equipment, excluded, sessions,
                prescriptions, week, unit.Days[dayIndex], sessionTemplate.Title, unit.SessionsPerPeriod, unit.WeeksPerUnit,
                isLastSessionOfUnit: dayIndex > 0 && dayIndex == unit.Templates.Count - 1, supersetPairs, addedAsAccessory, watch, dayIndex);

            // Final duration is calculated after weekly sets have been allocated.
            sessions.Add(new TrainingSessionPrescription(
                week,
                unit.Days[dayIndex],
                sessionTemplate.Title,
                WarmupAndTransitionsMinutes,
                prescriptions,
                supersetPairs?.Invoke(prescriptions)));
        }

        // Accessory and core exercises: the allocator gives weekly volume to the compound lifts before them.
        var accessoryIds = catalog
            .Where(x => x.MovementPattern is TrainingMovementPattern.Accessory or TrainingMovementPattern.Core)
            .Select(x => x.ExerciseId)
            .Concat(addedAsAccessory)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var allocation = TrainingProgramVolumeAllocator.Allocate(
            sessions, request.Goal, request.Experience, request.MuscleVolumeTargets,
            request.MaximumSessionDurationMinutes, accessoryIds, unit.WeeksPerUnit, unit.SessionsPerPeriod);
        if (!allocation.Succeeded)
            return new(null, allocation.Errors);
        var filled = FillShortfalls(request, catalog, equipment, excluded, allocation.Sessions, unit.SessionsPerPeriod, unit.WeeksPerUnit, watch);
        var balanced = TrainingProgramBalancer.Balance(
            filled, catalog, request.Goal, request.MaximumSessionDurationMinutes,
            TrainingProgramVolumeAllocator.GetWeeklyCeilings(request.Goal, request.Experience, request.MuscleVolumeTargets,
                unit.SessionsPerPeriod, request.MaximumSessionDurationMinutes),
            TrainingProgramVolumeAllocator.GetWeeklyTargets(request.Goal, request.Experience, request.MuscleVolumeTargets,
                unit.SessionsPerPeriod, request.MaximumSessionDurationMinutes),
            unit.WeeksPerUnit, request.Experience);
        var allocatedSessions = unit.LayOut(KeepHamstringFloor(request, catalog, KeepAskedLateralDose(request, catalog, balanced), unit.WeeksPerUnit), request.DurationWeeks);

        // Allocate volume before reordering. The allocator resolves exact ties by the current
        // exercise order; sorting earlier would silently move sets between exercises even though
        // the orderer itself only changes Order. Apply presentation/fatigue-aware ordering only
        // after weekly set allocation is complete.
        var orderedAllocatedSessions = allocatedSessions.Select(session => TrainingSupersetPairing.PlaceTogether(session with
        {
            Exercises = TrainingSessionExerciseOrderer.Reorder(
                session.Exercises, catalog, request.MuscleVolumeTargets, oneLegWithMainLifts: request.BeforeSpecificity)
        })).ToArray();
        var sessionsWithWarmups = ApplyLoadReferences(
            AddWarmupGuidance(orderedAllocatedSessions, TrainingApproachSets.DemandingIds(catalog)), request.LoadReferences, useEarnedLoads: !request.IsDeload);
        var prescribedSessions = request.IsDeload
            ? ApplyConservativeDeload(sessionsWithWarmups)
            : request.Goal is TrainingGoal.Hypertrophy or TrainingGoal.Strength || !request.BeforeSpecificity
                ? ApplyHypertrophyRamp(sessionsWithWarmups, request, catalog)
                : ApplyIntraBlockProgression(sessionsWithWarmups, request.DurationWeeks, request.ContinuesPreviousBlock);
        // A dense session says how long it really is after the ramp or the deload changed its sets.
        if (request.Density is not null)
            prescribedSessions = prescribedSessions.Select(session => session with
            {
                EstimatedDurationMinutes = (int)Math.Ceiling(TrainingProgramVolumeAllocator.EstimateDurationSeconds(session) / 60m)
            }).ToArray();
        // Everything above (volume, accessories, balance, peak week, duration) planned with the longer rest of the first heavy lift; the
        // shorter one is written now, unless the caller still has decisions to take and writes it itself.
        if (request.Goal == TrainingGoal.Hypertrophy && !request.RulesBeforeRoles && !request.CallerWritesRest)
            prescribedSessions = prescribedSessions.Select(session => session with
            {
                Exercises = session.Exercises.Select(e => e with { RestSeconds = WrittenHypertrophyRest(e.RestSeconds, e.Role) }).ToArray()
            }).ToArray();
        var plan = new TrainingProgramPrescription(
            EngineVersion,
            request.Goal.ToString(),
            request.StartDate,
            request.DurationWeeks,
            prescribedSessions);
        // A sequence plan has no weekly groups: its report describes one pass through the rotation, normalised to seven days.
        var qualityReport = unit.IsSequence
            ? TrainingProgramQualityAnalyzer.Analyze(plan with { DurationWeeks = 1, Sessions = filled }, unit.WeeksPerUnit, rotation: true)
            : TrainingProgramQualityAnalyzer.Analyze(plan);
        var oneSetExposures = allocatedSessions.SelectMany(session => session.Exercises)
            .Count(exercise => exercise.Sets <= 1);
        var deloadWarnings = request.IsDeload
            ? new[]
            {
                "Semana/fase de descarga activa: las series se reducen aproximadamente entre un tercio y la mitad (redondeo hacia arriba, mínimo una por ejercicio) y el objetivo de esfuerzo se aleja dos RIR. Es una heurística conservadora revisable, no una pauta establecida por ACSM.",
                oneSetExposures > 0
                    ? $"{oneSetExposures} exposiciones ya estaban prescritas a una serie y mantienen esa serie; en ellas la descarga actúa mediante el mayor margen de RIR, no mediante un recorte adicional de series."
                    : null
            }.Where(warning => warning is not null).Select(warning => warning!).ToArray()
            : Array.Empty<string>();
        plan = plan with
        {
            QualityReport = qualityReport with
            {
                Warnings = qualityReport.Warnings.Concat(selectionWarnings).Concat(unit.Warnings(RefreshShortfallWarnings(request, allocation.Warnings, allocation.Sessions, filled, unit.SessionsPerPeriod, unit.WeeksPerUnit), request.DurationWeeks)).Concat(deloadWarnings).Distinct(StringComparer.Ordinal).ToArray(),
                Notices = notices.Count > 0 ? notices.ToArray() : null,
                // Reported next to the set counts, never added to them: a function is covered or it is not.
                FunctionCoverage = (unit.IsSequence ? filled : plan.Sessions).GroupBy(s => s.WeekNumber).OrderBy(g => g.Key)
                    .Select(g => new TrainingWeeklyFunctionCoverage(g.Key, TrainingMuscleFunctions.Cover(g, catalog))).ToArray()
            }
        };
        var validationErrors = TrainingPrescriptionValidator.Validate(plan);
        return validationErrors.Count == 0
            ? new(plan, Array.Empty<string>())
            : new(null, validationErrors);

        TrainingProgramGenerationResult Failure(string error) => new(null, [error]);
    }

    /// <summary>The rest a hypertrophy compound is written with (provisional value, B1-2).</summary>
    public const int HypertrophyCompoundRestSeconds = 120;

    // The rest the first heavy lift of an experienced hypertrophy session is planned with, and was written with before 0.32.0.
    private const int HypertrophyOpenerPlanningRestSeconds = 150;

    /// <summary>
    /// What is written for a rest planned in a hypertrophy session: every compound rests the same, whatever its place. It is applied
    /// once nothing else is decided, so the freed time makes the session shorter and is not turned into more work (doing it earlier
    /// made sessions that fitted run over, because the time the person is told also counts approach sets and one-sided work). Only
    /// the first heavy lift, or a superset it is part of, plans longer; what a phase adds on top of that is kept.
    /// </summary>
    public static int WrittenHypertrophyRest(int plannedSeconds, ExerciseRole? role = null) =>
        role == ExerciseRole.PrimaryLift ? plannedSeconds
        : plannedSeconds > HypertrophyCompoundRestSeconds
            ? plannedSeconds - (HypertrophyOpenerPlanningRestSeconds - HypertrophyCompoundRestSeconds)
            : plannedSeconds;

    /// <summary>
    /// Automatic intra-block ramp (internal product heuristic, not a
    /// guideline figure). General fitness takes it too since engine 0.43.0: it trims week 1 as strength does and, above beginner
    /// level, adds the same last-week sets as hypertrophy. Effort rises across the block (RIR offset +1 in week 1, 0 in the middle
    /// weeks and -1 in the last one; blocks of five weeks or more step down in halves). The last week reaches RIR 1 in hypertrophy;
    /// beginners stop at RIR 2, and so do the compound lifts of strength. In hypertrophy blocks of three or more weeks volume rises too:
    /// the first week (the first two in blocks of four or more) trims one set from exercises with three or more sets, the middle weeks
    /// keep the allocated dose and the last week adds at most one set per muscle, never above the muscle's weekly ceiling, the
    /// per-exercise limit or the session duration. It is never a deload. A block that continues a previous one has no easier start:
    /// no extra reserve and no set trimming. A beginner never starts above the usual reserve.
    /// </summary>
    private static IReadOnlyList<TrainingSessionPrescription> ApplyHypertrophyRamp(
        IReadOnlyList<TrainingSessionPrescription> sessions,
        TrainingProgramGenerationRequest request,
        IReadOnlyCollection<TrainingExerciseCandidate> catalog)
    {
        var weeks = request.DurationWeeks;
        if (weeks < 2) return sessions;

        var patternById = catalog
            .GroupBy(x => x.ExerciseId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().MovementPattern, StringComparer.OrdinalIgnoreCase);
        var sessionsPerWeek = sessions.GroupBy(x => x.WeekNumber).Select(g => g.Count()).DefaultIfEmpty(3).Max();
        var ceilings = TrainingProgramVolumeAllocator.GetWeeklyCeilings(
            request.Goal, request.Experience, request.MuscleVolumeTargets,
            sessionsPerWeek, request.MaximumSessionDurationMinutes);
        var maxSets = TrainingProgramVolumeAllocator.GetMaximumSetsPerExercise(request.Goal, request.Experience);
        // The volume ramp with two trimmed weeks is hypertrophy-only; strength progresses through load, so it only gets the effort
        // ramp and the legacy week-1 trim. General fitness trims like strength (from three sets, as before) and also grows in the
        // last week, except for beginners, whose weekly volume is left as allocated.
        var rampVolume = request.Goal == TrainingGoal.Hypertrophy;
        var addsPeakSets = rampVolume || (request.Goal == TrainingGoal.GeneralFitness && request.Experience != TrainingExperience.Beginner);
        var continues = request.ContinuesPreviousBlock;

        var result = new List<TrainingSessionPrescription>();
        foreach (var weekGroup in sessions.GroupBy(x => x.WeekNumber).OrderBy(g => g.Key))
        {
            var week = weekGroup.Key;
            var offset = HypertrophyRirOffset(week, weeks, continues);
            // Only a first block starts further from failure for a beginner: nobody goes back to that after a lighter block.
            // A beginner's prescription already holds three in reserve: adding one more left the first week too far from effort
            // to teach anything about it, so their block never starts above that base.
            if ((request.ReturnsFromLighterBlock || !request.BeforeSpecificity) && request.Experience == TrainingExperience.Beginner)
                offset = Math.Min(offset, 0m);
            var trimSet = !continues && (rampVolume
                ? (weeks >= 4 && week <= 2) || (weeks == 3 && week == 1)
                : weeks >= 4 && week == 1);
            var weekSessions = weekGroup.OrderBy(x => x.Day).Select(session => session with
            {
                Exercises = session.Exercises.Select(exercise =>
                {
                    var isIsolation = patternById.TryGetValue(exercise.ExerciseId, out var pattern) &&
                        (pattern == TrainingMovementPattern.Accessory || pattern == TrainingMovementPattern.Core);
                    // The lift a session is built around never goes closer than two repetitions from failure.
                    var floor = request.Experience != TrainingExperience.Beginner && exercise.Role != ExerciseRole.PrimaryLift &&
                        (isIsolation || request.Goal == TrainingGoal.Hypertrophy) ? 1m : 2m;
                    return exercise with
                    {
                        // Strength keeps at least three sets: the introductory week only trims lifts with four or more.
                        Sets = trimSet && exercise.Sets >= (request.Goal == TrainingGoal.Strength ? 4 : 3) ? exercise.Sets - 1 : exercise.Sets,
                        TargetRepetitionsInReserve = exercise.TargetRepetitionsInReserve is { } rir
                            ? ApplyRirOffset(rir, offset, floor)
                            : null
                    };
                }).ToArray()
            }).ToArray();

            if (addsPeakSets && weeks >= 3 && week == weeks)
                AddPeakWeekSets(weekSessions, ceilings, maxSets, request.MaximumSessionDurationMinutes, patternById);

            result.AddRange(weekSessions.Select(session => session with
            {
                Exercises = session.Exercises.Select(exercise => exercise with
                {
                    SelectionRationale = exercise.SelectionRationale +
                        " Rampa del bloque: esfuerzo y volumen progresivos (heurística interna)."
                }).ToArray()
            }));
        }
        return result;
    }

    private static decimal HypertrophyRirOffset(int week, int weeks, bool continues)
    {
        decimal offset;
        if (week == weeks && weeks >= 3) offset = -1m;
        else if (week == 1) offset = 1m;
        // Whole repetitions in the blocks of up to four weeks: nobody can judge half a repetition in reserve.
        else if (weeks <= 4) offset = 0m;
        else offset = Math.Round(0.5m * (1m - (week - 2m) / (weeks - 3m)) * 2m, MidpointRounding.ToEven) / 2m;

        // A continuing block is already adapted: no introductory reserve, same final push.
        return continues ? Math.Min(offset, 0m) : offset;
    }

    private static decimal ApplyRirOffset(decimal rir, decimal offset, decimal floor)
    {
        var target = rir + offset;
        if (offset < 0m) target = Math.Max(target, Math.Min(rir, floor));
        return Math.Clamp(target, 0m, 5m);
    }

    private static void AddPeakWeekSets(
        TrainingSessionPrescription[] weekSessions,
        IReadOnlyDictionary<TrainingMuscleGroup, decimal> ceilings,
        int maxSets,
        int maximumSessionDurationMinutes,
        IReadOnlyDictionary<string, TrainingMovementPattern> patternById)
    {
        var volume = TrainingProgramVolumeAllocator.CalculateEffectiveVolume(weekSessions)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        var boosted = new HashSet<TrainingMuscleGroup>();
        for (var sessionIndex = 0; sessionIndex < weekSessions.Length; sessionIndex++)
        {
            foreach (var exercise in weekSessions[sessionIndex].Exercises.OrderBy(x => x.Order).ToArray())
            {
                if (exercise.Sets >= maxSets || (exercise.Role == ExerciseRole.PrimaryLift && exercise.Sets >=
                    TrainingProgramVolumeAllocator.MaximumSetsInWeek(weekSessions, exercise, TrainingGoal.Hypertrophy, generatedPlan: true, null)))
                    continue;
                var contributions = exercise.Contributions();
                var tracked = contributions.Keys
                    .Where(ceilings.ContainsKey)
                    .ToArray();
                if (tracked.Length == 0 || tracked.Any(boosted.Contains)) continue;
                if (tracked.Any(muscle => volume.GetValueOrDefault(muscle) + contributions[muscle] > ceilings[muscle])) continue;
                if (TrainingProgramVolumeAllocator.ExceedsSessionDose(weekSessions[sessionIndex], exercise)) continue;

                var session = weekSessions[sessionIndex];
                var candidateExercises = session.Exercises
                    .Select(x => x.Order == exercise.Order ? x with { Sets = x.Sets + 1 } : x)
                    .ToArray();
                if (TrainingProgramVolumeAllocator.EstimateDurationSeconds(session with { Exercises = candidateExercises }) >
                    maximumSessionDurationMinutes * 60m)
                    continue;

                var updated = session with { Exercises = candidateExercises };
                if (TrainingProgramBalancer.Worsens(weekSessions, sessionIndex, updated, patternById)) continue;
                weekSessions[sessionIndex] = updated with
                {
                    EstimatedDurationMinutes = (int)Math.Ceiling(
                        TrainingProgramVolumeAllocator.EstimateDurationSeconds(updated) / 60m)
                };
                foreach (var muscle in tracked)
                {
                    boosted.Add(muscle);
                    volume[muscle] = volume.GetValueOrDefault(muscle) + contributions[muscle];
                }
            }
        }
    }

    /// <summary>
    /// Internal product heuristic (not an ACSM-prescribed scheme): in blocks of three or more weeks
    /// the first week is introductory (+1 RIR; +0.5 RIR in week 2 of blocks of five or more) and,
    /// in blocks of four or more weeks, exercises with three or more sets lose one set in week 1.
    /// Later weeks keep the allocated weekly dose, so effort and volume rise across the block.
    /// It is never a deload and never reduces any exercise below two sets.
    /// </summary>
    private static IReadOnlyList<TrainingSessionPrescription> ApplyIntraBlockProgression(
        IReadOnlyList<TrainingSessionPrescription> sessions, int durationWeeks, bool continuesPreviousBlock = false)
    {
        if (durationWeeks < 3) return sessions;
        return sessions.Select(session =>
        {
            // A block that directly continues a training block is already adapted: no set trimming and
            // a smaller reserve bump, instead of repeating the full "introduction" week (sawtooth volume).
            var rirOffset = continuesPreviousBlock
                ? 0m
                : session.WeekNumber == 1 ? 1m
                : session.WeekNumber == 2 && durationWeeks >= 5 ? 0.5m : 0m;
            var trimSet = !continuesPreviousBlock && session.WeekNumber == 1 && durationWeeks >= 4;
            if (rirOffset == 0m && !trimSet) return session;
            return session with
            {
                Exercises = session.Exercises.Select(exercise => exercise with
                {
                    Sets = trimSet && exercise.Sets >= 3 ? exercise.Sets - 1 : exercise.Sets,
                    TargetRepetitionsInReserve = exercise.TargetRepetitionsInReserve is null
                        ? null
                        : Math.Min(5m, exercise.TargetRepetitionsInReserve.Value + rirOffset),
                    SelectionRationale = exercise.SelectionRationale +
                        " Semana de introducción del bloque: mayor reserva de repeticiones (umbral interno de producto, no pauta ACSM)."
                }).ToArray()
            };
        }).ToArray();
    }

    private static readonly TrainingMuscleGroup[] MajorMuscles =
    [
        TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.UpperBack, TrainingMuscleGroup.Deltoids,
        TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Hamstrings, TrainingMuscleGroup.Glutes, TrainingMuscleGroup.Biceps,
        TrainingMuscleGroup.Triceps
    ];

    private static readonly HashSet<TrainingMuscleGroup> SmallIsolationMuscles =
    [
        TrainingMuscleGroup.Calves, TrainingMuscleGroup.Deltoids, TrainingMuscleGroup.Forearms, TrainingMuscleGroup.Abdominals,
        TrainingMuscleGroup.Obliques
    ];

    // A pattern keeps at most this many "best fit" exercises in its rotation pool, and only those
    // whose curated SelectionPriority is within PoolPriorityWindow points of the best one.
    // Internal product criteria (not literature thresholds): rotation must never reach a clearly
    // worse exercise just to add variety.
    private const int RotationPoolSize = 3;
    private const int PoolPriorityWindow = 20;

    private static string[] ImplementNames(IEnumerable<TrainingExerciseCandidate> candidates) =>
        candidates.Select(c => TrainingExerciseSelection.ImplementClass(c).ToString()).ToArray();

    /// <summary>
    /// Orders candidates so that rotation moves among the few best-suited exercises of a pattern.
    /// Index 0 returns the original priority order (previous behaviour). Each higher index starts
    /// one position later in the pool, so successive mesocycles use different but equally suitable
    /// exercises while the exercises stay constant inside one block (progression needs continuity).
    /// Candidates outside the pool keep their order after the pool, as a fallback only.
    /// </summary>
    private static IReadOnlyList<TrainingExerciseCandidate> RotateCuratedPool(
        IReadOnlyList<TrainingExerciseCandidate> orderedByPriority, Func<TrainingExerciseCandidate, int> score,
        int rotationIndex, IReadOnlyList<string>? previousBlockExerciseIds = null, bool isDeload = false, Action<RotationTrace>? trace = null)
    {
        if (orderedByPriority.Count < 2)
        {
            trace?.Invoke(new RotationTrace(RotationMode.None, [], [], null, []));
            return orderedByPriority;
        }
        var best = score(orderedByPriority[0]);
        var withinWindow = orderedByPriority.Where(candidate => best - score(candidate) <= PoolPriorityWindow).ToArray();
        // The pool takes the best exercise of each implement family first (one barbell lift, one machine, one free
        // weight...), so several near-identical machines cannot fill it and leave the barbell lift out; the remaining
        // places go to the next best candidates.
        var pool = new List<TrainingExerciseCandidate>();
        var families = new HashSet<TrainingImplementClass>();
        foreach (var candidate in withinWindow)
            if (pool.Count < RotationPoolSize && families.Add(TrainingExerciseSelection.ImplementClass(candidate)))
                pool.Add(candidate);
        foreach (var candidate in withinWindow)
            if (pool.Count < RotationPoolSize && !pool.Contains(candidate))
                pool.Add(candidate);
        var rest = orderedByPriority.Where(candidate => !pool.Contains(candidate)).ToArray();
        if (previousBlockExerciseIds is { Count: > 0 })
        {
            // History-aware rotation: what the previous block really used decides, not the block number
            // (a one-week deload would otherwise shift the rotation). A training block moves to an equally
            // suitable exercise it did not use; a deload keeps the previous block's exercises.
            var used = previousBlockExerciseIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
            // The compound lifts of the previous block stay, so their loads go on progressing; variety comes from the
            // accessories (see AddOptionalAccessoryExercises).
            var ordered = pool.OrderBy(candidate => used.Contains(candidate.ExerciseId) ? 0 : 1).ToList();
            var keptOutside = rest.Where(candidate => used.Contains(candidate.ExerciseId) && best - score(candidate) <= PoolPriorityWindow).ToArray();
            var result = ordered.Where(c => used.Contains(c.ExerciseId)).Concat(keptOutside)
                .Concat(ordered.Where(c => !used.Contains(c.ExerciseId))).Concat(rest.Except(keptOutside)).ToArray();
            trace?.Invoke(new RotationTrace(RotationMode.Continuity, SelectionWatch.Ids(pool), ImplementNames(pool), null,
                SelectionWatch.Ids(ordered.Where(c => used.Contains(c.ExerciseId)).Concat(keptOutside))));
            return result;
        }
        var offset = Math.Max(0, rotationIndex) % pool.Count;
        trace?.Invoke(new RotationTrace(RotationMode.IndexRotation, SelectionWatch.Ids(pool), ImplementNames(pool), offset, []));
        return pool.Skip(offset).Concat(pool.Take(offset)).Concat(rest).ToArray();
    }

    /// <summary>
    /// Adds warm-up guidance without touching working volume. An exercise gets one or two very easy
    /// approach sets only when it trains a primary muscle that no earlier exercise of the session
    /// already worked as a primary mover (e.g. bench press -> cable fly: the chest is already warm,
    /// but lateral raises still need their own). The session's first exercise gets two sets, the rest
    /// one. A heavy low-repetition lift gets the ramp of <see cref="TrainingWarmupRamp"/> instead. Core-only exercises are skipped. These sets are not counted in weekly volume and their
    /// time is covered by the fixed warm-up/transition allowance of the session estimate.
    /// This is an internal product convention, not a figure taken from a guideline.
    /// </summary>
    public static IReadOnlyList<TrainingSessionPrescription> AddWarmupGuidanceForTesting(
        IReadOnlyList<TrainingSessionPrescription> sessions, IReadOnlySet<string>? demanding = null) => AddWarmupGuidance(sessions, demanding);

    private static IReadOnlyList<TrainingSessionPrescription> AddWarmupGuidance(
        IReadOnlyList<TrainingSessionPrescription> sessions, IReadOnlySet<string>? demanding) =>
        sessions.Select(session =>
        {
            var ordered = session.Exercises.OrderBy(exercise => exercise.Order).ToArray();
            var approach = TrainingApproachSets.For(ordered.Select(exercise => new ApproachSetInput(
                exercise.PrimaryMuscleGroups.Select(muscle => muscle.ToString()).ToArray(), exercise.MaxRepetitions, exercise.RestSeconds,
                demanding?.Contains(exercise.ExerciseId) ?? false, exercise.Role)).ToArray());
            var exercises = ordered.Select((exercise, index) => approach[index] is { } set
                ? exercise with { WarmupSets = set.Sets, WarmupNote = set.Note }
                : exercise).ToArray();
            return session with { Exercises = exercises };
        }).ToArray();

    /// <summary>
    /// Prescribes a working load for week 1 only, and only for exercises with a recorded reference
    /// (see <see cref="TrainingLoadEstimator"/>). Later weeks are left without a number because the
    /// right load depends on how week 1 goes; the progression engine proposes it session by session.
    /// Exercises without history keep no load rather than receiving an invented one.
    /// </summary>
    private static IReadOnlyList<TrainingSessionPrescription> ApplyLoadReferences(
        IReadOnlyList<TrainingSessionPrescription> sessions,
        IReadOnlyList<TrainingLoadReference>? references,
        bool useEarnedLoads)
    {
        if (references is null || references.Count == 0) return sessions;
        var byExercise = references
            .Where(reference => !string.IsNullOrWhiteSpace(reference.ExerciseId))
            .GroupBy(reference => reference.ExerciseId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Last(), StringComparer.OrdinalIgnoreCase);
        return sessions.Select(session => session.WeekNumber != 1 ? session : session with
        {
            Exercises = session.Exercises.Select(exercise =>
            {
                if (!byExercise.TryGetValue(exercise.ExerciseId, out var reference)) return exercise;
                var sets = Enumerable.Repeat(
                    new TrainingExecutedSet("working", reference.WeightKg, reference.Repetitions, reference.Rir, true),
                    Math.Clamp(reference.Sets, 1, 10)).ToArray();
                // A deload is not the place for a new load: it keeps to what was really lifted.
                if (useEarnedLoads && reference.Earned?.FirstOrDefault(load =>
                        load.MinRepetitions == exercise.MinRepetitions && load.MaxRepetitions == exercise.MaxRepetitions) is { } earned)
                    return exercise with { TargetLoadKg = earned.LoadKg, LoadBasis = earned.Basis };
                var suggestion = TrainingLoadEstimator.Suggest(
                    sets, exercise.MinRepetitions, exercise.MaxRepetitions,
                    exercise.TargetRepetitionsInReserve, exercise.SmallestLoadIncrementKg,
                    // A block that asks for clearly more repetitions than were last done may need a clearly lighter load.
                    maximumDropPercent: reference.Repetitions < exercise.MinRepetitions
                        ? TrainingLoadEstimator.NewRangeMaximumDropPercent : null);
                // An estimate is not a weight somebody has. The load already lifted is written when the estimate does not ask for
                // less; when it does, the block starts with no number.
                return suggestion is null || suggestion.LoadKg < reference.WeightKg
                    ? exercise
                    : exercise with { TargetLoadKg = reference.WeightKg, LoadBasis = "Misma carga que la última vez." };
            }).ToArray()
        }).ToArray();
    }

    private static IReadOnlyList<TrainingSessionPrescription> ApplyConservativeDeload(
        IReadOnlyList<TrainingSessionPrescription> sessions) =>
        sessions.Select(session => session with
        {
            Exercises = session.Exercises.Select(exercise => exercise with
            {
                Sets = Math.Max(1, (int)Math.Ceiling(exercise.Sets * 0.5m)),
                TargetRepetitionsInReserve = exercise.TargetRepetitionsInReserve is null
                    ? null
                    : Math.Min(5m, exercise.TargetRepetitionsInReserve.Value + 2m),
                // A deload is a recovery phase, not another opportunity to progress load.
                // The progression service must return NotApplicable until normal training resumes.
                ProgressionRule = TrainingProgressionRule.None,
                SelectionRationale = exercise.SelectionRationale + " Descarga activa: reducción conservadora de series, mayor reserva respecto al fallo y progresión de carga pausada."
            }).ToArray()
        }).ToArray();

    // Order in which a strength session looks for its main lift. A vertical pull is never the main lift: a
    // pulldown trained at 3-6 repetitions is not what a strength plan is built around.
    private static readonly TrainingMovementPattern[] StrengthMainLiftOrder =
    [
        TrainingMovementPattern.Squat, TrainingMovementPattern.Hinge, TrainingMovementPattern.HorizontalPush,
        TrainingMovementPattern.VerticalPush, TrainingMovementPattern.HorizontalPull
    ];

    /// <summary>
    /// The movement patterns each session of the week really trains, in order.
    /// Core: no direct core work by default, in any goal. The squat, hinge, presses and rows (free weights, cables,
    /// anything the transversus has to stabilize) already train it, and spending time on it is wasted; it is added to
    /// every session only when the professional prioritizes the abdominal wall.
    /// Strength: the session opens with a main lift that can be loaded heavily, and the sessions of the week open
    /// with different patterns when they can (squat, press, deadlift) instead of three squat-first days.
    /// </summary>
    private static (IReadOnlyList<TrainingMovementPattern>[] Sessions, TrainingLiftPriorities.Allocation Priorities) PlanSessionPatterns(
        IReadOnlyList<SessionTemplate> split,
        TrainingProgramGenerationRequest request,
        Func<TrainingMovementPattern, TrainingExerciseCandidate[]> compatible,
        Func<TrainingMovementPattern, TrainingExerciseCandidate[]> declarable)
    {
        var everySessionHasCore = HasExplicitCorePriority(request.MuscleVolumeTargets);
        var openedWith = new HashSet<TrainingMovementPattern>();
        var result = new IReadOnlyList<TrainingMovementPattern>[split.Count];
        var template = split.Select(t => (IReadOnlyList<TrainingMovementPattern>)t.Patterns
            .Where(pattern => pattern != TrainingMovementPattern.Core || everySessionHasCore).ToArray()).ToArray();
        // The families the person wants to get stronger at take the sessions they lead first; the rest of the week is planned around them.
        var declared = request.RulesBeforeRoles ? [] : TrainingLiftPriorities.Normalise(request.Goal, request.PriorityLifts);
        var priorities = declared.Count == 0
            ? TrainingLiftPriorities.Allocation.None(split.Count)
            : TrainingLiftPriorities.Allocate(template, declared, family => TrainingLiftPriorities.BestAvailable(declarable(family)));
        for (var index = 0; index < split.Count; index++)
        {
            var patterns = template[index].ToList();
            if (priorities.Lead[index] is { } chosen)
            {
                openedWith.Add(chosen);
                patterns.Remove(chosen);
                patterns.Insert(0, chosen);
            }
            else if (request.Goal == TrainingGoal.Strength && patterns.Count > 0)
            {
                // A family that is a priority leads only where it was given the session: its heavy exposures are already counted.
                var mainLifts = StrengthMainLiftOrder
                    .Where(pattern => patterns.Contains(pattern) && compatible(pattern).Any(StrengthAptitudes.IsHigh))
                    .ToArray();
                var open = mainLifts.Where(pattern => !priorities.Leads(pattern)).ToArray();
                if (open.Length > 0) mainLifts = open;
                if (mainLifts.Length > 0)
                {
                    var fresh = mainLifts.Where(pattern => !openedWith.Contains(pattern)).ToArray();
                    var mainLift = fresh.Length > 0
                        ? fresh[0]
                        : mainLifts.Contains(patterns[0]) ? patterns[0] : mainLifts[0];
                    openedWith.Add(mainLift);
                    patterns.Remove(mainLift);
                    patterns.Insert(0, mainLift);
                }
            }
            result[index] = patterns;
        }
        // The extra press needs room: shorter sessions keep their week as it was.
        if (request.Goal == TrainingGoal.Strength && request.MaximumSessionDurationMinutes >= MinutesForTheExtraPress)
            OpenWithBench(result, compatible, priorities);
        // Declaring a lift never takes a movement out of a session: what the week would have held without it (the second press of a
        // short strength week, for one) stays, behind the lift that leads.
        if (declared.Count > 0)
        {
            var (plain, _) = PlanSessionPatterns(split, request with { PriorityLifts = null }, compatible, declarable);
            for (var index = 0; index < result.Length; index++)
            {
                var missing = plain[index].Where(pattern => !result[index].Contains(pattern)).ToArray();
                if (missing.Length > 0 && result[index].Count > 0)
                    result[index] = [result[index][0], .. missing, .. result[index].Skip(1)];
            }
        }
        return (result, priorities);
    }

    private const int MinutesForTheExtraPress = 60;

    /// <summary>
    /// A strength week where no session opens with a horizontal press (two or three full-body days, where it only shows up behind the
    /// squat) would never train the bench press heavy and fresh. The session that opens with the overhead press then opens with the
    /// horizontal one and keeps the overhead press right after it.
    /// </summary>
    private static void OpenWithBench(
        IReadOnlyList<TrainingMovementPattern>[] sessions, Func<TrainingMovementPattern, TrainingExerciseCandidate[]> compatible,
        TrainingLiftPriorities.Allocation priorities)
    {
        if (sessions.Any(s => s.Count > 0 && s[0] == TrainingMovementPattern.HorizontalPush)) return;
        if (!compatible(TrainingMovementPattern.HorizontalPush).Any(StrengthAptitudes.IsHigh)) return;
        // A session given to a priority family keeps it.
        var index = Enumerable.Range(0, sessions.Length).FirstOrDefault(i => sessions[i].Count > 0
            && sessions[i][0] == TrainingMovementPattern.VerticalPush && !sessions[i].Contains(TrainingMovementPattern.HorizontalPush)
            && priorities.Lead[i] is null, -1);
        if (index >= 0) sessions[index] = [TrainingMovementPattern.HorizontalPush, .. sessions[index]];
    }

    // A professional's explicit priority/target always overrides the default core exclusion.
    private static bool HasExplicitCorePriority(IReadOnlyList<TrainingMuscleVolumeTarget>? preferences) =>
        (preferences ?? Array.Empty<TrainingMuscleVolumeTarget>())
            .Any(preference =>
                preference.MuscleGroup is TrainingMuscleGroup.Abdominals or TrainingMuscleGroup.Obliques &&
                (preference.Priority > 0 || preference.TargetWeeklyPrimarySets is not null));

    // Exclude only exercises whose reviewed primary targets are the abdominal wall.
    // Compounds that list abs/obliques as secondary muscles remain fully eligible.
    private static bool IsDirectCoreExercise(TrainingExerciseCandidate candidate) =>
        candidate.PrimaryMuscleGroups.Any(muscle =>
            muscle is TrainingMuscleGroup.Abdominals or TrainingMuscleGroup.Obliques);

    internal static bool IsAccessoryGoalCompatible(
        TrainingExerciseCandidate candidate,
        TrainingGoal requestedGoal)
    {
        if (candidate.SuitableGoals.Contains(requestedGoal)) return true;

        // Hypertrophy-oriented isolation work is also a valid accessory in strength plans.
        // Keep this exception limited to accessories; primary compound patterns still require
        // an explicit goal match.
        return requestedGoal == TrainingGoal.Strength
            && candidate.MovementPattern == TrainingMovementPattern.Accessory
            && candidate.SuitableGoals.Contains(TrainingGoal.Hypertrophy);
    }

    internal static string NormalizeEquipmentToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        // RepDB uses underscores while the application catalog uses hyphenated tokens.
        return string.Join("-", value.Trim().ToLowerInvariant()
            .Replace('_', ' ')
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>The notice of a plan built without pulling, or null when the material allows rowing or pulling down.</summary>
    public static string? NoPullingNotice(
        IReadOnlyCollection<TrainingExerciseCandidate> catalog, IReadOnlyCollection<string> availableEquipment,
        TrainingExperience experience)
    {
        var equipment = availableEquipment.Select(NormalizeEquipmentToken).Where(t => t.Length > 0).ToHashSet(StringComparer.Ordinal);
        if (equipment.Count == 0) return null;
        var pulls = catalog.Where(x => (x.IsReviewed || x.IsOwnedByCurrentProfessional)
            && x.MovementPattern is TrainingMovementPattern.HorizontalPull or TrainingMovementPattern.VerticalPull
            && (int)x.MinimumExperience <= (int)experience).ToArray();
        return pulls.Length > 0 && !pulls.Any(x => HasRequiredEquipment(x.RequiredEquipment, equipment)) ? NoPullingWarning : null;
    }

    // Every required token must be explicitly available. Machine types are never interchangeable:
    // a leg press, Smith machine and leg extension machine are different pieces of equipment.
    /// <summary>The equipment entry that stands for having everything (D-29). The person-side contract is documented in <c>EquipmentAvailability</c>.</summary>
    internal const string UnrestrictedEquipment = "any";

    internal static bool HasRequiredEquipment(
        IReadOnlyList<string> requiredEquipment,
        IReadOnlySet<string> availableEquipment)
    {
        if (availableEquipment.Count == 0) return true;
        // D-29: "any" is the person saying that everything can be used, as opposed to an empty list, which says nothing. It never names a piece of equipment.
        if (availableEquipment.Contains(UnrestrictedEquipment)) return true;
        return requiredEquipment.All(required => availableEquipment.Contains(NormalizeEquipmentToken(required)));
    }

    // Explains WHY no exercise was found by counting candidates after each filter step, so the
    // professional can see whether review status, goal, level, equipment or exclusions removed them.
    private static string BuildCandidateDiagnostic(
        TrainingMovementPattern pattern,
        TrainingProgramGenerationRequest request,
        IReadOnlyCollection<TrainingExerciseCandidate> catalog,
        IReadOnlySet<string> equipment,
        IReadOnlySet<string> excluded)
    {
        var reviewed = catalog.Where(x => x.IsReviewed || x.IsOwnedByCurrentProfessional).ToArray();
        var matchingPattern = reviewed.Where(x => x.MovementPattern == pattern).ToArray();
        var matchingGoal = matchingPattern.Where(x => x.SuitableGoals.Contains(request.Goal)).ToArray();
        var matchingExperience = matchingGoal.Where(x => (int)x.MinimumExperience <= (int)request.Experience).ToArray();
        var matchingEquipment = matchingExperience.Where(x => equipment.Count == 0 || HasRequiredEquipment(x.RequiredEquipment, equipment)).ToArray();
        var matchingExclusions = matchingEquipment.Where(x => !excluded.Contains(x.ExerciseId)).ToArray();

        return $"No hay ejercicios compatibles para el patrón '{pattern}'. " +
            $"Candidatos: catálogo={catalog.Count}, revisados/propios={reviewed.Length}, patrón={matchingPattern.Length}, " +
            $"objetivo={matchingGoal.Length}, experiencia={matchingExperience.Length}, material={matchingEquipment.Length}, " +
            $"tras exclusiones={matchingExclusions.Length}. " +
            "Comprueba aprobación, patrón, objetivo, nivel mínimo, material disponible y ejercicios excluidos.";
    }

    // The messages of the two gates stay exactly as they were; each also carries a stable code (and the subject it is about) so a trace can say WHY a run was
    // rejected without reading localised text. Several messages of one cause share one code (the text only varies with the split or the minimum duration).
    private static void Fail(List<string> errors, List<RejectionCode> codes, string code, string? subject, string message)
    {
        errors.Add(message);
        codes.Add(new RejectionCode(code, subject));
    }

    private static IReadOnlyList<string> ValidateRequest(TrainingProgramGenerationRequest request, out IReadOnlyList<RejectionCode> rejectionCodes)
    {
        var errors = new List<string>();
        var codes = new List<RejectionCode>();
        if (!Enum.IsDefined(request.Goal)) Fail(errors, codes, "goal-invalid", null, "El objetivo de entrenamiento no es válido.");
        if (!Enum.IsDefined(request.Experience)) Fail(errors, codes, "experience-invalid", null, "El nivel de experiencia no es válido.");
        if (request.DurationWeeks is < 1 or > 52) Fail(errors, codes, "duration-out-of-range", null, "La duración debe estar entre 1 y 52 semanas.");
        if (request.IsDeload && request.DurationWeeks != 1)
            Fail(errors, codes, "deload-not-one-week", null, "Una descarga activa debe durar exactamente una semana; divide la fase antes de generar.");
        if (request.Sequence is { } sequence)
        {
            // A sequence plan has no training days: its split is laid over a continuous rotation of sessions.
            if (sequence.SessionsPerPeriod is < TrainingSessionRotation.MinimumSessionsPerPeriod or > TrainingSessionRotation.MaximumSessionsPerPeriod)
                Fail(errors, codes, "sequence-sessions-out-of-range", null, "Indica entre 2 y 6 sesiones por ciclo.");
            if (sequence.StartPosition < 0)
                Fail(errors, codes, "sequence-start-negative", null, "La posición inicial de la rotación no puede ser negativa.");
            if (!Enum.IsDefined(request.Split)) Fail(errors, codes, "split-invalid", null, "La distribución semanal seleccionada no es válida.");
            else if (!TrainingSessionRotation.IsSupportedSequence(request.Split, sequence.SessionsPerPeriod))
                Fail(errors, codes, "split-unsupported", request.Split.ToString(), request.Split == TrainingProgramSplit.PushPullLegs
                    ? "Push/Pull/Legs admite de 3 a 6 sesiones por ciclo; cambia el número de sesiones o elige otra distribución."
                    : "Esta distribución admite de 2 a 6 sesiones por ciclo.");
        }
        else
        {
            if (request.TrainingDays is null || request.TrainingDays.Count is < 2 or > 6)
                Fail(errors, codes, "days-out-of-range", null, "Selecciona entre 2 y 6 días de entrenamiento por semana.");
            else
            {
                if (request.TrainingDays.Any(day => !Enum.IsDefined(day)))
                    Fail(errors, codes, "day-invalid", null, "La disponibilidad contiene un día no válido.");
                if (request.TrainingDays.Distinct().Count() != request.TrainingDays.Count)
                    Fail(errors, codes, "day-repeated", null, "No se puede repetir un día de entrenamiento.");
            }
            if (!Enum.IsDefined(request.Split)) Fail(errors, codes, "split-invalid", null, "La distribución semanal seleccionada no es válida.");
            else if (request.TrainingDays is not null && !TrainingSessionRotation.IsSupportedWeekly(request.Split, request.TrainingDays.Count))
                Fail(errors, codes, "split-unsupported", request.Split.ToString(), request.Split switch
                {
                    TrainingProgramSplit.FullBody => "Cuerpo completo admite de 2 a 4 días; cambia la disponibilidad o elige otra distribución.",
                    TrainingProgramSplit.UpperLower => "Torso/Pierna admite 2 o 4 días; cambia la disponibilidad o elige otra distribución.",
                    TrainingProgramSplit.PushPullLegs => "Push/Pull/Legs admite 3, 5 o 6 días; cambia la disponibilidad o elige otra distribución.",
                    TrainingProgramSplit.Hybrid => "La distribución híbrida necesita 5 días; cambia la disponibilidad o elige otra distribución.",
                    _ => "La distribución automática admite entre 2 y 4 días."
                });
        }
        if (request.MinimumSessionDurationMinutes is < 1 or > 180 || request.MaximumSessionDurationMinutes < request.MinimumSessionDurationMinutes || request.MaximumSessionDurationMinutes > 180)
            Fail(errors, codes, "session-duration-out-of-range", null, request.MinimumSessionDurationMinutes == 25
                ? "La duración máxima de sesión debe estar entre 25 y 180 minutos."
                : "La duración máxima de sesión debe estar entre 35 y 180 minutos.");
        if (request.AvailableEquipment is null)
            Fail(errors, codes, "equipment-list-missing", null, "Debe indicarse el equipamiento disponible, aunque sea una lista vacía.");
        if (request.ExcludedExerciseIds is null)
            Fail(errors, codes, "excluded-list-missing", null, "La lista de ejercicios excluidos es obligatoria, aunque esté vacía.");
        rejectionCodes = codes;
        return errors;
    }

    private static IReadOnlyList<string> ValidateCatalog(IReadOnlyCollection<TrainingExerciseCandidate> catalog, out IReadOnlyList<RejectionCode> rejectionCodes)
    {
        var errors = new List<string>();
        var codes = new List<RejectionCode>();
        rejectionCodes = codes;
        if (catalog.Count == 0)
        {
            Fail(errors, codes, "catalog-empty", null, "El catálogo de ejercicios está vacío.");
            return errors;
        }

        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var exercise in catalog)
        {
            if (string.IsNullOrWhiteSpace(exercise.ExerciseId) || exercise.ExerciseId.Length > 100)
                Fail(errors, codes, "exercise-id-invalid", exercise.ExerciseId, "Todos los ejercicios del catálogo deben tener un ID estable de hasta 100 caracteres.");
            else if (!seenIds.Add(exercise.ExerciseId))
                Fail(errors, codes, "exercise-id-duplicate", exercise.ExerciseId, $"El catálogo contiene el ID duplicado '{exercise.ExerciseId}'.");
            if (string.IsNullOrWhiteSpace(exercise.CatalogVersion) || exercise.CatalogVersion.Length > 40)
                Fail(errors, codes, "catalog-version-invalid", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' no tiene una versión de catálogo válida.");
            if (string.IsNullOrWhiteSpace(exercise.Name) || exercise.Name.Length > 160)
                Fail(errors, codes, "name-invalid", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' no tiene un nombre válido.");
            if (!Enum.IsDefined(exercise.MovementPattern))
                Fail(errors, codes, "pattern-invalid", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' tiene un patrón de movimiento no válido.");
            if (!Enum.IsDefined(exercise.MinimumExperience))
                Fail(errors, codes, "experience-invalid", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' tiene un nivel mínimo de experiencia no válido.");
            if (exercise.SelectionPriority is < 0 or > 100)
                Fail(errors, codes, "priority-out-of-range", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' debe tener una prioridad de selección entre 0 y 100.");
            if (exercise.PrimaryMuscleGroups is null || exercise.PrimaryMuscleGroups.Count == 0)
                Fail(errors, codes, "primary-muscles-missing", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' debe declarar al menos un grupo muscular principal revisado.");
            if (exercise.SecondaryMuscleGroups is null)
                Fail(errors, codes, "secondary-muscles-missing", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' debe declarar grupos secundarios, aunque la lista esté vacía.");
            if (exercise.PrimaryMuscleGroups is not null)
            {
                if (exercise.PrimaryMuscleGroups.Any(muscle => !Enum.IsDefined(muscle)))
                    Fail(errors, codes, "primary-muscle-invalid", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' contiene un grupo muscular principal no válido.");
                if (exercise.PrimaryMuscleGroups.Distinct().Count() != exercise.PrimaryMuscleGroups.Count)
                    Fail(errors, codes, "primary-muscles-repeated", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' repite grupos musculares principales.");
            }
            if (exercise.SecondaryMuscleGroups is not null)
            {
                if (exercise.SecondaryMuscleGroups.Any(muscle => !Enum.IsDefined(muscle)))
                    Fail(errors, codes, "secondary-muscle-invalid", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' contiene un grupo muscular secundario no válido.");
                if (exercise.SecondaryMuscleGroups.Distinct().Count() != exercise.SecondaryMuscleGroups.Count)
                    Fail(errors, codes, "secondary-muscles-repeated", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' repite grupos musculares secundarios.");
                if (exercise.PrimaryMuscleGroups is not null &&
                    exercise.PrimaryMuscleGroups.Intersect(exercise.SecondaryMuscleGroups).Any())
                    Fail(errors, codes, "muscle-primary-and-secondary", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' declara un músculo como principal y secundario.");
            }

            if (exercise.RequiredEquipment is null || exercise.SuitableGoals is null || exercise.SuitableGoals.Count == 0)
            {
                Fail(errors, codes, "equipment-or-goals-missing", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' debe declarar material y al menos un objetivo compatible.");
            }
            else
            {
                if (exercise.RequiredEquipment.Any(string.IsNullOrWhiteSpace))
                    Fail(errors, codes, "equipment-token-empty", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' contiene un requisito de material vacío.");
                if (exercise.RequiredEquipment.Any(value => !string.IsNullOrWhiteSpace(value) && NormalizeEquipmentToken(value).Equals("machine", StringComparison.OrdinalIgnoreCase)))
                    Fail(errors, codes, "equipment-generic-machine", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' debe especificar el tipo concreto de máquina, no el requisito genérico 'machine'.");
                if (exercise.SuitableGoals.Any(goal => !Enum.IsDefined(goal)))
                    Fail(errors, codes, "goal-invalid", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' contiene un objetivo compatible no válido.");
                if (exercise.SuitableGoals.Distinct().Count() != exercise.SuitableGoals.Count)
                    Fail(errors, codes, "goals-repeated", exercise.ExerciseId, $"El ejercicio '{exercise.ExerciseId}' repite objetivos compatibles.");
            }
        }

        return errors;
    }

    /// <summary>
    /// Adds only the optional isolation/accessory layer after the session's required movement patterns have been selected.
    /// The candidate pool is constrained by the split (upper/lower/push/pull), equipment, exclusions and remaining session time;
    /// within that pool the engine chooses the muscles with the largest remaining weekly deficit. This stage must not be used
    /// to compensate for a missing required compound pattern: those failures are handled earlier and reported explicitly.
    /// </summary>
    private static bool IsBandLatIsolation(TrainingExerciseCandidate x) =>
        x.MovementPattern == TrainingMovementPattern.Accessory && x.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Lats) &&
        x.RequiredEquipment.Count > 0 && x.RequiredEquipment.All(token => NormalizeEquipmentToken(token) == "resistance-band");

    private static void AddOptionalAccessoryExercises(
        TrainingProgramGenerationRequest request,
        IEnumerable<TrainingExerciseCandidate> catalog,
        HashSet<string> equipment,
        HashSet<string> excluded,
        IReadOnlyList<TrainingSessionPrescription> previousSessions,
        List<TrainingExercisePrescription> currentExercises,
        int week,
        DayOfWeek day,
        string title,
        int daysPerWeek,
        decimal weeksPerUnit,
        bool isLastSessionOfUnit = false,
        Func<IReadOnlyList<TrainingExercisePrescription>, IReadOnlyList<TrainingSupersetPair>>? supersetPairs = null,
        ISet<string>? addedAsAccessory = null,
        SelectionWatch? watch = null,
        int sessionIndex = -1)
    {
        // The deficit of a unit is judged against its share of the weekly targets (the whole week for a calendar plan).
        var targets = TrainingProgramVolumeAllocator.GetWeeklyTargets(
                request.Goal, request.Experience, request.MuscleVolumeTargets,
                daysPerWeek, request.MaximumSessionDurationMinutes)
            .ToDictionary(pair => pair.Key, pair => pair.Value * weeksPerUnit);
        var catalogCandidates = catalog.ToArray();
        var isFullBody = title.Contains("completo", StringComparison.OrdinalIgnoreCase);
        // Short sessions must protect time for the core movement patterns. Accessory slots
        // scale with the available duration instead of being appended in the same quantity
        // to a 35-minute session and a 90-minute session.
        // A dense session finds room for one more by alternating exercises; more would take the time from the sets of the
        // compound lifts. The duration check still protects its limit.
        var dense = request.Density is not null;
        var slots = dense
            ? DenseAccessorySlots
            : request.MaximumSessionDurationMinutes <= 40
            ? 1
            : request.MaximumSessionDurationMinutes <= 65
                ? 2
                : (isFullBody ? 4 : 3);
        var allowedMuscles = AccessoryMusclesOf(title);

        // Pressing and rowing already count in full toward triceps, biceps and deltoids, so the
        // deficit-driven selection never asks for direct arm or lateral-delt work. In hypertrophy
        // plans, upper-body sessions get one extra accessory slot reserved for that isolation work
        // (the duration check below still protects the session limit).
        var isolationSlotsApply = request.Goal == TrainingGoal.Hypertrophy && allowedMuscles is not null &&
            (allowedMuscles.Contains(TrainingMuscleGroup.Biceps) || allowedMuscles.Contains(TrainingMuscleGroup.Triceps) ||
             allowedMuscles.Contains(TrainingMuscleGroup.Deltoids)) &&
            !allowedMuscles.Contains(TrainingMuscleGroup.Quadriceps);
        if (isolationSlotsApply)
            slots++;

        // An emphasized muscle gets one more slot of its own after the regular ones: with a fixed number of exercises, each
        // stopped at its set ceiling, a higher weekly target could otherwise add nothing at all. It is used only while the
        // muscle is under that target and the session has time for it.
        var emphasized = (request.MuscleVolumeTargets ?? Array.Empty<TrainingMuscleVolumeTarget>())
            .Where(preference => preference.Priority > 0 && !preference.Maintenance && !preference.Learned)
            .Select(preference => preference.MuscleGroup)
            .ToHashSet();
        // A full-body session has no upper-body slot, and its first calls (hamstrings, quadriceps, lats, chest) usually take
        // the regular ones, so the arms were left to presses and rows. One more slot, only for direct biceps or triceps work,
        // comes last and only where the session has time. Short sessions keep their time for the compound lifts.
        var armSlot = request.Goal == TrainingGoal.Hypertrophy && allowedMuscles is null && isFullBody &&
            request.MaximumSessionDurationMinutes > ShortSessionMinutes;
        var slotKinds = Enumerable.Repeat(AccessorySlot.Regular, slots).ToList();
        if (emphasized.Count > 0) slotKinds.Add(AccessorySlot.Emphasis);
        if (armSlot) slotKinds.Add(AccessorySlot.Arms);
        // No press or row trains the side of the shoulder, and it recovers fast, so a pulling day and a full body get one
        // more slot for a lateral raise, last: it takes no exercise from the back or the arms, only time that is left.
        var isPull = title.Contains("tracción", StringComparison.OrdinalIgnoreCase) || title.Contains("traccion", StringComparison.OrdinalIgnoreCase);
        // Dense programs keep their own contract and the older rules keep generating what they did. These are added
        // accessories too, so a comparison that leaves those out (RulesBeforeWeeklyVolume) leaves them out as well.
        var lateralRules = !dense && !request.RulesBeforeRoles && !request.RulesBeforeWeeklyVolume;
        var lateralSlot = request.Goal == TrainingGoal.Hypertrophy && lateralRules && (isPull || allowedMuscles is null);
        // A full body then gives the rear of the shoulder the time still left, when nothing of the week trains it directly.
        if (lateralSlot) slotKinds.Add(AccessorySlot.Lateral);
        // In a shorter session there is no time left over: the extra raise would take sets from the compound lifts.
        if (lateralSlot && allowedMuscles is null && request.MaximumSessionDurationMinutes >= MinimumMinutesForRearSlot) slotKinds.Add(AccessorySlot.Rear);
        var rearIds = catalogCandidates
            .Where(candidate => IsShoulderIsolation(candidate) && Direct(candidate, TrainingMuscleFunction.PosteriorDeltoid))
            .Select(candidate => candidate.ExerciseId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var lateralIds = catalogCandidates
            .Where(candidate => candidate.MovementPattern == TrainingMovementPattern.Accessory &&
                Direct(candidate, TrainingMuscleFunction.LateralDeltoid))
            .Select(candidate => candidate.ExerciseId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A new training block renews accessories; a deload keeps the previous block's exercises.
        var renewed = !request.IsDeload
            ? (request.PreviousBlockExerciseIds ?? Array.Empty<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>();

        var regularExhausted = false;
        var slotPlace = -1;
        foreach (var slotKind in slotKinds)
        {
            slotPlace++;
            // Why the slot exists (A-01): the kind the generator built it as. A slot of the regular kind comes from the duration (and an extra isolation slot is one more of them).
            var slotReason = slotKind switch
            {
                AccessorySlot.Regular => "SlotsByDuration", AccessorySlot.Emphasis => "EmphasizedMuscle", AccessorySlot.Arms => "ArmSlot",
                AccessorySlot.Lateral => "LateralSlot", _ => "RearSlot"
            };
            var trace = watch is null ? null : new AccessoryTrace(watch, sessionIndex, title, slotPlace);
            if (slotKind == AccessorySlot.Regular && regularExhausted)
            {
                // A slot the generator opened and did not evaluate: nothing before it left room. Its pool was never built, so its size is 0.
                trace?.Open(slotKind.ToString(), 0, slotReason);
                trace?.SkippedUnevaluated("RegularSlotsExhausted");
                continue;
            }
            var currentEffectiveVolume = TrainingStimulus.Volume(previousSessions.Where(session => session.WeekNumber == week)
                .SelectMany(session => session.Exercises).Concat(currentExercises));

            var selectedThisWeek = previousSessions
                .Where(session => session.WeekNumber == week)
                .SelectMany(session => session.Exercises)
                .Concat(currentExercises)
                .Select(exercise => exercise.ExerciseId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var hamstringsExplicitlyPrioritized = (request.MuscleVolumeTargets ?? Array.Empty<TrainingMuscleVolumeTarget>())
                .Any(preference => preference.MuscleGroup == TrainingMuscleGroup.Hamstrings && !preference.Maintenance && !preference.Learned &&
                    (preference.Priority > 0 || preference.TargetWeeklyPrimarySets is not null));
            // Direct hamstring accessories (leg curls) already placed this week, counted per session.
            var directHamstringAccessoryIds = catalogCandidates
                .Where(candidate => candidate.MovementPattern == TrainingMovementPattern.Accessory &&
                    candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings))
                .Select(candidate => candidate.ExerciseId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var directHamstringAccessories = previousSessions
                .Where(session => session.WeekNumber == week)
                .SelectMany(session => session.Exercises)
                .Concat(currentExercises)
                .Count(exercise => directHamstringAccessoryIds.Contains(exercise.ExerciseId));
            var hasDirectHamstringAccessory = directHamstringAccessories >= MaximumWeeklyHamstringAccessories;
            var hasDirectLatAccessory = catalogCandidates.Any(candidate =>
                candidate.MovementPattern == TrainingMovementPattern.Accessory &&
                candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Lats) &&
                selectedThisWeek.Contains(candidate.ExerciseId));
            var selectedAccessoryPrimaryMuscles = currentExercises
                .SelectMany(exercise => catalogCandidates
                    .Where(candidate => candidate.MovementPattern == TrainingMovementPattern.Accessory &&
                        string.Equals(candidate.ExerciseId, exercise.ExerciseId, StringComparison.OrdinalIgnoreCase))
                    .SelectMany(candidate => candidate.PrimaryMuscleGroups.Where(muscle =>
                    targets.ContainsKey(muscle) && (allowedMuscles is null || allowedMuscles.Contains(muscle)))))
                .ToHashSet();

            // Squat-pattern compounds commonly train both glutes and quadriceps. The volume
            // allocator may add several sets to those compounds later in the generation pass;
            // reserve a direct quad accessory when glutes are within a six-set planning buffer
            // of target, accounting for the compound sets the allocator may add later.
            var hasDirectQuadricepsAccessory = catalogCandidates.Any(candidate =>
                candidate.MovementPattern == TrainingMovementPattern.Accessory &&
                candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Quadriceps) &&
                selectedThisWeek.Contains(candidate.ExerciseId));
            var prioritizeQuadricepsAccessory =
                !hasDirectQuadricepsAccessory &&
                currentEffectiveVolume.GetValueOrDefault(TrainingMuscleGroup.Glutes) + QuadAccessoryGluteTargetBufferSets * weeksPerUnit >=
                    targets.GetValueOrDefault(TrainingMuscleGroup.Glutes) &&
                currentEffectiveVolume.GetValueOrDefault(TrainingMuscleGroup.Quadriceps) <
                    targets.GetValueOrDefault(TrainingMuscleGroup.Quadriceps) &&
                (allowedMuscles is null || allowedMuscles.Contains(TrainingMuscleGroup.Quadriceps));
            // Hamstrings only receive work from the hinge, so the first accessory slot of the week that may train
            // them goes to a leg curl while they are under target. Calves no longer reserve a slot: they compete
            // by deficit with a reduced weight, behind hamstrings, chest and back.
            var prioritizeHamstringAccessory =
                directHamstringAccessories == 0 &&
                currentEffectiveVolume.GetValueOrDefault(TrainingMuscleGroup.Hamstrings) <
                    targets.GetValueOrDefault(TrainingMuscleGroup.Hamstrings) &&
                (allowedMuscles is null || allowedMuscles.Contains(TrainingMuscleGroup.Hamstrings));
            // In a hypertrophy plan with sessions longer than 45 minutes the calves get one direct exercise a
            // week, after hamstrings, quadriceps, lats and the direct arm and deltoid work have had their slot.
            // Everywhere else they compete by deficit with a reduced weight.
            var hasDirectCalfAccessory = catalogCandidates.Any(candidate =>
                candidate.MovementPattern == TrainingMovementPattern.Accessory &&
                candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Calves) &&
                selectedThisWeek.Contains(candidate.ExerciseId));
            var prioritizeCalfAccessory =
                request.Goal == TrainingGoal.Hypertrophy && !hasDirectCalfAccessory &&
                targets.ContainsKey(TrainingMuscleGroup.Calves) &&
                (dense || request.MaximumSessionDurationMinutes > 45) &&
                (allowedMuscles is null || allowedMuscles.Contains(TrainingMuscleGroup.Calves));
            var prioritizeLatAccessory =
                !hasDirectLatAccessory &&
                currentEffectiveVolume.GetValueOrDefault(TrainingMuscleGroup.Lats) <
                    targets.GetValueOrDefault(TrainingMuscleGroup.Lats) &&
                (allowedMuscles is null || allowedMuscles.Contains(TrainingMuscleGroup.Lats));
            // The chest gets the same first call as the lats. Without it the back had a reserved direct exercise and the chest did not, and
            // upper sessions ended with the chest at the bottom of its range (a press is limited to five sets) and the back above it.
            var hasDirectChestAccessory = catalogCandidates.Any(candidate =>
                candidate.MovementPattern == TrainingMovementPattern.Accessory &&
                candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Chest) &&
                selectedThisWeek.Contains(candidate.ExerciseId));
            var prioritizeChestAccessory =
                !hasDirectChestAccessory &&
                currentEffectiveVolume.GetValueOrDefault(TrainingMuscleGroup.Chest) <
                    targets.GetValueOrDefault(TrainingMuscleGroup.Chest) &&
                (allowedMuscles is null || allowedMuscles.Contains(TrainingMuscleGroup.Chest));

            // Direct lateral raises so far this week: a full body aims for two sessions, a split puts them on every pushing,
            // pulling and upper day, and neither goes past the weekly sets this product gives the side of the shoulder.
            var earlier = previousSessions.Where(session => session.WeekNumber == week).ToArray();
            var lateralSessions = earlier.Count(session => session.Exercises.Any(e => lateralIds.Contains(e.ExerciseId)));
            var lateralSets = earlier.SelectMany(session => session.Exercises).Where(e => lateralIds.Contains(e.ExerciseId)).Sum(e => e.Sets);
            var lateralHere = currentExercises.Any(e => lateralIds.Contains(e.ExerciseId));
            var lateralWanted = lateralRules && !lateralHere &&
                lateralSets + DirectLateralDeltoidSets <= MaximumWeeklyLateralSets(request.Experience) * weeksPerUnit &&
                lateralSessions < (allowedMuscles is null ? DirectIsolationWeeklyExposures : MaximumWeeklyLateralSessions) * weeksPerUnit;

            var rearWanted = !selectedThisWeek.Overlaps(rearIds);
            bool OwnSlot(TrainingExerciseCandidate candidate) =>
                slotKind == AccessorySlot.Lateral && lateralWanted && lateralIds.Contains(candidate.ExerciseId) ||
                slotKind == AccessorySlot.Rear && rearWanted && rearIds.Contains(candidate.ExerciseId);
            var shoulderSlot = slotKind is AccessorySlot.Lateral or AccessorySlot.Rear;

            // Remaining direct-isolation exposures needed this week (hypertrophy only).
            var directNeeds = new Dictionary<DirectIsolationGap, int>();
            // Outside its own slot a full body keeps choosing by deficit: the arms never displace a first call there.
            if (isolationSlotsApply || slotKind == AccessorySlot.Arms)
            {
                var directCounts = catalogCandidates
                    .Where(candidate => selectedThisWeek.Contains(candidate.ExerciseId))
                    .Select(GetDirectIsolationGap)
                    .Where(gap => gap != DirectIsolationGap.None)
                    .GroupBy(gap => gap)
                    .ToDictionary(group => group.Key, group => group.Count());
                foreach (var gap in new[] { DirectIsolationGap.LateralDeltoid, DirectIsolationGap.Biceps, DirectIsolationGap.Triceps })
                    directNeeds[gap] = Math.Max(0, DirectIsolationWeeklyExposures - directCounts.GetValueOrDefault(gap));
                // Lateral raises are counted by session, not by different exercise: the same raise twice is two exposures.
                if (lateralRules)
                    directNeeds[DirectIsolationGap.LateralDeltoid] = !lateralWanted ? 0
                        : Math.Max(1, DirectIsolationWeeklyExposures - lateralSessions);
            }

            int DirectNeed(TrainingExerciseCandidate candidate) =>
                directNeeds.GetValueOrDefault(GetDirectIsolationGap(candidate));

            // In the last session of the unit, a major muscle that so far gets only one session of the week comes first: twice
            // a week spreads its sets better than once.
            var onlyOnce = new HashSet<TrainingMuscleGroup>();
            if (isLastSessionOfUnit && request.Goal == TrainingGoal.Hypertrophy)
                foreach (var muscle in MajorMuscles)
                    if (currentEffectiveVolume.GetValueOrDefault(muscle) < targets.GetValueOrDefault(muscle) &&
                        previousSessions.Count(session => session.Exercises.Any(e => e.StimulatedMuscles().Contains(muscle))) == 1 &&
                        !currentExercises.Any(e => e.StimulatedMuscles().Contains(muscle)))
                        onlyOnce.Add(muscle);
            bool GivesSecondExposure(TrainingExerciseCandidate candidate) => candidate.PrimaryMuscleGroups.Any(onlyOnce.Contains);

            // The accessory filter, one condition per step (A-F02..A-F14). Every condition is the one the single conjunction always had, in the same order; without an
            // observer each step is a plain Where. A candidate is reported at the first step that removed it.
            IEnumerable<TrainingExerciseCandidate> pool = catalogCandidates
                .Where(candidate => candidate.MovementPattern == TrainingMovementPattern.Accessory
                    // Emphasized glutes may also take a hip thrust or a bridge in their own slot, next to the hinge and never instead of it.
                    || slotKind == AccessorySlot.Emphasis && emphasized.Contains(TrainingMuscleGroup.Glutes) && IsGluteOnlyHipExtension(candidate));
            if (trace is not null) pool = pool.ToArray();
            trace?.Open(slotKind.ToString(), ((TrainingExerciseCandidate[])pool).Length, slotReason);
            // The first condition of the old single predicate that a candidate fails among the five that decide whether it can be offered at all.
            (string Code, string? Qualifier)? BasicFailure(TrainingExerciseCandidate candidate) =>
                !(candidate.IsReviewed || candidate.IsOwnedByCurrentProfessional) ? ("NotReviewed", null)
                : !IsAccessoryGoalCompatible(candidate, request.Goal) ? ("GoalMismatch", null)
                : !((int)candidate.MinimumExperience <= (int)request.Experience) ? ("ExperienceTooHigh", candidate.MinimumExperience.ToString())
                : !(equipment.Count == 0 || HasRequiredEquipment(candidate.RequiredEquipment, equipment))
                    ? ("MissingEquipment", candidate.RequiredEquipment.Select(NormalizeEquipmentToken).FirstOrDefault(token => !equipment.Contains(token)))
                : excluded.Contains(candidate.ExerciseId) ? ("Excluded", null)
                : null;
            string IdOf(TrainingExerciseCandidate candidate) => candidate.ExerciseId;
            var staged = pool
                .Stage(trace, "A-F02", SelectionDisposition.ExcludedByHardFilter, IdOf,
                    candidate => HasExplicitCorePriority(request.MuscleVolumeTargets) || !IsDirectCoreExercise(candidate))
                .Stage(trace, "A-F03", SelectionDisposition.ExcludedByHardFilter, IdOf, candidate => BasicFailure(candidate) is null, BasicFailure)
                // A band isolation for the lats is only a lever for someone who prioritizes them: rows and pulldowns
                // already train them, and it would take the place of work nothing else covers.
                .Stage(trace, "A-F04", SelectionDisposition.ExcludedByHardFilter, IdOf,
                    candidate => !(IsBandLatIsolation(candidate) && !emphasized.Contains(TrainingMuscleGroup.Lats)))
                // In a short or dense session the curl done with nothing at all would take sets from the compound lifts.
                .Stage(trace, "A-F05", SelectionDisposition.ExcludedByHardFilter, IdOf,
                    candidate => !((dense || request.MaximumSessionDurationMinutes <= 35) && candidate.RequiredEquipment.Count == 0 &&
                        candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings)))
                .Stage(trace, "A-F06", SelectionDisposition.NotConsideredForFunction, IdOf,
                    candidate => shoulderSlot || allowedMuscles is null || candidate.StimulatedMuscles().Any(allowedMuscles.Contains))
                // By default, two direct hamstring accessories a week are enough.
                // An explicit professional target/priority can add more.
                .Stage(trace, "A-F07", SelectionDisposition.ExcludedByHardFilter, IdOf,
                    candidate => !(hasDirectHamstringAccessory && !hamstringsExplicitlyPrioritized &&
                         candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings)))
                // Other accessory exercises may repeat on different training days. Only prevent
                // duplicate prescription of the same accessory within this session.
                .Stage(trace, "A-F08", SelectionDisposition.ExcludedByHardFilter, IdOf,
                    candidate => !currentExercises.Any(exercise =>
                        string.Equals(exercise.ExerciseId, candidate.ExerciseId, StringComparison.OrdinalIgnoreCase)))
                .Stage(trace, "A-F09", SelectionDisposition.NotConsideredForFunction, IdOf, candidate => !shoulderSlot || OwnSlot(candidate))
                // The same raise is not written more than twice in a week: a third pushing or pulling day takes another one.
                .Stage(trace, "A-F10", SelectionDisposition.NotConsideredForFunction, IdOf,
                    candidate => !(lateralRules && lateralIds.Contains(candidate.ExerciseId) && earlier.Count(session => session.Exercises.Any(e =>
                        string.Equals(e.ExerciseId, candidate.ExerciseId, StringComparison.OrdinalIgnoreCase))) >= 2))
                // Avoid spending multiple accessory slots on the same primary muscle in one
                // session while another direct target group still has no accessory exposure.
                .Stage(trace, "A-F11", SelectionDisposition.CannotCoverGap, IdOf,
                    candidate => shoulderSlot || candidate.PrimaryMuscleGroups.Any(muscle =>
                        targets.ContainsKey(muscle) &&
                        (allowedMuscles is null || allowedMuscles.Contains(muscle)) &&
                        !selectedAccessoryPrimaryMuscles.Contains(muscle)))
                .Stage(trace, "A-F12", SelectionDisposition.CannotCoverGap, IdOf,
                    candidate => slotKind != AccessorySlot.Emphasis || candidate.PrimaryMuscleGroups.Any(muscle => emphasized.Contains(muscle) &&
                        currentEffectiveVolume.GetValueOrDefault(muscle) < targets.GetValueOrDefault(muscle)))
                .Stage(trace, "A-F13", SelectionDisposition.CannotCoverGap, IdOf,
                    candidate => slotKind != AccessorySlot.Arms ||
                        (GetDirectIsolationGap(candidate) is DirectIsolationGap.Biceps or DirectIsolationGap.Triceps && DirectNeed(candidate) > 0))
                .Select(candidate => new ScoredAccessory(
                    candidate, AccessoryDeficitScore(candidate, currentEffectiveVolume, targets, allowedMuscles, request.MuscleVolumeTargets)))
                .Stage(trace, "A-F14", SelectionDisposition.CannotCoverGap, item => item.Candidate.ExerciseId,
                    item => shoulderSlot || item.Score > 0m || DirectNeed(item.Candidate) > 0 || GivesSecondExposure(item.Candidate));

            // The fifteen keys of the chain, named once: the sort below and the trace read the same functions.
            bool Reserve(ScoredAccessory item, bool prioritized, TrainingMuscleGroup muscle) => prioritized && item.Candidate.PrimaryMuscleGroups.Contains(muscle);
            bool K1(ScoredAccessory item) => GivesSecondExposure(item.Candidate);
            bool K2(ScoredAccessory item) => Reserve(item, prioritizeHamstringAccessory, TrainingMuscleGroup.Hamstrings);
            bool K3(ScoredAccessory item) => Reserve(item, prioritizeQuadricepsAccessory, TrainingMuscleGroup.Quadriceps);
            bool K4(ScoredAccessory item) => Reserve(item, prioritizeLatAccessory, TrainingMuscleGroup.Lats);
            bool K5(ScoredAccessory item) => Reserve(item, prioritizeChestAccessory, TrainingMuscleGroup.Chest);
            int K6(ScoredAccessory item) => DirectNeed(item.Candidate);
            // On equal need the arm slot goes to the biceps: presses leave the triceps ahead once the sets are allocated.
            bool K7(ScoredAccessory item) => slotKind == AccessorySlot.Arms && item.Candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Biceps);
            bool K8(ScoredAccessory item) => Reserve(item, prioritizeCalfAccessory, TrainingMuscleGroup.Calves);
            // A new training block renews accessories: one the previous block used gives
            // way to an equally useful one that is about as well curated (the same window as the other rotations).
            int K10(ScoredAccessory item) => item.Candidate.SelectionPriority - (renewed.Contains(item.Candidate.ExerciseId) ? PoolPriorityWindow + 1 : 0);
            // Between equally curated accessories, the one that can be loaded (a machine before a bodyweight drill).
            // Machines, cables and dumbbells all progress well on an isolation exercise (training studies find no difference in
            // growth), so none goes first for being one of them; among equals, equipment few gyms have goes last.
            int K11(ScoredAccessory item) => Math.Min((int)TrainingExerciseSelection.LoadTier(item.Candidate), (int)TrainingLoadTier.Loadable);
            // Among equals, one that stays within what the session trains goes first (not a face pull on a pushing day).
            bool K12(ScoredAccessory item) => allowedMuscles is not null && item.Candidate.PrimaryMuscleGroups.Any(muscle => !allowedMuscles.Contains(muscle));
            bool K13(ScoredAccessory item) => TrainingExerciseSelection.NeedsUncommonEquipment(item.Candidate);
            uint K14(ScoredAccessory item) => TrainingExerciseSelection.TieBreak(request.SelectionSeed, item.Candidate.ExerciseId);

            // Quadriceps receive first call on an accessory slot when glutes are already
            // at target and quads remain under target. Hamstring accessories compete by
            // their lower default target/score instead of reserving a slot unconditionally.
            var ranked = staged
                .OrderByDescending(K1)
                .ThenByDescending(K2)
                .ThenByDescending(K3)
                .ThenByDescending(K4)
                .ThenByDescending(K5)
                .ThenByDescending(K6)
                .ThenByDescending(K7)
                .ThenByDescending(K8)
                .ThenByDescending(item => item.Score)
                .ThenByDescending(K10)
                .ThenByDescending(K11)
                .ThenBy(K12)
                .ThenBy(K13)
                .ThenBy(K14)
                .ThenBy(item => item.Candidate.ExerciseId, StringComparer.Ordinal)
                .ToArray();
            trace?.Ordered(ranked.Select(item => (item.Candidate.ExerciseId, new[]
            {
                AccessoryTrace.Text(K1(item)), AccessoryTrace.Text(K2(item)), AccessoryTrace.Text(K3(item)), AccessoryTrace.Text(K4(item)), AccessoryTrace.Text(K5(item)),
                AccessoryTrace.Text(K6(item)), AccessoryTrace.Text(K7(item)), AccessoryTrace.Text(K8(item)), AccessoryTrace.Text(item.Score), AccessoryTrace.Text(K10(item)),
                AccessoryTrace.Text(K11(item)), AccessoryTrace.Text(K12(item)), AccessoryTrace.Text(K13(item)), AccessoryTrace.Text(K14(item)), item.Candidate.ExerciseId
            })).ToArray());
            // The reorderings below change the list after the chain; the tuples keep their anonymous shape for the code that reads them.
            var candidates = ranked.Select(item => new { item.Candidate, item.Score }).ToArray();

            // The shoulder has three parts and the set count of the group does not tell them apart: a shoulder isolation that is
            // not one of the reserved lateral exposures goes to a part nothing has trained yet, before repeating one that has
            // work. The slot of an emphasized muscle is left as it is: there the person asked for more of it.
            // A person who asked for more shoulder gets it where no press or row gives it: the lateral raise, in any slot.
            var askedForShoulder = emphasized.Contains(TrainingMuscleGroup.Deltoids);
            if (candidates.Length > 1 && IsShoulderIsolation(candidates[0].Candidate) &&
                (askedForShoulder || slotKind != AccessorySlot.Emphasis && !shoulderSlot && (DirectNeed(candidates[0].Candidate) == 0 ||
                    // Past the two lateral sessions of a week, the rear of the shoulder may have its turn in the slot.
                    lateralRules && lateralSessions >= DirectIsolationWeeklyExposures * weeksPerUnit &&
                    // Never on a pushing day: its shoulder slot stays with the side.
                    !title.Contains("empuje", StringComparison.OrdinalIgnoreCase))))
            {
                var shoulders = candidates.Where(item => IsShoulderIsolation(item.Candidate)).ToArray();
                var done = TrainingMuscleFunctions.Cover(
                    [new TrainingSessionPrescription(week, day, title, 0,
                        previousSessions.Where(s => s.WeekNumber == week).SelectMany(s => s.Exercises).Concat(currentExercises).ToArray())],
                    catalogCandidates).Functions.ToDictionary(f => f.Function);
                var next = new Queue<int>(askedForShoulder
                    ? Enumerable.Range(0, shoulders.Length).OrderBy(i => DeltoidPartRank(shoulders[i].Candidate))
                    : Enumerable.Range(0, shoulders.Length).OrderBy(i => ShoulderPartRank(shoulders[i].Candidate, done)));
                var beforeShoulders = trace is null ? null : candidates.Select(item => item.Candidate.ExerciseId).ToArray();
                candidates = candidates.Select(item => IsShoulderIsolation(item.Candidate) ? shoulders[next.Dequeue()] : item).ToArray();
                trace?.Reorder("A-R01", beforeShoulders!, candidates.Select(item => item.Candidate.ExerciseId).ToArray());
            }

            // The side of the shoulder matters more than a second way to train the hamstrings: while a week still lacks its
            // lateral raises, a leg curl waits for the next slot. Someone who asked for more hamstrings keeps the curl first.
            if (request.Goal == TrainingGoal.Hypertrophy && lateralWanted && !hamstringsExplicitlyPrioritized && candidates.Length > 1 &&
                candidates[0].Candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings))
            {
                var raise = Array.FindIndex(candidates, item => lateralIds.Contains(item.Candidate.ExerciseId));
                if (raise > 0)
                {
                    var beforeRaise = trace is null ? null : candidates.Select(item => item.Candidate.ExerciseId).ToArray();
                    candidates = [candidates[raise], .. candidates[..raise], .. candidates[(raise + 1)..]];
                    trace?.Reorder("A-R02", beforeRaise!, candidates.Select(item => item.Candidate.ExerciseId).ToArray(), movedToFront: true);
                }
            }

            // Lateral raises go before a second way to train the hamstrings, never before the only one: once the week has its
            // raise, a week with no exercise for them at all gives this slot to the curl.
            if (request.Goal == TrainingGoal.Hypertrophy && lateralRules && slotKind == AccessorySlot.Regular &&
                lateralSessions >= 1 && !earlier.SelectMany(session => session.Exercises).Concat(currentExercises)
                    .Any(e => e.PrimaryMuscleGroups?.Contains(TrainingMuscleGroup.Hamstrings) == true))
            {
                var curl = Array.FindIndex(candidates, item => item.Candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings));
                if (curl > 0)
                {
                    var beforeCurl = trace is null ? null : candidates.Select(item => item.Candidate.ExerciseId).ToArray();
                    candidates = [candidates[curl], .. candidates[..curl], .. candidates[(curl + 1)..]];
                    trace?.Reorder("A-R03", beforeCurl!, candidates.Select(item => item.Candidate.ExerciseId).ToArray(), movedToFront: true);
                }
            }

            var selected = false;
            string? chosenAccessory = null;
            var slotName = slotKind.ToString();
            watch?.Emit(a => new AccessoryRanked(a, sessionIndex, title, slotName,
                candidates.Select(item => new AccessoryEntry(item.Candidate.ExerciseId, item.Score)).ToArray()));
            // F5.9: an observer that also steers may put another eligible candidate first; the slot still tries them in order and skips what does not fit.
            var attempts = trace?.Steer(candidates.Select(c => c.Candidate.ExerciseId).ToArray()) is { } steeredAccessory
                ? candidates.OrderBy(c => string.Equals(c.Candidate.ExerciseId, steeredAccessory, StringComparison.Ordinal) ? 0 : 1).ToArray()
                : candidates;
            foreach (var item in attempts)
            {
                var candidate = item.Candidate;
                // A core exercise added here is prescribed as an accessory; its role is still that of core work.
                var hipExtensionAccessory = candidate.MovementPattern == TrainingMovementPattern.Hinge;
                var role = ExerciseRoles.For(request.Goal, hipExtensionAccessory ? TrainingMovementPattern.Accessory : candidate.MovementPattern, leads: false);
                var (sets, minReps, maxReps, rir, rest, progression) = PrescriptionFor(
                    request.Goal, request.Experience, TrainingMovementPattern.Accessory, role,
                    isSmallIsolation: candidate.PrimaryMuscleGroups.All(SmallIsolationMuscles.Contains));
                // The allocator only adds sets where a muscle is below target, and compounds already
                // cover arms/deltoids on paper, so a direct isolation exercise needs its own
                // starting dose instead of a single set.
                var directGap = isolationSlotsApply ? GetDirectIsolationGap(candidate) : DirectIsolationGap.None;
                if (directGap != DirectIsolationGap.None)
                    sets = directGap == DirectIsolationGap.LateralDeltoid ? DirectLateralDeltoidSets : DirectArmSets;
                var underTargetMuscles = candidate.StimulatedMuscles()
                    .Where(muscle => currentEffectiveVolume.GetValueOrDefault(muscle) < targets.GetValueOrDefault(muscle))
                    .ToArray();
                var prescription = new TrainingExercisePrescription(
                    candidate.ExerciseId,
                    candidate.CatalogVersion,
                    candidate.Name,
                    currentExercises.Count + 1,
                    sets,
                    minReps,
                    maxReps,
                    rir,
                    rest,
                    progression,
                    $"Accesorio seleccionado para atender el déficit de estímulo efectivo de {string.Join(", ", underTargetMuscles)} sin sustituir los patrones básicos; metadatos {(candidate.IsReviewed ? "revisados" : "aportados por el profesional propietario")}.",
                    candidate.PrimaryMuscleGroups.ToArray(),
                    candidate.SecondaryMuscleGroups.ToArray(),
                    EffectiveSecondaryMuscleGroups: candidate.EffectiveSecondaryMuscleGroups ?? [],
                    MuscleContributions: candidate.MuscleContributions, ParticipatingWithoutMagnitude: candidate.ParticipatingWithoutMagnitude, ParticipationUnknown: candidate.ParticipationUnknown,
                    Role: request.RulesBeforeRoles ? null : role);
                var (accessoryMin, accessoryMax) = RepetitionsFor(request.Goal, request.Experience, candidate, minReps, maxReps);
                prescription = prescription with { MinRepetitions = accessoryMin, MaxRepetitions = accessoryMax };

                var durationSession = new TrainingSessionPrescription(
                    week,
                    day,
                    title,
                    WarmupAndTransitionsMinutes,
                    currentExercises.Append(prescription).ToArray());
                if (supersetPairs is not null)
                    durationSession = durationSession with { SupersetPairs = supersetPairs(durationSession.Exercises) };
                if (TrainingProgramVolumeAllocator.EstimateDurationSeconds(durationSession) >
                    request.MaximumSessionDurationMinutes * 60m)
                    continue;

                currentExercises.Add(prescription);
                if (hipExtensionAccessory) addedAsAccessory?.Add(candidate.ExerciseId);
                selected = true;
                chosenAccessory = candidate.ExerciseId;
                break;
            }
            watch?.Emit(a => new AccessoryChosen(a, sessionIndex, title, slotName, chosenAccessory, candidates.Length));
            trace?.Resolve(candidates.Select(item => item.Candidate.ExerciseId).ToArray(), chosenAccessory, renewed.Contains);

            // When the regular slots run out of candidates the emphasis and arm slots still have their turn.
            if (!selected && slotKind == AccessorySlot.Regular) regularExhausted = true;
        }
    }

    private enum AccessorySlot { Regular, Emphasis, Arms, Lateral, Rear }

    // A candidate with the deficit score the ranking read (the same two values the chain always carried as an anonymous pair).
    private sealed record ScoredAccessory(TrainingExerciseCandidate Candidate, decimal Score);

    // What an accessory of a session may train, read from its title; null: anything.
    private static IReadOnlySet<TrainingMuscleGroup>? AccessoryMusclesOf(string title) =>
        title.Contains("superior", StringComparison.OrdinalIgnoreCase)
            ? UpperBodyAccessoryMuscles
            : title.Contains("inferior", StringComparison.OrdinalIgnoreCase) || title.Contains("pierna", StringComparison.OrdinalIgnoreCase)
                ? LowerBodyAccessoryMuscles
                : title.Contains("empuje", StringComparison.OrdinalIgnoreCase)
                    ? new HashSet<TrainingMuscleGroup> { TrainingMuscleGroup.Chest, TrainingMuscleGroup.Deltoids, TrainingMuscleGroup.Triceps }
                    : title.Contains("tracción", StringComparison.OrdinalIgnoreCase) || title.Contains("traccion", StringComparison.OrdinalIgnoreCase)
                        ? new HashSet<TrainingMuscleGroup> { TrainingMuscleGroup.Lats, TrainingMuscleGroup.UpperBack, TrainingMuscleGroup.Biceps, TrainingMuscleGroup.Forearms }
                        : null;

    private enum DirectIsolationGap { None, LateralDeltoid, Biceps, Triceps }

    // Internal product conventions (not guideline figures): two direct exposures per week for
    // each of these groups, 3 sets for lateral raises and 2 for arm isolation.
    private const int DirectIsolationWeeklyExposures = 2;
    private const int DirectLateralDeltoidSets = 3;
    private const int DirectArmSets = 2;
    // Internal product ceilings for direct lateral-raise work.
    private const int MaximumWeeklyLateralSessions = 4;
    private static int MaximumWeeklyLateralSets(TrainingExperience experience) => experience == TrainingExperience.Beginner ? 9 : 12;
    private const int MaximumWeeklyHamstringAccessories = 2;
    private const int ShortSessionMinutes = 45;

    // Internal product heuristics for the declared lift of a hypertrophy plan (provisional).
    private const int MinutesForTheLongLiftRest = 75;
    private const int ShortSessionLiftRestSeconds = 120;
    private const int DenseAccessorySlots = 2;

    private static Func<IReadOnlyList<TrainingExercisePrescription>, IReadOnlyList<TrainingSupersetPair>>? SupersetPairing(
        TrainingProgramGenerationRequest request, IReadOnlyCollection<TrainingExerciseCandidate> catalog)
    {
        if (request.Density is not { Supersets: true } density) return null;
        var candidates = catalog.GroupBy(x => x.ExerciseId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var unpaired = (density.UnpairedExerciseIds ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return exercises => TrainingSupersetPairing.Pair(exercises, candidates, unpaired);
    }

    private static bool Direct(TrainingExerciseCandidate candidate, TrainingMuscleFunction function) =>
        candidate.Functions is { } functions && functions.TryGetValue(function, out var role) && role == TrainingFunctionRole.Direct;

    private static TrainingExerciseCandidate[] PreferDirectHamstringHinge(
        TrainingExerciseCandidate[] candidates, Func<TrainingExerciseCandidate, int> score,
        IEnumerable<TrainingExerciseCandidate> catalog, IEnumerable<TrainingExercisePrescription> unitSoFar,
        IReadOnlyList<string>? previousBlockExerciseIds)
    {
        if (candidates.Length < 2) return candidates;
        var done = unitSoFar.Select(e => e.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (catalog.Any(c => done.Contains(c.ExerciseId) && c.MovementPattern == TrainingMovementPattern.Hinge
                && Direct(c, TrainingMuscleFunction.HamstringHipExtension)))
            return candidates;
        // Only among the hinges about as good as the best one: never a niche variant just for this.
        var best = candidates.Max(score);
        var direct = candidates.Where(c => Direct(c, TrainingMuscleFunction.HamstringHipExtension) && best - score(c) <= PoolPriorityWindow).ToArray();
        if (direct.Length == 0) return candidates;
        var previous = (previousBlockExerciseIds ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (candidates.Any(c => previous.Contains(c.ExerciseId)) && !direct.Any(c => previous.Contains(c.ExerciseId)))
            return candidates;
        return direct;
    }

    /// <summary>A hip extension that counts for the glutes and nothing else (hip thrust, bridge, glute drive): safe to add as accessory work.</summary>
    internal static bool IsGluteOnlyHipExtension(TrainingExerciseCandidate candidate) =>
        candidate.MovementPattern == TrainingMovementPattern.Hinge && Direct(candidate, TrainingMuscleFunction.GluteHipExtension)
        && candidate.Contributions().Where(part => MuscleContribution.HasAny(part.Value)).All(part => part.Key == TrainingMuscleGroup.Glutes);

    private static bool IsShoulderIsolation(TrainingExerciseCandidate candidate) =>
        candidate.MovementPattern == TrainingMovementPattern.Accessory
        && candidate.PrimaryMuscleGroups.Count == 1 && candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Deltoids);

    /// <summary>
    /// Lower goes first: a part without work before one with it (keeping their order), and among the first lateral, rear and
    /// front. Presses already train the front, so for it their partial work counts too; for the others only direct work does
    /// (a row is not enough to call the rear covered).
    /// </summary>
    private static (int Covered, int Part) ShoulderPartRank(
        TrainingExerciseCandidate candidate, IReadOnlyDictionary<TrainingMuscleFunction, TrainingFunctionSets> done)
    {
        static (int, int) Rank(int sets, int part) => sets == 0 ? (0, part) : (1, 0);
        if (Direct(candidate, TrainingMuscleFunction.LateralDeltoid)) return Rank(done[TrainingMuscleFunction.LateralDeltoid].DirectSets, 0);
        if (Direct(candidate, TrainingMuscleFunction.PosteriorDeltoid)) return Rank(done[TrainingMuscleFunction.PosteriorDeltoid].DirectSets, 1);
        if (Direct(candidate, TrainingMuscleFunction.AnteriorDeltoid))
            return Rank(done[TrainingMuscleFunction.AnteriorDeltoid].DirectSets + done[TrainingMuscleFunction.AnteriorDeltoid].PartialSets, 2);
        return (2, 0);
    }

    private static DirectIsolationGap GetDirectIsolationGap(TrainingExerciseCandidate candidate)
    {
        if (candidate.MovementPattern != TrainingMovementPattern.Accessory)
            return DirectIsolationGap.None;
        if (candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Deltoids) &&
            (candidate.Emphasis?.Contains(TrainingExerciseEmphasis.LateralDeltoid) ?? false))
            return DirectIsolationGap.LateralDeltoid;
        if (candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Biceps))
            return DirectIsolationGap.Biceps;
        if (candidate.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Triceps))
            return DirectIsolationGap.Triceps;
        return DirectIsolationGap.None;
    }

    private static readonly HashSet<TrainingMuscleGroup> UpperBodyAccessoryMuscles =
    [
        TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.UpperBack,
        TrainingMuscleGroup.Deltoids, TrainingMuscleGroup.Biceps, TrainingMuscleGroup.Triceps,
        TrainingMuscleGroup.Forearms, TrainingMuscleGroup.Serratus, TrainingMuscleGroup.RotatorCuff
    ];

    private static readonly HashSet<TrainingMuscleGroup> LowerBodyAccessoryMuscles =
    [
        TrainingMuscleGroup.Glutes, TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Hamstrings,
        TrainingMuscleGroup.Calves, TrainingMuscleGroup.Adductors, TrainingMuscleGroup.Abductors,
        TrainingMuscleGroup.HipFlexors, TrainingMuscleGroup.TibialisAnterior, TrainingMuscleGroup.ErectorSpinae
    ];

    // Higher score = bigger remaining weekly deficit across the muscles the accessory trains,
    // weighted by muscle importance. Glutes count 0.3: every squat, hinge and single-leg lift trains them and the
    // allocator adds those sets after the accessories are chosen. Calves and minor muscles count 0.6.
    private static decimal AccessoryDeficitScore(
        TrainingExerciseCandidate candidate,
        IReadOnlyDictionary<TrainingMuscleGroup, decimal> currentEffectiveVolume,
        IReadOnlyDictionary<TrainingMuscleGroup, decimal> targets,
        IReadOnlySet<TrainingMuscleGroup>? allowedMuscles,
        IReadOnlyList<TrainingMuscleVolumeTarget>? preferences)
    {
        var contributions = candidate.Contributions();
        var muscles = contributions.Keys
            .Where(muscle => targets.ContainsKey(muscle) &&
                             (allowedMuscles is null || allowedMuscles.Contains(muscle)))
            .ToArray();
        if (muscles.Length == 0) return 0m;
        // A muscle weighs as much as the exercise counts for it.
        return muscles.Sum(muscle =>
        {
            var deficit = Math.Max(0m, targets[muscle] - currentEffectiveVolume.GetValueOrDefault(muscle));
            var importance = muscle == TrainingMuscleGroup.Glutes
                ? 0.3m
                : muscle is TrainingMuscleGroup.Chest or TrainingMuscleGroup.Lats or
                    TrainingMuscleGroup.UpperBack or TrainingMuscleGroup.Deltoids or TrainingMuscleGroup.Biceps or
                    TrainingMuscleGroup.Triceps or TrainingMuscleGroup.Hamstrings or TrainingMuscleGroup.Quadriceps
                    ? 1m : 0.6m;
            return deficit * importance * contributions[muscle];
        }) / muscles.Sum(muscle => contributions[muscle]);
    }

    /// <summary>
    /// The repetitions an exercise is prescribed. Strength keeps the ranges of the goal. Hypertrophy starts at the range the catalog
    /// prefers for the exercise; a beginner starts no lower than <see cref="BeginnerMinimumRepetitions"/> (technique first), inside
    /// what the exercise allows. General fitness keeps its ranges as far as the exercise allows them. Without catalog ranges, those
    /// given by <see cref="PrescriptionFor"/> stand. Every rule here is a product preference: hypertrophy happens across a wide range
    /// of loads when sets are close to failure, and no range is presented as an optimum.
    /// </summary>
    internal static (int Min, int Max) RepetitionsFor(
        TrainingGoal goal, TrainingExperience experience, TrainingExerciseCandidate candidate, int min, int max)
    {
        if (goal == TrainingGoal.Strength || candidate.HypertrophyAllowedRepRange is not { } allowed ||
            candidate.HypertrophyPreferredRepRange is not { } preferred)
            return (min, max);
        if (goal == TrainingGoal.GeneralFitness)
        {
            var low = Math.Max(min, allowed.Min);
            var high = Math.Min(max, allowed.Max);
            return high - low >= MinimumRangeWidth ? (low, high) : (preferred.Min, preferred.Max);
        }
        if (experience != TrainingExperience.Beginner || preferred.Min >= BeginnerMinimumRepetitions)
            return (preferred.Min, preferred.Max);
        var floor = Math.Max(preferred.Min, Math.Min(BeginnerMinimumRepetitions, allowed.Max - MinimumRangeWidth));
        return (floor, Math.Min(allowed.Max, Math.Max(preferred.Max, floor + BeginnerRangeWidth)));
    }

    private const int BeginnerMinimumRepetitions = 8;
    private const int BeginnerRangeWidth = 4;
    // Double progression needs room to add repetitions before adding load.
    private const int MinimumRangeWidth = 2;

    /// <summary>
    /// Keep rep ranges and effort targets stable through the mesocycle. Weekly set distribution
    /// is handled by TrainingProgramVolumeAllocator. Deload planning is a separate, explicit
    /// mesocycle decision; this prescription method never imposes a fixed calendar deload.
    /// </summary>
    private static (int Sets, int MinReps, int MaxReps, decimal Rir, int RestSeconds, TrainingProgressionRule Progression)
        PrescriptionFor(TrainingGoal goal, TrainingExperience experience, TrainingMovementPattern pattern, ExerciseRole role,
            bool highAptitude = false, bool opensWithHeavyLift = false, bool isSmallIsolation = false, bool rulesBeforeRoles = false)
    {
        var beginner = experience == TrainingExperience.Beginner;
        // Single-leg work, accessories and core start at two sets: a lone set of lunges or leg extensions is not a
        // training dose. The allocator still adds sets to single-leg lifts as it does to the other compounds.
        if (pattern is TrainingMovementPattern.Accessory or TrainingMovementPattern.Core or TrainingMovementPattern.SingleLeg)
        {
            // Small muscles worked on their own take higher repetitions well, with loads that are easy to handle.
            var high = isSmallIsolation && goal == TrainingGoal.Hypertrophy && !beginner;
            return (2, high ? 12 : goal == TrainingGoal.Strength ? 8 : 10, high ? 20 : 15,
                beginner ? 3m : 2m, pattern == TrainingMovementPattern.Core ? 60 : 90,
                TrainingProgressionRule.DoubleProgression);
        }
        // Internal product heuristic (not an ACSM-prescribed figure): in strength plans the first compound of each
        // session is the session's main lift. It starts at three sets (the allocator may raise it to five) and, on a lift
        // that accepts high loads, uses low repetitions and long rest (beginners stop a little higher, further from
        // failure). Profiles whose equipment has no heavy lift for that slot keep the 5-8 range.
        if (role == ExerciseRole.PrimaryLift && goal != TrainingGoal.Strength)
        {
            // The lift a person asked to get stronger at inside a hypertrophy plan: heavier than the muscle work around it, never close
            // to failure, with enough rest to repeat the sets. The volume is the one the muscle already has; only the dose per set changes
            // (provisional: product design on the evidence that strength is specific to the load and the movement, not a figure from a guideline).
            // Five is the bottom of what the catalog allows these lifts in hypertrophy work, so the lead stays inside the general rules.
            return beginner
                ? (3, 6, 10, 3m, 150, TrainingProgressionRule.DoubleProgression)
                : (3, 5, 8, 2m, 180, TrainingProgressionRule.DoubleProgression);
        }
        if (role == ExerciseRole.PrimaryLift)
        {
            if (!highAptitude) return (3, 5, 8, beginner ? 3m : 2m, 180, TrainingProgressionRule.DoubleProgression);
            return beginner
                ? (3, 4, 6, 3m, 180, TrainingProgressionRule.DoubleProgression)
                : (3, 3, 6, 2m, 240, TrainingProgressionRule.DoubleProgression);
        }
        // The first heavy lift of an experienced hypertrophy session is given more rest while the week is planned. Since 0.32.0 it is
        // not what is written (see WrittenHypertrophyRest); under the rules before roles it is. Its repetitions come from the catalog;
        // the range written here only stands for exercises without one.
        if (goal == TrainingGoal.Hypertrophy && opensWithHeavyLift && !beginner)
            return (2, rulesBeforeRoles ? 6 : 8, rulesBeforeRoles ? 10 : 12, 2m, HypertrophyOpenerPlanningRestSeconds, TrainingProgressionRule.DoubleProgression);
        // Give the main bilateral compound patterns a two-set starting dose. The allocator
        // preserves this baseline and adds volume only where the weekly targets and time allow.
        var baseline = goal switch
        {
            TrainingGoal.Strength => (Sets: 2, MinReps: 5, MaxReps: 8, Rir: beginner ? 3m : 2m, RestSeconds: 180),
            TrainingGoal.Hypertrophy => (Sets: 2, MinReps: 8, MaxReps: 12, Rir: beginner ? 3m : 2m, RestSeconds: 120),
            _ => (Sets: 2, MinReps: 8, MaxReps: 15, Rir: 3m, RestSeconds: 90)
        };
        return (baseline.Sets, baseline.MinReps, baseline.MaxReps, baseline.Rir,
            baseline.RestSeconds, TrainingProgressionRule.DoubleProgression);
    }

}

public enum TrainingProgramSplit
{
    Automatic,
    FullBody,
    UpperLower,
    PushPullLegs,
    // Five different sessions: upper and lower, then push, legs and pull (the legs keep push and pull apart). Used by the prebuilt programs.
    Hybrid
}

public sealed record TrainingProgramGenerationRequest(
    TrainingGoal Goal,
    TrainingExperience Experience,
    DateOnly StartDate,
    int DurationWeeks,
    IReadOnlyList<DayOfWeek> TrainingDays,
    int MaximumSessionDurationMinutes,
    IReadOnlyList<string> AvailableEquipment,
    IReadOnlyList<string> ExcludedExerciseIds,
    IReadOnlyList<TrainingMuscleVolumeTarget>? MuscleVolumeTargets = null,
    bool IsDeload = false,
    TrainingProgramSplit Split = TrainingProgramSplit.Automatic,
    int? RotationIndex = null,
    IReadOnlyList<TrainingLoadReference>? LoadReferences = null,
    // History of the previous block of the same plan (filled by the server, never trusted for safety):
    // exercises it used, and whether this block directly continues a non-deload block.
    IReadOnlyList<string>? PreviousBlockExerciseIds = null,
    bool ContinuesPreviousBlock = false,
    // This block comes after a deload or a preparation: it eases in again, but it is not the first one.
    bool ReturnsFromLighterBlock = false,
    // Seed of the plan, the same for every block. It only orders candidates that are equally good.
    int SelectionSeed = 0,
    // Generates as engine 0.31.0 did, without roles: for a block that had already started under it when its training days change.
    bool RulesBeforeRoles = false,
    // Leaves out the accessory added for a muscle under its range (engine 0.38.0), to compare what another rule changes on its own.
    bool RulesBeforeWeeklyVolume = false,
    // Generates as engine 0.42.0 did (order, main lift of a strength session, beginner ramp): to reproduce recorded evaluations.
    bool RulesBeforeSpecificity = false,
    // A plan created before engine 0.41.0: without anything to pull with it keeps the days and sessions it was made with.
    bool KeepsWeekWithoutPulling = false,
    // The caller still has decisions to take with the planned rests and writes the hypertrophy ones itself (WrittenHypertrophyRest).
    bool CallerWritesRest = false,
    // Families of lift the person wants to get stronger at (see TrainingLiftPriorities). Null or empty: no specific work.
    IReadOnlyList<TrainingMovementPattern>? PriorityLifts = null,
    // A sequence (asynchronous) plan: the sessions follow one continuous rotation instead of the training days of a week, and
    // TrainingDays is ignored. Null for a calendar plan.
    TrainingSessionSequence? Sequence = null,
    // The engine can generate short sessions, but ordinary profiles keep the 35-minute policy; only an explicit program opts into less.
    int MinimumSessionDurationMinutes = 35,
    // Dense sessions (see TrainingSupersetPairing). Null generates as always.
    TrainingDensityRequest? Density = null)
{
    internal bool BeforeSpecificity => RulesBeforeRoles || RulesBeforeSpecificity;
}

public sealed record TrainingExerciseCandidate(
    string ExerciseId,
    string CatalogVersion,
    string Name,
    TrainingMovementPattern MovementPattern,
    IReadOnlyList<string> RequiredEquipment,
    IReadOnlyList<TrainingGoal> SuitableGoals,
    TrainingExperience MinimumExperience,
    int SelectionPriority,
    bool IsReviewed,
    IReadOnlyList<TrainingMuscleGroup> PrimaryMuscleGroups,
    IReadOnlyList<TrainingMuscleGroup> SecondaryMuscleGroups,
    bool IsOwnedByCurrentProfessional = false,
    IReadOnlyList<TrainingMuscleGroup>? EffectiveSecondaryMuscleGroups = null,
    IReadOnlyList<TrainingExerciseEmphasis>? Emphasis = null,
    // Body areas for which the exercise is avoided. Read by whoever applies the user's limitations.
    IReadOnlyList<string>? LimitationAreas = null,
    // The techniques the catalog admits on this exercise.
    IReadOnlyList<TrainingTechniqueType>? AllowedTechniques = null,
    // How much a set counts for each muscle (see TrainingStimulus). Null falls back to 1 primary / 0.5 effective secondary.
    IReadOnlyDictionary<TrainingMuscleGroup, decimal>? MuscleContributions = null,
    // Where the hypertrophy prescriptions of this exercise start, and the wider range they stay in. Programming preferences, not
    // demonstrated optima. Null (older or custom exercises) falls back to the ranges the engine used before the catalog had them.
    TrainingRepetitionRange? HypertrophyPreferredRepRange = null,
    TrainingRepetitionRange? HypertrophyAllowedRepRange = null,
    // Done one side at a time: the sets of the exercise are done twice (once per side).
    bool IsUnilateral = false,
    // Only when the catalog states it; otherwise StrengthAptitudes decides.
    StrengthAptitude? StrengthAptitude = null,
    // Whether this is the lift people mean by its family, or a variation of it (catalog metadata). Null: neither.
    LiftSpecificity? LiftSpecificity = null,
    // The functions of its muscles the exercise serves (see TrainingMuscleFunction). Null: none stated.
    IReadOnlyDictionary<TrainingMuscleFunction, TrainingFunctionRole>? Functions = null,
    // Muscles the exercise takes part in whose contribution has no reliable magnitude (the state "participates, magnitude not estimated"). They count nothing in the volume, they are not a stated zero
    // and no default of the lists applies to them (see TrainingStimulus). Null: none. No active configuration states any yet.
    IReadOnlyList<TrainingMuscleGroup>? ParticipatingWithoutMagnitude = null,
    IReadOnlyList<TrainingMuscleGroup>? ParticipationUnknown = null);

/// <summary>A part of a muscle group that an exercise trains and that the plan reserves direct work for.</summary>
public enum TrainingExerciseEmphasis
{
    LateralDeltoid
}

public sealed record TrainingProgramGenerationResult(
    TrainingProgramPrescription? Prescription,
    IReadOnlyList<string> Errors)
{
    public bool Succeeded => Prescription is not null && Errors.Count == 0;
}

public enum TrainingGoal
{
    GeneralFitness,
    Hypertrophy,
    Strength
}

public enum TrainingExperience
{
    Beginner,
    Intermediate,
    Advanced
}

public enum TrainingMovementPattern
{
    Squat,
    Hinge,
    HorizontalPush,
    VerticalPush,
    HorizontalPull,
    VerticalPull,
    SingleLeg,
    Core,
    Accessory
}
