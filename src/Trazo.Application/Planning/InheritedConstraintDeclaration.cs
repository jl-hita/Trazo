using Trazo.Training;

namespace Trazo.Application.Planning;

// F5.2, delivery 3: what the caller of the generator had already decided, declared to the selection trace.
//
// The generator receives RESULTS: one merged list of excluded ids and a catalog whose priorities may already be lowered. Where each came from is known
// only here (and, for tolerance, one step earlier, in the plan service). Nothing in this file decides anything or re-evaluates a rule: it labels the lists
// the caller computed and hands to the generator, and it only runs when somebody observes.
//
// Sources, as they exist today (see docs/selection-observation.md):
//   user exclusion      PlanProfile.ExcludedExerciseIds                      -> request.ExcludedExerciseIds      (ExcludedByUser, "profile-exclusion")
//   limitation          LimitationRules.ExcludedExerciseIds(...)             -> request.ExcludedExerciseIds      (ExcludedByLimitation, "limitation-rule")
//   tolerance           ExerciseTolerance.Deprioritise(...), in the service  -> SelectionPriority of the catalog (PriorityAdjusted, "tolerance")
// The first two are concatenated and de-duplicated before the call, so the generator cannot tell them apart; an id in both lists is declared twice.

/// <summary>The stable names of the stages that apply a constraint before the generator (the <c>AppliedBy</c> of an <see cref="InheritedConstraint"/>).</summary>
public static class InheritedConstraintStages
{
    public const string ProfileExclusion = "profile-exclusion";
    public const string LimitationRule = "limitation-rule";
    public const string Tolerance = "tolerance";
}

/// <summary>Builds the declarations. Pure: it reads lists the caller already computed and never changes them.</summary>
public static class InheritedConstraints
{
    /// <summary>
    /// The exclusions the caller applied: the person's own, then those of the limitation rules, each id once per source, in ordinal order, blank ids left out.
    /// An id present in both sources appears in both (two different reasons the caller applied).
    /// </summary>
    public static IReadOnlyList<InheritedConstraint> Exclusions(IEnumerable<string> byUser, IEnumerable<string> byLimitation) =>
        [.. Distinct(byUser).Select(id => new InheritedConstraint(InheritedConstraintKind.ExcludedByUser, id, InheritedConstraintOrigin.User, InheritedConstraintStages.ProfileExclusion)),
         .. Distinct(byLimitation).Select(id => new InheritedConstraint(InheritedConstraintKind.ExcludedByLimitation, id, InheritedConstraintOrigin.Limitation, InheritedConstraintStages.LimitationRule))];

    /// <summary>
    /// The priorities a tolerance step changed, found by comparing the catalog before and after it (so the values are the ones the generator will read, not a
    /// recalculation). A poorly tolerated exercise whose priority did not change (already at the floor) changed nothing for the generator and is not declared.
    /// </summary>
    public static IReadOnlyList<InheritedConstraint> PriorityChanges(IReadOnlyList<TrainingExerciseCandidate> before, IReadOnlyList<TrainingExerciseCandidate> after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (before.Count != after.Count) throw new ArgumentException("A tolerance step changes priorities; it does not add or remove exercises.", nameof(after));
        var changes = new List<InheritedConstraint>();
        for (var i = 0; i < before.Count; i++)
        {
            if (!string.Equals(before[i].ExerciseId, after[i].ExerciseId, StringComparison.Ordinal))
                throw new ArgumentException("The catalog after a tolerance step must keep the order of the one before.", nameof(after));
            if (before[i].SelectionPriority != after[i].SelectionPriority)
                changes.Add(new InheritedConstraint(InheritedConstraintKind.PriorityAdjusted, before[i].ExerciseId, InheritedConstraintOrigin.Tolerance,
                    InheritedConstraintStages.Tolerance, before[i].SelectionPriority, after[i].SelectionPriority));
        }
        return changes.OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ToArray();
    }

    private static IEnumerable<string> Distinct(IEnumerable<string> ids) =>
        ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal);
}

/// <summary>
/// Wraps the observer of a caller so that the run it watches also carries what the caller applied before generating. Events go to the inner observer unchanged;
/// the context is the inner one (correlation id, stamp, constraints it declared itself) with the caller's constraints appended after them.
/// One instance per call of <c>MesocycleGenerator.Generate</c>: it holds no state beyond its two readonly fields.
/// </summary>
internal sealed class ConstraintDeclaringObserver(ISelectionObserver inner, IReadOnlyList<InheritedConstraint> constraints) : ISelectionObserver, ISelectionSteering
{
    public void Observe(SelectionEvent selectionEvent) => inner.Observe(selectionEvent);

    /// <summary>F5.9: passes a steering request on to the inner observer when it steers (see <see cref="ISelectionSteering"/>); an inner observer that does not steer answers nothing, so the wrapper changes no generation.</summary>
    public string? Prefer(SteeringPoint point) => (inner as ISelectionSteering)?.Prefer(point);

    public SelectionRunContext? Context
    {
        get
        {
            // A context that throws is the inner observer's fault: it propagates and the run counts it (nothing is declared, honestly "not recorded").
            var own = inner.Context;
            return new SelectionRunContext(own?.CorrelationId, own?.Stamp, [.. own?.Constraints ?? [], .. constraints]);
        }
    }
}
