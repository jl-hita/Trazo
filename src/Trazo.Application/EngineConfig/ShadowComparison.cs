using System.Globalization;
using System.Text;

namespace Trazo.Application.EngineConfig;

// F5.1: the vocabulary and the pure classifier of a shadow comparison at the level of ONE decision (one gap in one
// session). Nothing here reads a database, a clock or a configuration, nothing is wired into plan generation, and nothing is
// persisted: it takes already-produced decisions and says how they differ.
// Severity is about how much human attention a difference deserves, decided from structure only; it is never a statement that
// the alternative is better or worse (that is scientific evaluation, which this code does not do).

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
    UnevaluatedData,
    /// <summary>Between candidates equally valid inside the priority window, the one used fewer times so far in the weekly unit was chosen (rule M-13). Added after the others so no earlier value changes.</summary>
    WeeklyVariety
}

/// <summary>A candidate of a gap, in the order the rule left it, with the reason it was dropped if it was. <paramref name="Evaluated"/> false = the data about it is unknown, which is not the same as zero.</summary>
public sealed record ShadowCandidate(string ExerciseId, int? Position, string? DiscardedBy = null, bool Evaluated = true);

/// <summary>What one side (current or alternative) decided for a gap. Only identifiers and counts: nothing about a person.</summary>
public sealed record ShadowDecision(
    string? SelectedExerciseId,
    DecisiveCriterion Decisive,
    IReadOnlyList<ShadowCandidate> Candidates,
    string ConfigurationId,
    string? Error = null,
    string? EngineVersion = null,
    string? RuleId = null)
{
    public bool Failed => Error is not null;
    public IReadOnlyList<string> Eligible => Candidates.Where(c => c.DiscardedBy is null).OrderBy(c => c.Position ?? int.MaxValue).ThenBy(c => c.ExerciseId, StringComparer.Ordinal).Select(c => c.ExerciseId).ToArray();
}

/// <summary>The gap both sides decided: where it is and under which conditions. The same for both sides, or the comparison is not valid.</summary>
public sealed record ShadowGap(string CaseName, int Week, int Session, int Place, string Pattern, string Goal, string Level, string Equipment, int Seed)
{
    /// <summary>A stable key: the same gap always has the same key, and two different gaps never share one.</summary>
    public string Key => string.Create(CultureInfo.InvariantCulture, $"{CaseName}|w{Week}|s{Session}|p{Place}|{Pattern}|{Goal}|{Level}|{Equipment}|seed{Seed}");
}

/// <summary>Exactly one per difference. A classification is a statement about HOW two decisions differ, never about whether the new one is better.</summary>
public enum DifferenceKind
{
    NoDifference,
    /// <summary>Reserved: assigned only when a candidate rule with an approved list of expected criteria exists. No code assigns it today.</summary>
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
    /// <summary>One side failed while running.</summary>
    TechnicalError,
    /// <summary>Different selection and no declared criterion that accounts for it. Kept as such on purpose.</summary>
    Unexplained,
    /// <summary>The two decisions were not produced under comparable conditions (another engine version, no configuration identified): nothing can be said about them.</summary>
    NotComparable,
    /// <summary>Decided by weekly variety (M-13). Added last so no earlier value changes.</summary>
    WeeklyVariety
}

/// <summary>How much attention a difference deserves. Structural, not scientific.</summary>
public enum DifferenceSeverity
{
    /// <summary>No difference, or a difference only the deterministic tie-break explains.</summary>
    Informational,
    /// <summary>The selection changed for a declared reason, or the result rests on unknown data.</summary>
    Relevant,
    /// <summary>The comparison cannot be trusted or the change has no declared reason: failures, invalid comparisons, unexplained differences, or a decision that contradicts its own candidate list.</summary>
    PotentiallyCritical
}

public enum Comparability
{
    Comparable,
    /// <summary>Something the comparison needs is missing from a decision (no selection with candidates, a selection outside the candidates…). The class is given, but it is provisional.</summary>
    Incomplete,
    NotComparable
}

/// <summary>Stable codes explaining why a comparison is incomplete or not comparable. Part of the report: changing a code changes its hash.</summary>
public static class ShadowNote
{
    public const string SelectionNotEligible = "selection-not-eligible";
    public const string NoSelectionWithCandidates = "no-selection-with-candidates";
    public const string SelectionWithoutCandidates = "selection-without-candidates";
    public const string UnevaluatedCandidates = "unevaluated-candidates";
    public const string EngineVersionMismatch = "engine-version-mismatch";
    public const string ConfigurationNotIdentified = "configuration-not-identified";
}

public sealed record ShadowDifference(
    ShadowGap Gap, DifferenceKind Kind, DecisiveCriterion Criterion, string? Current, string? Alternative,
    int CandidatesWhosePositionChanged, int EligibleCurrent, int EligibleAlternative, bool FirstCandidateChanged,
    DifferenceSeverity Severity = DifferenceSeverity.Informational,
    Comparability Comparability = Comparability.Comparable,
    IReadOnlyList<string>? Notes = null)
{
    public IReadOnlyList<string> NoteCodes => Notes ?? [];
}

public sealed record ShadowSummary(
    int Gaps, int Changed, int FirstCandidateChanged, int NotEvaluable, int Unexplained,
    int EligibleCandidates, int CandidatesWhosePositionChanged, int GapsWithFewCandidates, int GapsWithoutCandidate,
    IReadOnlyDictionary<DifferenceKind, int> ByKind,
    IReadOnlyDictionary<DifferenceSeverity, int>? BySeverity = null,
    int Incomplete = 0, int NotComparable = 0)
{
    public IReadOnlyDictionary<DifferenceSeverity, int> SeverityCounts => BySeverity ?? new Dictionary<DifferenceSeverity, int>();
}

public sealed record ShadowComparison(IReadOnlyList<ShadowDifference> Differences, ShadowSummary Summary)
{
    /// <summary>Deterministic text: equal inputs give the same bytes.</summary>
    public string ToText()
    {
        var s = Summary;
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture,
            $"gaps={s.Gaps} changed={s.Changed} firstCandidateChanged={s.FirstCandidateChanged} notEvaluable={s.NotEvaluable} unexplained={s.Unexplained} " +
            $"eligible={s.EligibleCandidates} positionChanged={s.CandidatesWhosePositionChanged} fewCandidates={s.GapsWithFewCandidates} noCandidate={s.GapsWithoutCandidate} " +
            $"incomplete={s.Incomplete} notComparable={s.NotComparable}\n");
        foreach (var kind in Enum.GetValues<DifferenceKind>())
            text.Append(CultureInfo.InvariantCulture, $"kind.{kind}={s.ByKind.GetValueOrDefault(kind)}\n");
        foreach (var severity in Enum.GetValues<DifferenceSeverity>())
            text.Append(CultureInfo.InvariantCulture, $"severity.{severity}={s.SeverityCounts.GetValueOrDefault(severity)}\n");
        foreach (var d in Differences.Where(d => d.Kind != DifferenceKind.NoDifference || d.Comparability != Comparability.Comparable))
            text.Append(CultureInfo.InvariantCulture,
                $"{d.Gap.Key}|{d.Kind}|{d.Severity}|{d.Comparability}|{d.Criterion}|{d.Current ?? "-"}|{d.Alternative ?? "-"}|{string.Join(',', d.NoteCodes)}\n");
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
    /// <summary>At or below this many eligible candidates a gap is reported as having few (descriptive threshold from the F1 baseline: three or fewer; not an acceptance limit).</summary>
    public const int FewCandidates = 3;

    public static ShadowDifference Classify(ShadowGap gap, ShadowDecision current, ShadowDecision alternative)
    {
        var eligibleCurrent = current.Eligible;
        var eligibleAlternative = alternative.Eligible;
        var positionChanged = PositionsChanged(eligibleCurrent, eligibleAlternative);
        var firstChanged = !string.Equals(eligibleCurrent.FirstOrDefault(), eligibleAlternative.FirstOrDefault(), StringComparison.Ordinal);

        var notes = new List<string>();
        var notComparable = false;
        if (string.IsNullOrWhiteSpace(current.ConfigurationId) || string.IsNullOrWhiteSpace(alternative.ConfigurationId))
        { notes.Add(ShadowNote.ConfigurationNotIdentified); notComparable = true; }
        if (current.EngineVersion is not null && alternative.EngineVersion is not null && current.EngineVersion != alternative.EngineVersion)
        { notes.Add(ShadowNote.EngineVersionMismatch); notComparable = true; }

        var incomplete = false;
        if (!current.Failed && !alternative.Failed)
        {
            foreach (var side in new[] { current, alternative })
            {
                var eligible = side.Eligible;
                if (side.SelectedExerciseId is null && eligible.Count > 0) { Add(notes, ShadowNote.NoSelectionWithCandidates); incomplete = true; }
                else if (side.SelectedExerciseId is not null && eligible.Count == 0) { Add(notes, ShadowNote.SelectionWithoutCandidates); incomplete = true; }
                else if (side.SelectedExerciseId is not null && !eligible.Contains(side.SelectedExerciseId, StringComparer.Ordinal)) { Add(notes, ShadowNote.SelectionNotEligible); incomplete = true; }
                if (side.Candidates.Any(c => !c.Evaluated)) Add(notes, ShadowNote.UnevaluatedCandidates);
            }
        }

        DifferenceKind kind;
        if (current.Failed || alternative.Failed) kind = DifferenceKind.TechnicalError;
        else if (notComparable) kind = DifferenceKind.NotComparable;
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
            DecisiveCriterion.WeeklyVariety => DifferenceKind.WeeklyVariety,
            _ => DifferenceKind.Unexplained
        };

        var comparability = kind is DifferenceKind.TechnicalError or DifferenceKind.NotComparable ? Comparability.NotComparable
            : incomplete ? Comparability.Incomplete : Comparability.Comparable;

        return new(gap, kind, alternative.Decisive, current.SelectedExerciseId, alternative.SelectedExerciseId,
            positionChanged, eligibleCurrent.Count, eligibleAlternative.Count, firstChanged,
            SeverityOf(kind, comparability), comparability, notes);
    }

    /// <summary>Structural severity. A tie-break-only change and no change are informational; any other declared change, and any dependence on unknown data, is relevant; failures, invalid comparisons, unexplained differences and decisions that contradict their own candidates are potentially critical.</summary>
    public static DifferenceSeverity SeverityOf(DifferenceKind kind, Comparability comparability)
    {
        if (comparability == Comparability.NotComparable) return DifferenceSeverity.PotentiallyCritical;
        if (kind == DifferenceKind.Unexplained) return DifferenceSeverity.PotentiallyCritical;
        if (comparability == Comparability.Incomplete) return DifferenceSeverity.PotentiallyCritical;
        return kind switch
        {
            DifferenceKind.NoDifference or DifferenceKind.TieBreak => DifferenceSeverity.Informational,
            _ => DifferenceSeverity.Relevant
        };
    }

    /// <summary>Compares every gap. The two lists must be parallel (same gap at the same index).</summary>
    public static ShadowComparison Compare(
        IReadOnlyList<(ShadowGap Gap, ShadowDecision Current, ShadowDecision Alternative)> pairs)
    {
        var differences = pairs.Select(p => Classify(p.Gap, p.Current, p.Alternative)).ToList();
        var valid = differences.Where(d => d.Comparability != Comparability.NotComparable).ToList();
        var byKind = Enum.GetValues<DifferenceKind>().ToDictionary(k => k, k => differences.Count(d => d.Kind == k));
        var bySeverity = Enum.GetValues<DifferenceSeverity>().ToDictionary(s => s, s => differences.Count(d => d.Severity == s));
        var summary = new ShadowSummary(
            differences.Count,
            valid.Count(d => d.Kind != DifferenceKind.NoDifference),
            valid.Count(d => d.FirstCandidateChanged),
            byKind[DifferenceKind.TechnicalError],
            byKind[DifferenceKind.Unexplained],
            valid.Sum(d => d.EligibleAlternative),
            valid.Sum(d => d.CandidatesWhosePositionChanged),
            valid.Count(d => d.EligibleCurrent is > 0 and <= FewCandidates),
            valid.Count(d => d.EligibleCurrent == 0 || d.EligibleAlternative == 0),
            byKind, bySeverity,
            differences.Count(d => d.Comparability == Comparability.Incomplete),
            byKind[DifferenceKind.NotComparable]);
        return new(differences, summary);
    }

    private static void Add(List<string> notes, string code) { if (!notes.Contains(code)) notes.Add(code); }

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
