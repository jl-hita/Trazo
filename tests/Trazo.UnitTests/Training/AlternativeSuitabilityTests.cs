using System.Text.Json;
using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>F13: the suitability category of an alternative, by fixed rules over what the search returns, checked on every pair of the real catalogue.</summary>
public sealed class AlternativeSuitabilityTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();

    private static TrainingExerciseAlternative Alt(string similarity, string level = "pattern", bool less = false, string[]? lostMuscles = null, string[]? lostFunctions = null) =>
        new("x", "v1", "X", "Push", ["Chest"], [], ["barbell"], level, false)
        { Similarity = similarity, LostMuscles = lostMuscles ?? [], LostFunctions = lostFunctions ?? [], LessLoadable = less };

    [Theory]
    [InlineData("same", "pattern", false, AlternativeSuitabilityCategory.Matches)]
    [InlineData("similar", "pattern", false, AlternativeSuitabilityCategory.Close)]
    [InlineData("similar", "pattern", true, AlternativeSuitabilityCategory.Partial)]
    [InlineData("similar", "muscles", false, AlternativeSuitabilityCategory.Partial)]
    [InlineData("same", "pattern", true, AlternativeSuitabilityCategory.Partial)]
    [InlineData("different", "pattern", false, AlternativeSuitabilityCategory.Different)]
    public void TheCategoryFollowsTheFixedRules(string similarity, string level, bool less, string expected) =>
        Assert.Equal(expected, TrainingAlternativeSuitability.Of(Alt(similarity, level, less))!.Category);

    [Fact]
    public void AnyLossIsDifferentWhateverElseTheSearchSaid()
    {
        Assert.Equal(AlternativeSuitabilityCategory.Different, TrainingAlternativeSuitability.Of(Alt("similar", lostMuscles: ["Triceps"]))!.Category);
        Assert.Equal(AlternativeSuitabilityCategory.Different, TrainingAlternativeSuitability.Of(Alt("same", lostFunctions: ["Stabiliser"]))!.Category);
    }

    [Fact]
    public void APairTheSearchCouldNotCompareHasNoSuitabilityAtAll() =>
        Assert.Null(TrainingAlternativeSuitability.Of(Alt("same") with { Similarity = null }));

    [Fact]
    public void WhatTheCatalogueCannotCompareIsListedAsNotComparedAndNothingClaimsEquivalence()
    {
        var s = TrainingAlternativeSuitability.Of(Alt("same"))!;
        foreach (var d in new[] { SuitabilityDimensions.HypertrophyEquivalence, SuitabilityDimensions.ProgressionBeyondLoad, SuitabilityDimensions.KnownLimitations })
            Assert.Equal(SuitabilityState.NotCompared, s.Dimensions.Single(x => x.Dimension == d).State);
        Assert.DoesNotContain("equivalent", JsonSerializer.Serialize(s), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("equivalente", JsonSerializer.Serialize(s), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OverTheWholeRealCatalogueTheCategoryIsConsistentWithTheFactsAndDeterministic()
    {
        var all = new List<(string From, TrainingExerciseAlternative To)>();
        foreach (var c in Real.OrderBy(c => c.ExerciseId, StringComparer.Ordinal))
            all.AddRange(TrainingExerciseAlternativeFinder.Find(c.ExerciseId, c.PrimaryMuscleGroups, Real.ToList(), new HashSet<string>(StringComparer.OrdinalIgnoreCase), null, null, null, 10)
                .Alternatives.Select(a => (c.ExerciseId, a)));
        Assert.NotEmpty(all);
        var counts = new Dictionary<string, int>();
        foreach (var (_, a) in all)
        {
            var s = TrainingAlternativeSuitability.Of(a)!;
            counts[s.Category] = counts.GetValueOrDefault(s.Category) + 1;
            if (s.Category == AlternativeSuitabilityCategory.Matches) { Assert.Empty(a.LostMuscles); Assert.Empty(a.LostFunctions); Assert.False(a.LessLoadable); Assert.Equal("pattern", a.MatchLevel); }
            if (a.LostMuscles.Count > 0 || a.LostFunctions.Count > 0) Assert.Equal(AlternativeSuitabilityCategory.Different, s.Category);
            Assert.Equal(JsonSerializer.Serialize(s), JsonSerializer.Serialize(TrainingAlternativeSuitability.Of(a)));
        }
        Assert.All(counts.Keys, k => Assert.Contains(k, AlternativeSuitabilityCategory.All));
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "suitability-distribution.txt"), string.Join("; ", counts.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}")) + $"; pairs={all.Count}");
    }
}
