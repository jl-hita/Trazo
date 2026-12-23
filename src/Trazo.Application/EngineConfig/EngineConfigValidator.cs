using Trazo.Training;

namespace Trazo.Application.EngineConfig;

public sealed record ConfigIssue(string Code, string Message);

/// <summary>A line of the activation log as the validators and the resolver see it.</summary>
public sealed record ActivationRecord(long Id, string ActivationId, int ConfigId, string Scope, DateTimeOffset ActivatedAt, bool Shadow);

/// <summary>What a configuration may be activated for in the current stage; anything else is refused.</summary>
public sealed record EngineConfigPolicy(IReadOnlySet<string> Scopes, IReadOnlySet<string> ChangeKinds)
{
    /// <summary>Stage F3: only the legacy configuration, globally (decision D-I1, precision P2).</summary>
    public static EngineConfigPolicy F3 { get; } = new(new HashSet<string> { "global" }, new HashSet<string> { "legacy" });
    public static EngineConfigPolicy Unrestricted { get; } =
        new(new HashSet<string> { "global", "hypertrophy", "strength" }, new HashSet<string>(EngineConfigManifest.ChangeKinds));
}

/// <summary>
/// The rules the stored configuration must meet (codes V-C, V-P and V-E of the design). Pure: no database, no clock. Evidence
/// and review fields are not part of the content in this stage, so their rules (V-C05..C12, V-C14/15, V-P06..P18) have no counterpart yet.
/// </summary>
public static class EngineConfigValidator
{
    private static readonly HashSet<string> Groups = Enum.GetNames<TrainingMuscleGroup>().ToHashSet(StringComparer.Ordinal);
    private static readonly HashSet<string> Specificities = Enum.GetNames<LiftSpecificity>().ToHashSet(StringComparer.Ordinal);
    private static readonly decimal[] Scale = [0m, 0.5m, 1m];

    /// <param name="catalogIds">Every exercise of the catalog; null skips the reference check.</param>
    /// <param name="activeIds">The active ones, which must have a row; null skips that check.</param>
    /// <param name="parent">The previous set: none of its rows may disappear (absence is not zero).</param>
    public static IReadOnlyList<ConfigIssue> ContributionSet(
        string contentJson, string? storedHash, IReadOnlySet<string>? catalogIds, IReadOnlySet<string>? activeIds, ContributionSetContent? parent = null)
    {
        var issues = new List<ConfigIssue>();
        var content = ContributionSetContent.Parse(contentJson, out var duplicates);
        issues.AddRange(duplicates.Select(d => new ConfigIssue("V-C01", $"duplicated {d}")));
        foreach (var (exercise, values) in content.Exercises)
        {
            if (catalogIds is not null && !catalogIds.Contains(exercise)) issues.Add(new("V-C02", $"unknown exercise {exercise}"));
            foreach (var (group, value) in values)
            {
                if (!Groups.Contains(group)) issues.Add(new("V-C03", $"unknown group {group} in {exercise}"));
                if (!Scale.Contains(value)) issues.Add(new("V-C04", $"value {value} outside the scale in {exercise}/{group}"));
            }
        }
        if (activeIds is not null)
            issues.AddRange(activeIds.Where(id => !content.Exercises.TryGetValue(id, out var v) || v.Count == 0)
                .Order(StringComparer.Ordinal).Select(id => new ConfigIssue("V-C13", $"active exercise without rows: {id}")));
        if (parent is not null)
            foreach (var (exercise, values) in parent.Exercises)
                foreach (var group in values.Keys)
                    if (!content.Exercises.TryGetValue(exercise, out var now) || !now.ContainsKey(group))
                        issues.Add(new("V-C16", $"row of the previous set disappeared: {exercise}/{group} (absence is not zero)"));
        if (storedHash is not null && storedHash != EngineCanonical.Sha256Hex(contentJson))
            issues.Add(new("V-C17", "the stored hash does not match the content"));
        return issues;
    }

    public static IReadOnlyList<ConfigIssue> PriorityModel(string contentJson, string? storedHash, IReadOnlySet<string>? catalogIds)
    {
        var issues = new List<ConfigIssue>();
        if (contentJson.Contains("fatigueCost", StringComparison.OrdinalIgnoreCase))
            issues.Add(new("V-P01", "fatigueCost belongs to the recovery model, not to the priority model"));
        var content = PriorityModelContent.Parse(contentJson);
        foreach (var (exercise, priority) in content.LegacyPriority)
        {
            if (catalogIds is not null && !catalogIds.Contains(exercise)) issues.Add(new("V-P03", $"unknown exercise {exercise}"));
            if (priority is < 0 or > 100) issues.Add(new("V-P20", $"legacy priority {priority} outside 0..100 in {exercise}"));
        }
        foreach (var (exercise, specificity) in content.LiftSpecificity)
        {
            if (catalogIds is not null && !catalogIds.Contains(exercise)) issues.Add(new("V-P03", $"unknown exercise {exercise}"));
            if (!Specificities.Contains(specificity)) issues.Add(new("V-P11", $"specificity {specificity} not allowed in {exercise}"));
        }
        if (storedHash is not null && storedHash != EngineCanonical.Sha256Hex(contentJson))
            issues.Add(new("V-P21", "the stored hash does not match the content"));
        return issues;
    }

    /// <param name="contributionSets">Versions that exist, with the hash they were stored with.</param>
    public static IReadOnlyList<ConfigIssue> Manifest(
        EngineConfigManifest manifest, string? storedHash, IReadOnlySet<int> contributionSets, IReadOnlySet<int> priorityModels,
        IReadOnlySet<int> selectionRules, EngineConfigManifest? parent = null, IReadOnlyDictionary<int, string>? setHashes = null)
    {
        var issues = new List<ConfigIssue>();
        if (manifest.ContributionSet < 0) issues.Add(new("V-E01", "contributionSet is required"));
        if (manifest.PriorityModel < 0) issues.Add(new("V-E01", "priorityModel is required"));
        if (manifest.SelectionRule < 0) issues.Add(new("V-E01", "selectionRule is required"));
        if (manifest.ContributionSet >= 0 && !contributionSets.Contains(manifest.ContributionSet)) issues.Add(new("V-E02", $"contributionSet={manifest.ContributionSet} does not exist"));
        if (manifest.PriorityModel >= 0 && !priorityModels.Contains(manifest.PriorityModel)) issues.Add(new("V-E02", $"priorityModel={manifest.PriorityModel} does not exist"));
        if (manifest.SelectionRule >= 0 && !selectionRules.Contains(manifest.SelectionRule)) issues.Add(new("V-E02", $"selectionRule={manifest.SelectionRule} does not exist"));
        if (storedHash is not null && storedHash != manifest.Hash()) issues.Add(new("V-E04", "configHash does not match the manifest"));
        if (!EngineConfigManifest.ChangeKinds.Contains(manifest.ChangeKind)) issues.Add(new("V-E05", $"changeKind {manifest.ChangeKind} is not one of the four kinds"));
        if (parent is not null)
        {
            var coefficients = parent.ContributionSet != manifest.ContributionSet;
            var priorities = parent.PriorityModel != manifest.PriorityModel;
            var selection = parent.SelectionRule != manifest.SelectionRule;
            if (coefficients && (priorities || selection))
                issues.Add(new("V-E05", "a manifest cannot change coefficients and priorities or selection rules at the same time"));
            var expected = coefficients ? "coefficients" : priorities ? "priorities" : selection ? "selection" : null;
            if (expected is not null && manifest.ChangeKind != expected && !(coefficients && (priorities || selection)))
                issues.Add(new("V-E05", $"changeKind is {manifest.ChangeKind} but the manifest changes {expected}"));
        }
        return issues;
    }

    /// <summary>The log as it is now, against the log as it was (append-only) and the policy of the stage.</summary>
    public static IReadOnlyList<ConfigIssue> ActivationLog(
        IReadOnlyList<ActivationRecord> log, IReadOnlyList<ActivationRecord>? previous, IReadOnlySet<int> knownConfigIds,
        EngineConfigPolicy policy, IReadOnlyDictionary<int, string>? changeKindOfConfig = null, IReadOnlyDictionary<int, int>? contributionSetOfConfig = null)
    {
        var issues = new List<ConfigIssue>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var lastOfScope = new Dictionary<string, ActivationRecord>(StringComparer.Ordinal);
        foreach (var line in log)
        {
            if (!knownConfigIds.Contains(line.ConfigId)) issues.Add(new("V-E06", $"{line.ActivationId}: configId {line.ConfigId} does not exist"));
            if (!ids.Add(line.ActivationId)) issues.Add(new("V-E09", $"duplicated activationId {line.ActivationId}"));
            if (lastOfScope.TryGetValue(line.Scope, out var before) && line.ActivatedAt < before.ActivatedAt)
                issues.Add(new("V-E07", $"activations out of order in scope {line.Scope}: {line.ActivationId}"));
            // V-E12 (F9): moving from one line to the next in a scope may change the contribution set only if the new configuration says it changes coefficients.
            // Activating a priority model or a selection rule never moves the muscle model, whatever the manifests say, and a step that moves it is not combined with them.
            if (!line.Shadow && contributionSetOfConfig is not null && lastOfScope.TryGetValue(line.Scope, out var previousLine) && !previousLine.Shadow
                && contributionSetOfConfig.TryGetValue(previousLine.ConfigId, out var setBefore) && contributionSetOfConfig.TryGetValue(line.ConfigId, out var setAfter) && setBefore != setAfter
                && !(changeKindOfConfig is not null && changeKindOfConfig.TryGetValue(line.ConfigId, out var kindOfNew) && kindOfNew == "coefficients"))
                issues.Add(new("V-E12", $"{line.ActivationId}: the contribution set changes from {setBefore} to {setAfter} in an activation that is not a coefficients change"));
            lastOfScope[line.Scope] = line;
            if (!policy.Scopes.Contains(line.Scope)) issues.Add(new("V-E11", $"{line.ActivationId}: scope {line.Scope} is not allowed in this stage"));
            if (changeKindOfConfig is not null && changeKindOfConfig.TryGetValue(line.ConfigId, out var kind) && !policy.ChangeKinds.Contains(kind))
                issues.Add(new("V-E11", $"{line.ActivationId}: a {kind} configuration cannot be activated in this stage"));
        }
        if (previous is not null)
        {
            var prefix = log.Take(previous.Count).ToList();
            if (prefix.Count != previous.Count || !prefix.SequenceEqual(previous))
                issues.Add(new("V-E10", "the activation log is not append-only: a previous line was changed or removed"));
        }
        return issues;
    }
}
