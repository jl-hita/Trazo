namespace Trazo.Application.EngineConfig;

/// <summary>How a configuration was found, so a result can say how far it can be trusted.</summary>
public enum ConfigSource
{
    /// <summary>The line of the activation log in force.</summary>
    Activation,
    /// <summary>The id stored with the record itself: exact.</summary>
    Stored,
    /// <summary>Found by the date of the record in the log: approximate, because nothing was stored with the record.</summary>
    ResolvedByDate,
    /// <summary>The date is before the first line of the log: the legacy configuration that applied before the log existed.</summary>
    BeforeFirstActivation,
    /// <summary>The log is empty or has no valid line: legacy configuration, with an alert.</summary>
    LegacyFallback,
    /// <summary>The id stored does not exist, or the record has neither an id nor a date. Nothing is substituted.</summary>
    NotReconstructible,
    /// <summary>A published configuration named by the caller for a comparison in shadow mode. It is not the one in force and nothing marks it as such.</summary>
    Shadow
}

/// <param name="ConfigId">Null only when the source is <see cref="ConfigSource.NotReconstructible"/>.</param>
public sealed record ConfigResolution(int? ConfigId, ConfigSource Source)
{
    /// <summary>Only a stored id or the line in force is exact.</summary>
    public bool Exact => Source is ConfigSource.Stored or ConfigSource.Activation;
    public bool Reconstructible => ConfigId is not null;
}

/// <summary>
/// Which configuration applies, for a generation now and for reading history (decision D-I2): the id stored with the record; if it has
/// none, the log at the date of the record; if the id does not exist, nothing. A line takes effect at its own instant (inclusive) and lasts until
/// the next non-shadow line of the same scope; a scope without a line uses the global one.
/// </summary>
public static class EngineConfigResolver
{
    public const string Global = "global";

    /// <summary>The configuration in force at <paramref name="instant"/> (use the present for a generation).</summary>
    public static ConfigResolution At(IReadOnlyList<ActivationRecord> log, string scope, DateTimeOffset instant, IReadOnlySet<int>? knownConfigIds = null)
    {
        var valid = log.Where(l => !l.Shadow && (knownConfigIds is null || knownConfigIds.Contains(l.ConfigId))).ToList();
        var own = InForce(valid.Where(l => l.Scope == scope), instant);
        var line = own ?? InForce(valid.Where(l => l.Scope == Global), instant);
        if (line is not null) return new(line.ConfigId, ConfigSource.Activation);
        var anyLater = valid.Any(l => l.Scope == scope || l.Scope == Global);
        return new(EngineConfigManifest.LegacyConfigId, anyLater ? ConfigSource.BeforeFirstActivation : ConfigSource.LegacyFallback);
    }

    /// <summary>The configuration of a stored record: its own id, else its date, else none.</summary>
    public static ConfigResolution ForRecord(
        int? storedConfigId, DateTimeOffset? recordDate, IReadOnlyList<ActivationRecord> log, string scope, IReadOnlySet<int> knownConfigIds)
    {
        if (storedConfigId is { } id)
            return knownConfigIds.Contains(id) ? new(id, ConfigSource.Stored) : new(null, ConfigSource.NotReconstructible);
        if (recordDate is not { } date) return new(null, ConfigSource.NotReconstructible);
        var found = At(log, scope, date, knownConfigIds);
        return found.Source == ConfigSource.Activation ? found with { Source = ConfigSource.ResolvedByDate } : found;
    }

    private static ActivationRecord? InForce(IEnumerable<ActivationRecord> lines, DateTimeOffset instant) =>
        lines.Where(l => l.ActivatedAt <= instant).OrderBy(l => l.ActivatedAt).ThenBy(l => l.Id).LastOrDefault();
}
