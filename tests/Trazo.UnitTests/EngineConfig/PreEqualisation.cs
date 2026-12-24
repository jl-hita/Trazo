using Trazo.Application.EngineConfig;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// D-43 (F9.6): the two pairs cable-fly / db-fly and cable-lateral-raise / lateral-raise were put at the same tier. Every report written before that decision (D-35, F5.9 to F5.13)
/// was built on the two cells as they were, so those reports are reproduced by putting exactly those two cells back. The cells below are the previous content, kept verbatim.
/// </summary>
internal static class PreEqualisation
{
    public static readonly IReadOnlyList<HypertrophyCell> PreviousCells =
    [
        new("cable-fly", "Chest", HypertrophyTier.High, EvidenceBasis.IndirectEvidence, CellConfidence.Low, "STRETCH-LOADABLE"),
        new("cable-lateral-raise", "Deltoids", HypertrophyTier.High, EvidenceBasis.IndirectEvidence, CellConfidence.Low, "STRETCH-LOADABLE")
    ];

    public static PriorityCandidateSet Of(PriorityCandidateSet set) =>
        new(set.Hypertrophy.Select(c => PreviousCells.FirstOrDefault(p => p.ExerciseId == c.ExerciseId && p.Group == c.Group) ?? c).ToList(), set.Lifts);
}
