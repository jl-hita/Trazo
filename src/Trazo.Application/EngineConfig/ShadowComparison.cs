using System.Globalization;
using System.Text;

namespace Trazo.Application.EngineConfig;

// F5 preparation: the vocabulary and the pure classifier of a shadow comparison at the level of ONE decision (one gap in one
// session). Nothing here reads a database, a clock or a configuration, nothing is wired into plan generation, and nothing is
// persisted: it takes already-produced decisions and says how they differ. The decisions come from a selection rule that exposes
// its candidate lists; until that rule exists (F5 proper) these types are fed only by tests and by exported files.

/// <summary>The first criterion that separated the chosen candidate from the rest. Declared by whoever produced the decision, never inferred here.</summary>
public enum DecisiveCriterion
{
    /// <summary>The producer did not say. A difference decided by this is never explained, only reported.</summary>
    Undeclared,
    IntrinsicPriority,
    MuscleCoverage,
    LiftSpecificity,
    Tolerance,
    Continuity,
    Rotation,
    Equipment,
    TieBreak,
    /// <summary>The cell that decided it is not evaluated (unknown is not zero): the result is provisional.</summary>
    UnevaluatedData
}

/// <summary>A candidate of a gap, in the order the rule left it, with the reason it was dropped if it was.</summary>
public sealed record ShadowCandidate(string ExerciseId, int? Position, string? DiscardedBy = null);

/// <summary>What one side (current or alternative) decided for a gap. Only identifiers and counts: nothing about a person.</summary>
public sealed record ShadowDecision(
    string? SelectedExerciseId,
    DecisiveCriterion Decisive,
    IReadOnlyList<ShadowCandidate> Candidates,
    string ConfigurationId,
    string? Error = null)
{
    public bool Failed => Error is not null;
    public IReadOnlyList<string> Eligible => Candidates.Where(c => c.DiscardedBy is null).OrderBy(c => c.Position ?? int.MaxValue).ThenBy(c => c.ExerciseId, StringComparer.Ordinal).Select(c => c.ExerciseId).ToArray();
}

/// <summary>The gap both sides decided: where it is and under which conditions. The same for both sides, or the comparison is not valid.</summary>
public sealed record ShadowGap(string CaseName, int Week, int Session, int Place, string Pattern, string Goal, string Level, string Equipment, int Seed);

/// <summary>Exactly one per difference. A classification is a statement about HOW two decisions differ, never about whether the new one is better.</summary>
public enum DifferenceKind
{
    NoDifference,
    /// <summary>Changed, and the alternative declares a criterion of the new rule as decisive (see <see cref="ShadowDifference.Criterion"/>).</summary>
    ExpectedByNewRule,
    IntrinsicPriority,
    MuscleCoverage,
    LiftSpecificity,
    Tolerance,
    Continuity,
    Rotation,
    Equipment,
    TieBreak,
    /// <summary>Decided by data that is not evaluated or unknown. Neither a regression nor an improvement: provisional.</summary>
    UnknownData,
    /// <summary>One side failed, or the two were not run under the same conditions.</summary>
    TechnicalError,
    /// <summary>Different selection and no declared criterion that accounts for it. Kept as such on purpose.</summary>
    Unexplained
}

public sealed record ShadowDifference(
    ShadowGap Gap, DifferenceKind Kind, DecisiveCriterion Criterion, string? Current, string? Alternative,
    int CandidatesWhosePositionChanged, int EligibleCurrent, int EligibleAlternative, bool FirstCandidateChanged);

public sealed record ShadowSummary(
    int Gaps, int Changed, int FirstCandidateChanged, int NotEvaluable, int Unexplained,
    int EligibleCandidates, int CandidatesWhosePositionChanged, int GapsWithFewCandidates, int GapsWithoutCandidate,
    IReadOnlyDictionary<DifferenceKind, int> ByKind);

public sealed record ShadowComparison(IReadOnlyList<ShadowDifference> Differences, ShadowSummary Summary)
{
    /// <summary>Deterministic text: equal inputs give the same bytes.</summary>
    public string ToText()
    {
        var s = Summary;
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture,
            $"gaps={s.Gaps} changed={s.Changed} firstCandidateChanged={s.FirstCandidateChanged} notEvaluable={s.NotEvaluable} unexplained={s.Unexplained} " +
            $"eligible={s.EligibleCandidates} positionChanged={s.CandidatesWhosePositionChanged} fewCandidates={s.GapsWithFewCandidates} noCandidate={s.GapsWithoutCandidate}\n");
        foreach (var kind in Enum.GetValues<DifferenceKind>())
            text.Append(CultureInfo.InvariantCulture, $"kind.{kind}={s.ByKind.GetValueOrDefault(kind)}\n");
        foreach (var d in Differences.Where(d => d.Kind != DifferenceKind.NoDifference))
            text.Append(CultureInfo.InvariantCulture,
                $"{d.Gap.CaseName}|w{d.Gap.Week}|s{d.Gap.Session}|p{d.Gap.Place}|{d.Gap.Pattern}|{d.Kind}|{d.Criterion}|{d.Current ?? "-"}|{d.Alternative ?? "-"}\n");
        return text.ToString();
    }

    public string Hash() => EngineCanonical.Sha256Hex(ToText());
}

/// <summary>
/// Classifies how two decisions for the same gap differ. The rule is deterministic and total, and it never forces a class: a
/// difference whose alternative declares no criterion stays <see cref="DifferenceKind.Unexplained"/>.
/// A technical match proves nothing about scientific validity, and a difference is not by itself a regression.
/// </summary>
public static class ShadowComparer
{
    /// <summary>Below this many eligible candidates a gap is reported as having few (descriptive threshold from the F1 baseline: three or fewer; not an acceptance limit).</summary>
    public const int FewCandidates = 3;

    public static ShadowDifference Classify(ShadowGap gap, ShadowDecision current, ShadowDecision alternative)
    {
        var eligibleCurrent = current.Eligible;
        var eligibleAlternative = alternative.Eligible;
        var positionChanged = PositionsChanged(eligibleCurrent, eligibleAlternative);
        var firstChanged = !string.Equals(eligibleCurrent.FirstOrDefault(), eligibleAlternative.FirstOrDefault(), StringComparison.Ordinal);

        DifferenceKind kind;
        if (current.Failed || alternative.Failed) kind = DifferenceKind.TechnicalError;
        else if (string.Equals(current.SelectedExerciseId, alternative.SelectedExerciseId, StringComparison.Ordinal)) kind = DifferenceKind.NoDifference;
        else kind = alternative.Decisive switch
        {
            DecisiveCriterion.IntrinsicPriority => DifferenceKind.IntrinsicPriority,
            DecisiveCriterion.MuscleCoverage => DifferenceKind.MuscleCoverage,
            DecisiveCriterion.LiftSpecificity => DifferenceKind.LiftSpecificity,
            DecisiveCriterion.Tolerance => DifferenceKind.Tolerance,
            DecisiveCriterion.Continuity => DifferenceKind.Continuity,
            DecisiveCriterion.Rotation => DifferenceKind.Rotation,
            DecisiveCriterion.Equipment => DifferenceKind.Equipment,
            DecisiveCriterion.TieBreak => DifferenceKind.TieBreak,
            DecisiveCriterion.UnevaluatedData => DifferenceKind.UnknownData,
            _ => DifferenceKind.Unexplained
        };

        return new(gap, kind, alternative.Decisive, current.SelectedExerciseId, alternative.SelectedExerciseId,
            positionChanged, eligibleCurrent.Count, eligibleAlternative.Count, firstChanged);
    }

    /// <summary>Compares every gap. The two lists must be parallel (same gap at the same index); a mismatch is a technical error, not a skipped gap.</summary>
    public static ShadowComparison Compare(
        IReadOnlyList<(ShadowGap Gap, ShadowDecision Current, ShadowDecision Alternative)> pairs)
    {
        var differences = pairs.Select(p => Classify(p.Gap, p.Current, p.Alternative)).ToList();
        var byKind = Enum.GetValues<DifferenceKind>().ToDictionary(k => k, k => differences.Count(d => d.Kind == k));
        var summary = new ShadowSummary(
            differences.Count,
            differences.Count(d => d.Kind != DifferenceKind.NoDifference && d.Kind != DifferenceKind.TechnicalError),
            differences.Count(d => d.Kind != DifferenceKind.TechnicalError && d.FirstCandidateChanged),
            byKind[DifferenceKind.TechnicalError],
            byKind[DifferenceKind.Unexplained],
            differences.Sum(d => d.EligibleAlternative),
            differences.Sum(d => d.CandidatesWhosePositionChanged),
            differences.Count(d => d.Kind != DifferenceKind.TechnicalError && d.EligibleCurrent is > 0 and <= FewCandidates),
            differences.Count(d => d.Kind != DifferenceKind.TechnicalError && (d.EligibleCurrent == 0 || d.EligibleAlternative == 0)),
            byKind);
        return new(differences, summary);
    }

    /// <summary>Candidates present on both sides whose place in the order differs.</summary>
    private static int PositionsChanged(IReadOnlyList<string> current, IReadOnlyList<string> alternative)
    {
        var indexInAlternative = alternative.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i, StringComparer.Ordinal);
        var changed = 0;
        for (var i = 0; i < current.Count; i++)
            if (indexInAlternative.TryGetValue(current[i], out var j) && j != i) changed++;
        return changed;
    }
}
