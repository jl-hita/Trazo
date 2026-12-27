using System.Text;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.Sequential;

/// <summary>F5.11: the catalog-level map of the classification: for every hypertrophy group, which exercises sit in each tier, and how many of them are eligible for each level and material. A group whose best eligible tier has one member is a candidate for curation.</summary>
internal static class CatalogGapMap
{
    public static string Build(IReadOnlyList<ExerciseCatalogItem> catalog, PriorityCandidateSet set)
    {
        var byId = catalog.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var sb = new StringBuilder();
        sb.AppendLine("CATALOG GAP MAP (hypertrophy): group | tier members | best eligible tier size by level x material");
        foreach (var g in set.Hypertrophy.GroupBy(c => c.Group).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            sb.AppendLine($"== {g.Key}");
            foreach (var tier in new[] { HypertrophyTier.High, HypertrophyTier.Medium, HypertrophyTier.NotEvaluated, HypertrophyTier.Low })
            {
                var members = g.Where(c => c.Tier == tier && byId.TryGetValue(c.ExerciseId, out var i) && i.IsActive).OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ToList();
                if (members.Count == 0) continue;
                sb.AppendLine($"  {tier}: " + string.Join(", ", members.Select(m => $"{m.ExerciseId}[{string.Join("+", byId[m.ExerciseId].RequiredEquipment.DefaultIfEmpty("-"))};{byId[m.ExerciseId].MinimumExperience[0]}]")));
            }
            foreach (var level in new[] { "Beginner", "Intermediate", "Advanced" })
                foreach (var eq in new[] { "full-gym", "dumbbells", "none" })
                {
                    var elig = g.Where(c => byId.TryGetValue(c.ExerciseId, out var i) && i.IsActive && PriorityCandidateFixture.DiscardedBy(i, level, eq) is null).ToList();
                    if (elig.Count == 0) { sb.AppendLine($"  {level}/{eq}: no eligible exercise"); continue; }
                    var best = elig.Min(c => PriorityCandidateRules.HypertrophyRank(c.Tier));
                    var top = elig.Where(c => PriorityCandidateRules.HypertrophyRank(c.Tier) == best).Select(c => c.ExerciseId).OrderBy(x => x, StringComparer.Ordinal).ToList();
                    sb.AppendLine($"  {level}/{eq}: best-tier={top.Count} [{string.Join(",", top)}] eligible={elig.Count}");
                }
        }
        return sb.ToString();
    }
}

public sealed class CatalogGapMapTests
{
    [Fact]
    public void TheGapMapIsWrittenWhenAFolderIsGiven()
    {
        var text = CatalogGapMap.Build(PriorityCandidateFixture.Catalog, PriorityCandidateFixture.Set);
        Assert.Equal(text, CatalogGapMap.Build(PriorityCandidateFixture.Catalog, PriorityCandidateFixture.Set));
        var dir = Environment.GetEnvironmentVariable("TRAZO_F511_REPORT_DIR");
        if (!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "mapa-carencias.txt"), text); }
    }
}
