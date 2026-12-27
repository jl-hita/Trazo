using Trazo.Application.EngineConfig;
using Trazo.Training.Calibration;
using Trazo.UnitTests.Planning;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The verified snapshot the F12.18 shadow evaluation reads. The numeric set is the legacy capture of the effective catalogue (the same function the product uses to seal configuration 1), so the numbers
/// and their hash are the ones the engine reads today; the companion is the candidate of F12.16/F12.17. The database is not read: it is not reachable from here, and the snapshot is checked against
/// the seed and by hash instead (see SHADOW-EVALUATOR.md, limitation of the real configuration).
/// </summary>
internal static class ManifestFixture
{
    internal sealed record World(
        ShadowFixture.Fixture Shadow, LegacyCapture Capture, string NumericHash, string PriorityModelHash, string SelectionRuleHash, IntegratedManifest Legacy, IntegratedManifest Candidate,
        StoredCompanion Stored, CatalogComponent Catalog, NumericSetComponent Numeric)
    {
        public SnapshotComponentSource Source() => new([Numeric], new Dictionary<int, string> { [0] = PriorityModelHash }, new Dictionary<int, string> { [0] = SelectionRuleHash }, [Stored], Catalog);
    }

    private static World? cached;
    internal static World Get() => cached ??= Build();

    private static World Build()
    {
        var shadow = ShadowFixture.Get();
        var items = RealCatalog.AllItems();
        var capture = EngineLegacyCapture.From(items.Select(i => new CapturedRow(i.Id, i.IsActive, i.MuscleContributions, i.SelectionPriority, i.LiftSpecificity ?? "")));
        var numericHash = capture.Set.Hash();
        var values = capture.Set.Exercises.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, decimal>)new Dictionary<string, decimal>(p.Value), StringComparer.Ordinal);
        var numeric = new NumericSetComponent(1, numericHash, values);
        var companion = new RelationEstimateSet(shadow.Model.Relations, shadow.Model.References, numericHash);
        var stored = new StoredCompanion("calibration-companion", 1, companion.Hash(), companion.ToCanonicalText());
        var ruleHash = SelectionRuleContent.Legacy("0.42.0").Hash();
        var modelHash = capture.Model.Hash();
        var legacy = new IntegratedManifest(1, 1, new(1, numericHash), new(0, modelHash), new(0, ruleHash), null, "0.42.0", null, "legacy");
        var candidate = new IntegratedManifest(2, 2, new(1, numericHash), new(0, modelHash), new(0, ruleHash), new("calibration-companion", 1, RelationEstimateSet.SchemaId, stored.StoredHash), "0.42.0", 1, "calibration");
        var catalog = new CatalogComponent("catalogue-seed-155", items.Select(i => new ShadowCatalogEntry(i.Id, i.IsActive)).OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ToList());
        return new World(shadow, capture, numericHash, modelHash, ruleHash, legacy, candidate, stored, catalog, numeric);
    }
}
