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
    /// <summary>
    /// F9: the legacy configuration and configurations that change priorities and selection rule, globally. Coefficients stay out: a coefficients change is another
    /// step with its own validation (F12) and no stage of F9 can activate one. A catalog addition (new exercises only, existing values untouched) is the one exception and is proven on the content.
    /// </summary>
    public static EngineConfigPolicy F9 { get; } = new(new HashSet<string> { "global" }, new HashSet<string> { "legacy", "priorities", EngineConfigManifest.CatalogAdditionKind });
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
    /// <summary>
    /// F12.1 (contract in docs/muscle-contribution-scale.md): a contribution is 0.0 to 1.0 in steps of 0.1. The legacy values (0, 0.5, 1) are on that scale, so the sealed set 1 still
    /// validates unchanged. This validator never decides WHICH value a relation gets; it only refuses a value that is not on the scale. Which sets may be published or activated is a
    /// separate decision (the policy of the stage allows no coefficients change yet).
    /// </summary>
    public static bool OnContributionScale(decimal value) => MuscleContribution.OnScale(value);

    /// <param name="catalogIds">Every exercise of the catalog; null skips the reference check.</param>
    /// <param name="activeIds">The active ones, which must have a row; null skips that check.</param>
    /// <param name="parent">The previous set: none of its rows may disappear (absence is not zero).</param>
    public static IReadOnlyList<ConfigIssue> ContributionSet(
        string contentJson, string? storedHash, IReadOnlySet<string>? catalogIds, IReadOnlySet<string>? activeIds, ContributionSetContent? parent = null)
    {
        var issues = new List<ConfigIssue>();
        ContributionSetContent content; IReadOnlyList<string> duplicates;
        try { content = ContributionSetContent.Parse(contentJson, out duplicates); }
        catch (ContributionContentException e) { return [new("V-C18", e.Message)]; }
        issues.AddRange(duplicates.Select(d => new ConfigIssue("V-C01", $"duplicated {d}")));
        foreach (var (exercise, values) in content.Exercises)
        {
            if (catalogIds is not null && !catalogIds.Contains(exercise)) issues.Add(new("V-C02", $"unknown exercise {exercise}"));
            foreach (var (group, value) in values)
            {
                if (!Groups.Contains(group)) issues.Add(new("V-C03", $"unknown group {group} in {exercise}"));
                if (MuscleContribution.Refusal(value) is { } why) issues.Add(new("V-C04", $"value {value.ToString(System.Globalization.CultureInfo.InvariantCulture)} outside the scale in {exercise}/{group}: {why}"));
            }
        }
        foreach (var (exercise, declared) in content.States ?? new Dictionary<string, IReadOnlyDictionary<string, ContributionDeclaration>>())
        {
            if (catalogIds is not null && !catalogIds.Contains(exercise)) issues.Add(new("V-C02", $"unknown exercise {exercise} in the states"));
            foreach (var group in declared.Keys)
            {
                if (!Groups.Contains(group)) issues.Add(new("V-C03", $"unknown group {group} in the states of {exercise}"));
                // A number and a declaration for the same muscle say two things about it: the set is refused, nothing is chosen between them.
                if (content.Exercises.TryGetValue(exercise, out var numbers) && numbers.ContainsKey(group))
                    issues.Add(new("V-C19", $"{exercise}/{group} has a number and a declaration"));
            }
        }
        if (activeIds is not null)
            issues.AddRange(activeIds.Where(id => !content.Knows(id) || ((!content.Exercises.TryGetValue(id, out var v) || v.Count == 0) && !(content.States?.TryGetValue(id, out var declaredHere) == true && declaredHere.Count > 0)))
                .Order(StringComparer.Ordinal).Select(id => new ConfigIssue("V-C13", $"active exercise without rows: {id}")));
        if (parent is not null)
            foreach (var (exercise, values) in parent.Exercises)
                foreach (var group in values.Keys)
                    // A number that is replaced by a declaration is a change somebody made on purpose (the row is still there, now without a number); a row that is simply gone is not.
                    if ((!content.Exercises.TryGetValue(exercise, out var now) || !now.ContainsKey(group))
                        && !(content.States?.TryGetValue(exercise, out var nowStates) == true && nowStates.ContainsKey(group)))
                        issues.Add(new("V-C16", $"row of the previous set disappeared: {exercise}/{group} (absence is not zero)"));
        if (parent?.States is not null)
            foreach (var (exercise, declared) in parent.States)
                foreach (var group in declared.Keys)
                    if (!(content.States?.TryGetValue(exercise, out var nowDeclared) == true && nowDeclared.ContainsKey(group))
                        && !(content.Exercises.TryGetValue(exercise, out var nowNumbers) && nowNumbers.ContainsKey(group)))
                        issues.Add(new("V-C21", $"declaration of the previous set disappeared: {exercise}/{group} (absence is not a declaration)"));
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

    /// <summary>
    /// F9.1: the rules an objective-priority model and its selection rule must meet (V-O codes). Pure. A model without the section has nothing to check here;
    /// a rule that names the candidate needs the section, and a section needs its rule: the pair travels together or not at all.
    /// </summary>
    public static IReadOnlyList<ConfigIssue> ObjectivePriorities(
        PriorityModelContent model, ContributionSetContent contributions, IReadOnlyDictionary<string, CatalogEntry> catalog, SelectionRuleContent rule)
    {
        var issues = new List<ConfigIssue>();
        var section = model.Objective;
        if (section is null)
        {
            if (rule.Rule != SelectionRuleContent.LegacyName) issues.Add(new("V-O01", $"the rule {rule.Rule} needs an objective-priority section and the model has none"));
            return issues;
        }
        if (rule.Rule != section.RuleVersion) issues.Add(new("V-O01", $"the rule is {rule.Rule} and the section was written for {section.RuleVersion}"));
        if (!ObjectiveCandidateBuilder.KnownRules.Contains(section.RuleVersion, StringComparer.Ordinal) || section.RuleVersion == SelectionRuleContent.LegacyName)
            issues.Add(new("V-O01", $"the rule version {section.RuleVersion} is not one this engine can apply"));
        if (section.SetId != PriorityCandidateSet.SetId) issues.Add(new("V-O01", $"the set {section.SetId} is not one this engine knows"));
        if (!rule.Parameters.TryGetValue("setHash", out var ruleSetHash) || ruleSetHash != section.SetHash)
            issues.Add(new("V-O07", "the rule does not name the hash of the set it applies"));

        PriorityCandidateSet set;
        try { set = section.ParseCells(); }
        catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
        {
            issues.Add(new("V-O02", $"the cells cannot be read: {exception.Message}"));
            return issues;
        }
        if (set.Hash() != section.SetHash || EngineCanonical.Sha256Hex(section.Cells) != section.SetHash)
            issues.Add(new("V-O03", "the cells do not match the hash of the set"));
        if (contributions.Hash() != section.ContributionSetHash)
            issues.Add(new("V-O04", "the set was classified against another contribution set than the one the configuration carries"));
        if (ObjectiveCatalogIdentity.Of(catalog) != section.CatalogHash)
            issues.Add(new("V-O05", "the catalog is not the one the set was classified against"));
        var patternOf = ObjectiveCandidateBuilder.ActivePatterns(catalog);
        IReadOnlyDictionary<string, IReadOnlyList<string>> primaryOf;
        try { primaryOf = PrimaryMuscleRole.OfCatalog(contributions, catalog); }
        catch (InvalidOperationException exception) { issues.Add(new("V-O09", exception.Message)); return issues; }
        issues.AddRange(PrimaryMuscleRole.Consistency(contributions, catalog).Select(p => new ConfigIssue("V-O10", p)));
        var primary = primaryOf.Where(e => patternOf.ContainsKey(e.Key)).SelectMany(e => e.Value.Select(g => (e.Key, g))).ToArray();
        issues.AddRange(PriorityCandidateValidator.Validate(set, primary, patternOf.Keys.ToArray(), patternOf).Select(p => new ConfigIssue("V-O06", p)));
        return issues;
    }

    /// <summary>F9.1 (V-O08): a model that adds the objective section must carry the legacy priorities and specificities of its parent unchanged.</summary>
    public static IReadOnlyList<ConfigIssue> ObjectiveModelKeepsParent(PriorityModelContent parent, PriorityModelContent model)
    {
        var issues = new List<ConfigIssue>();
        foreach (var (id, priority) in parent.LegacyPriority)
            if (!model.LegacyPriority.TryGetValue(id, out var now) || now != priority) issues.Add(new("V-O08", $"legacy priority of {id} differs from the parent's"));
        foreach (var id in model.LegacyPriority.Keys.Except(parent.LegacyPriority.Keys)) issues.Add(new("V-O08", $"legacy priority of {id} is not in the parent"));
        foreach (var (id, specificity) in parent.LiftSpecificity)
            if (!model.LiftSpecificity.TryGetValue(id, out var now) || now != specificity) issues.Add(new("V-O08", $"lift specificity of {id} differs from the parent's"));
        foreach (var id in model.LiftSpecificity.Keys.Except(parent.LiftSpecificity.Keys)) issues.Add(new("V-O08", $"lift specificity of {id} is not in the parent"));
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
        if (!EngineConfigManifest.ChangeKinds.Contains(manifest.ChangeKind)) issues.Add(new("V-E05", $"changeKind {manifest.ChangeKind} is not one of the five kinds"));
        if (parent is not null)
        {
            var coefficients = parent.ContributionSet != manifest.ContributionSet;
            var priorities = parent.PriorityModel != manifest.PriorityModel;
            var selection = parent.SelectionRule != manifest.SelectionRule;
            if (manifest.ChangeKind == EngineConfigManifest.CatalogAdditionKind)
            {
                // The strict exception: it moves the set and the model together (a new exercise needs both) and never the selection rule. That nothing EXISTING changed is not
                // decidable from a manifest: it is proven on the content by CatalogAdditionValidator before the configuration is published or activated.
                if (!coefficients || !priorities || selection)
                    issues.Add(new("V-E05", "a catalog addition changes the contribution set and the priority model, and never the selection rule"));
            }
            else
            {
                if (coefficients && (priorities || selection))
                    issues.Add(new("V-E05", "a manifest cannot change coefficients and priorities or selection rules at the same time"));
                var expected = coefficients ? "coefficients" : priorities ? "priorities" : selection ? "selection" : null;
                if (expected is not null && manifest.ChangeKind != expected && !(coefficients && (priorities || selection)))
                    issues.Add(new("V-E05", $"changeKind is {manifest.ChangeKind} but the manifest changes {expected}"));
            }
        }
        return issues;
    }

    /// <summary>
    /// A rollback that goes back to a configuration the previous line was built on (its parent, or an ancestor) is the way out of a coefficients change or a catalog addition: it moves
    /// the contribution set back to a set that was already in force, and that is allowed. Going to anything else is not.
    /// </summary>
    private static bool ReturnsToAnAncestor(IReadOnlyDictionary<int, int?>? parentOf, int from, int to)
    {
        if (parentOf is null) return false;
        var seen = new HashSet<int>();
        var current = from;
        while (parentOf.TryGetValue(current, out var parent) && parent is { } p && seen.Add(current))
        {
            if (p == to) return true;
            current = p;
        }
        return false;
    }

    /// <summary>The log as it is now, against the log as it was (append-only) and the policy of the stage.</summary>
    public static IReadOnlyList<ConfigIssue> ActivationLog(
        IReadOnlyList<ActivationRecord> log, IReadOnlyList<ActivationRecord>? previous, IReadOnlySet<int> knownConfigIds,
        EngineConfigPolicy policy, IReadOnlyDictionary<int, string>? changeKindOfConfig = null, IReadOnlyDictionary<int, int>? contributionSetOfConfig = null,
        IReadOnlyDictionary<int, int?>? parentOfConfig = null)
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
            // V-E12 (F9): moving from one line to the next in a scope may change the contribution set only if the new configuration says it changes coefficients or adds catalog exercises.
            // Activating a priority model or a selection rule never moves the muscle model, whatever the manifests say, and a step that moves it is not combined with them.
            if (!line.Shadow && contributionSetOfConfig is not null && lastOfScope.TryGetValue(line.Scope, out var previousLine) && !previousLine.Shadow
                && contributionSetOfConfig.TryGetValue(previousLine.ConfigId, out var setBefore) && contributionSetOfConfig.TryGetValue(line.ConfigId, out var setAfter) && setBefore != setAfter
                && !(changeKindOfConfig is not null && changeKindOfConfig.TryGetValue(line.ConfigId, out var kindOfNew) && kindOfNew is "coefficients" or EngineConfigManifest.CatalogAdditionKind)
                && !ReturnsToAnAncestor(parentOfConfig, previousLine.ConfigId, line.ConfigId))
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
