namespace Trazo.Training;

public static partial class TrainingProgramGenerator
{
    /// <summary>A muscle gets another exercise only when it is this far under the bottom of its range: a new exercise is two sets.</summary>
    public const decimal ShortfallThatJustifiesAnotherExercise = 2m;
    public const int MaximumExercisesPerSession = 8;
    private const int MaximumSetsOfAnAddedExercise = 3;

    /// <summary>
    /// The accessory slots are a fixed number and every exercise stops at its set ceiling, so a hypertrophy week could leave a
    /// muscle under its range with half of the time offered unused. Once the sets are allocated, a muscle that is still
    /// <see cref="ShortfallThatJustifiesAnotherExercise"/> or more under gets one more accessory, in the session with most time left,
    /// counted as the person will be told. Nothing is added past a weekly ceiling, a session dose or the time, and nothing for a
    /// muscle that is inside its range: the range bottom is the goal here, not its middle.
    /// </summary>
    private static IReadOnlyList<TrainingSessionPrescription> FillShortfalls(
        TrainingProgramGenerationRequest request, IReadOnlyCollection<TrainingExerciseCandidate> catalog,
        HashSet<string> equipment, HashSet<string> excluded, IReadOnlyList<TrainingSessionPrescription> allocated,
        int sessionsPerPeriod, decimal weeksPerUnit, SelectionWatch? watch = null)
    {
        if (request.Goal != TrainingGoal.Hypertrophy || request.RulesBeforeRoles || request.RulesBeforeWeeklyVolume || request.Density is not null) return allocated;

        var targets = TrainingProgramVolumeAllocator.GetWeeklyTargets(request.Goal, request.Experience, request.MuscleVolumeTargets,
            sessionsPerPeriod, request.MaximumSessionDurationMinutes);
        var ceilings = TrainingProgramVolumeAllocator.GetWeeklyCeilings(request.Goal, request.Experience, request.MuscleVolumeTargets,
            sessionsPerPeriod, request.MaximumSessionDurationMinutes);
        var tolerance = TrainingProgramVolumeAllocator.DefaultTargetTolerance(request.Experience);
        var unilateral = catalog.Where(c => c.IsUnilateral).Select(c => c.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var demanding = TrainingApproachSets.DemandingIds(catalog);
        var limit = request.MaximumSessionDurationMinutes * 60m;
        var usable = catalog
            .Where(c => c.MovementPattern == TrainingMovementPattern.Accessory && !IsDirectCoreExercise(c)
                && (c.IsReviewed || c.IsOwnedByCurrentProfessional)
                && IsAccessoryGoalCompatible(c, request.Goal)
                && (int)c.MinimumExperience <= (int)request.Experience
                && (equipment.Count == 0 || HasRequiredEquipment(c.RequiredEquipment, equipment))
                && !excluded.Contains(c.ExerciseId))
            .ToArray();
        var priorities = (request.MuscleVolumeTargets ?? [])
            .Where(p => p.Priority > 0 && !p.Maintenance && !p.Learned).Select(p => p.MuscleGroup).ToHashSet();
        var sessions = allocated.ToArray();
        var exhausted = new HashSet<TrainingMuscleGroup>();
        var ordinal = 0;

        while (true)
        {
            var volume = TrainingProgramVolumeAllocator.CalculateEffectiveVolume(sessions)
                .ToDictionary(pair => pair.Key, pair => pair.Value / weeksPerUnit);
            var lacking = targets
                .Select(t => (Muscle: t.Key, Shortfall: t.Value - tolerance - volume.GetValueOrDefault(t.Key)))
                .Where(x => x.Shortfall >= ShortfallThatJustifiesAnotherExercise && !exhausted.Contains(x.Muscle))
                // Asked-for muscles first, then the one furthest under.
                .OrderByDescending(x => priorities.Contains(x.Muscle)).ThenByDescending(x => x.Shortfall).ThenBy(x => x.Muscle)
                .ToArray();
            if (lacking.Length == 0) return sessions;

            var (muscle, shortfall) = lacking[0];
            var trace = watch is null ? null : new ShortfallTrace(watch, ordinal++, muscle.ToString());
            trace?.Detected(ShortfallThatJustifiesAnotherExercise, lacking.Select(x => new ShortfallEntry(
                x.Muscle.ToString(), targets[x.Muscle], tolerance, volume.GetValueOrDefault(x.Muscle), x.Shortfall, priorities.Contains(x.Muscle))).ToArray());
            var inWeek = sessions.SelectMany(s => s.Exercises).ToArray();
            var functions = TrainingMuscleFunctions.Cover(
                [new TrainingSessionPrescription(1, DayOfWeek.Monday, "-", 1, inWeek)], catalog).Functions.ToDictionary(f => f.Function);
            // The pool is the usable accessories that train the muscle as a primary one; the shoulder keeps the parts a press does not already train.
            IEnumerable<TrainingExerciseCandidate> pool = usable.Where(c => c.PrimaryMuscleGroups.Contains(muscle));
            if (trace is not null)
            {
                pool = pool.ToArray();
                trace.Open(shortfall, pool.Count(), priorities.Contains(muscle) ? "PrioritizedMuscle" : "LargestShortfall");
            }
            var allowedByShoulder = pool.Where(c => ShoulderCandidateAllowed(c, muscle, functions));
            if (trace is not null)
            {
                var kept = allowedByShoulder.ToArray();
                var taken = pool.Where(c => !ShoulderCandidateAllowed(c, muscle, functions)).Select(c => new RemovedCandidate(c.ExerciseId, SelectionDisposition.NotConsideredForFunction, "H-02", null)).ToArray();
                if (taken.Length > 0) trace.Removed("H-02", SelectionDisposition.NotConsideredForFunction, SelectionWatch.Ids(kept), taken);
                allowedByShoulder = kept;
            }
            // The sort keys are named once: the sort and the trace read the same values. A movement that trains nothing of the week yet, then the best curated and the easiest to load.
            int DeltoidPart(TrainingExerciseCandidate c) => muscle == TrainingMuscleGroup.Deltoids ? DeltoidPartRank(c) : 0;
            bool AlreadyInWeek(TrainingExerciseCandidate c) => inWeek.Any(e => string.Equals(e.ExerciseId, c.ExerciseId, StringComparison.OrdinalIgnoreCase));
            int LoadTierKey(TrainingExerciseCandidate c) => Math.Min((int)TrainingExerciseSelection.LoadTier(c), (int)TrainingLoadTier.Loadable);
            uint TieBreakKey(TrainingExerciseCandidate c) => TrainingExerciseSelection.TieBreak(request.SelectionSeed, c.ExerciseId);
            var candidates = allowedByShoulder
                .OrderBy(DeltoidPart)
                .ThenBy(AlreadyInWeek)
                .ThenByDescending(c => c.SelectionPriority)
                .ThenByDescending(LoadTierKey)
                .ThenBy(c => TrainingExerciseSelection.NeedsUncommonEquipment(c))
                .ThenBy(TieBreakKey)
                .ThenBy(c => c.ExerciseId, StringComparer.Ordinal)
                .ToArray();
            trace?.Ordered(candidates.Select(c => (c.ExerciseId, new[]
            {
                ShortfallTrace.Text(DeltoidPart(c)), ShortfallTrace.Text(AlreadyInWeek(c)), ShortfallTrace.Text(c.SelectionPriority), ShortfallTrace.Text(LoadTierKey(c)),
                ShortfallTrace.Text(TrainingExerciseSelection.NeedsUncommonEquipment(c)), ShortfallTrace.Text(TieBreakKey(c)), c.ExerciseId
            })).ToArray());

            (int Index, TrainingSessionPrescription Session, decimal Seconds)? best = null;
            // F5.9: an observer that also steers may put another eligible candidate first; the step still tries them in order and skips what does not fit.
            var attempts = trace?.Steer(SelectionWatch.Ids(candidates)) is { } steeredShortfall
                ? candidates.OrderBy(c => string.Equals(c.ExerciseId, steeredShortfall, StringComparison.Ordinal) ? 0 : 1).ToArray()
                : candidates;
            foreach (var candidate in attempts)
            {
                for (var index = 0; index < sessions.Length; index++)
                {
                    var session = sessions[index];
                    var allowed = AccessoryMusclesOf(session.Title);
                    // The first condition that fails, in the order the original disjunction tested them.
                    var blocked =
                        session.Exercises.Count >= MaximumExercisesPerSession ? "MaxExercises" :
                        allowed is not null && !allowed.Contains(muscle) ? "Scope" :
                        session.Exercises.Any(e => string.Equals(e.ExerciseId, candidate.ExerciseId, StringComparison.OrdinalIgnoreCase)) ? "Duplicate" :
                        // One accessory per primary muscle and session, as in the slots.
                        session.Exercises.Any(e => e.PrimaryMuscleGroups.Contains(muscle) &&
                            usable.Any(u => string.Equals(u.ExerciseId, e.ExerciseId, StringComparison.OrdinalIgnoreCase))) ? "PrimaryMuscleCovered" : null;
                    if (blocked is not null) { trace?.Placement(candidate.ExerciseId, index, false, blocked, null, null); continue; }

                    var wanted = Math.Clamp((int)Math.Ceiling(shortfall * weeksPerUnit), 2, MaximumSetsOfAnAddedExercise);
                    string? lastCause = null;
                    var placed = false;
                    for (var sets = wanted; sets >= 2; sets--)
                    {
                        var added = AccessoryPrescription(request, candidate, session.Exercises.Count + 1, sets, muscle);
                        if (added.Contributions().Any(pair =>
                                ceilings.TryGetValue(pair.Key, out var ceiling) && volume.GetValueOrDefault(pair.Key) + pair.Value * sets / weeksPerUnit > ceiling))
                        { lastCause = "WeeklyCeiling"; continue; }
                        var changed = session with { Exercises = session.Exercises.Append(added).ToArray() };
                        if (TrainingStimulus.Volume(changed.Exercises).Any(pair =>
                                added.Contributions().ContainsKey(pair.Key) && pair.Value > TrainingProgramVolumeAllocator.MaximumSessionSetsPerMuscle))
                        { lastCause = "SessionDose"; continue; }
                        var seconds = TrainingSessionTime.PlanningSeconds(WithShortRests(changed, usable), unilateral, demanding);
                        // Both estimates fit: the one the plan is decided with, and the one the person is told once rests are shortened.
                        if (seconds > limit || TrainingProgramVolumeAllocator.EstimateDurationSeconds(changed) > limit) { lastCause = "Time"; continue; }
                        if (best is null || seconds < best.Value.Seconds) best = (index, changed, seconds);
                        trace?.Placement(candidate.ExerciseId, index, true, null, seconds, sets);
                        placed = true;
                        break;
                    }
                    if (!placed) trace?.Placement(candidate.ExerciseId, index, false, lastCause, null, null);
                }
                if (best is not null) break;
            }

            watch?.Emit(a => new ShortfallRanked(a, muscle.ToString(), SelectionWatch.Ids(candidates),
                best is null ? null : best.Value.Session.Exercises[^1].ExerciseId, best?.Index));
            if (best is null) exhausted.Add(muscle);
            else sessions[best.Value.Index] = best.Value.Session with
            {
                EstimatedDurationMinutes = (int)Math.Ceiling(
                    TrainingProgramVolumeAllocator.EstimateDurationSeconds(best.Value.Session) / 60m)
            };
            if (trace is not null)
            {
                // The shortfall is recomputed the way the loop will see it next: effective sets of the week as they now stand.
                var added = best?.Session.Exercises[^1];
                var after = best is null ? shortfall
                    : targets[muscle] - tolerance - TrainingProgramVolumeAllocator.CalculateEffectiveVolume(sessions).GetValueOrDefault(muscle) / weeksPerUnit;
                trace.Resolve(SelectionWatch.Ids(candidates), added?.ExerciseId);
                trace.Effect(shortfall, after, ShortfallThatJustifiesAnotherExercise, best is null, best?.Index, added?.Sets);
            }
        }
    }

    // What the allocation warned as short is said again with what the week has after the added exercises, or not at all.
    private static IReadOnlyList<string> RefreshShortfallWarnings(
        TrainingProgramGenerationRequest request, IReadOnlyList<string> warnings, IReadOnlyList<TrainingSessionPrescription> allocated,
        IReadOnlyList<TrainingSessionPrescription> filled, int sessionsPerPeriod, decimal weeksPerUnit)
    {
        var result = warnings.ToList();
        var targets = TrainingProgramVolumeAllocator.GetWeeklyTargets(request.Goal, request.Experience, request.MuscleVolumeTargets,
            sessionsPerPeriod, request.MaximumSessionDurationMinutes);
        foreach (var week in filled.Select(s => s.WeekNumber).Distinct())
        {
            var before = TrainingProgramVolumeAllocator.CalculateEffectiveVolume(allocated.Where(s => s.WeekNumber == week));
            var after = TrainingProgramVolumeAllocator.CalculateEffectiveVolume(filled.Where(s => s.WeekNumber == week));
            foreach (var (muscle, target) in targets)
            {
                var was = before.GetValueOrDefault(muscle) / weeksPerUnit;
                var now = after.GetValueOrDefault(muscle) / weeksPerUnit;
                if (was == now) continue;
                var tolerance = TrainingProgramVolumeAllocator.GetTargetTolerance(request.Goal, request.Experience, request.MuscleVolumeTargets, muscle);
                var minimum = Math.Max(0m, target - tolerance);
                var index = result.IndexOf(TrainingProgramVolumeAllocator.ShortfallWarning(week, muscle, was, minimum, target + tolerance));
                if (index < 0) continue;
                if (now + 0.001m < minimum)
                    result[index] = TrainingProgramVolumeAllocator.ShortfallWarning(week, muscle, now, minimum, target + tolerance);
                else
                    result.RemoveAt(index);
            }
        }
        return result;
    }

    // The time a session can be brought down to by resting less, which is what the final fit does first (see SessionTimeFit).
    private static TrainingSessionPrescription WithShortRests(
        TrainingSessionPrescription session, IReadOnlyCollection<TrainingExerciseCandidate> accessories) => session with
    {
        Exercises = session.Exercises.Select(e => e.Role == ExerciseRole.PrimaryLift ? e : e with
        {
            RestSeconds = Math.Min(e.RestSeconds, accessories.Any(a => a.ExerciseId == e.ExerciseId) ? 60 : 90)
        }).ToArray()
    };

    // Presses already train the front of the shoulder, so a front raise is never what a shoulder short of sets is given.
    private static bool ShoulderCandidateAllowed(
        TrainingExerciseCandidate candidate, TrainingMuscleGroup muscle, IReadOnlyDictionary<TrainingMuscleFunction, TrainingFunctionSets> done) =>
        muscle != TrainingMuscleGroup.Deltoids
        || Direct(candidate, TrainingMuscleFunction.LateralDeltoid) || Direct(candidate, TrainingMuscleFunction.PosteriorDeltoid);

    // Lateral raises first: no press or row trains the side of the shoulder directly, while rows reach the rear and presses the front.
    private static int DeltoidPartRank(TrainingExerciseCandidate candidate) =>
        Direct(candidate, TrainingMuscleFunction.LateralDeltoid) ? 0 : Direct(candidate, TrainingMuscleFunction.PosteriorDeltoid) ? 1 : 2;

    private static TrainingExercisePrescription AccessoryPrescription(
        TrainingProgramGenerationRequest request, TrainingExerciseCandidate candidate, int order, int sets, TrainingMuscleGroup muscle)
    {
        var role = ExerciseRoles.For(request.Goal, candidate.MovementPattern, leads: false);
        var (_, minReps, maxReps, rir, rest, progression) = PrescriptionFor(
            request.Goal, request.Experience, TrainingMovementPattern.Accessory, role,
            isSmallIsolation: candidate.PrimaryMuscleGroups.All(SmallIsolationMuscles.Contains));
        (minReps, maxReps) = RepetitionsFor(request.Goal, request.Experience, candidate, minReps, maxReps);
        return new TrainingExercisePrescription(
            candidate.ExerciseId, candidate.CatalogVersion, candidate.Name, order, sets, minReps, maxReps, rir, rest, progression,
            $"Accesorio añadido porque {muscle} quedaba por debajo de su rango semanal y había tiempo; metadatos {(candidate.IsReviewed ? "revisados" : "aportados por el profesional propietario")}.",
            candidate.PrimaryMuscleGroups.ToArray(), candidate.SecondaryMuscleGroups.ToArray(),
            EffectiveSecondaryMuscleGroups: candidate.EffectiveSecondaryMuscleGroups ?? [],
            MuscleContributions: candidate.MuscleContributions, ParticipatingWithoutMagnitude: candidate.ParticipatingWithoutMagnitude, ParticipationUnknown: candidate.ParticipationUnknown, Role: role);
    }
}
