using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Planning;

/// <summary>
/// The writes that change the data a load recommendation is read from, or what it would be written into. Each runs holding the user's
/// lock (<see cref="UserWriteLock"/>), so accepting a recommendation and any of them never interleave.
/// </summary>
public sealed partial class TrainingPlanService
{
    private Task<T> InLineAsync<T>(Guid userId, Func<Task<T>> write, CancellationToken ct) => UserWriteLock.RunAsync(db, userId, write, ct);

    public async Task<PlanResult<LogResult>> LogSessionAsync(Guid userId, Guid sessionId, ParsedLog log, CancellationToken ct)
    {
        var result = await InLineAsync(userId, () => LogSessionUnderLockAsync(userId, sessionId, log, ct), ct);
        if (!result.Succeeded || result.Value!.Replayed) return result;
        // The user's pace may have just become a persistent change: this is the write that keeps the frequency proposal in line with it.
        await TryRefreshFrequencyProposalAsync(userId, ct);
        return await WithCurrentLoadsAsync(userId, result, ct);
    }

    public async Task<PlanResult<SessionView>> UndoLogAsync(Guid userId, Guid sessionId, CancellationToken ct)
    {
        var result = await InLineAsync(userId, () => UndoLogUnderLockAsync(userId, sessionId, ct), ct);
        if (result.Succeeded) await TryRefreshFrequencyProposalAsync(userId, ct);
        return result;
    }

    public Task<PlanResult<SkipResult>> SkipSessionAsync(Guid userId, Guid sessionId, string? reason, string? notes, CancellationToken ct) =>
        InLineAsync(userId, () => SkipSessionUnderLockAsync(userId, sessionId, reason, notes, ct), ct);

    public Task<PlanResult<PlanView>> UpdateManualAsync(Guid userId, ManualPlan manual, CancellationToken ct) =>
        InLineAsync(userId, () => UpdateManualUnderLockAsync(userId, manual, ct), ct);

    public Task<PlanResult<SessionView>> SwapExerciseAsync(
        Guid userId, Guid sessionId, string exerciseId, string replacementId, bool applyToRemainingBlock, CancellationToken ct) =>
        InLineAsync(userId, () => SwapExerciseUnderLockAsync(userId, sessionId, exerciseId, replacementId, applyToRemainingBlock, ct), ct);

    public Task<PlanResult<SessionView>> AddExerciseAsync(Guid userId, Guid sessionId, AddExerciseRequest request, CancellationToken ct) =>
        InLineAsync(userId, () => AddExerciseUnderLockAsync(userId, sessionId, request, ct), ct);

    public Task<PlanResult<RescheduleResult>> RescheduleAsync(Guid userId, CancellationToken ct) =>
        InLineAsync(userId, () => RescheduleUnderLockAsync(userId, ct), ct);

    public Task<PlanResult<Guid>> ArchiveAsync(Guid userId, PlanArchiveReason? reason, Guid? planId, CancellationToken ct) =>
        InLineAsync(userId, () => ArchiveUnderLockAsync(userId, reason, planId, ct), ct);

    public Task<bool> ResolvePainHoldAsync(Guid userId, Guid holdId, CancellationToken ct) =>
        InLineAsync(userId, () => ResolvePainHoldUnderLockAsync(userId, holdId, ct), ct);
}
