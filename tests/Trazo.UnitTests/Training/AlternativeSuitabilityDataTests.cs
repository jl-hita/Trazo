using Trazo.Training;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// F13 design study (no behaviour change). What the finder already says about every pair of the real catalogue, measured, so that a presentation of "how suitable is this alternative"
/// is built only on facts that exist. The invariants below are the ones a presentation would rely on; the distribution is written to the test output for the design document.
/// </summary>
public sealed class AlternativeSuitabilityDataTests
{
    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();

    private sealed record Pair(string From, TrainingExerciseAlternative To);

    private static IReadOnlyList<Pair> AllPairs()
    {
        var pairs = new List<Pair>();
        foreach (var c in Real.OrderBy(c => c.ExerciseId, StringComparer.Ordinal))
        {
            var result = TrainingExerciseAlternativeFinder.Find(c.ExerciseId, c.PrimaryMuscleGroups, Real.ToList(), new HashSet<string>(StringComparer.OrdinalIgnoreCase), null, null, null, 10);
            pairs.AddRange(result.Alternatives.Select(a => new Pair(c.ExerciseId, a)));
        }
        return pairs;
    }

    [Fact]
    public void TheThreeCategoriesFollowTheFactsTheyAreMadeOfAndNeverOverclaim()
    {
        var pairs = AllPairs();
        Assert.NotEmpty(pairs);
        foreach (var p in pairs)
        {
            Assert.NotNull(p.To.Similarity);                                                           // the replaced exercise is in the catalogue, so a statement exists
            if (p.To.Similarity == TrainingAlternativeSimilarity.Same)
            {
                Assert.Empty(p.To.LostMuscles); Assert.Empty(p.To.LostFunctions); Assert.False(p.To.LessLoadable);   // "same" never hides a loss
            }
            if (p.To.LostMuscles.Count > 0 || p.To.LostFunctions.Count > 0)
                Assert.Equal(TrainingAlternativeSimilarity.Different, p.To.Similarity);                  // a loss is always "different"
        }
    }

    [Fact]
    public void TheFinderIsDeterministicOverTheWholeCatalogue()
    {
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(AllPairs()), System.Text.Json.JsonSerializer.Serialize(AllPairs()));
    }

    [Fact]
    public void TheDistributionOfWhatTheFinderSaysIsMeasured()
    {
        var pairs = AllPairs();
        var by = pairs.GroupBy(p => p.To.Similarity).ToDictionary(g => g.Key ?? "none", g => g.Count());
        var samePattern = pairs.Count(p => Real.Single(c => c.ExerciseId == p.From).MovementPattern.ToString() == p.To.MovementPattern);
        var lessLoadable = pairs.Count(p => p.To.LessLoadable);
        var similarLess = pairs.Count(p => p.To.Similarity == TrainingAlternativeSimilarity.Similar && p.To.LessLoadable);
        var lostMuscle = pairs.Count(p => p.To.LostMuscles.Count > 0); var lostFunction = pairs.Count(p => p.To.LostFunctions.Count > 0);
        var matchLevels = string.Join(", ", pairs.GroupBy(p => p.To.MatchLevel).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}"));
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "alternatives-distribution.txt"),
            $"pairs={pairs.Count}; " + string.Join("; ", by.OrderBy(k => k.Key).Select(k => $"{k.Key}={k.Value}")) +
            $"; samePattern={samePattern}; lessLoadable={lessLoadable}; similarAndLessLoadable={similarLess}; lostMuscle={lostMuscle}; lostFunction={lostFunction}; matchLevels=[{matchLevels}]");
        Assert.True(by.Values.Sum() == pairs.Count);
    }
}
