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
}
