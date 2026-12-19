using System.Globalization;
using System.Text;

namespace Trazo.Application.EngineConfig;

// F5.2 and F5.3: the decision port and the offline runner. Contracts and orchestration only: no selection rule lives here (a rule
// is whatever implements ISelectionDecider), nothing reads a database or a clock, nothing is written anywhere and the runner is
// not connected to plan generation. The candidates are obtained once, by a source, and handed identically to both deciders,
// so a difference can only come from the deciders.

/// <summary>A candidate as obtained, before any decision: what is known about it. <paramref name="Evaluated"/> false = its data is unknown (not zero).</summary>
public sealed record ShadowCandidateFact(string ExerciseId, bool Evaluated = true, string? DiscardedBy = null);

/// <summary>Obtains the candidates of a gap (hard filters included). Pure: the same gap gives the same facts, and it never decides.</summary>
public interface IShadowCandidateSource
{
    IReadOnlyList<ShadowCandidateFact> GetCandidates(ShadowGap gap);
}

/// <summary>
/// Decides one gap from the candidates it is given. Pure and deterministic: no writes, no clock, no randomness other than a seed carried by
/// the gap. It names the configuration and the engine version it runs under, so that every report says what was compared.
/// </summary>
public interface IShadowDecider
{
    string RuleId { get; }
    string ConfigurationId { get; }
    string EngineVersion { get; }
    ShadowDecision Decide(ShadowGap gap, IReadOnlyList<ShadowCandidateFact> candidates);
}

/// <summary>Replays decisions that were produced elsewhere and exported (a file, a golden), keyed by gap. It contains no rule: a gap without a record is reported, never invented.</summary>
public sealed class RecordedDecisions(string ruleId, string configurationId, string engineVersion, IEnumerable<(ShadowGap Gap, ShadowDecision Decision)> records) : IShadowDecider
{
    private readonly Dictionary<string, ShadowDecision> byKey = records.ToDictionary(r => r.Gap.Key, r => r.Decision, StringComparer.Ordinal);
    public string RuleId => ruleId;
    public string ConfigurationId => configurationId;
    public string EngineVersion => engineVersion;

    public ShadowDecision Decide(ShadowGap gap, IReadOnlyList<ShadowCandidateFact> candidates) =>
        byKey.TryGetValue(gap.Key, out var decision)
            ? decision with { ConfigurationId = configurationId, EngineVersion = engineVersion, RuleId = ruleId }
            : new(null, DecisiveCriterion.Undeclared, [], configurationId, "no-recorded-decision", engineVersion, ruleId);
}

public static class ShadowCandidates
{
    /// <summary>Turns the facts into the candidates of a decision: the eligible ones take the positions of <paramref name="order"/>, the discarded ones keep their reason. An eligible fact missing from the order is left without position (it sorts last), never dropped.</summary>
    public static IReadOnlyList<ShadowCandidate> FromFacts(IReadOnlyList<ShadowCandidateFact> facts, IReadOnlyList<string> order)
    {
        var position = order.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i, StringComparer.Ordinal);
        return facts.Select(f => f.DiscardedBy is not null
            ? new ShadowCandidate(f.ExerciseId, null, f.DiscardedBy, f.Evaluated)
            : new ShadowCandidate(f.ExerciseId, position.TryGetValue(f.ExerciseId, out var i) ? i : null, null, f.Evaluated)).ToArray();
    }
}

public enum ShadowIssueKind
{
    /// <summary>The run itself is not valid (no gaps, duplicated gaps, the two sides are the same rule under the same configuration).</summary>
    InvalidComparison,
    /// <summary>A decider threw: that gap is reported as a technical error and the run goes on.</summary>
    DeciderFailed,
    /// <summary>The source threw for a gap: nothing can be compared there.</summary>
    SourceFailed,
    /// <summary>Candidates whose data is unknown were handed to the deciders.</summary>
    IncompleteInput
}

public sealed record ShadowIssue(ShadowIssueKind Kind, string Where, string Detail);

public sealed record ShadowRunDefinition(
    string RunId, IReadOnlyList<ShadowGap> Gaps, IShadowCandidateSource Source, IShadowDecider Current, IShadowDecider Alternative);

/// <summary>What a run compared, so that it can be repeated: the run, both sides (rule, configuration, engine version) and a hash of every input handed to them.</summary>
public sealed record ShadowRunIdentity(
    string RunId, string CurrentRule, string CurrentConfiguration, string CurrentEngine,
    string AlternativeRule, string AlternativeConfiguration, string AlternativeEngine, int Gaps, string InputHash);

public sealed record ShadowRunResult(ShadowRunIdentity Identity, ShadowComparison Comparison, IReadOnlyList<ShadowIssue> Issues)
{
    /// <summary>A run is valid when no invalid-comparison issue was raised. A valid run can still contain differences, errors and unknown data.</summary>
    public bool Valid => Issues.All(i => i.Kind != ShadowIssueKind.InvalidComparison);

    /// <summary>Deterministic text: identity, issues and comparison. Equal inputs give the same bytes.</summary>
    public string ToText()
    {
        var i = Identity;
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"run={i.RunId} gaps={i.Gaps} valid={Valid}\n");
        text.Append(CultureInfo.InvariantCulture, $"current={i.CurrentRule}@{i.CurrentConfiguration}/engine {i.CurrentEngine}\n");
        text.Append(CultureInfo.InvariantCulture, $"alternative={i.AlternativeRule}@{i.AlternativeConfiguration}/engine {i.AlternativeEngine}\n");
        text.Append(CultureInfo.InvariantCulture, $"input={i.InputHash}\n");
        foreach (var issue in Issues) text.Append(CultureInfo.InvariantCulture, $"issue.{issue.Kind}|{issue.Where}|{issue.Detail}\n");
        text.Append(Comparison.ToText());
        return text.ToString();
    }

    public string Hash() => EngineCanonical.Sha256Hex(ToText());
}

/// <summary>
/// Runs two deciders over the same gaps and the same candidates and classifies every difference. It is the offline tool of stage F5:
/// it is not given a plan, a user or a database, and it keeps nothing. Gaps are processed in the order of their key, so the order of the input is irrelevant.
/// </summary>
public static class ShadowRunner
{
    public static ShadowRunResult Run(ShadowRunDefinition definition)
    {
        var issues = new List<ShadowIssue>();
        var ordered = definition.Gaps.OrderBy(g => g.Key, StringComparer.Ordinal).ToList();

        if (ordered.Count == 0) issues.Add(new(ShadowIssueKind.InvalidComparison, "run", "no-gaps"));
        foreach (var duplicate in ordered.GroupBy(g => g.Key, StringComparer.Ordinal).Where(g => g.Count() > 1))
            issues.Add(new(ShadowIssueKind.InvalidComparison, duplicate.Key, "duplicated-gap"));
        var unique = ordered.GroupBy(g => g.Key, StringComparer.Ordinal).Select(g => g.First()).ToList();
        if (definition.Current.RuleId == definition.Alternative.RuleId && definition.Current.ConfigurationId == definition.Alternative.ConfigurationId)
            issues.Add(new(ShadowIssueKind.InvalidComparison, "run", "same-rule-and-configuration"));

        var input = new StringBuilder();
        var pairs = new List<(ShadowGap, ShadowDecision, ShadowDecision)>();
        foreach (var gap in unique)
        {
            IReadOnlyList<ShadowCandidateFact> facts;
            try { facts = definition.Source.GetCandidates(gap).OrderBy(f => f.ExerciseId, StringComparer.Ordinal).ToArray(); }
            catch (Exception exception)
            {
                issues.Add(new(ShadowIssueKind.SourceFailed, gap.Key, exception.GetType().Name));
                var failed = Failed(definition.Current, "source-failed");
                pairs.Add((gap, failed, Failed(definition.Alternative, "source-failed")));
                input.Append(gap.Key).Append("|source-failed\n");
                continue;
            }

            input.Append(gap.Key).Append('|');
            foreach (var f in facts) input.Append(f.ExerciseId).Append(f.Evaluated ? '+' : '?').Append(f.DiscardedBy ?? "").Append(';');
            input.Append('\n');
            if (facts.Any(f => !f.Evaluated))
                issues.Add(new(ShadowIssueKind.IncompleteInput, gap.Key, string.Join(',', facts.Where(f => !f.Evaluated).Select(f => f.ExerciseId))));

            pairs.Add((gap, Decide(definition.Current, gap, facts, issues), Decide(definition.Alternative, gap, facts, issues)));
        }

        var identity = new ShadowRunIdentity(definition.RunId,
            definition.Current.RuleId, definition.Current.ConfigurationId, definition.Current.EngineVersion,
            definition.Alternative.RuleId, definition.Alternative.ConfigurationId, definition.Alternative.EngineVersion,
            unique.Count, EngineCanonical.Sha256Hex(input.ToString()));
        return new(identity, ShadowComparer.Compare(pairs), issues);
    }

    private static ShadowDecision Decide(IShadowDecider decider, ShadowGap gap, IReadOnlyList<ShadowCandidateFact> facts, List<ShadowIssue> issues)
    {
        try
        {
            var decision = decider.Decide(gap, facts);
            // The deciders say who they are once; a decision that says something else about itself is corrected to what the run declares.
            return decision with { ConfigurationId = decider.ConfigurationId, EngineVersion = decider.EngineVersion, RuleId = decider.RuleId };
        }
        catch (Exception exception)
        {
            issues.Add(new(ShadowIssueKind.DeciderFailed, $"{gap.Key}|{decider.RuleId}", exception.GetType().Name));
            return Failed(decider, exception.GetType().Name);
        }
    }

    private static ShadowDecision Failed(IShadowDecider decider, string error) =>
        new(null, DecisiveCriterion.Undeclared, [], decider.ConfigurationId, error, decider.EngineVersion, decider.RuleId);
}
