using System.Globalization;

namespace Trazo.Application.EngineConfig;

/// <summary>One catalog row as far as the engine configuration is concerned: the three columns it governs.</summary>
public sealed record CapturedRow(string Id, bool IsActive, IReadOnlyDictionary<string, decimal> Contributions, int SelectionPriority, string LiftSpecificity);

/// <summary>Where the sealed content came from and how it was checked. Stored next to the content, outside its hash.</summary>
public sealed record CaptureProvenance(
    string Source, DateTimeOffset CapturedAt, string EngineVersion, int Rows, int ActiveRows, string SetHash, string ModelHash,
    string? SeedSha256, int? DifferencesFromSeed, IReadOnlyList<string> DifferenceSample, string? DifferencesDigest, IReadOnlyList<string> Findings)
{
    public string ToCanonicalJson()
    {
        static string Array(IEnumerable<string> values) => "[" + string.Join(",", values.Select(EngineCanonical.Quote)) + "]";
        static string Nullable(string? value) => value is null ? "null" : EngineCanonical.Quote(value);
        return EngineCanonical.Object([
            new("source", EngineCanonical.Quote(Source)),
            new("capturedAt", EngineCanonical.Quote(CapturedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))),
            new("engineVersion", EngineCanonical.Quote(EngineVersion)),
            new("rows", Rows.ToString(CultureInfo.InvariantCulture)),
            new("activeRows", ActiveRows.ToString(CultureInfo.InvariantCulture)),
            new("setHash", EngineCanonical.Quote(SetHash)),
            new("modelHash", EngineCanonical.Quote(ModelHash)),
            new("seedSha256", Nullable(SeedSha256)),
            new("differencesFromSeed", DifferencesFromSeed is null ? "null" : DifferencesFromSeed.Value.ToString(CultureInfo.InvariantCulture)),
            new("differenceSample", Array(DifferenceSample)),
            new("differencesDigest", Nullable(DifferencesDigest)),
            new("findings", Array(Findings))]);
    }
}

/// <summary>The result of reading the catalog as the content of the legacy configuration.</summary>
public sealed record LegacyCapture(
    ContributionSetContent Set, PriorityModelContent Model, IReadOnlyList<string> Rejections, IReadOnlyList<string> Findings, int Rows, int ActiveRows)
{
    /// <summary>A capture with a rejection is never published: it would seal something the engine does not do.</summary>
    public bool Accepted => Rejections.Count == 0;
}

/// <summary>
/// Reads the effective catalog (what the engine consumed) as the legacy engine configuration. The values are kept exactly as stored: the
/// engine applies its own normalisation (parsing of muscle names, the 0..100 clamp of the priority, the parsing of the specificity) to the
/// sealed values in the same place it applied it to the catalog values, so nothing is transformed here and nothing is invented.
/// What cannot be kept exactly is rejected, not rounded.
/// </summary>
public static class EngineLegacyCapture
{
    public static LegacyCapture From(IEnumerable<CapturedRow> catalog)
    {
        var rows = catalog.ToList();
        var rejections = new List<string>();
        var findings = new List<string>();
        if (rows.Count == 0) rejections.Add("The catalog has no exercise: there is nothing to capture.");

        var set = new Dictionary<string, IReadOnlyDictionary<string, decimal>>(StringComparer.Ordinal);
        var priorities = new Dictionary<string, int>(StringComparer.Ordinal);
        var lifts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in rows.OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(row.Id)) { rejections.Add("A row has no exercise id."); continue; }
            if (set.ContainsKey(row.Id)) { rejections.Add($"{row.Id}: the exercise appears more than once."); continue; }
            if (row.Contributions is null) { rejections.Add($"{row.Id}: the contributions are missing."); continue; }
            var values = new Dictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var (group, value) in row.Contributions)
            {
                if (string.IsNullOrWhiteSpace(group)) { rejections.Add($"{row.Id}: a contribution has no muscle group."); continue; }
                if (value < 0m) { rejections.Add($"{row.Id}/{group}: a negative contribution ({value})."); continue; }
                // The canonical form keeps four decimals. Rounding would change what the engine does, so a value that does not fit is refused.
                if (decimal.Parse(EngineCanonical.Number(value), CultureInfo.InvariantCulture) != value)
                { rejections.Add($"{row.Id}/{group}: {value} does not survive the canonical form (more than four decimals)."); continue; }
                values[group] = value;
            }
            set[row.Id] = values;
            priorities[row.Id] = row.SelectionPriority;
            if (!string.IsNullOrEmpty(row.LiftSpecificity)) lifts[row.Id] = row.LiftSpecificity;

            // Facts the engine absorbs by itself; they are recorded, not corrected.
            if (row.SelectionPriority is < 0 or > 100) findings.Add($"{row.Id}: selectionPriority {row.SelectionPriority} is clamped to 0..100 by the engine.");
            if (!string.IsNullOrEmpty(row.LiftSpecificity) && !Enum.TryParse<Trazo.Training.LiftSpecificity>(row.LiftSpecificity, out _))
                findings.Add($"{row.Id}: lift specificity '{row.LiftSpecificity}' is not recognised by the engine and is read as none.");
        }

        var content = new ContributionSetContent(set);
        var model = new PriorityModelContent(priorities, lifts);
        if (rejections.Count == 0)
        {
            var ids = set.Keys.ToHashSet(StringComparer.Ordinal);
            var active = rows.Where(r => r.IsActive).Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
            findings.AddRange(EngineConfigValidator.ContributionSet(content.ToCanonicalJson(), content.Hash(), ids, active).Select(i => $"{i.Code}: {i.Message}"));
            findings.AddRange(EngineConfigValidator.PriorityModel(model.ToCanonicalJson(), model.Hash(), ids).Select(i => $"{i.Code}: {i.Message}"));
        }
        return new(content, model, rejections, findings, rows.Count, rows.Count(r => r.IsActive));
    }
}
