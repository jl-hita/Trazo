using Trazo.Application.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>Canonical form, validators (V-C, V-P, V-E) and the resolver, with no database.</summary>
public sealed class EngineConfigPureTests
{
    private static ContributionSetContent Set(params (string Exercise, (string Group, decimal Value)[] Values)[] rows) =>
        new(rows.ToDictionary(r => r.Exercise, r => (IReadOnlyDictionary<string, decimal>)r.Values.ToDictionary(v => v.Group, v => v.Value)));

    private static readonly IReadOnlySet<string> Catalog = new HashSet<string> { "squat", "bench", "row" };

    private static IReadOnlyList<string> Codes(IEnumerable<ConfigIssue> issues) => issues.Select(i => i.Code).Distinct().Order().ToList();

    // ---- canonical form

    [Fact]
    public void TheCanonicalFormDoesNotDependOnTheOrderOrOnTheSpellingOfNumbers()
    {
        var a = Set(("squat", [("Quadriceps", 1m), ("Glutes", 0.5m)]), ("bench", [("Chest", 1m)]));
        var b = Set(("bench", [("Chest", 1.0m)]), ("squat", [("Glutes", 0.50m), ("Quadriceps", 1.00m)]));
        Assert.Equal(a.ToCanonicalJson(), b.ToCanonicalJson());
        Assert.Equal(a.Hash(), b.Hash());
        Assert.Equal("""{"exercises":{"bench":{"Chest":1},"squat":{"Glutes":0.5,"Quadriceps":1}}}""", a.ToCanonicalJson());
        Assert.Equal(64, a.Hash().Length);
    }

    [Fact]
    public void AChangeOfOneValueChangesTheHashAndTheContentSurvivesAReadBack()
    {
        var a = Set(("squat", [("Quadriceps", 1m)]));
        var b = Set(("squat", [("Quadriceps", 0.5m)]));
        Assert.NotEqual(a.Hash(), b.Hash());
        var back = ContributionSetContent.Parse(a.ToCanonicalJson(), out var duplicates);
        Assert.Empty(duplicates);
        Assert.Equal(a.ToCanonicalJson(), back.ToCanonicalJson());
    }

    [Fact]
    public void TheManifestHashIdentifiesTheThreeComponents()
    {
        var legacy = EngineConfigManifest.Legacy("0.42.0");
        Assert.Equal((1, 0, 0), (legacy.ContributionSet, legacy.PriorityModel, legacy.SelectionRule));
        Assert.NotEqual(legacy.Hash(), (legacy with { PriorityModel = 1 }).Hash());
        Assert.NotEqual(legacy.Hash(), (legacy with { ContributionSet = 2 }).Hash());
        Assert.NotEqual(legacy.Hash(), (legacy with { SelectionRule = 1 }).Hash());
    }

    // ---- V-C

    [Fact]
    public void AValidSetHasNoIssues() =>
        Assert.Empty(EngineConfigValidator.ContributionSet(Set(("squat", [("Quadriceps", 1m), ("Glutes", 0.5m)])).ToCanonicalJson(), null, Catalog, new HashSet<string> { "squat" }));

    [Theory]
    [InlineData(0.35)]
    [InlineData(0.15)]
    [InlineData(0.55)]
    [InlineData(0.95)]
    [InlineData(0.05)]
    [InlineData(0.25)]
    [InlineData(1.1)]
    [InlineData(1.5)]
    [InlineData(-0.1)]
    [InlineData(-1)]
    public void AValueOutsideTheScaleIsRejected(double value) =>
        Assert.Contains("V-C04", Codes(EngineConfigValidator.ContributionSet(Set(("squat", [("Quadriceps", (decimal)value)])).ToCanonicalJson(), null, Catalog, null)));

    [Theory]
    [InlineData("0")]
    [InlineData("0.1")]
    [InlineData("0.3")]
    [InlineData("0.5")]
    [InlineData("0.9")]
    [InlineData("1")]
    [InlineData("1.0")]
    public void EveryTenthFromZeroToOneIsOnTheDecimalScale(string value) =>
        Assert.Empty(EngineConfigValidator.ContributionSet(Set(("squat", [("Quadriceps", decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture))])).ToCanonicalJson(), null, Catalog, null));

    [Fact]
    public void EveryValueOfTheScaleSurvivesTheCanonicalFormAndAReadBack_AndNonNumbersNeverParse()
    {
        for (var tenth = 0; tenth <= 10; tenth++)
        {
            var value = tenth / 10m;
            var content = Set(("squat", [("Quadriceps", value)]));
            var back = ContributionSetContent.Parse(content.ToCanonicalJson(), out var duplicates);
            Assert.Empty(duplicates);
            Assert.Equal(value, back.Exercises["squat"]["Quadriceps"]);
            Assert.Equal(content.Hash(), back.Hash());
            Assert.Empty(EngineConfigValidator.ContributionSet(content.ToCanonicalJson(), content.Hash(), Catalog, null));
        }
        // NaN and infinity are not decimals and not JSON: stored content that holds them cannot even be read.
        foreach (var bad in new[] { "NaN", "Infinity", "-Infinity", "1e400", "\"0.5\"" })
            Assert.ThrowsAny<Exception>(() => ContributionSetContent.Parse("{\"exercises\":{\"squat\":{\"Quadriceps\":" + bad + "}}}", out _));
    }

    [Fact]
    public void TheDecimalScaleKeepsTheLegacyValuesAndTheSealedLegacyHash()
    {
        // The three legacy values are on the scale, and writing 0.5 as 0.50 (or 1 as 1.0) does not change the canonical content or its hash.
        foreach (var v in new[] { 0m, 0.5m, 1m }) Assert.True(EngineConfigValidator.OnContributionScale(v));
        var plain = Set(("squat", [("Quadriceps", 1m), ("Glutes", 0.5m)]));
        var padded = Set(("squat", [("Quadriceps", 1.0m), ("Glutes", 0.50m)]));
        Assert.Equal(plain.ToCanonicalJson(), padded.ToCanonicalJson());
        Assert.Equal(plain.Hash(), padded.Hash());
    }

    [Fact]
    public void AnUnknownGroupAndAnUnknownExerciseAreRejected()
    {
        var json = Set(("squat", [("Spleen", 1m)]), ("ghost", [("Chest", 1m)])).ToCanonicalJson();
        Assert.Equal(["V-C02", "V-C03"], Codes(EngineConfigValidator.ContributionSet(json, null, Catalog, null)));
    }

    [Fact]
    public void ARepeatedPairIsRejected() =>
        Assert.Contains("V-C01", Codes(EngineConfigValidator.ContributionSet("""{"exercises":{"squat":{"Chest":1,"Chest":0.5}}}""", null, Catalog, null)));

    [Fact]
    public void AnActiveExerciseWithoutRowsIsRejected() =>
        Assert.Contains("V-C13", Codes(EngineConfigValidator.ContributionSet(Set(("squat", [("Quadriceps", 1m)])).ToCanonicalJson(), null, Catalog, new HashSet<string> { "squat", "bench" })));

    [Fact]
    public void ARowOfTheParentCannotDisappear()
    {
        var parent = Set(("squat", [("Quadriceps", 1m), ("Glutes", 0.5m)]));
        var child = Set(("squat", [("Quadriceps", 1m)]));
        Assert.Contains("V-C16", Codes(EngineConfigValidator.ContributionSet(child.ToCanonicalJson(), null, Catalog, null, parent)));
    }

    [Fact]
    public void AHashThatDoesNotMatchTheContentIsRejected()
    {
        var json = Set(("squat", [("Quadriceps", 1m)])).ToCanonicalJson();
        Assert.Empty(EngineConfigValidator.ContributionSet(json, EngineCanonical.Sha256Hex(json), Catalog, null));
        Assert.Contains("V-C17", Codes(EngineConfigValidator.ContributionSet(json, new string('0', 64), Catalog, null)));
    }

    // ---- V-P

    [Fact]
    public void ThePriorityModelRejectsFatigueAndOutOfRangeValues()
    {
        var model = new PriorityModelContent(new Dictionary<string, int> { ["squat"] = 150, ["ghost"] = 10 }, new Dictionary<string, string> { ["squat"] = "Nonsense" });
        Assert.Equal(["V-P03", "V-P11", "V-P20"], Codes(EngineConfigValidator.PriorityModel(model.ToCanonicalJson(), null, Catalog)));
        Assert.Contains("V-P01", Codes(EngineConfigValidator.PriorityModel("""{"legacyPriority":{},"liftSpecificity":{},"fatigueCost":{}}""", null, Catalog)));
    }

    // ---- V-E manifest

    private static readonly IReadOnlySet<int> Sets = new HashSet<int> { 1, 2 };
    private static readonly IReadOnlySet<int> Models = new HashSet<int> { 0, 1 };
    private static readonly IReadOnlySet<int> Rules = new HashSet<int> { 0, 1 };

    [Fact]
    public void TheLegacyManifestIsValid() =>
        Assert.Empty(EngineConfigValidator.Manifest(EngineConfigManifest.Legacy("0.42.0"), EngineConfigManifest.Legacy("0.42.0").Hash(), Sets, Models, Rules));

    [Fact]
    public void AManifestNeedsItsThreeIdsToExistAndItsHashToMatch()
    {
        var m = EngineConfigManifest.Legacy("0.42.0") with { ContributionSet = 9, PriorityModel = -1 };
        Assert.Equal(["V-E01", "V-E02", "V-E04"], Codes(EngineConfigValidator.Manifest(m, new string('0', 64), Sets, Models, Rules)));
    }

    [Fact]
    public void AManifestCannotChangeCoefficientsAndPrioritiesOrRulesAtOnce()
    {
        var parent = EngineConfigManifest.Legacy("0.42.0");
        Assert.Contains("V-E05", Codes(EngineConfigValidator.Manifest(
            parent with { ConfigId = 2, ContributionSet = 2, PriorityModel = 1, ChangeKind = "coefficients", ParentConfigId = 1 }, null, Sets, Models, Rules, parent)));
        Assert.Contains("V-E05", Codes(EngineConfigValidator.Manifest(
            parent with { ConfigId = 2, ContributionSet = 2, SelectionRule = 1, ChangeKind = "selection", ParentConfigId = 1 }, null, Sets, Models, Rules, parent)));
        Assert.Empty(EngineConfigValidator.Manifest(parent with { ConfigId = 2, PriorityModel = 1, ChangeKind = "priorities", ParentConfigId = 1 }, null, Sets, Models, Rules, parent));
        Assert.Contains("V-E05", Codes(EngineConfigValidator.Manifest(parent with { ConfigId = 2, PriorityModel = 1, ChangeKind = "coefficients", ParentConfigId = 1 }, null, Sets, Models, Rules, parent)));
    }

    // ---- V-E activation log

    private static ActivationRecord Line(long id, string name, int config, string scope, string at, bool shadow = false) =>
        new(id, name, config, scope, DateTimeOffset.Parse(at), shadow);

    private static readonly IReadOnlySet<int> Known = new HashSet<int> { 1, 2 };

    [Fact]
    public void ALogWithOneParityLineIsValid() =>
        Assert.Empty(EngineConfigValidator.ActivationLog([Line(1, "a1", 1, "global", "2026-12-20T10:00:00Z")], null, Known, EngineConfigPolicy.F3));

    [Fact]
    public void TheLogRejectsUnknownConfigsDuplicateIdsAndDisorder()
    {
        var log = new[]
        {
            Line(1, "a1", 1, "global", "2026-12-20T10:00:00Z"), Line(2, "a1", 7, "global", "2026-12-19T10:00:00Z")
        };
        Assert.Equal(["V-E06", "V-E07", "V-E09"], Codes(EngineConfigValidator.ActivationLog(log, null, Known, EngineConfigPolicy.F3)));
    }

    [Fact]
    public void ThisStageOnlyAllowsTheLegacyConfigurationGlobally()
    {
        var kinds = new Dictionary<int, string> { [1] = "legacy", [2] = "priorities" };
        Assert.Contains("V-E11", Codes(EngineConfigValidator.ActivationLog([Line(1, "a1", 2, "global", "2026-12-20T10:00:00Z")], null, Known, EngineConfigPolicy.F3, kinds)));
        Assert.Contains("V-E11", Codes(EngineConfigValidator.ActivationLog([Line(1, "a1", 1, "strength", "2026-12-20T10:00:00Z")], null, Known, EngineConfigPolicy.F3, kinds)));
        Assert.Empty(EngineConfigValidator.ActivationLog([Line(1, "a1", 2, "strength", "2026-12-20T10:00:00Z")], null, Known, EngineConfigPolicy.Unrestricted, kinds));
    }

    [Fact]
    public void TheLogIsAppendOnly()
    {
        var before = new[] { Line(1, "a1", 1, "global", "2026-12-20T10:00:00Z") };
        var appended = before.Append(Line(2, "a2", 2, "global", "2026-12-21T10:00:00Z")).ToList();
        Assert.Empty(EngineConfigValidator.ActivationLog(appended, before, Known, EngineConfigPolicy.Unrestricted));
        Assert.Contains("V-E10", Codes(EngineConfigValidator.ActivationLog([Line(1, "a1", 2, "global", "2026-12-20T10:00:00Z")], before, Known, EngineConfigPolicy.Unrestricted)));
        Assert.Contains("V-E10", Codes(EngineConfigValidator.ActivationLog([], before, Known, EngineConfigPolicy.Unrestricted)));
    }

    // ---- resolver

    private static readonly IReadOnlyList<ActivationRecord> TwoLines =
    [
        Line(1, "a1", 1, "global", "2026-12-20T10:00:00Z"),
        Line(2, "a2", 2, "global", "2026-12-25T10:00:00Z")
    ];

    [Fact]
    public void ALineTakesEffectAtItsOwnInstantInclusive()
    {
        var at = DateTimeOffset.Parse("2026-12-25T10:00:00Z");
        Assert.Equal(2, EngineConfigResolver.At(TwoLines, "global", at, Known).ConfigId);
        Assert.Equal(1, EngineConfigResolver.At(TwoLines, "global", at.AddTicks(-1), Known).ConfigId);
        Assert.Equal(2, EngineConfigResolver.At(TwoLines, "global", at.AddYears(5), Known).ConfigId);
    }

    [Fact]
    public void BeforeTheFirstLineTheLegacyConfigurationAppliesAndIsMarkedAsSuch()
    {
        var found = EngineConfigResolver.At(TwoLines, "global", DateTimeOffset.Parse("2026-01-01T00:00:00Z"), Known);
        Assert.Equal(new ConfigResolution(1, ConfigSource.BeforeFirstActivation), found);
        Assert.False(found.Exact);
    }

    [Fact]
    public void AnEmptyLogFallsBackToLegacyWithAnAlertSource()
    {
        var found = EngineConfigResolver.At([], "global", DateTimeOffset.UtcNow, Known);
        Assert.Equal(new ConfigResolution(1, ConfigSource.LegacyFallback), found);
    }

    [Fact]
    public void ShadowLinesAndUnknownConfigsNeverTakeEffect()
    {
        var log = new[] { Line(1, "a1", 1, "global", "2026-12-20T10:00:00Z"), Line(2, "a2", 2, "global", "2026-12-21T10:00:00Z", shadow: true), Line(3, "a3", 99, "global", "2026-12-22T10:00:00Z") };
        Assert.Equal(1, EngineConfigResolver.At(log, "global", DateTimeOffset.Parse("2026-12-30T00:00:00Z"), Known).ConfigId);
    }

    [Fact]
    public void AScopeUsesItsOwnLineAndOtherwiseTheGlobalOne()
    {
        var log = new[] { Line(1, "a1", 1, "global", "2026-12-20T10:00:00Z"), Line(2, "a2", 2, "strength", "2026-12-22T10:00:00Z") };
        var after = DateTimeOffset.Parse("2026-12-30T00:00:00Z");
        Assert.Equal(2, EngineConfigResolver.At(log, "strength", after, Known).ConfigId);
        Assert.Equal(1, EngineConfigResolver.At(log, "hypertrophy", after, Known).ConfigId);
        Assert.Equal(1, EngineConfigResolver.At(log, "strength", DateTimeOffset.Parse("2026-12-21T00:00:00Z"), Known).ConfigId);
    }

    [Fact]
    public void TwoLinesAtTheSameInstantAreOrderedByTheirPositionInTheLog()
    {
        var log = new[] { Line(1, "a1", 1, "global", "2026-12-20T10:00:00Z"), Line(2, "a2", 2, "global", "2026-12-20T10:00:00Z") };
        Assert.Equal(2, EngineConfigResolver.At(log, "global", DateTimeOffset.Parse("2026-12-20T10:00:00Z"), Known).ConfigId);
    }

    [Fact]
    public void AStoredIdIsExactAnUnknownOneIsNotReconstructibleAndNothingIsSubstituted()
    {
        var date = DateTimeOffset.Parse("2026-12-26T00:00:00Z");
        Assert.Equal(new ConfigResolution(1, ConfigSource.Stored), EngineConfigResolver.ForRecord(1, date, TwoLines, "global", Known));
        var lost = EngineConfigResolver.ForRecord(77, date, TwoLines, "global", Known);
        Assert.Equal(new ConfigResolution(null, ConfigSource.NotReconstructible), lost);
        Assert.False(lost.Reconstructible);
    }

    [Fact]
    public void ARecordWithoutIdIsResolvedByItsDateAndMarkedApproximate()
    {
        var byDate = EngineConfigResolver.ForRecord(null, DateTimeOffset.Parse("2026-12-26T00:00:00Z"), TwoLines, "global", Known);
        Assert.Equal(new ConfigResolution(2, ConfigSource.ResolvedByDate), byDate);
        Assert.False(byDate.Exact);
        var old = EngineConfigResolver.ForRecord(null, DateTimeOffset.Parse("2026-01-01T00:00:00Z"), TwoLines, "global", Known);
        Assert.Equal(ConfigSource.BeforeFirstActivation, old.Source);
    }

    [Fact]
    public void ARecordWithNeitherIdNorDateIsNotReconstructible() =>
        Assert.Equal(ConfigSource.NotReconstructible, EngineConfigResolver.ForRecord(null, null, TwoLines, "global", Known).Source);
}
