using Trazo.Application.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>D-43 (F9.6): the two pairs that were separated only by reasoning are at the same, more conservative tier, and nothing else changed.</summary>
public sealed class F96PairEqualisationTests
{
    private static readonly PriorityCandidateSet Set = PriorityCandidateFixture.Set;

    [Theory]
    [InlineData("cable-fly", "db-fly", "Chest")]
    [InlineData("cable-lateral-raise", "lateral-raise", "Deltoids")]
    public void EachPairHasTheSameTierAndItIsTheMoreConservativeOfTheTwoPreviousOnes(string cable, string free, string group)
    {
        var previous = PreEqualisation.PreviousCells.Single(c => c.ExerciseId == cable);
        var now = Set.HypertrophyOf(cable, group)!;
        var other = Set.HypertrophyOf(free, group)!;
        Assert.Equal(HypertrophyTier.High, previous.Tier);      // the tier the cable cell had
        Assert.Equal(HypertrophyTier.Medium, other.Tier);       // the tier the free-weight cell has always had
        Assert.Equal(other.Tier, now.Tier);                     // the common tier is the lower one: nothing went up
        Assert.Equal(CellConfidence.Low, now.Confidence);       // provisional, low confidence
        Assert.NotEqual(EvidenceBasis.DirectEvidence, now.Basis);
        Assert.DoesNotContain(now.RationaleKey, PriorityCandidateData.CitedKeys);
    }

    [Fact]
    public void TheDifferenceInResistanceProfileStaysDocumentedButIsNotPresentedAsADemonstratedDifferenceOrAComparativeTrial()
    {
        foreach (var key in new[] { "PAIR-FLY", "PAIR-LATERAL" })
        {
            var text = PriorityCandidateData.Rationales[key];
            Assert.Contains("D-43", text);
            Assert.Contains("resistance", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("biomechanical", text, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Contains("No trial compares the two", PriorityCandidateData.Rationales["PAIR-FLY"]);
        Assert.Contains("NOT of demonstrated hypertrophy", PriorityCandidateData.Rationales["PAIR-FLY"]);
        Assert.Contains("One small trial", PriorityCandidateData.Rationales["PAIR-LATERAL"]);
        Assert.Contains("Larsen", PriorityCandidateData.Rationales["PAIR-LATERAL"]);
    }

    [Fact]
    public void NoOtherCellChanged_PuttingTheTwoPreviousCellsBackGivesTheExactPreviousSetHash()
    {
        Assert.Equal("e8861ce857feda3211c775c573310251a64f624d77cf50ff51ffbe986f595a2b", PreEqualisation.Of(Set).Hash());
        Assert.Equal("98e588ae6e09fdaf21efeeaea4cfe4d3085273a760d32681ac562332ecd40bca", Set.Hash());
        var changed = Set.Hypertrophy.Where(c => PreEqualisation.Of(Set).HypertrophyOf(c.ExerciseId, c.Group) != c).Select(c => c.ExerciseId).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["cable-fly", "cable-lateral-raise"], changed);
        Assert.Equal(PreEqualisation.Of(Set).Lifts, Set.Lifts);
    }
}
