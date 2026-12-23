using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>
/// The user changes the time per session of a generated plan (docs/plan-customisation.md). The new time reaches every block
/// generated from then on and, when asked for, the weeks already written that have not started: their pending sessions are
/// rewritten in place, so they keep their identity and nothing is duplicated or lost.
/// </summary>
public sealed partial class TrainingPlanService
{
    private const string MinutesFailedMessage = "No se pudo generar un plan con ese perfil.";

    // Changes of a pending session that are the user's own choice: a session carrying one is left as they made it.
    private static readonly string[] HandMadeKinds = [EditKind, SwapKind, AddKind];
    // Changes that only rewrite what the engine would generate anyway: nothing of them has to be kept.
    private static readonly string[] RegeneratingKinds = [DurationKind, TrainingDaysKind, ReappliedKind, LimitationsKind];

    /// <summary>What was decided about the pending sessions after they were generated, read from the record of each change.</summary>
    private sealed class LaterDecisions
    {
        public HashSet<Guid> EditedAlone { get; } = [];
        public HashSet<Guid> Edited { get; } = [];
        /// <summary>The engine replaced or removed an exercise (pain, a limitation).</summary>
        public HashSet<Guid> ExerciseTakenOut { get; } = [];
        /// <summary>The engine asked for fewer sets or more repetitions in reserve.</summary>
        public Dictionary<(Guid Session, string Exercise), (int? Sets, decimal? Rir)> Eased { get; } = [];
    }

    private sealed record MinutesApplication(
        int FromWeek, int Updated, int Kept, int LongestBefore, int LongestAfter, int SetsBefore, int SetsAfter,
        IReadOnlyList<PlannedSession> Sessions, IReadOnlyList<SessionChange> Changes);

    public async Task<PlanResult<PlanView>> UpdateSessionMinutesAsync(Guid userId, SessionMinutesRequest request, CancellationToken ct)
    {
        var read = await MinutesChangeAsync(userId, request.Minutes ?? 0, ct);
        if (!read.Succeeded) return PlanResult<PlanView>.Fail(read.Failure, read.Message!, read.Errors);
        var plan = read.Value!;
        var minutes = request.Minutes!.Value;
        var apply = request.ApplyToPendingWeeks == true;
        var changed = plan.MaxSessionMinutes != minutes;
        // An app that does not ask to apply it keeps the old behaviour: from the next block on.
        if (!changed && !apply) return PlanResult<PlanView>.Ok((await GetCurrentAsync(userId, ct))!);

        if (apply && !await EnsureWeekInProgressAsync(plan, ct)) return MinutesFailed([]);
        plan = (await ActivePlanAsync(userId, ct))!;

        var candidates = await LoadCandidatesAsync(ct);
        // The block must still be possible to generate with the new time, or the plan would stop at the next one.
        var slot = SlotsOf(plan).FirstOrDefault(s => plan.Mesocycles.All(m => m.Sequence != s.Sequence)) ?? SlotsOf(plan).Last();
        var checkProfile = ProfileOf(plan) with { MaxSessionMinutes = minutes };
        var checkPrevious = await LastBlockExerciseIdsAsync(plan, ct);
        var check = MesocycleGenerator.Generate(checkProfile, plan.Seed, slot, candidates.Candidates, checkPrevious,
            observer: (await ObjectiveSteeringAsync(checkProfile, plan.Seed, candidates.Candidates, checkPrevious, plan.UserId, null, ct))());
        if (!check.Succeeded) return MinutesFailed(check.Errors);

        plan.MaxSessionMinutes = minutes;
        plan.UpdatedAt = clock.GetUtcNow();
        MinutesApplication? application = null;
        if (apply)
        {
            var applied = await ApplyMinutesAsync(plan, candidates, request.StartedSessionIds, ct);
            if (!applied.Succeeded) return MinutesFailed(applied.Errors?.Values.SelectMany(v => v).ToArray() ?? []);
            application = applied.Value;
        }
        // The same request sent again finds nothing to change and records nothing.
        if (changed || application is { Changes.Count: > 0 })
            db.PlanAdaptations.Add(Traced(new PlanAdaptation
            {
                Id = Guid.NewGuid(), PlanId = plan.Id, Kind = DurationKind, ExerciseIds = [], SessionsChanged = application?.Changes.Count ?? 0,
                AppliedAt = plan.UpdatedAt,
                Explanation = application is { Changes.Count: > 0 }
                    ? "El usuario cambió la duración máxima y se actualizaron las semanas sin empezar."
                    : "El usuario cambió la duración máxima de las sesiones."
            }, PrescriptionSources.User, application?.Changes.ToList() ?? []));
        if (!await SaveUnlessConflictAsync(ct, plan.Id, application?.Sessions.ToList() ?? []))
            return PlanResult<PlanView>.Fail(PlanFailure.ConcurrentModification, ConcurrentModificationMessage);
        return PlanResult<PlanView>.Ok((await GetCurrentAsync(userId, ct))!);

        PlanResult<PlanView> MinutesFailed(IReadOnlyList<string> errors)
        {
            db.ChangeTracker.Clear();
            return PlanResult<PlanView>.Fail(PlanFailure.GenerationFailed, MinutesFailedMessage,
                new Dictionary<string, string[]> { ["plan"] = errors.ToArray() });
        }
    }

    public async Task<PlanResult<SessionMinutesPreview>> PreviewSessionMinutesAsync(Guid userId, SessionMinutesRequest request, CancellationToken ct)
    {
        var read = await MinutesChangeAsync(userId, request.Minutes ?? 0, ct);
        if (!read.Succeeded) return PlanResult<SessionMinutesPreview>.Fail(read.Failure, read.Message!, read.Errors);
        var plan = read.Value!;
        plan.MaxSessionMinutes = request.Minutes!.Value;
        var applied = await ApplyMinutesAsync(plan, await LoadCandidatesAsync(ct), request.StartedSessionIds, ct);
        var start = plan.StartDate;
        var sequence = IsSequence(plan);
        db.ChangeTracker.Clear(); // a preview stores nothing
        if (!applied.Succeeded) return PlanResult<SessionMinutesPreview>.Fail(applied.Failure, applied.Message!, applied.Errors);
        var a = applied.Value!;
        return PlanResult<SessionMinutesPreview>.Ok(new(
            request.Minutes.Value, a.Updated > 0 ? a.FromWeek : null, a.Updated > 0 && !sequence ? PlanSchedule.WeekStart(start, a.FromWeek) : null,
            a.Updated, a.Kept, a.LongestBefore, a.LongestAfter, a.SetsBefore, a.SetsAfter));
    }

    private async Task<PlanResult<TrainingPlan>> MinutesChangeAsync(Guid userId, int minutes, CancellationToken ct)
    {
        await UseUserClockAsync(userId, ct);
        var plan = await ActivePlanAsync(userId, ct);
        if (plan is null) return PlanResult<TrainingPlan>.Fail(PlanFailure.NoActivePlan, "No tienes un plan activo.");
        if (plan.Origin != TrainingPlanOrigin.Generated) return PlanResult<TrainingPlan>.Fail(PlanFailure.NotAllowed, ManualEditorMessage);
        if (await IsLockedAsync(plan, ct)) return PlanResult<TrainingPlan>.Fail(PlanFailure.PremiumRequired, LockedMessage);
        // A program may allow sessions shorter than an ordinary plan, for its whole life.
        var profile = ProfileOf(plan);
        if (minutes < profile.MinimumSessionMinutes || minutes > 180)
        {
            var message = PlanProfileParser.SessionMinutesMessage(profile.MinimumSessionMinutes);
            return PlanResult<TrainingPlan>.Fail(PlanFailure.InvalidRequest, message,
                new Dictionary<string, string[]> { ["minutes"] = [message] });
        }
        return PlanResult<TrainingPlan>.Ok(plan);
    }

    // The week in progress belongs to the old time: if its block was never read, it is generated before the time changes.
    private async Task<bool> EnsureWeekInProgressAsync(TrainingPlan plan, CancellationToken ct)
    {
        if (IsSequence(plan)) return true;
        var position = PlanSchedule.Position(plan.StartDate, plan.TotalWeeks, Today);
        if (position.State != PlanTimeline.InProgress) return true;
        var inProgress = SlotsOf(plan).First(s => s.Contains(position.Week));
        if (plan.Mesocycles.Any(m => m.Sequence == inProgress.Sequence)) return true;
        if (await GenerateMesocycleAsync(plan, inProgress, ct) is null) return false;
        db.ChangeTracker.Clear();
        return true;
    }

    /// <summary>
    /// The first week the new time reaches. A week has started when its dates have begun (calendar plans), when one of its
    /// sessions was logged or omitted, or when the app says one of them is being trained right now.
    /// </summary>
    private int FirstWeekNotStarted(TrainingPlan plan, IReadOnlyList<PlannedSession> sessions, IReadOnlyCollection<Guid> inProgress)
    {
        var last = sessions.Where(s => s.Status != PlannedSessionStatus.Planned || inProgress.Contains(s.Id))
            .Select(s => s.WeekNumber).DefaultIfEmpty(0).Max();
        if (!IsSequence(plan))
        {
            var position = PlanSchedule.Position(plan.StartDate, plan.TotalWeeks, Today);
            if (position.State == PlanTimeline.Finished) return plan.TotalWeeks + 1;
            if (position.State == PlanTimeline.InProgress) last = Math.Max(last, position.Week);
        }
        return last + 1;
    }

    private async Task<PlanResult<MinutesApplication>> ApplyMinutesAsync(
        TrainingPlan plan, CandidateMappingResult candidates, IReadOnlyCollection<Guid>? inProgress, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var sessions = await db.PlannedSessions.Where(s => s.PlanId == plan.Id).ToListAsync(ct);
        var from = FirstWeekNotStarted(plan, sessions, inProgress ?? []);
        var pending = sessions.Where(s => s.WeekNumber >= from && s.Status == PlannedSessionStatus.Planned).ToList();
        if (pending.Count == 0) return PlanResult<MinutesApplication>.Ok(new(from, 0, 0, 0, 0, 0, 0, [], []));

        var decided = await LaterDecisionsAsync(plan, ct);
        var lasting = (await db.PlanSessionAdjustments.AsNoTracking().Where(a => a.PlanId == plan.Id).Select(a => a.SessionTitle).ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);
        var facts = ExerciseFacts.From(candidates.Candidates);
        var before = pending.ToDictionary(s => s.Id, s => (Json: s.PrescriptionJson, Minutes: s.EstimatedDurationMinutes));
        var updated = new List<PlannedSession>();
        var kept = 0;
        foreach (var block in plan.Mesocycles.Where(m => m.StartWeek + m.Weeks - 1 >= from).OrderBy(m => m.Sequence).ToList())
        {
            var mine = sessions.Where(s => s.MesocycleId == block.Id).OrderBy(s => s.SequenceIndex).ToList();
            var targets = mine.Where(s => s.WeekNumber >= from && s.Status == PlannedSessionStatus.Planned).ToList();
            if (targets.Count == 0) continue;
            var slot = SlotsOf(plan).First(s => s.Sequence == block.Sequence);
            // The same inputs the block was generated with, so only the time changes what comes out.
            var inputs = RecordedInputsOf(block) ?? InputsFromNeighbours(plan, block, slot, sessions, mine);
            Task<BlockBuild> Build(bool older) => BuildBlockAsync(plan, slot, candidates, inputs.PreviousIds, inputs.Continues,
                inputs.RotationPosition, learn: false, ct, rulesBeforeRoles: older, recordedTargets: inputs.LearnedTargets);
            var older = ExerciseRoles.Predates(block.EngineVersion);
            var build = await Build(older);
            // Older rules do not fit sessions to the time: when they cannot respect the new one, today's rules are used.
            if (older && build.Generation.Sessions.Any(s => s.EstimatedDurationMinutes > plan.MaxSessionMinutes))
                build = await Build(older = false);
            if (!build.Generation.Succeeded)
                return PlanResult<MinutesApplication>.Fail(PlanFailure.GenerationFailed, MinutesFailedMessage,
                    new Dictionary<string, string[]> { ["plan"] = build.Generation.Errors.ToArray() });

            // The days and their titles are the same: each pending session takes the one generated for its week and title, in order.
            var generated = build.Generation.Sessions.Where(s => s.WeekNumber >= from)
                .GroupBy(s => (s.WeekNumber, s.Title))
                .ToDictionary(g => g.Key, g => new Queue<GeneratedSession>(g.OrderBy(s => s.Date)));
            var rewritten = new List<PlannedSession>();
            foreach (var session in mine.Where(s => s.WeekNumber >= from))
            {
                var next = generated.GetValueOrDefault((session.WeekNumber, session.Title));
                var replacement = next is { Count: > 0 } ? next.Dequeue() : null;
                if (session.Status != PlannedSessionStatus.Planned) continue;
                if (replacement is null || Untouchable(session, decided, lasting))
                {
                    kept++;
                    continue;
                }
                var json = CarryOver(session, replacement.PrescriptionJson, decided);
                var closed = Closed(plan, json, facts);
                if (json == session.PrescriptionJson || closed.Json == session.PrescriptionJson) continue;
                Store(session, closed);
                session.UpdatedAt = now;
                rewritten.Add(session);
            }
            if (rewritten.Count == 0) continue;
            block.RegenerationsJson = AppendRegeneration(
                block.RegenerationsJson, Math.Max(from, block.StartWeek), build.Trace!, older);
            await ApplyAdjustmentsAsync(plan, block, rewritten, candidates, now, ct);
            updated.AddRange(rewritten);
        }

        var changes = updated.Where(s => s.PrescriptionJson != before[s.Id].Json)
            .Select(s => Modified(s, before[s.Id].Json, s.PrescriptionJson)).ToList();
        var week = pending.Min(s => s.WeekNumber);
        var shown = pending.Where(s => s.WeekNumber == week).ToList();
        return PlanResult<MinutesApplication>.Ok(new(
            from, changes.Count, kept,
            shown.Max(s => before[s.Id].Minutes), shown.Max(s => s.EstimatedDurationMinutes),
            shown.Sum(s => PrescriptionJson.Read(before[s.Id].Json).Sum(e => e.Sets)),
            shown.Sum(s => PrescriptionJson.Read(s.PrescriptionJson).Sum(e => e.Sets)),
            updated, changes));
    }

    private sealed record BlockInputs(
        string[]? PreviousIds, bool Continues, int RotationPosition, IReadOnlyDictionary<TrainingMuscleGroup, decimal>? LearnedTargets);

    /// <summary>What the last generation of this block recorded (see <see cref="MesocycleGenerationTrace"/>); null when it recorded nothing.</summary>
    private static BlockInputs? RecordedInputsOf(TrainingMesocycle block)
    {
        try
        {
            using var regenerations = block.RegenerationsJson is null ? null : JsonDocument.Parse(block.RegenerationsJson);
            using var first = block.GenerationSnapshotJson is null ? null : JsonDocument.Parse(block.GenerationSnapshotJson);
            JsonElement snapshot;
            if (regenerations?.RootElement.EnumerateArray().LastOrDefault() is { ValueKind: JsonValueKind.Object } last)
                snapshot = last.GetProperty("snapshot");
            else if (first is not null) snapshot = first.RootElement;
            else return null;
            var inputs = snapshot.GetProperty("inputs");
            var previous = inputs.GetProperty("previousBlockExerciseIds").EnumerateArray().Select(x => x.GetString()!).ToArray();
            var targets = snapshot.GetProperty("learning").GetProperty("learnedTargets").EnumerateObject()
                .ToDictionary(p => Enum.Parse<TrainingMuscleGroup>(p.Name), p => p.Value.GetDecimal());
            return new(previous.Length > 0 ? previous : null, inputs.GetProperty("continuesPreviousBlock").GetBoolean(),
                inputs.GetProperty("rotationPosition").GetInt32(), targets.Count > 0 ? targets : null);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    // A block without a record follows the last week of the block before it, as it did when it was first generated.
    private static BlockInputs InputsFromNeighbours(
        TrainingPlan plan, TrainingMesocycle block, MesocycleSlot slot, IReadOnlyList<PlannedSession> sessions, IReadOnlyList<PlannedSession> mine)
    {
        var previous = plan.Mesocycles.Where(m => m.Sequence < block.Sequence).OrderByDescending(m => m.Sequence).FirstOrDefault();
        var ids = previous is null ? null
            : sessions.Where(s => s.MesocycleId == previous.Id).GroupBy(s => s.WeekNumber).OrderByDescending(g => g.Key).FirstOrDefault()?
                .SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson).Select(e => e.ExerciseId)).Distinct().ToArray();
        return new(ids, ContinuesFrom(previous, slot), mine[0].SequenceIndex - 1, null);
    }

    private async Task<LaterDecisions> LaterDecisionsAsync(TrainingPlan plan, CancellationToken ct)
    {
        var rows = await db.PlanAdaptations.AsNoTracking()
            .Where(a => a.PlanId == plan.Id && a.ChangesJson != null && !RegeneratingKinds.Contains(a.Kind))
            .OrderBy(a => a.AppliedAt)
            .Select(a => new { a.Kind, Changes = a.ChangesJson! }).ToListAsync(ct);
        var decisions = new LaterDecisions();
        foreach (var row in rows)
        {
            var changes = PrescriptionChangeTrace.Read(row.Changes);
            if (HandMadeKinds.Contains(row.Kind))
            {
                var touched = changes.Select(c => c.SessionId).Distinct().ToList();
                decisions.Edited.UnionWith(touched);
                if (touched.Count == 1) decisions.EditedAlone.Add(touched[0]);
                continue;
            }
            foreach (var change in changes)
            {
                if (change.Before is null || change.After is null) continue;
                var after = PrescriptionJson.Read(change.After).ToDictionary(e => e.ExerciseId, StringComparer.OrdinalIgnoreCase);
                foreach (var was in PrescriptionJson.Read(change.Before))
                {
                    if (!after.TryGetValue(was.ExerciseId, out var now))
                    {
                        decisions.ExerciseTakenOut.Add(change.SessionId);
                        continue;
                    }
                    var key = (change.SessionId, was.ExerciseId);
                    var eased = decisions.Eased.GetValueOrDefault(key);
                    // A later change that gives the sets or the effort back cancels the earlier one.
                    if (now.Sets < was.Sets) eased.Sets = now.Sets;
                    else if (now.Sets > was.Sets) eased.Sets = null;
                    if (now.TargetRepetitionsInReserve > was.TargetRepetitionsInReserve) eased.Rir = now.TargetRepetitionsInReserve;
                    else if (now.TargetRepetitionsInReserve < was.TargetRepetitionsInReserve) eased.Rir = null;
                    decisions.Eased[key] = eased;
                }
            }
        }
        return decisions;
    }

    // A change made to one session alone, or kept by no stored adjustment, cannot be put back after rewriting it. One the user
    // asked to keep for later weeks is put back by its adjustment.
    private static bool Untouchable(PlannedSession session, LaterDecisions decided, IReadOnlySet<string> lasting) =>
        decided.EditedAlone.Contains(session.Id) || decided.Edited.Contains(session.Id) && !lasting.Contains(session.Title)
        || decided.ExerciseTakenOut.Contains(session.Id) && !lasting.Contains(session.Title)
        // An easier session because of pain, fatigue or a break stays as it is.
        || PrescriptionJson.IsAdaptationDeload(session.PrescriptionJson)
        || PrescriptionJson.EasedBackFor(session.PrescriptionJson) is not null;

    /// <summary>
    /// The new prescription with what was decided about the old one after it was generated: the load to use, and fewer sets or
    /// more repetitions in reserve than the engine first asked for.
    /// </summary>
    private static string CarryOver(PlannedSession session, string generated, LaterDecisions decided)
    {
        var current = PrescriptionJson.Read(session.PrescriptionJson).ToDictionary(e => e.ExerciseId, StringComparer.OrdinalIgnoreCase);
        var asked = PrescriptionJson.Read(generated);
        var exercises = asked.Select(e =>
        {
            if (!current.TryGetValue(e.ExerciseId, out var now)) return e;
            var result = now.TargetLoadKg is null || now.TargetLoadKg == e.TargetLoadKg
                ? e : e with { TargetLoadKg = now.TargetLoadKg, LoadBasis = now.LoadBasis };
            var eased = decided.Eased.GetValueOrDefault((session.Id, e.ExerciseId));
            if (eased.Sets is { } sets && sets < result.Sets) result = result with { Sets = sets };
            if (eased.Rir is { } rir && !(result.TargetRepetitionsInReserve >= rir)) result = result with { TargetRepetitionsInReserve = rir };
            return result;
        }).ToList();
        // Nothing carried over: the generated text as it is.
        if (exercises.Zip(asked).All(pair => ReferenceEquals(pair.First, pair.Second))) return generated;
        var groups = exercises.Select(e => (e.ExerciseId, Group: PrescriptionJson.SupersetGroup(generated, e.ExerciseId)))
            .Where(x => x.Group is not null).ToDictionary(x => x.ExerciseId, x => x.Group!);
        return PrescriptionJson.Serialize(exercises, groups, PrescriptionJson.Supersets(generated));
    }
}
