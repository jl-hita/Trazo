namespace Trazo.Training.Calibration;

/// <summary>How a criterion for an established reference stands. NotAssessable is not a failure of the reference: it says the information needed to judge does not exist yet.</summary>
public enum CriterionState { Met, Partial, NotMet, NotAssessable }

/// <summary>The ten criteria. No criterion asks for a number of trials: they ask what the trials show.</summary>
public enum ReferenceCriterion
{
    AnatomicalDefinition, Homogeneity, ReferenceExercises, LongitudinalEvidence, QualityAndConsistency,
    ProtocolComparability, UncertaintyEstimation, CatalogueApplicability, Reproducibility, Limitations
}

public sealed record CriterionAssessment(ReferenceCriterion Criterion, CriterionState State, string Basis);

public static class ReferenceCriteria
{
    /// <summary>The criteria without which a reference is not even provisional: it must say what the unit is, which exercises define it and what it does not cover.</summary>
    public static readonly IReadOnlyList<ReferenceCriterion> ProvisionalRequires = [ReferenceCriterion.AnatomicalDefinition, ReferenceCriterion.ReferenceExercises, ReferenceCriterion.Limitations];

    /// <summary>The criteria that must be Met for a reference to be established. Homogeneity and reproducibility may stay Partial: a group can be established with a stated heterogeneity.</summary>
    public static readonly IReadOnlyList<ReferenceCriterion> EstablishedRequiresMet =
    [
        ReferenceCriterion.AnatomicalDefinition, ReferenceCriterion.ReferenceExercises, ReferenceCriterion.LongitudinalEvidence, ReferenceCriterion.QualityAndConsistency,
        ReferenceCriterion.ProtocolComparability, ReferenceCriterion.UncertaintyEstimation, ReferenceCriterion.CatalogueApplicability, ReferenceCriterion.Limitations
    ];

    /// <summary>The status the criteria support. It does not depend on how many relations of the family can be quantified.</summary>
    public static ReferenceStatus StatusOf(IReadOnlyList<CriterionAssessment> assessments)
    {
        CriterionState Of(ReferenceCriterion c) => assessments.FirstOrDefault(a => a.Criterion == c)?.State ?? CriterionState.NotAssessable;
        if (EstablishedRequiresMet.All(c => Of(c) == CriterionState.Met) && Of(ReferenceCriterion.Homogeneity) != CriterionState.NotMet && Of(ReferenceCriterion.Reproducibility) != CriterionState.NotMet) return ReferenceStatus.Established;
        return ProvisionalRequires.All(c => Of(c) == CriterionState.Met) ? ReferenceStatus.Provisional : ReferenceStatus.NotEstablished;
    }

    /// <summary>What is missing, criterion by criterion, to move up one level.</summary>
    public static IReadOnlyList<ReferenceCriterion> Missing(IReadOnlyList<CriterionAssessment> assessments, ReferenceStatus target)
    {
        CriterionState Of(ReferenceCriterion c) => assessments.FirstOrDefault(a => a.Criterion == c)?.State ?? CriterionState.NotAssessable;
        var needed = target == ReferenceStatus.Established ? EstablishedRequiresMet : ProvisionalRequires;
        return needed.Where(c => Of(c) != CriterionState.Met).ToList();
    }
}
