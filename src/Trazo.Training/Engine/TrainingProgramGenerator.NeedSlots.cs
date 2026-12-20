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
            var inWeek = sessions.SelectMany(s => s.Exercises).ToArray();
            var functions = TrainingMuscleFunctions.Cover(
                [new TrainingSessionPrescription(1, DayOfWeek.Monday, "-", 1, inWeek)], catalog).Functions.ToDictionary(f => f.Function);
            var candidates = usable
                .Where(c => c.PrimaryMuscleGroups.Contains(muscle) && ShoulderCandidateAllowed(c, muscle, functions))
                // A movement that trains nothing of the week yet, then the best curated and the easiest to load.
                .OrderBy(c => muscle == TrainingMuscleGroup.Deltoids ? DeltoidPartRank(c) : 0)
                .ThenBy(c => inWeek.Any(e => string.Equals(e.ExerciseId, c.ExerciseId, StringComparison.OrdinalIgnoreCase)))
                .ThenByDescending(c => c.SelectionPriority)
                .ThenByDescending(c => Math.Min((int)TrainingExerciseSelection.LoadTier(c), (int)TrainingLoadTier.Loadable))
                .ThenBy(c => TrainingExerciseSelection.NeedsUncommonEquipment(c))
                .ThenBy(c => TrainingExerciseSelection.TieBreak(request.SelectionSeed, c.ExerciseId))
                .ThenBy(c => c.ExerciseId, StringComparer.Ordinal)
                .ToArray();

            (int Index, TrainingSessionPrescription Session, decimal Seconds)? best = null;
            foreach (var candidate in candidates)
            {
                for (var index = 0; index < sessions.Length; index++)
                {
                    var session = sessions[index];
                    var allowed = AccessoryMusclesOf(session.Title);
                    if (session.Exercises.Count >= MaximumExercisesPerSession ||
                        (allowed is not null && !allowed.Contains(muscle)) ||
                        session.Exercises.Any(e => string.Equals(e.ExerciseId, candidate.ExerciseId, StringComparison.OrdinalIgnoreCase)) ||
                        // One accessory per primary muscle and session, as in the slots.
                        session.Exercises.Any(e => e.PrimaryMuscleGroups.Contains(muscle) &&
                            usable.Any(u => string.Equals(u.ExerciseId, e.ExerciseId, StringComparison.OrdinalIgnoreCase))))
                        continue;

                    var wanted = Math.Clamp((int)Math.Ceiling(shortfall * weeksPerUnit), 2, MaximumSetsOfAnAddedExercise);
                    for (var sets = wanted; sets >= 2; sets--)
                    {
                        var added = AccessoryPrescription(request, candidate, session.Exercises.Count + 1, sets, muscle);
                        if (added.Contributions().Any(pair =>
                                ceilings.TryGetValue(pair.Key, out var ceiling) && volume.GetValueOrDefault(pair.Key) + pair.Value * sets / weeksPerUnit > ceiling))
                            continue;
                        var changed = session with { Exercises = session.Exercises.Append(added).ToArray() };
                        if (TrainingStimulus.Volume(changed.Exercises).Any(pair =>
                                added.Contributions().ContainsKey(pair.Key) && pair.Value > TrainingProgramVolumeAllocator.MaximumSessionSetsPerMuscle))
                            continue;
                        var seconds = TrainingSessionTime.PlanningSeconds(WithShortRests(changed, usable), unilateral, demanding);
                        // Both estimates fit: the one the plan is decided with, and the one the person is told once rests are shortened.
                        if (seconds > limit || TrainingProgramVolumeAllocator.EstimateDurationSeconds(changed) > limit) continue;
                        if (best is null || seconds < best.Value.Seconds) best = (index, changed, seconds);
                        break;
                    }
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
            MuscleContributions: candidate.MuscleContributions, Role: role);
    }
}
