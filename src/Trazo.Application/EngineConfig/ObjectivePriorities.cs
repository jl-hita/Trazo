using System.Globalization;

namespace Trazo.Application.EngineConfig;

// F9.1: the persistent, versioned, immutable form of the per-objective priority candidate (F5.7). It lives INSIDE the priority model content (a section that is
// absent from every earlier model, so their hashes do not move) and in a selection rule whose name is the rule version. Nothing here activates anything:
// publishing rows is not activating, and a snapshot that finds this content only builds the steering for the plan being generated.
//
// What is stored: the cells in the canonical text of the candidate set (tier or specificity, evidence basis, confidence, rationale key; unknown is the explicit
// NotEvaluated, never a missing line or a zero), the identity of the set, the rule version, and the three hashes that tie it to what it was validated against:
// the cell text itself, the contribution set whose primary pairs it classifies, and the catalog (exercise ids and movement patterns). No cell carries a number.

/// <summary>The objective-priority section of a priority model.</summary>
public sealed record ObjectivePriorityContent(string SetId, string RuleVersion, string SetHash, string ContributionSetHash, string CatalogHash, string Cells)
{
    public string ToCanonicalJson() => EngineCanonical.Object([
        new("catalogHash", EngineCanonical.Quote(CatalogHash)), new("cells", EngineCanonical.Quote(Cells)),
        new("contributionSetHash", EngineCanonical.Quote(ContributionSetHash)), new("ruleVersion", EngineCanonical.Quote(RuleVersion)),
        new("setHash", EngineCanonical.Quote(SetHash)), new("setId", EngineCanonical.Quote(SetId))]);

    /// <summary>The set the stored text describes. Throws <see cref="FormatException"/> on a line that is not exactly the documented format.</summary>
    public PriorityCandidateSet ParseCells() => PriorityCandidateText.Parse(Cells);
}

/// <summary>The one inverse of <see cref="PriorityCandidateSet.ToCanonicalText"/>. It accepts nothing the writer would not write.</summary>
public static class PriorityCandidateText
{
    public static PriorityCandidateSet Parse(string text)
    {
        var lines = text.Split('\n');
        if (lines.Length < 2 || !lines[0].StartsWith("set=", StringComparison.Ordinal) || !lines[1].StartsWith("rule=", StringComparison.Ordinal))
            throw new FormatException("The candidate text must begin with its set and rule lines.");
        var hypertrophy = new List<HypertrophyCell>();
        var lifts = new List<LiftCell>();
        foreach (var line in lines.Skip(2))
        {
            var f = line.Split('|');
            if (f[0] == "h" && f.Length == 7)
                hypertrophy.Add(new(f[1], f[2], Enum.Parse<HypertrophyTier>(f[3]), Enum.Parse<EvidenceBasis>(f[4]), Enum.Parse<CellConfidence>(f[5]), f[6]));
            else if (f[0] == "l" && f.Length == 8)
                lifts.Add(new(f[1], f[2], Enum.Parse<LiftSpecificityLevel>(f[3]), (TransferPaths)int.Parse(f[4], CultureInfo.InvariantCulture), Enum.Parse<EvidenceBasis>(f[5]), Enum.Parse<CellConfidence>(f[6]), f[7]));
            else throw new FormatException($"Unrecognised candidate line: {line}");
        }
        return new PriorityCandidateSet(hypertrophy, lifts);
    }
}

/// <summary>
/// One row of the catalog as the candidate sees it: the movement pattern, whether the exercise can be selected (only those are classified) and the seed version of the row,
/// which is the content version of the entry (it moves when the entry is revised) and never a date.
/// </summary>
public sealed record CatalogEntry(string Pattern, bool Active, int SeedVersion = 0);

/// <summary>
/// The identity of the catalog a candidate was classified against: the id, movement pattern, active flag and seed (content) version of every row, in ordinal order. It never
/// contains a time: the catalog version a plan stamps on its exercises is "seed version-minute of the last update", and the minute is PROVENANCE (when this database was
/// seeded), different in two databases with identical content, so it can neither identify a catalog nor be allowed to hide a difference between two of them. The primary groups are NOT
/// part of it: they come from the contribution set the configuration carries, whose own hash is stored beside it, so the two identities never overlap. An exercise that
/// becomes active, or changes pattern, after the candidate was published is therefore a different catalog: it has no cell, and the candidate is refused, never guessed.
/// </summary>
public static class ObjectiveCatalogIdentity
{
    public static string Of(IReadOnlyDictionary<string, CatalogEntry> catalog) =>
        EngineCanonical.Sha256Hex(string.Join('\n', catalog.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => $"{e.Key}|{e.Value.Pattern}|{(e.Value.Active ? 1 : 0)}|{e.Value.SeedVersion}")));
}

/// <summary>What a published candidate configuration is made of, before it is written anywhere.</summary>
public sealed record ObjectiveCandidateBuild(PriorityModelContent Model, SelectionRuleContent Rule, PriorityCandidateSet Set, IReadOnlyList<ConfigIssue> Issues)
{
    public bool Valid => Issues.Count == 0;
}

public static class ObjectiveCandidateBuilder
{
    /// <summary>The names of the rules this build of the engine can apply. Anything else is refused when a configuration is resolved, never ignored.</summary>
    public static readonly IReadOnlyList<string> KnownRules = [SelectionRuleContent.LegacyName, PriorityCandidateRules.RuleVersion];

    /// <summary>
    /// Builds the model and the rule of the candidate from what the configuration it extends already carries. The legacy priorities and specificities of
    /// <paramref name="parent"/> are copied unchanged: an F9 model changes what ranks the exercises of a hole, never what the catalog columns say.
    /// </summary>
    public static ObjectiveCandidateBuild Build(
        PriorityModelContent parent, ContributionSetContent contributions, IReadOnlyDictionary<string, CatalogEntry> catalog, string engineVersion)
    {
        var active = ActivePatterns(catalog);
        var primaryGroups = contributions.Exercises.Where(e => active.ContainsKey(e.Key)).ToDictionary(
            e => e.Key, e => (IReadOnlyList<string>)e.Value.Where(v => v.Value == 1m).Select(v => v.Key).OrderBy(g => g, StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        var set = new PriorityCandidateSet(PriorityCandidateData.HypertrophyCells(primaryGroups), PriorityCandidateData.LiftCells(active));
        var content = new ObjectivePriorityContent(
            PriorityCandidateSet.SetId, PriorityCandidateRules.RuleVersion, set.Hash(), contributions.Hash(), ObjectiveCatalogIdentity.Of(catalog), set.ToCanonicalText());
        var model = parent with { Objective = content };
        var rule = new SelectionRuleContent(PriorityCandidateRules.RuleVersion, engineVersion, new Dictionary<string, string>
        {
            ["setId"] = content.SetId, ["setHash"] = content.SetHash, ["tieBreak"] = "seed-hash-then-id", ["hierarchy"] = "strict"
        });
        return new ObjectiveCandidateBuild(model, rule, set, EngineConfigValidator.ObjectivePriorities(model, contributions, catalog, rule));
    }

    /// <summary>The exercises that can be selected, with their pattern: the only ones the candidate classifies.</summary>
    public static IReadOnlyDictionary<string, string> ActivePatterns(IReadOnlyDictionary<string, CatalogEntry> catalog) =>
        catalog.Where(e => e.Value.Active).ToDictionary(e => e.Key, e => e.Value.Pattern, StringComparer.Ordinal);
}
