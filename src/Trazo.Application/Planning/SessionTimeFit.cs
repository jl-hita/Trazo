using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// Makes a generated block fit the maximum time the person gave, as that time is told to them (approach sets and one-sided work
/// included; see <see cref="TrainingSessionTime"/>). The allocation plans with a shorter model, so without this step a session
/// could be shown as longer than the maximum. It goes one step at a time, from where it costs least: first the rest of an
/// isolation exercise (to 60 s) and of a compound lift that is not the main one (to 90 s, or 120 s in a strength plan); then a
/// session with techniques or a superset goes back to how it was without them; then
/// sets above two of muscles that are over the bottom of their range, then sets above two of accessories and of the other lifts,
/// then a whole accessory, and only at the very end a set of the main lift. A movement pattern is never dropped, and a session that
/// cannot fit even so is left as it is.
/// </summary>
internal static class SessionTimeFit
{
    private const int FloorSets = 2;
    // Direct lateral-raise sets a hypertrophy week keeps for as long as anything else can give way.
    private const int ProtectedWeeklyLateralSets = 8;
    // The least hamstring work a hypertrophy week keeps while anything else can give way.
    private const decimal ProtectedWeeklyHamstringSets = 4m;
    private const int StrengthLeadFloorSets = 3;
    // Hypertrophy gains little from resting more than a minute and nothing clear from resting more than a minute and a half.
    private const int ShortIsolationRestSeconds = 60;
    private const int ShortCompoundRestSeconds = 90;
    // A strength plan keeps the two minutes that training for strength asks of its other lifts; the main lift keeps its own rest.
    private const int ShortStrengthCompoundRestSeconds = 120;

    /// <param name="withoutTechniques">The same sessions before any technique or superset was added.</param>
    public static void Apply(PlanProfile profile, TechniqueSession[] sessions, IReadOnlyList<TechniqueSession> withoutTechniques,
        IReadOnlyList<string> titles, IReadOnlyCollection<TrainingExerciseCandidate> catalog, ExerciseFacts facts)
    {
        var accessories = catalog
            .Where(c => c.MovementPattern is TrainingMovementPattern.Accessory or TrainingMovementPattern.Core)
            .Select(c => c.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var lateral = catalog
            .Where(c => c.MovementPattern == TrainingMovementPattern.Accessory &&
                c.Functions?.GetValueOrDefault(TrainingMuscleFunction.LateralDeltoid) == TrainingFunctionRole.Direct)
            .Select(c => c.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A lift the person declared as theirs is protected like the one a session is built around, wherever it appears.
        var declared = catalog
            .Where(c => !accessories.Contains(c.ExerciseId) && (profile.PriorityLifts?.Contains(c.MovementPattern) ?? false))
            .Select(c => c.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targets = MesocycleGenerator.Baselines(profile).ToDictionary(b => b.Muscle, b => b.Target);
        var tolerance = profile.Goal != TrainingGoal.Hypertrophy ? 0m : profile.Experience switch
        {
            TrainingExperience.Beginner => 2m,
            TrainingExperience.Intermediate => 3m,
            _ => 4m
        };
        for (var index = 0; index < sessions.Length; index++)
            while (Minutes(sessions[index], facts) > profile.MaxSessionMinutes)
                if (!Shorten(index)) break;

        bool Shorten(int index)
        {
            var session = sessions[index];
            var volume = TrainingProgramVolumeAllocator.CalculateEffectiveVolume(
                sessions.Where(s => s.WeekNumber == session.WeekNumber)
                    .Select(s => new TrainingSessionPrescription(1, DayOfWeek.Monday, "-", 1, s.Exercises)));

            // How far over the bottom of its range the worst-off muscle of the exercise stays after losing these sets.
            decimal Spare(TrainingExercisePrescription exercise, int sets) => exercise.Contributions()
                .Where(c => MuscleContribution.HasAny(c.Value) && targets.ContainsKey(c.Key))
                .Select(c => (volume.GetValueOrDefault(c.Key) - c.Value * sets - (targets[c.Key] - tolerance)) / targets[c.Key])
                .DefaultIfEmpty(1m).Min();

            bool Accessory(TrainingExercisePrescription e) => accessories.Contains(e.ExerciseId);
            // A generated plan says the role: the lift a session is built around is the primary one.
            bool Lead(TrainingExercisePrescription e) => e.Role == ExerciseRole.PrimaryLift || declared.Contains(e.ExerciseId);
            var leadFloor = profile.Goal == TrainingGoal.Strength ? StrengthLeadFloorSets : FloorSets;

            // The shoulder's set count includes what presses give its front, so a lateral raise looks spare when it is the
            // only work its side gets: it gives way last while the week has little of it.
            var lateralSets = sessions.Where(s => s.WeekNumber == session.WeekNumber).SelectMany(s => s.Exercises)
                .Where(e => lateral.Contains(e.ExerciseId)).Sum(e => e.Sets);
            bool Kept(TrainingExercisePrescription e, int sets) =>
                profile.Goal == TrainingGoal.Hypertrophy && lateral.Contains(e.ExerciseId) &&
                lateralSets - (sets == 0 ? e.Sets : sets) < ProtectedWeeklyLateralSets;

            // A hip hinge looks spare for the glutes when it is what the week has for the hamstrings.
            bool NeededForHamstrings(TrainingExercisePrescription e, int sets) =>
                profile.Goal == TrainingGoal.Hypertrophy &&
                e.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings) && e.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings) is var share && MuscleContribution.HasAny(share) &&
                volume.GetValueOrDefault(TrainingMuscleGroup.Hamstrings) - share * (sets == 0 ? e.Sets : sets) < ProtectedWeeklyHamstringSets;

            TrainingExercisePrescription? Best(Func<TrainingExercisePrescription, bool> wanted, Func<TrainingExercisePrescription, int> sets) =>
                session.Exercises.Where(wanted)
                    .Where(e => !(sets(e) == 0 && session.SupersetGroups.ContainsKey(e.ExerciseId)))
                    .OrderBy(e => Kept(e, sets(e)) || NeededForHamstrings(e, sets(e))).ThenByDescending(e => Spare(e, sets(e))).ThenByDescending(Accessory)
                    .ThenByDescending(e => e.Sets).ThenByDescending(e => e.Order)
                    .FirstOrDefault();

            var compoundRest = profile.Goal == TrainingGoal.Strength ? ShortStrengthCompoundRestSeconds : ShortCompoundRestSeconds;
            int ShortRest(TrainingExercisePrescription e) => Accessory(e) ? ShortIsolationRestSeconds : compoundRest;
            // The rest of an exercise in a superset is the rest of the round, which is not this one.
            bool Restable(TrainingExercisePrescription e) =>
                !Lead(e) && e.Sets > 1 && e.RestSeconds > ShortRest(e) && !session.SupersetGroups.ContainsKey(e.ExerciseId);
            var rested = Best(e => Accessory(e) && Restable(e), _ => 0) ?? Best(e => !Accessory(e) && Restable(e), _ => 0);
            if (rested is not null)
            {
                sessions[index] = Rebuild(session, session.Exercises
                    .Select(e => e.ExerciseId == rested.ExerciseId ? e with { RestSeconds = ShortRest(e) } : e).ToArray());
                return true;
            }

            // Techniques and supersets are an optional way to save time. A session that still does not fit with them goes back to
            // how it was without them, before any working set is taken for their sake.
            if (session.Supersets.Count > 0 || session.Exercises.Any(e => e.Technique is not null))
            {
                sessions[index] = withoutTechniques[index];
                return true;
            }

            var trim = Best(e => !Lead(e) && e.Sets > FloorSets && Spare(e, 1) >= 0m && !NeededForHamstrings(e, 1), _ => 1)
                       ?? Best(e => Accessory(e) && e.Sets > FloorSets && !NeededForHamstrings(e, 1), _ => 1)
                       ?? Best(e => !Lead(e) && e.Sets > FloorSets, _ => 1);
            if (trim is not null)
            {
                sessions[index] = Rebuild(session, session.Exercises
                    .Select(e => e.ExerciseId == trim.ExerciseId ? e with { Sets = e.Sets - 1 } : e).ToArray());
                return true;
            }

            if (Best(e => Accessory(e) && !Lead(e), e => e.Sets) is { } dropped)
            {
                // The sessions of one title are one session of the plan: every week keeps the same exercises.
                for (var other = 0; other < sessions.Length; other++)
                    if (titles[other] == titles[index] && sessions[other].Exercises.Any(e => e.ExerciseId == dropped.ExerciseId))
                        sessions[other] = Rebuild(sessions[other],
                            sessions[other].Exercises.Where(e => e.ExerciseId != dropped.ExerciseId).ToArray());
                return true;
            }

            // The main lift is the training itself: it gives sets back only when nothing else is left.
            var lead = Best(e => Lead(e) && e.Sets > leadFloor, _ => 1) ?? Best(e => Lead(e) && e.Sets > FloorSets, _ => 1);
            if (lead is null) return false;
            sessions[index] = Rebuild(session, session.Exercises
                .Select(e => e.ExerciseId == lead.ExerciseId ? e with { Sets = e.Sets - 1 } : e).ToArray());
            return true;
        }
    }

    private static int Minutes(TechniqueSession session, ExerciseFacts facts) => SessionClosure.Close(
        PrescriptionJson.Serialize(session.Exercises, session.SupersetGroups, session.Supersets), SessionModel.Generated, facts).Minutes;

    private static TechniqueSession Rebuild(TechniqueSession session, IReadOnlyList<TrainingExercisePrescription> exercises)
    {
        var ordered = exercises.OrderBy(e => e.Order).Select((e, i) => e with { Order = i + 1 }).ToArray();
        // A superset lives while both of its exercises do, with no more rounds than their sets.
        var supersets = session.Supersets
            .Select(s => (Superset: s, Members: ordered.Where(e => session.SupersetGroups.GetValueOrDefault(e.ExerciseId) == s.Group).ToArray()))
            .Where(x => x.Members.Length > 1)
            .Select(x => x.Superset with { Rounds = Math.Min(x.Superset.Rounds, x.Members.Max(e => e.Sets)) })
            .ToArray();
        var groups = session.SupersetGroups
            .Where(g => supersets.Any(s => s.Group == g.Value) && ordered.Any(e => e.ExerciseId == g.Key))
            .ToDictionary(g => g.Key, g => g.Value);
        var changed = session with { Exercises = ordered, SupersetGroups = groups, Supersets = supersets };
        return changed with
        {
            EstimatedDurationMinutes = (int)Math.Ceiling(
                SessionClosure.GeneratedSeconds(changed.Exercises, changed.SupersetGroups, changed.Supersets) / 60m)
        };
    }
}
