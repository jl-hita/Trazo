namespace Trazo.Application.EngineConfig;

// Readiness of the engine: "the process answers" (liveness, /health) is not "the service can generate plans and compute statistics"
// (readiness, /health/ready). This is the pure part of the second: given what was resolved and what was sealed, is it usable?
// Nothing here reads a database or a clock, and nothing ever falls back to the catalog, the seed or another configuration.

/// <summary>Why the engine is not ready. The code is the only thing an HTTP response says about it; the detail goes to the log.</summary>
public enum EngineReadinessReason
{
    Ready,
    /// <summary>No configuration in force, an activation pointing nowhere, or a set or model that was never sealed.</summary>
    Missing,
    /// <summary>Stored content or manifest that does not match its own hash.</summary>
    Corrupt,
    /// <summary>A schema version or a minimum engine version this build does not support.</summary>
    Incompatible,
    /// <summary>Sealed data that does not cover what the engine needs (empty content, an exercise in one of the two models and not in the other).</summary>
    Incomplete,
    /// <summary>A provider that cannot answer for an exercise the configuration contains.</summary>
    ProviderUnresolvable,
    ContributionHashMismatch,
    PriorityHashMismatch,
    /// <summary>The environment demands expected hashes (<c>EngineConfig:RequireExpectedHashes</c>) and they are not configured.</summary>
    ExpectedHashesRequired,
    /// <summary><c>EngineConfig:RequireExpectedHashes</c> holds something that is neither <c>true</c> nor <c>false</c>.</summary>
    ExpectedHashesSettingInvalid,
    /// <summary>The store could not be read at all.</summary>
    Unavailable
}

/// <summary>
/// What the expected hashes told. <see cref="NotConfigured"/> is NOT a successful verification: it says nothing was compared.
/// </summary>
public enum ExpectedHashesState { NotConfigured, Partial, Matched }

/// <summary>The hashes the owner reviewed (the controlled import of stage R1), compared with the sealed legacy contribution set and priority model.</summary>
public sealed record ExpectedHashes(string? ContributionSet, string? PriorityModel, bool Required)
{
    public bool HasContributionSet => !string.IsNullOrWhiteSpace(ContributionSet);
    public bool HasPriorityModel => !string.IsNullOrWhiteSpace(PriorityModel);
}

/// <summary>The configuration that is in force, as a readiness response may say it: identifiers only, never content or hashes.</summary>
public sealed record EngineReadinessDetails(int ConfigId, string Source, int ContributionSet, int PriorityModel, int SelectionRule, ExpectedHashesState ExpectedHashes);

public sealed record EngineReadinessReport(EngineReadinessReason Reason, EngineReadinessDetails? Engine, string? Detail = null)
{
    public bool Ready => Reason == EngineReadinessReason.Ready;

    /// <summary>The stable code for HTTP: <c>engine-configuration-…</c>.</summary>
    public string Code => Reason switch
    {
        EngineReadinessReason.Ready => "ready",
        EngineReadinessReason.Missing => "engine-configuration-missing",
        EngineReadinessReason.Corrupt => "engine-configuration-corrupt",
        EngineReadinessReason.Incompatible => "engine-configuration-incompatible",
        EngineReadinessReason.Incomplete => "engine-configuration-incomplete",
        EngineReadinessReason.ProviderUnresolvable => "engine-configuration-provider-unresolvable",
        EngineReadinessReason.ContributionHashMismatch => "engine-configuration-contribution-hash-mismatch",
        EngineReadinessReason.PriorityHashMismatch => "engine-configuration-priority-hash-mismatch",
        EngineReadinessReason.ExpectedHashesRequired => "engine-configuration-expected-hashes-required",
        EngineReadinessReason.ExpectedHashesSettingInvalid => "engine-configuration-expected-hashes-setting-invalid",
        _ => "engine-configuration-unavailable"
    };
}

public static class EngineReadiness
{
    public static EngineReadinessReason Map(EngineConfigFailure failure) => failure switch
    {
        EngineConfigFailure.Missing => EngineReadinessReason.Missing,
        EngineConfigFailure.Corrupt => EngineReadinessReason.Corrupt,
        EngineConfigFailure.Incompatible => EngineReadinessReason.Incompatible,
        _ => EngineReadinessReason.Unavailable
    };

    /// <summary>
    /// Decides readiness from the configuration in force (<paramref name="snapshot"/>, whose manifest was already checked for integrity and
    /// compatibility), its sealed content, and the sealed legacy contribution set and priority model that the expected hashes refer to.
    /// Order: completeness, providers, expected hashes. The first failure wins, so the reason is stable.
    /// </summary>
    public static EngineReadinessReport Evaluate(
        EngineSnapshot snapshot, ContributionSetContent set, PriorityModelContent model,
        ContributionSetContent? legacySet, PriorityModelContent? legacyModel, ExpectedHashes expected)
    {
        var stamp = snapshot.Stamp;
        EngineReadinessReport Failed(EngineReadinessReason reason, string detail, ExpectedHashesState state = ExpectedHashesState.NotConfigured) =>
            new(reason, new(stamp.ConfigId, stamp.Source, stamp.ContributionSet, stamp.PriorityModel, stamp.SelectionRule, state), detail);

        if (set.Exercises.Count == 0 && !set.HasStates) return Failed(EngineReadinessReason.Incomplete, "the contribution set has no exercises.");
        if (model.LegacyPriority.Count == 0) return Failed(EngineReadinessReason.Incomplete, "the priority model has no exercises.");
        var known = set.Exercises.Keys.Concat(set.States?.Keys ?? []).Distinct(StringComparer.Ordinal).ToList();
        var onlyInSet = known.Where(id => !model.LegacyPriority.ContainsKey(id)).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var onlyInModel = model.LegacyPriority.Keys.Where(id => !set.Knows(id)).OrderBy(id => id, StringComparer.Ordinal).ToList();
        if (onlyInSet.Count > 0 || onlyInModel.Count > 0)
            return Failed(EngineReadinessReason.Incomplete, $"{onlyInSet.Count} exercise(s) only in the contribution set and {onlyInModel.Count} only in the priority model.");

        foreach (var id in known.OrderBy(id => id, StringComparer.Ordinal))
        {
            try
            {
                if (!snapshot.Context.Contributions.Covers(id) || !snapshot.Context.Priorities.Covers(id))
                    return Failed(EngineReadinessReason.ProviderUnresolvable, $"a provider does not cover {id}.");
                _ = snapshot.Context.Contributions.Contributions(id, EmptyContributions);
                _ = snapshot.Context.Priorities.LegacyPriority(id, 0);
                _ = snapshot.Context.Priorities.LiftSpecificity(id, "");
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                return Failed(EngineReadinessReason.ProviderUnresolvable, $"a provider cannot answer for {id} ({exception.GetType().Name}).");
            }
        }

        var state = ExpectedHashesState.NotConfigured;
        if (expected.HasContributionSet || expected.HasPriorityModel)
        {
            if (expected.HasContributionSet)
            {
                if (legacySet is null) return Failed(EngineReadinessReason.Missing, "the legacy contribution set is not sealed.");
                if (!string.Equals(expected.ContributionSet!.Trim(), legacySet.Hash(), StringComparison.OrdinalIgnoreCase))
                    return Failed(EngineReadinessReason.ContributionHashMismatch, "the sealed legacy contribution set is not the expected one.");
            }
            if (expected.HasPriorityModel)
            {
                if (legacyModel is null) return Failed(EngineReadinessReason.Missing, "the legacy priority model is not sealed.");
                if (!string.Equals(expected.PriorityModel!.Trim(), legacyModel.Hash(), StringComparison.OrdinalIgnoreCase))
                    return Failed(EngineReadinessReason.PriorityHashMismatch, "the sealed legacy priority model is not the expected one.");
            }
            state = expected.HasContributionSet && expected.HasPriorityModel ? ExpectedHashesState.Matched : ExpectedHashesState.Partial;
        }

        if (expected.Required && state != ExpectedHashesState.Matched)
            return Failed(EngineReadinessReason.ExpectedHashesRequired, "the environment requires both expected hashes and they are not both configured.", state);

        return new(EngineReadinessReason.Ready, new(stamp.ConfigId, stamp.Source, stamp.ContributionSet, stamp.PriorityModel, stamp.SelectionRule, state));
    }

    private static readonly IReadOnlyDictionary<string, decimal> EmptyContributions = new Dictionary<string, decimal>();
}
