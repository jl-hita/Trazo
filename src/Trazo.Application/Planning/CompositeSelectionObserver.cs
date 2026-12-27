using System.Runtime.ExceptionServices;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// Lets the explanation recorder watch the same generation as the observer the caller already uses (the objective steering, or none). The generator accepts a single observer, so the two are composed here
/// with a fixed contract:
/// <list type="bullet">
/// <item>Every event goes to both, the primary first. Neither can hide an event from the other.</item>
/// <item>Steering, the run context and the constraint declaration belong to the primary alone: the recorder takes no part in them, so it can never change which exercise is chosen.</item>
/// <item>A fault of the recorder is swallowed and marks its record as cut (<see cref="DecisionRecorder.MarkFaulted"/>); the primary is unaffected. A fault of the primary is passed on after the recorder
/// has seen the event, exactly as it would have surfaced without the recorder (the generator then counts it as an observer fault).</item>
/// </list>
/// With no primary the recorder is used alone (see <see cref="Compose"/>); with no recorder the primary is returned untouched, so a caller that records nothing runs exactly as before.
/// </summary>
public sealed class CompositeSelectionObserver(ISelectionObserver primary, DecisionRecorder recorder) : ISelectionObserver, ISelectionSteering
{
    public static ISelectionObserver? Compose(ISelectionObserver? primary, DecisionRecorder? recorder) =>
        recorder is null ? primary : primary is null ? recorder : new CompositeSelectionObserver(primary, recorder);

    public void Observe(SelectionEvent selectionEvent)
    {
        ExceptionDispatchInfo? primaryFault = null;
        try { primary.Observe(selectionEvent); }
        catch (Exception ex) { primaryFault = ExceptionDispatchInfo.Capture(ex); }
        try { recorder.Observe(selectionEvent); }
        catch { recorder.MarkFaulted(); }
        primaryFault?.Throw();
    }

    public string? Prefer(SteeringPoint point) => (primary as ISelectionSteering)?.Prefer(point);

    public SelectionRunContext? Context => primary.Context;
}
