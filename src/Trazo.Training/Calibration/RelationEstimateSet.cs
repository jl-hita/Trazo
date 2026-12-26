using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Trazo.Training.Calibration;

/// <summary>
/// The companion of a contribution set in the candidate architecture: the relations in the vocabulary of participation, magnitude and resolution, and the reference families they are measured against.
/// It is immutable once sealed like a contribution set, has its own canonical text and hash, and names the hash of the numeric contribution set that is its lossy projection, so the two can never drift apart.
/// The numeric set, its hash and the consumers that read it are not touched by this type: a configuration that has no companion reads exactly what it read before.
/// </summary>
public sealed class RelationEstimateSet
{
    public const string SchemaId = "relation-estimates/1";

    public RelationEstimateSet(IEnumerable<RelationEstimate> relations, IEnumerable<StimulusReference> references, string? projectedContributionSetHash = null)
    {
        Relations = relations.OrderBy(r => r.ExerciseId, StringComparer.Ordinal).ThenBy(r => r.Muscle, StringComparer.Ordinal).ThenBy(r => r.Portion ?? "", StringComparer.Ordinal).ToList();
        References = references.OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
        ProjectedContributionSetHash = projectedContributionSetHash;
    }

    public IReadOnlyList<RelationEstimate> Relations { get; }
    public IReadOnlyList<StimulusReference> References { get; }
    /// <summary>The hash of the numeric contribution set this companion projects to, or null when it is not bound to one yet.</summary>
    public string? ProjectedContributionSetHash { get; }

    private static string E(string? s) => s is null ? "-" : s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("|", "\\|", StringComparison.Ordinal).Replace("\r", "", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);
    private static string N(decimal? v) => v is { } x ? x.ToString("0.0", CultureInfo.InvariantCulture) : "-";

    public string ToCanonicalText()
    {
        var sb = new StringBuilder();
        sb.Append(SchemaId).Append('\n').Append("projects|").Append(E(ProjectedContributionSetHash)).Append('\n');
        foreach (var r in References)
            sb.Append("reference|").Append(E(r.Id)).Append('|').Append(E(r.Muscle)).Append('|').Append(E(r.Portion)).Append('|').Append(r.Status).Append('|').Append(E(r.Confidence)).Append('|')
              .Append(r.Version.ToString(CultureInfo.InvariantCulture)).Append('|').Append(E(r.Definition)).Append('|').Append(E(string.Join(",", r.ReferenceExercises))).Append('|')
              .Append(E(string.Join(",", r.EvidenceIds))).Append('|').Append(E(r.Limitations)).Append('\n');
        foreach (var r in Relations)
        {
            var m = r.Magnitude;
            sb.Append("relation|").Append(E(r.ExerciseId)).Append('|').Append(E(r.Muscle)).Append('|').Append(E(r.Portion)).Append('|').Append(r.Participation).Append('|').Append(r.Resolution).Append('|')
              .Append(N(m?.Value)).Append('|').Append(N(m?.Low)).Append('|').Append(N(m?.High)).Append('|').Append(m?.IntervalKind.ToString() ?? "-").Append('|').Append(E(m?.ReferenceId)).Append('|')
              .Append(m?.Provenance.ToString() ?? "-").Append('|').Append(E(m?.Method)).Append('|').Append(m?.ZeroMeaning.ToString() ?? "-").Append('|').Append(E(r.ParticipationBasis)).Append('|')
              .Append(E(string.Join(",", r.EvidenceIds))).Append('|').Append(E(r.Note)).Append('\n');
        }
        return sb.ToString();
    }

    public string Hash() => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ToCanonicalText()))).ToLowerInvariant();

    /// <summary>The numeric set this companion projects to under a policy: one value per relation that counts, never a value for a relation without a number.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> Projection(WeightPolicy policy = WeightPolicy.IncludeProvisional)
    {
        var result = new SortedDictionary<string, IReadOnlyDictionary<string, decimal>>(StringComparer.Ordinal);
        foreach (var g in Relations.GroupBy(r => r.ExerciseId, StringComparer.Ordinal))
        {
            var inner = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var r in g)
                if (EquivalentSetWeight.Of(r, policy) is { Value: { } v } && v > 0m) inner[r.Muscle] = v;
            if (inner.Count > 0) result[g.Key] = inner;
        }
        return result;
    }

    public IReadOnlyList<string> Validate() => RelationEstimateValidator.ValidateSet(Relations, References).Concat(StimulusReferenceValidator.Validate(References)).ToList();

    // ---- reading a stored companion back (F12.18)

    private static List<string> Fields(string line)
    {
        // The canonical text escapes the separator inside a field, so a field ends at the first separator that is not escaped.
        var fields = new List<string>(); var current = new StringBuilder();
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '\\' && i + 1 < line.Length) { i++; current.Append(line[i] == 'n' ? '\n' : line[i]); }
            else if (c == '|') { fields.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }
        fields.Add(current.ToString());
        return fields;
    }

    private static string? Opt(string v) => v == "-" ? null : v;
    private static decimal? Dec(string v) => v == "-" ? null : decimal.Parse(v, NumberStyles.Number, CultureInfo.InvariantCulture);
    private static List<string> Items(string v) => v.Length == 0 ? [] : v.Split(',').ToList();

    /// <summary>
    /// Reads a companion from its canonical text, so a stored companion can be recovered exactly as it was sealed: writing the result again gives the same text and the same hash. A literal "-" in a free-text
    /// field cannot be told from an absent one in the canonical text and reads back as absent, which writes the same text. Throws <see cref="FormatException"/> when the text is not a companion of this
    /// schema, so a reader can refuse it instead of guessing.
    /// </summary>
    public static RelationEstimateSet Parse(string canonicalText)
    {
        var lines = canonicalText.Split('\n');
        if (lines.Length < 2 || lines[0] != SchemaId) throw new FormatException($"not a {SchemaId} companion");
        var head = Fields(lines[1]);
        if (head.Count != 2 || head[0] != "projects") throw new FormatException("the binding line is missing");
        var references = new List<StimulusReference>(); var relations = new List<RelationEstimate>();
        try
        {
            foreach (var line in lines.Skip(2).Where(l => l.Length > 0))
            {
                var f = Fields(line);
                if (f[0] == "reference" && f.Count == 11)
                    references.Add(new StimulusReference(f[1], f[2], Opt(f[3]), Enum.Parse<ReferenceStatus>(f[4]), f[7], Items(f[8]), Items(f[9]), f[5], f[10], int.Parse(f[6], CultureInfo.InvariantCulture)));
                else if (f[0] == "relation" && f.Count == 17)
                {
                    var value = Dec(f[6]);
                    var magnitude = value is null ? null : new StimulusMagnitude(value.Value, Dec(f[7]), Dec(f[8]), f[9] is "-" or "" ? null : Enum.Parse<IntervalKind>(f[9]), Opt(f[10]),
                        Enum.Parse<EstimateProvenance>(f[11]), f[12], f[13] is "-" or "" ? null : Enum.Parse<ZeroMeaning>(f[13]));
                    relations.Add(new RelationEstimate(f[1], f[2], Opt(f[3]), Enum.Parse<MuscleParticipation>(f[4]), magnitude, Enum.Parse<MagnitudeResolution>(f[5]), Opt(f[14]), Items(f[15]), Opt(f[16])));
                }
                else throw new FormatException("unknown line: " + f[0]);
            }
        }
        catch (Exception e) when (e is ArgumentException or OverflowException or FormatException) { throw new FormatException("the companion text is malformed: " + e.Message, e); }
        return new RelationEstimateSet(relations, references, Opt(head[1]));
    }
}
