namespace Trazo.Training.Calibration;

// The protocol that decides whether a reference family may be called established (F12.18), and the conditions for moving from the transition policy to the destination policy for the relations without a
// magnitude. Both are verifiable lists, not judgements of convenience: nothing is established or completed because a build needs it to be.

/// <summary>
/// The approval of the owner of the model for a reference family. It is data that is read from the approvals register; this code never creates one, and an approval does not make a reference established by itself:
/// it is the last condition, after the criteria are met.
/// </summary>
public sealed record OwnerApproval(string ReferenceId, int ReferenceVersion, string ApprovedBy, string Date, string DecisionRecord);

public enum ApprovalState { NotRequested, Missing, Invalid, Recorded }

public sealed record ProtocolResult(string ReferenceId, ReferenceStatus Technical, ReferenceStatus Final, ApprovalState Approval, IReadOnlyList<string> Missing);

public static class ReferenceProtocol
{
    public const string Version = "reference-protocol-1";

    /// <summary>
    /// A reference is established when, in this order: the ten criteria of <see cref="ReferenceCriteria"/> support it; its coherence with the biomechanics and the function of the muscle holds (a mismatch
    /// between what the exercises are said to equal and how they load the muscle is a refusal); the scope of its extrapolation to other exercises is stated; and the owner's approval is on record for
    /// this exact reference and version. Technical status can reach established without approval; the final status cannot. No number of studies is required: a reference that does not meet the
    /// criteria stays provisional however many studies are listed.
    /// </summary>
    public static ProtocolResult Evaluate(string referenceId, int version, IReadOnlyList<CriterionAssessment> criteria, CriterionState biomechanicalCoherence, CriterionState extrapolationScope, OwnerApproval? approval)
    {
        var missing = ReferenceCriteria.Missing(criteria, ReferenceStatus.Established).Select(c => c.ToString()).ToList();
        var technical = ReferenceCriteria.StatusOf(criteria);
        if (biomechanicalCoherence == CriterionState.NotMet) { missing.Add("BiomechanicalCoherence"); }
        if (extrapolationScope is CriterionState.NotMet or CriterionState.NotAssessable) { missing.Add("ExtrapolationScope"); }
        if (technical == ReferenceStatus.Established && (biomechanicalCoherence == CriterionState.NotMet || extrapolationScope is CriterionState.NotMet or CriterionState.NotAssessable))
            technical = ReferenceStatus.Provisional;
        if (technical != ReferenceStatus.Established)
            return new(referenceId, technical, technical, ApprovalState.NotRequested, missing);

        if (approval is null) { missing.Add("OwnerApproval"); return new(referenceId, technical, ReferenceStatus.Provisional, ApprovalState.Missing, missing); }
        var valid = approval.ReferenceId == referenceId && approval.ReferenceVersion == version && !string.IsNullOrWhiteSpace(approval.ApprovedBy)
            && !string.IsNullOrWhiteSpace(approval.Date) && !string.IsNullOrWhiteSpace(approval.DecisionRecord);
        if (!valid) { missing.Add("OwnerApproval (the record does not name this reference and version, who approved, when and where it is written)"); return new(referenceId, technical, ReferenceStatus.Provisional, ApprovalState.Invalid, missing); }
        return new(referenceId, technical, ReferenceStatus.Established, ApprovalState.Recorded, missing);
    }

    /// <summary>The approvals register is a tab-separated file with a header; every line is one approval. An empty register is the normal state until the owner decides.</summary>
    public static IReadOnlyList<OwnerApproval> ParseRegister(string text)
    {
        var approvals = new List<OwnerApproval>();
        foreach (var line in text.Replace("\r", "", StringComparison.Ordinal).Split('\n').Skip(1).Where(l => l.Trim().Length > 0 && !l.StartsWith('#')))
        {
            var f = line.Split('\t');
            if (f.Length != 5 || !int.TryParse(f[1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var version)) throw new FormatException("malformed approval line: " + line);
            approvals.Add(new OwnerApproval(f[0], version, f[2], f[3], f[4]));
        }
        return approvals;
    }
}

public enum Readiness { Ready, NotReady, NotAssessable }

/// <summary>A consumer of the stimulus and what it does with a relation that participates without an estimable magnitude.</summary>
public sealed record ConsumerReadiness(string Consumer, string Reads, bool AdmitsParticipatesNotEstimated, bool DistinguishesValueKinds, string Basis);

public sealed record TransitionCriterion(string Id, string Description, Readiness State, string Evidence);

/// <summary>
/// The conditions for moving the 11 relations without a magnitude from the transition (the historical number kept as a marked fallback) to the destination (no number in volume). Each condition is
/// checked from a fact, and the transition is complete only when every one is ready; a consumer that reads the absence of a number as zero keeps it from being complete.
/// </summary>
public static class TransitionAssessment
{
    public const string Version = "transition-1";

    public static IReadOnlyList<TransitionCriterion> Evaluate(
        IReadOnlyList<ConsumerReadiness> consumers, bool statisticsDistinguishValueKinds, bool historicalProjectionReproducible, bool biTargetsRecalibratedAndEvaluated,
        bool historicalCompatibilityTested, bool fullComparisonExists, bool reversibleAndTraceable)
    {
        var unready = consumers.Where(c => !c.AdmitsParticipatesNotEstimated).Select(c => c.Consumer).ToList();
        Readiness R(bool ok) => ok ? Readiness.Ready : Readiness.NotReady;
        return
        [
            new("T1", "every consumer admits \"participates, magnitude not estimated\"", R(unready.Count == 0), unready.Count == 0 ? "all consumers admit it" : "consumers that read a missing number as zero: " + string.Join(", ", unready)),
            new("T2", "statistics distinguish observed, estimated, inherited and not estimable values", R(statisticsDistinguishValueKinds), statisticsDistinguishValueKinds ? "they do" : "statistics read one number per muscle"),
            new("T3", "the historical projection stays reproducible", R(historicalProjectionReproducible), historicalProjectionReproducible ? "the adapter returns the numeric set hash" : "the projection no longer returns the historical hash"),
            new("T4", "the biceps and triceps targets are recalibrated and evaluated", R(biTargetsRecalibratedAndEvaluated), biTargetsRecalibratedAndEvaluated ? "recalibrated and evaluated" : "candidate proposal only: nothing is recalibrated or approved"),
            new("T5", "compatibility with historical configurations is tested", R(historicalCompatibilityTested), historicalCompatibilityTested ? "tested" : "not tested"),
            new("T6", "a complete comparison of the results exists", R(fullComparisonExists), fullComparisonExists ? "exists" : "missing"),
            new("T7", "the transition is reversible and traceable", R(reversibleAndTraceable), reversibleAndTraceable ? "reversible and traced" : "no mechanism"),
        ];
    }

    public static bool Complete(IReadOnlyList<TransitionCriterion> criteria) => criteria.Count > 0 && criteria.All(c => c.State == Readiness.Ready);
}
