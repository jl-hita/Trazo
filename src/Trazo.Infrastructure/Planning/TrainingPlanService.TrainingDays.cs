using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Application.Planning.Frequency;
using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>
/// The user changes the days they train (and the split) of a generated calendar plan (docs/plan-customisation.md). The week in
/// progress stays; from the next one the pending sessions are generated again with the new days, in the same block structure.
/// </summary>
public sealed partial class TrainingPlanService
{
    private const string TrainingDaysKind = "training_days";
    private const string UserDaysProposal = "user";
    private const string DaysNotAllowedMessage = "Los días de entrenamiento solo se pueden cambiar en un plan generado con calendario que no sea un programa.";
    private const string NoWeeksLeftMessage = "Ya no quedan semanas del plan en las que aplicar el cambio.";
    private const string SplitNotAllowedMessage = "Esa distribución no admite ese número de días.";
    private const string DaysFailedMessage = "No se pudo generar un plan con esos días; el plan no se ha modificado.";

    private static bool CanChangeDays(TrainingPlan plan) =>
        plan.Origin == TrainingPlanOrigin.Generated && !IsSequence(plan) && plan.GenerationStrategyJson is null;

    /// <summary>A validated change: the plan as it is, what is wanted and the first week it reaches.</summary>
    private sealed record DaysChange(
        TrainingPlan Plan, PlanPosition Position, int FromWeek, IReadOnlyList<DayOfWeek> Days, TrainingProgramSplit Split,
        IReadOnlyList<TrainingProgramSplit> Splits, TrainingProgramSplit Recommended, bool Changes);

    private async Task<PlanResult<DaysChange>> DaysChangeAsync(Guid userId, TrainingDaysRequest request, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<DaysChange>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        if (!CanChangeDays(plan)) return PlanResult<DaysChange>.Fail(PlanFailure.NotAllowed, DaysNotAllowedMessage);
        if (await IsLockedAsync(plan, ct)) return PlanResult<DaysChange>.Fail(PlanFailure.PremiumRequired, LockedMessage);

        var days = new List<DayOfWeek>();
        foreach (var name in request.Days ?? [])
        {
            if (!Enum.TryParse<DayOfWeek>(name, ignoreCase: true, out var day) || !Enum.IsDefined(day) || int.TryParse(name, out _) || days.Contains(day))
                return InvalidDays("days", "Los días indicados no son válidos.");
            days.Add(day);
        }
        if (days.Count is < 2 or > 6) return InvalidDays("days", "Selecciona entre 2 y 6 días de entrenamiento por semana.");
        days = days.OrderBy(d => ((int)d + 6) % 7).ToList(); // Monday first
        // As when the plan was made: without anything to pull with, three days at most, built by the engine its own way.
        if (days.Count > TrainingSessionRotation.MaximumDaysWithoutPulling && ExperienceOf(plan) is { } level &&
            await NothingToPullWithAsync(plan.AvailableEquipment, level, ct))
        {
            days = TrainingSessionRotation.Spread(days, TrainingSessionRotation.MaximumDaysWithoutPulling).ToList();
            request = request with { Split = null };
        }

        var splits = Enum.GetValues<TrainingProgramSplit>().Where(s => TrainingSessionRotation.IsSupportedWeekly(s, days.Count)).ToList();
        // "Automatic" only covers two to four days; five are the hybrid week and six push/pull/legs, as when a plan is created.
        var recommended = days.Count switch { 5 => TrainingProgramSplit.Hybrid, 6 => TrainingProgramSplit.PushPullLegs, _ => TrainingProgramSplit.Automatic };
        var current = Enum.Parse<TrainingProgramSplit>(plan.Split);
        TrainingProgramSplit split;
        if (string.IsNullOrWhiteSpace(request.Split)) split = splits.Contains(current) ? current : recommended;
        else if (!Enum.TryParse(request.Split, ignoreCase: true, out split) || !Enum.IsDefined(split) || int.TryParse(request.Split, out _))
            return InvalidDays("split", "La distribución no es válida.");
        else if (split == TrainingProgramSplit.Automatic) split = recommended;
        if (!splits.Contains(split)) return InvalidDays("split", SplitNotAllowedMessage);

        var position = PlanSchedule.Position(plan.StartDate, plan.TotalWeeks, Today);
        // The week in progress stays as it is, and so does any later week with something already registered or omitted.
        var resolved = await db.PlannedSessions.AsNoTracking()
            .Where(s => s.PlanId == plan.Id && s.Status != PlannedSessionStatus.Planned).Select(s => (int?)s.WeekNumber).MaxAsync(ct) ?? 0;
        var from = Math.Max(position.State == PlanTimeline.NotStarted ? 1 : position.Week + 1, resolved + 1);
        if (position.State == PlanTimeline.Finished || from > plan.TotalWeeks)
            return PlanResult<DaysChange>.Fail(PlanFailure.NotAllowed, NoWeeksLeftMessage);

        var changes = split != current || !days.Select(d => d.ToString()).Order().SequenceEqual(plan.TrainingDays.Order());
        if (changes)
        {
            var priorities = TrainingMusclePriorityPlanner.Build(
                Enum.Parse<TrainingGoal>(plan.Goal!), Enum.Parse<TrainingExperience>(plan.Experience!), DecodePriorities(plan.MusclePriorities),
                days.Count, plan.MaxSessionMinutes);
            if (!priorities.Succeeded)
                return PlanResult<DaysChange>.Fail(PlanFailure.InvalidRequest, "Las prioridades musculares no son válidas.",
                    new Dictionary<string, string[]> { ["days"] = priorities.Errors.ToArray() });
        }
        return PlanResult<DaysChange>.Ok(new(plan, position, from, days, split, splits, recommended, changes));

        static PlanResult<DaysChange> InvalidDays(string field, string message) =>
            PlanResult<DaysChange>.Fail(PlanFailure.InvalidRequest, message, new Dictionary<string, string[]> { [field] = [message] });
    }

    /// <summary>The block a change is shown and checked against: the first training one it reaches (a deload says little).</summary>
    private static MesocycleSlot SlotToShow(TrainingPlan plan, int fromWeek)
    {
        var reached = SlotsOf(plan).Where(s => s.EndWeek >= fromWeek).ToList();
        return reached.FirstOrDefault(s => !s.IsDeload && !s.IsPreparation) ?? reached[0];
    }

    public async Task<PlanResult<TrainingDaysPreview>> PreviewTrainingDaysAsync(Guid userId, TrainingDaysRequest request, CancellationToken ct)
    {
        var read = await DaysChangeAsync(userId, request, ct);
        if (!read.Succeeded) return PlanResult<TrainingDaysPreview>.Fail(read.Failure, read.Message!, read.Errors);
        var change = read.Value!;
        var plan = change.Plan;

        FrequencyPreview? comparison = null;
        var replaced = 0;
        var adjusted = 0;
        IReadOnlyList<string> lost = [];
        if (change.Changes)
        {
            var candidates = (await LoadCandidatesAsync(ct)).Candidates;
            var slot = SlotToShow(plan, change.FromWeek);
            var current = ProfileOf(plan);
            var proposed = current with { TrainingDays = change.Days, Split = change.Split, SessionsPerPeriod = change.Days.Count };
            var previousIds = await LastBlockExerciseIdsAsync(plan, ct);
            // A block already generated is shown with the rules it will be generated again with.
            var before = plan.Mesocycles.FirstOrDefault(m => m.Sequence == slot.Sequence) is { } shown && ExerciseRoles.Predates(shown.EngineVersion);
            var generated = MesocycleGenerator.Generate(proposed, plan.Seed, slot, candidates, previousIds, rulesBeforeRoles: before,
                observer: (await ObjectiveSteeringAsync(proposed, plan.Seed, candidates, previousIds, plan.UserId, null, ct))());
            comparison = generated.Succeeded ? FrequencyReorganizer.Preview(current, proposed, plan.Seed, slot, candidates, previousIds, before) : null;
            if (comparison is null)
                return PlanResult<TrainingDaysPreview>.Fail(PlanFailure.GenerationFailed, DaysFailedMessage,
                    new Dictionary<string, string[]> { ["plan"] = generated.Errors.ToArray() });
            comparison = comparison with { Warnings = comparison.Warnings.Select(w => Tn(w) ?? w).ToList() };

            var pending = await db.PlannedSessions.AsNoTracking()
                .Where(s => s.PlanId == plan.Id && s.WeekNumber >= change.FromWeek && s.Status == PlannedSessionStatus.Planned)
                .Select(s => new { s.PrescriptionJson, s.OriginalPrescriptionJson }).ToListAsync(ct);
            replaced = pending.Count;
            adjusted = pending.Count(s => s.OriginalPrescriptionJson is not null && s.OriginalPrescriptionJson != s.PrescriptionJson);
            var titles = generated.Sessions.Select(s => s.Title).ToHashSet(StringComparer.Ordinal);
            lost = (await db.PlanSessionAdjustments.AsNoTracking().Where(a => a.PlanId == plan.Id).Select(a => a.SessionTitle).ToListAsync(ct))
                .Where(title => !titles.Contains(title)).Order(StringComparer.Ordinal).Select(TitleOf).ToList();
        }
        return PlanResult<TrainingDaysPreview>.Ok(new(
            change.FromWeek, PlanSchedule.WeekStart(plan.StartDate, change.FromWeek), change.Days.Select(d => d.ToString()).ToList(),
            change.Split.ToString(), plan.Split, change.Splits.Select(s => s.ToString()).ToList(), change.Recommended.ToString(),
            change.Changes, comparison, replaced, adjusted, lost));
    }

    public async Task<PlanResult<PlanView>> UpdateTrainingDaysAsync(Guid userId, TrainingDaysRequest request, CancellationToken ct)
    {
        var read = await DaysChangeAsync(userId, request, ct);
        if (!read.Succeeded) return PlanResult<PlanView>.Fail(read.Failure, read.Message!, read.Errors);
        var change = read.Value!;
        var plan = change.Plan;
        // Sending the same days again (a retry whose answer was lost) changes nothing.
        if (!change.Changes) return PlanResult<PlanView>.Ok((await GetCurrentAsync(userId, ct))!);

        // The week in progress belongs to the old days: if its block was never read, it is generated before they change.
        if (change.Position.State == PlanTimeline.InProgress)
        {
            var inProgress = SlotsOf(plan).First(s => s.Contains(change.Position.Week));
            if (plan.Mesocycles.All(m => m.Sequence != inProgress.Sequence))
            {
                if (await GenerateMesocycleAsync(plan, inProgress, ct) is null)
                    return PlanResult<PlanView>.Fail(PlanFailure.GenerationFailed, DaysFailedMessage);
                // Read again: the save above, or another request that generated it first, changed what is stored.
                db.ChangeTracker.Clear();
                plan = (await ActivePlanAsync(userId, ct))!;
            }
        }

        var candidates = await LoadCandidatesAsync(ct);
        var now = clock.GetUtcNow();
        var adaptationId = Guid.NewGuid();
        var sessions = await db.PlannedSessions.Where(s => s.PlanId == plan.Id).ToListAsync(ct);
        var removed = sessions.Where(s => s.WeekNumber >= change.FromWeek && s.Status == PlannedSessionStatus.Planned).ToList();
        var kept = sessions.Except(removed).ToList();
        var fromDays = plan.TrainingDays;
        var fromSplit = plan.Split;
        plan.TrainingDays = change.Days.Select(d => d.ToString()).ToArray();
        plan.SessionsPerPeriod = change.Days.Count;
        plan.Split = change.Split.ToString();
        plan.UpdatedAt = now;

        // A block not generated yet must be possible with the new days too, or the plan would stop there.
        var checkProfile = ProfileOf(plan);
        var checkPrevious = await LastBlockExerciseIdsAsync(plan, ct);
        var check = MesocycleGenerator.Generate(
            checkProfile, plan.Seed, SlotToShow(plan, change.FromWeek), candidates.Candidates, checkPrevious,
            observer: (await ObjectiveSteeringAsync(checkProfile, plan.Seed, candidates.Candidates, checkPrevious, plan.UserId, null, ct))());
        if (!check.Succeeded) return Discard(check.Errors);

        var added = new List<PlannedSession>();
        var index = kept.Select(s => s.SequenceIndex).DefaultIfEmpty().Max() + 1;
        var learn = true;
        foreach (var block in plan.Mesocycles.Where(m => m.StartWeek + m.Weeks - 1 >= change.FromWeek).OrderBy(m => m.Sequence).ToList())
        {
            var slot = SlotsOf(plan).First(s => s.Sequence == block.Sequence);
            var previous = plan.Mesocycles.Where(m => m.Sequence < block.Sequence).OrderByDescending(m => m.Sequence).FirstOrDefault();
            // A block already begun keeps its own exercises where the new days allow it; a whole one follows the block before it.
            var source = block.StartWeek < change.FromWeek ? sessions.Where(s => s.MesocycleId == block.Id).ToList()
                : previous is null ? []
                : sessions.Where(s => s.MesocycleId == previous.Id).GroupBy(s => s.WeekNumber).OrderByDescending(g => g.Key).FirstOrDefault()?.ToList() ?? [];
            var previousIds = source.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson).Select(e => e.ExerciseId)).Distinct().ToArray();
            // Only the first block learns: two would add the same observations twice in one save.
            var build = await BuildBlockAsync(plan, slot, candidates, previousIds.Length > 0 ? previousIds : null,
                ContinuesFrom(previous, slot), index - 1, learn, ct, rulesBeforeRoles: ExerciseRoles.Predates(block.EngineVersion), recordFacts: true);
            learn = false;
            if (!build.Generation.Succeeded) return Discard(build.Generation.Errors);

            var generatedHere = build.Generation.Sessions.Where(s => s.WeekNumber >= change.FromWeek)
                .OrderBy(s => s.WeekNumber).ThenBy(s => s.Date).ThenBy(s => s.Title, StringComparer.Ordinal).ToList();
            var created = generatedHere.Select(s => NewSession(plan.Id, block.Id, s, now)).ToList();
            foreach (var session in created) session.SequenceIndex = index++;
            db.PlannedSessions.AddRange(created);
            db.LongitudinalDecisions.AddRange(build.Decisions);
            block.RegenerationsJson = AppendRegeneration(
                block.RegenerationsJson, Math.Max(change.FromWeek, block.StartWeek), build.Trace!, ExerciseRoles.Predates(block.EngineVersion));
            await ApplyAdjustmentsAsync(plan, block, created, candidates, now, ct);
            // The engine's own reasons for the sessions it has just generated, tied to the decision that asked for them.
            db.PlanEngineFacts.AddRange(EngineFactsFor(plan.Id, build.Generation, created, "days", adaptationId, now, generatedHere));
            added.AddRange(created);
        }
        db.PlannedSessions.RemoveRange(removed);

        // A pending proposal was about the old days, and the pace is read again from today against the new ones.
        foreach (var pending in await db.FrequencyProposals.Where(p => p.PlanId == plan.Id && p.Status == FrequencyProposal.Pending).ToListAsync(ct))
        {
            pending.Status = FrequencyProposal.Superseded;
            pending.DecidedAt = now;
        }
        db.FrequencyProposals.Add(new FrequencyProposal
        {
            Id = Guid.NewGuid(), UserId = userId, PlanId = plan.Id, Kind = UserDaysProposal, Status = FrequencyProposal.Accepted,
            FromDays = string.Join(",", fromDays), ToDays = string.Join(",", plan.TrainingDays), FromSplit = fromSplit, ToSplit = plan.Split,
            WeeksAnalysed = 0, LowWeeks = 0, PolicyVersion = FrequencyPolicy.Version, CreatedAt = now, DecidedAt = now,
            Reason = "Cambiaste tus días de entrenamiento.", PreviewJson = "{}",
            AppliedFromSequence = SlotsOf(plan).First(s => s.EndWeek >= change.FromWeek).Sequence
        });
        var edits = removed.Select(r => new SessionChange(PrescriptionChangeTrace.Removed, r.Id, r.MesocycleId, r.WeekNumber, r.SequenceIndex, r.PrescriptionJson, null))
            .Concat(added.Select(a => new SessionChange(PrescriptionChangeTrace.Added, a.Id, a.MesocycleId, a.WeekNumber, a.SequenceIndex, null, a.PrescriptionJson)))
            .ToList();
        db.PlanAdaptations.Add(Traced(new PlanAdaptation
        {
            Id = adaptationId, PlanId = plan.Id, Kind = TrainingDaysKind, ExerciseIds = [], SessionsChanged = added.Count, AppliedAt = now,
            Explanation = "Cambiaste tus días de entrenamiento o la distribución: se aplica desde la semana siguiente y lo anterior no cambia."
        }, PrescriptionSources.User, edits));
        if (!await SaveUnlessConflictAsync(ct, plan.Id, sessions))
            return PlanResult<PlanView>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
        return PlanResult<PlanView>.Ok((await GetCurrentAsync(userId, ct))!);

        PlanResult<PlanView> Discard(IReadOnlyList<string> errors)
        {
            db.ChangeTracker.Clear();
            return PlanResult<PlanView>.Fail(PlanFailure.GenerationFailed, DaysFailedMessage,
                new Dictionary<string, string[]> { ["plan"] = errors.ToArray() });
        }
    }

    private static string AppendRegeneration(string? stored, int fromWeek, GenerationTrace trace, bool rulesBeforeRoles)
    {
        var list = stored is null ? new JsonArray() : JsonNode.Parse(stored)!.AsArray();
        var entry = new JsonObject
        {
            ["fromWeek"] = fromWeek, ["generatedAt"] = trace.GeneratedAt, ["engineVersion"] = trace.EngineVersion,
            ["catalogFingerprint"] = trace.CatalogFingerprint, ["snapshotSchemaVersion"] = trace.SnapshotSchemaVersion,
            ["snapshot"] = JsonNode.Parse(trace.SnapshotJson)
        };
        // The engine version alone would not say that the sessions kept the rules the block started with.
        if (rulesBeforeRoles) entry["rulesBeforeRoles"] = true;
        list.Add(entry);
        return list.ToJsonString();
    }
}
