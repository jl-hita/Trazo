using System.Text.Json;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>The trace of a block says which engine configuration produced it, and the shadow comparison shows a difference without causing one.</summary>
public sealed class EngineTraceAndShadowTests
{
    private static readonly EngineConfigStamp Stamp = new(1, 1, 0, 0, EngineConfigManifest.Legacy("0.42.0").Hash(), "Activation");

    private static GenerationTrace Capture(EngineConfigStamp? stamp)
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        var catalog = RealCatalog.Candidates();
        var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, ["barbell", "bench", "dumbbell", "cable", "machine"],
            null, null, 12, 75, TrainingProgramSplit.UpperLower);
        var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);
        var generation = MesocycleGenerator.Generate(profile, 7, slot, catalog);
        return MesocycleGenerationTrace.Capture(profile, 7, slot, catalog, generation, 0, false, null, LoadReferenceSelection.None, null,
            DateTimeOffset.Parse("2026-12-20T10:00:00Z"), engineConfig: stamp);
    }

    // ---- trace v6

    [Fact]
    public void TheTraceCarriesTheThreeIdentifiersTheManifestHashAndHowItWasFound()
    {
        var trace = Capture(Stamp);
        Assert.Equal(6, trace.SnapshotSchemaVersion);
        Assert.Equal(1, trace.EngineConfigId);
        using var document = JsonDocument.Parse(trace.SnapshotJson);
        var config = document.RootElement.GetProperty("engineConfig");
        Assert.Equal((1, 1, 0, 0), (config.GetProperty("configId").GetInt32(), config.GetProperty("contributionSet").GetInt32(),
            config.GetProperty("priorityModel").GetInt32(), config.GetProperty("selectionRule").GetInt32()));
        Assert.Equal(Stamp.ManifestHash, config.GetProperty("manifestHash").GetString());
        Assert.Equal("Activation", config.GetProperty("source").GetString());
        Assert.Equal(6, document.RootElement.GetProperty("schemaVersion").GetInt32());
    }

    [Fact]
    public void WithoutAResolvedConfigurationTheTraceSaysNullAndInventsNothing()
    {
        var trace = Capture(null);
        Assert.Null(trace.EngineConfigId);
        using var document = JsonDocument.Parse(trace.SnapshotJson);
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("engineConfig").ValueKind);
    }

    [Fact]
    public void ABlockOfTheEarlierLayoutStaysReadable()
    {
        // A v5 snapshot has no engineConfig field; reading it as JSON gives "no configuration recorded", it is not an error.
        using var document = JsonDocument.Parse("""{"schemaVersion":5,"engineVersion":"0.42.0"}""");
        Assert.False(document.RootElement.TryGetProperty("engineConfig", out _));
    }

    [Fact]
    public void TheSameInputsGiveTheSameTrace() => Assert.Equal(Capture(Stamp).SnapshotJson, Capture(Stamp).SnapshotJson);

    // ---- shadow

    private static IReadOnlyList<ShadowCase> Cases()
    {
        var cases = new List<ShadowCase>();
        foreach (var goal in Enum.GetValues<TrainingGoal>())
        foreach (var experience in Enum.GetValues<TrainingExperience>())
        foreach (var (split, days) in new[] { (TrainingProgramSplit.Automatic, 3), (TrainingProgramSplit.UpperLower, 4), (TrainingProgramSplit.PushPullLegs, 6) })
        foreach (var equipment in new[] { Array.Empty<string>(), new[] { "barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar" } })
            cases.Add(new($"{goal}|{experience}|{split}|{days}|eq{equipment.Length}",
                PlanTestCatalog.Profile(goal, experience, days, equipment, null, null, 12, 75, split), 7, new MesocycleSlot(1, 1, "accumulation", 1, 4)));
        return cases;
    }

    [Fact]
    public void TheLegacyConfigurationAgainstItselfDoesNotDifferInASinglePosition()
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        var items = RealCatalog.Items();
        var current = ExerciseCandidateMapper.Map(items, EngineContext.CatalogFacts).Candidates;
        var alternative = ExerciseCandidateMapper.MapCatalogFacts(items).Candidates;
        var report = EngineShadow.Compare(Cases(), current, alternative);
        Assert.Equal(0, report.Changed);
        Assert.Equal(0, report.NotEvaluable);
        Assert.Equal(report.Positions, report.Unchanged);
        Assert.True(report.Positions > 1000, $"only {report.Positions} positions were compared");
        Assert.Empty(report.Differences);
    }

    /// <summary>A priority model only for the test: every exercise whose id starts with a letter before "m" gets the highest priority.</summary>
    private static IExercisePriorityProvider Skewed() => new SkewedPriorities();

    private sealed class SkewedPriorities : IExercisePriorityProvider
    {
        public bool Covers(string exerciseId) => true;
        public int LegacyPriority(string exerciseId, int catalogValue) => string.CompareOrdinal(exerciseId, "m") < 0 ? 100 : 0;
        public string LiftSpecificity(string exerciseId, string catalogValue) => catalogValue;
    }

    [Fact]
    public void ADifferentPriorityModelShowsUpAsClassifiedDifferencesWithOnlyIdentifiers()
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        var items = RealCatalog.Items();
        var current = ExerciseCandidateMapper.MapCatalogFacts(items).Candidates;
        var alternative = ExerciseCandidateMapper.Map(items, new EngineContext(CatalogFactsProvider.Instance, Skewed())).Candidates;
        var report = EngineShadow.Compare(Cases(), current, alternative);

        Assert.True(report.Changed > 0, "the test model must change something or it proves nothing");
        Assert.Equal(report.Positions, report.Unchanged + report.Changed + report.NotEvaluable);
        Assert.All(report.Differences, d => Assert.True(d.Category is ShadowCategory.Changed or ShadowCategory.NotEvaluable));
        Assert.All(report.Differences.Where(d => d.Category == ShadowCategory.Changed), d => Assert.NotEqual(d.Current, d.Alternative));
        var text = report.ToText();
        Assert.DoesNotContain("@", text);                            // identifiers of cases and exercises, nothing about a person
        Assert.Equal(text, EngineShadow.Compare(Cases(), current, alternative).ToText());           // deterministic
        Assert.Equal(report.Hash(), EngineShadow.Compare(Cases(), current, alternative).Hash());
    }

    [Fact]
    public void ComparingDoesNotChangeWhatTheCurrentConfigurationGenerates()
    {
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        var items = RealCatalog.Items();
        var current = ExerciseCandidateMapper.MapCatalogFacts(items).Candidates;
        var alternative = ExerciseCandidateMapper.Map(items, new EngineContext(CatalogFactsProvider.Instance, Skewed())).Candidates;
        var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, TrainingExperience.Intermediate, 4, ["barbell", "bench", "dumbbell", "cable", "machine"],
            null, null, 12, 75, TrainingProgramSplit.UpperLower);
        var slot = new MesocycleSlot(1, 1, "accumulation", 1, 4);

        string Real() => string.Join("\n", MesocycleGenerator.Generate(profile, 7, slot, current).Sessions.Select(s => s.PrescriptionJson));
        var before = Real();
        _ = EngineShadow.Compare(Cases().Take(10).ToList(), current, alternative);
        Assert.Equal(before, Real());
    }

    [Fact]
    public void AGenerationThatFailsIsNeverReportedAsUnchanged()
    {
        var items = RealCatalog.Items();
        var current = ExerciseCandidateMapper.MapCatalogFacts(items).Candidates;
        var none = new List<TrainingExerciseCandidate>();                      // a catalog nothing can be generated from
        var profile = PlanTestCatalog.Profile(TrainingGoal.Hypertrophy, TrainingExperience.Beginner, 3, [], null, null, 12, 75, TrainingProgramSplit.FullBody);
        var report = EngineShadow.Compare([new("empty", profile, 7, new MesocycleSlot(1, 1, "accumulation", 1, 4))], current, none);
        Assert.Equal(1, report.NotEvaluable);
        Assert.Equal(0, report.Unchanged);
        Assert.Equal(ShadowCategory.NotEvaluable, Assert.Single(report.Differences).Category);
    }
}
