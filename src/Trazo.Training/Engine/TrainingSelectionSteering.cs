namespace Trazo.Training;

// F5.9: an optional capability of an observer, used ONLY by the shadow evaluation (never by production). A caller that wants to know what the generator would produce if a
// given hole took a given candidate hands the generator an observer that also implements this interface. The generator asks it, at each hole it is about to resolve, which of
// the eligible candidates it prefers; the answer is honoured only when it is one of them, and everything downstream (time, ceilings, the next holes, the next blocks) then
// follows from that choice as it would from any other. An observer that does not implement it, or answers null, leaves the generator exactly as it is: nothing here names a
// rule, a configuration or a candidate set, and a test pins that a run without steering is byte-identical to one that never knew this existed.

/// <summary>A hole about to be resolved. <see cref="Eligible"/> is the list the generator itself chooses among, in the order it holds it.</summary>
public sealed record SteeringPoint(int Attempt, string GapId, GapKind Kind, bool Leads, IReadOnlyList<string> Eligible);

public interface ISelectionSteering
{
    /// <summary>The id of the eligible candidate this hole should take, or null to leave the generator's own choice. Called at most once per hole.</summary>
    string? Prefer(SteeringPoint point);
}
