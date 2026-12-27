using Xunit;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.EngineConfig;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>The strict exception to V-E05: what a catalog addition may do (add exercises) and the many things it must refuse. Pure.</summary>
public sealed class CatalogAdditionTests
{
    private static readonly ContributionSetContent Set = new(new Dictionary<string, IReadOnlyDictionary<string, decimal>>
    {
        ["a-press"] = new Dictionary<string, decimal> { ["Chest"] = 1m, ["Triceps"] = 0.5m },
        ["b-row"] = new Dictionary<string, decimal> { ["Back"] = 1m }
    });
    private static readonly PriorityModelContent Model = new(new Dictionary<string, int> { ["a-press"] = 70, ["b-row"] = 60 }, new Dictionary<string, string> { ["a-press"] = "Reference" });

    private static CatalogAdditionEntry Entry(string id = "c-new", bool active = true, string lift = "none", int priority = 50, Dictionary<string, decimal>? values = null) =>
        new(id, active, values ?? new Dictionary<string, decimal> { ["Triceps"] = 1m }, priority, lift);

    private static CatalogAdditionDeclaration Declaration(params CatalogAdditionEntry[] entries) => new("test", "test basis", entries);

    private static IReadOnlyList<string> Codes(ContributionSetContent set, PriorityModelContent model, CatalogAdditionDeclaration d) =>
        CatalogAdditionValidator.Check(Set, Model, set, model, d).Select(i => i.Code).ToList();

    [Fact]
    public void AValidAdditionKeepsEverythingAndAddsOnlyWhatWasDeclared()
    {
        var d = Declaration(Entry("c-new"), Entry("d-off", active: false, values: new() { ["Lats"] = 1m, ["Chest"] = 0m }));
        var build = CatalogAdditionBuilder.Build(Set, Model, d);
        Assert.Empty(build.Issues);
        Assert.Empty(CatalogAdditionValidator.Check(Set, Model, build.Set, build.Model, d));
        Assert.Equal(["a-press", "b-row", "c-new", "d-off"], build.Set.Exercises.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(Set.Exercises["a-press"], build.Set.Exercises["a-press"]);
        Assert.Equal(70, build.Model.LegacyPriority["a-press"]);
        Assert.Equal("Reference", build.Model.LiftSpecificity["a-press"]);
        Assert.False(build.Model.LiftSpecificity.ContainsKey("c-new"));
        Assert.NotEqual(Set.Hash(), build.Set.Hash());
    }

    [Fact]
    public void TheHashesAreReproducibleWhateverTheOrderOfTheDeclaration()
    {
        var one = Declaration(Entry("c-new"), Entry("d-off", false));
        var two = Declaration(Entry("d-off", false), Entry("c-new"));
        Assert.Equal(one.Hash(), two.Hash());
        Assert.Equal(CatalogAdditionBuilder.Build(Set, Model, one).Set.Hash(), CatalogAdditionBuilder.Build(Set, Model, two).Set.Hash());
        Assert.Equal(CatalogAdditionBuilder.Build(Set, Model, one).Model.Hash(), CatalogAdditionBuilder.Build(Set, Model, two).Model.Hash());
    }

    [Fact]
    public void ReDeclaringAnExistingExerciseIsRefused_EvenWithTheSameValues()
    {
        Assert.Contains(CatalogAdditionBuilder.Build(Set, Model, Declaration(Entry("a-press", values: new() { ["Chest"] = 1m, ["Triceps"] = 0.5m }, priority: 70, lift: "Reference"))).Issues, i => i.Code == "V-A02");
    }

    [Fact]
    public void AnEmptyOrRepeatedDeclarationIsRefused()
    {
        Assert.Contains(CatalogAdditionBuilder.Build(Set, Model, Declaration()).Issues, i => i.Code == "V-A01");
        Assert.Contains(CatalogAdditionBuilder.Build(Set, Model, Declaration(Entry("c-new"), Entry("c-new"))).Issues, i => i.Code == "V-A03");
    }

    [Theory]
    [InlineData("Wings", 1.0, 50, "none", "V-A04")]   // unknown muscle group
    [InlineData("Triceps", 0.37, 50, "none", "V-A04")] // off the scale
    [InlineData("Triceps", -0.1, 50, "none", "V-A04")] // negative
    [InlineData("Triceps", 1.0, 101, "none", "V-A05")] // priority out of range
    [InlineData("Triceps", 1.0, -1, "none", "V-A05")]
    [InlineData("Triceps", 1.0, 50, "Gigantic", "V-A06")] // unknown lift specificity
    public void IncompleteOrOutOfVocabularyDataIsRefused(string group, double value, int priority, string lift, string code)
    {
        var d = Declaration(Entry(values: new() { [group] = (decimal)value }, priority: priority, lift: lift));
        Assert.Contains(CatalogAdditionBuilder.Build(Set, Model, d).Issues, i => i.Code == code);
    }

    [Fact]
    public void AnExerciseWithoutAnyDeclaredContributionIsRefused()
    {
        Assert.Contains(CatalogAdditionBuilder.Build(Set, Model, Declaration(Entry(values: new()))).Issues, i => i.Code == "V-A04");
    }

    [Fact]
    public void AnythingThatTouchesAnExistingExerciseIsRefusedByTheValidator()
    {
        var d = Declaration(Entry("c-new"));
        var built = CatalogAdditionBuilder.Build(Set, Model, d);

        ContributionSetContent WithSet(Action<Dictionary<string, IReadOnlyDictionary<string, decimal>>> change)
        { var copy = built.Set.Exercises.ToDictionary(p => p.Key, p => p.Value); change(copy); return new(copy); }
        PriorityModelContent WithModel(Action<Dictionary<string, int>, Dictionary<string, string>> change)
        { var p = built.Model.LegacyPriority.ToDictionary(x => x.Key, x => x.Value); var l = built.Model.LiftSpecificity.ToDictionary(x => x.Key, x => x.Value); change(p, l); return new(p, l); }

        Assert.Contains("V-A20", Codes(WithSet(c => c.Remove("b-row")), built.Model, d));                                                          // deleted
        Assert.Contains("V-A21", Codes(WithSet(c => c["a-press"] = new Dictionary<string, decimal> { ["Chest"] = 0.5m, ["Triceps"] = 0.5m }), built.Model, d)); // coefficient changed
        Assert.Contains("V-A21", Codes(WithSet(c => c["a-press"] = new Dictionary<string, decimal> { ["Chest"] = 1m }), built.Model, d));             // a muscle dropped
        Assert.Contains("V-A24", Codes(built.Set, WithModel((p, l) => p["a-press"] = 71), d));                                                     // priority changed
        Assert.Contains("V-A23", Codes(built.Set, WithModel((p, l) => p.Remove("b-row")), d));                                                     // priority removed
        Assert.Contains("V-A26", Codes(built.Set, WithModel((p, l) => l["a-press"] = "Variation"), d));                                            // lift changed
        Assert.Contains("V-A25", Codes(built.Set, WithModel((p, l) => l.Remove("a-press")), d));                                                   // lift removed
        Assert.Contains("V-A30", Codes(WithSet(c => c["sneaky"] = new Dictionary<string, decimal> { ["Chest"] = 1m }), built.Model, d));          // an exercise that was not declared
        Assert.Contains("V-A31", Codes(built.Set, WithModel((p, l) => p["sneaky"] = 50), d));
        Assert.Contains("V-A33", Codes(WithSet(c => c["c-new"] = new Dictionary<string, decimal> { ["Triceps"] = 0.5m }), built.Model, d));       // declared value altered
        Assert.Contains("V-A34", Codes(built.Set, WithModel((p, l) => p["c-new"] = 51), d));
        Assert.Contains("V-A35", Codes(built.Set, WithModel((p, l) => l["c-new"] = "Reference"), d));
        Assert.Contains("V-A32", Codes(built.Set, WithModel((p, l) => l["sneaky"] = "Variation"), d));
        Assert.Empty(Codes(built.Set, built.Model, d));
    }

    [Fact]
    public void ChangingTheGlobalPriorityRulesIsRefused()
    {
        var d = Declaration(Entry("c-new"));
        var built = CatalogAdditionBuilder.Build(Set, Model, d);
        var objective = new ObjectivePriorityContent("set-x", "rule-x", "e", "c", "k", "cells");
        Assert.Contains("V-A27", Codes(built.Set, new PriorityModelContent(built.Model.LegacyPriority, built.Model.LiftSpecificity, objective), d));
    }

    [Fact]
    public void TheManifestRuleAcceptsOnlyTheShapeOfAnAddition()
    {
        var parent = new EngineConfigManifest(1, 1, 1, 0, 0, "0.42.0", null, "legacy");
        IReadOnlySet<int> Has(params int[] v) => v.ToHashSet();
        List<string> Run(EngineConfigManifest m) => EngineConfigValidator.Manifest(m, m.Hash(), Has(1, 2), Has(0, 1), Has(0, 1), parent).Select(i => i.Code).ToList();

        Assert.Empty(Run(new(2, 1, 2, 1, 0, "0.42.0", 1, EngineConfigManifest.CatalogAdditionKind)));
        Assert.Contains("V-E05", Run(new(2, 1, 2, 1, 1, "0.42.0", 1, EngineConfigManifest.CatalogAdditionKind)));   // also moves the rule
        Assert.Contains("V-E05", Run(new(2, 1, 2, 0, 0, "0.42.0", 1, EngineConfigManifest.CatalogAdditionKind)));   // set only
        Assert.Contains("V-E05", Run(new(2, 1, 1, 1, 0, "0.42.0", 1, EngineConfigManifest.CatalogAdditionKind)));   // model only
        // The exception is not available to any other kind: coefficients plus priorities in one step still is refused.
        Assert.Contains("V-E05", Run(new(2, 1, 2, 1, 0, "0.42.0", 1, "coefficients")));
        Assert.Contains("V-E05", Run(new(2, 1, 2, 1, 0, "0.42.0", 1, "priorities")));
    }

    [Fact]
    public void ThePolicyOfF9AllowsTheAdditionButStillNotCoefficients()
    {
        Assert.Contains(EngineConfigManifest.CatalogAdditionKind, EngineConfigPolicy.F9.ChangeKinds);
        Assert.DoesNotContain("coefficients", EngineConfigPolicy.F9.ChangeKinds);
    }

    [Fact]
    public void TheActivationLogMayMoveTheSetOnlyForAnAdditionOrACoefficientsChange()
    {
        var t = DateTimeOffset.UtcNow;
        var log = new List<ActivationRecord> { new(1, "a", 1, "global", t, false), new(2, "b", 2, "global", t.AddMinutes(1), false) };
        var known = new HashSet<int> { 1, 2 };
        var sets = new Dictionary<int, int> { [1] = 1, [2] = 2 };
        Assert.Empty(EngineConfigValidator.ActivationLog(log, null, known, EngineConfigPolicy.F9, new Dictionary<int, string> { [1] = "legacy", [2] = EngineConfigManifest.CatalogAdditionKind }, sets));
        Assert.Contains(EngineConfigValidator.ActivationLog(log, null, known, EngineConfigPolicy.F9, new Dictionary<int, string> { [1] = "legacy", [2] = "priorities" }, sets), i => i.Code == "V-E12");
    }

    [Fact]
    public void ARollbackMayReturnTheSetToAnAncestorButNothingElseMayMoveItBackwards()
    {
        var t = DateTimeOffset.UtcNow;
        var known = new HashSet<int> { 1, 2, 3 };
        var kinds = new Dictionary<int, string> { [1] = "legacy", [2] = EngineConfigManifest.CatalogAdditionKind, [3] = "priorities" };
        var sets = new Dictionary<int, int> { [1] = 1, [2] = 2, [3] = 1 };
        var parents = new Dictionary<int, int?> { [1] = null, [2] = 1, [3] = 1 };
        var back = new List<ActivationRecord> { new(1, "a", 1, "global", t, false), new(2, "b", 2, "global", t.AddMinutes(1), false), new(3, "c", 1, "global", t.AddMinutes(2), false) };
        Assert.Empty(EngineConfigValidator.ActivationLog(back, null, known, EngineConfigPolicy.F9, kinds, sets, parents));
        // Without the lineage, or going to a configuration that is not an ancestor, a set that moves backwards is still refused.
        Assert.Contains(EngineConfigValidator.ActivationLog(back, null, known, EngineConfigPolicy.F9, kinds, sets), i => i.Code == "V-E12");
        var sideways = new List<ActivationRecord> { new(1, "a", 2, "global", t, false), new(2, "b", 3, "global", t.AddMinutes(1), false) };
        Assert.Contains(EngineConfigValidator.ActivationLog(sideways, null, known, EngineConfigPolicy.F9, kinds, sets, parents), i => i.Code == "V-E12");
    }

    [Fact]
    public void TheDeclarationReaderIsStrict()
    {
        const string ok = """{"additionId":"x","basis":"b","entries":[{"id":"e","isActive":true,"contributions":{"Triceps":1},"selectionPriority":50,"liftSpecificity":"none"}]}""";
        Assert.NotNull(CatalogAdditionDeclaration.Parse(ok).Declaration);
        foreach (var bad in new[]
        {
            ok.Replace("\"isActive\":true,", ""), ok.Replace("\"selectionPriority\":50,", ""), ok.Replace(",\"liftSpecificity\":\"none\"", ""), ok.Replace("{\"Triceps\":1}", "{}"),
            ok.Replace("\"basis\":\"b\",", ""), ok.Replace("\"entries\":[", "\"extra\":1,\"entries\":["), ok.Replace("\"selectionPriority\":50", "\"selectionPriority\":50.5"), "[]", "{", ok.Replace("[{", "[{\"surprise\":1,")
        })
        {
            var (declaration, issues) = CatalogAdditionDeclaration.Parse(bad);
            Assert.Null(declaration);
            Assert.NotEmpty(issues);
        }
    }

    [Fact]
    public void TheShippedDeclarationIsTheOneOfD35()
    {
        var (d, issues) = CatalogAdditionDeclaration.Parse(File.ReadAllText(EngineConfigOperations.DeclarationPath("d35-two-exercises")));
        Assert.Empty(issues);
        Assert.Equal(["dumbbell-pullover", "seated-dumbbell-overhead-tricep-extension"], d!.Entries.Select(e => e.Id).Order(StringComparer.Ordinal));
        Assert.False(d.Entries.Single(e => e.Id == "dumbbell-pullover").IsActive);
        Assert.True(d.Entries.Single(e => e.Id == "seated-dumbbell-overhead-tricep-extension").IsActive);
    }
}
