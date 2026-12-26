using System.Globalization;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// How much of an aspect of a decision can be demonstrated. <see cref="NotApplicable"/> (the aspect does not exist for this decision, for example the
/// engine's reasons for a choice the user made) is not the same as <see cref="NotRecorded"/> (it exists but nothing stored proves it).
/// </summary>
public enum ExplanationBasis { Demonstrated, Partial, NotRecorded, NotApplicable }

/// <summary>The nine aspects an explanation can speak about. Each is its own section so one never stands in for another.</summary>
public static class ExplanationAspects
{
    public const string IntrinsicPriority = "intrinsicPriority";
    public const string ProgrammaticNeed = "programmaticNeed";
    public const string ChoiceAgainstOthers = "choiceAgainstOthers";
    public const string Constraints = "constraints";
    public const string Continuity = "continuity";
    public const string VolumeChange = "volumeChange";
    public const string Participation = "participation";
    public const string Uncertainty = "uncertainty";
    public const string Authorship = "authorship";

    /// <summary>The aspects the engine alone can state: they describe why the engine chose, so they exist only for a choice that is still the engine's.</summary>
    public static readonly IReadOnlyList<string> EngineReasons = [IntrinsicPriority, ProgrammaticNeed, ChoiceAgainstOthers, Constraints, Continuity];

    public static readonly IReadOnlyList<string> All =
        [IntrinsicPriority, ProgrammaticNeed, ChoiceAgainstOthers, Constraints, Continuity, VolumeChange, Participation, Uncertainty, Authorship];
}

/// <summary>One demonstrated statement: a stable code and its values, never user-facing text.</summary>
public sealed record ExplanationFact(string Code, IReadOnlyDictionary<string, string> Values);

public sealed record ExplanationSection(string Aspect, ExplanationBasis Basis, IReadOnlyList<ExplanationFact> Facts);

/// <summary>
/// What the engine recorded when it chose an exercise (the facts a selection recorder will supply). A null aspect means the engine recorded nothing for
/// it, which an explanation reports as <see cref="ExplanationBasis.NotRecorded"/>. <see cref="Truncated"/> says the record is incomplete.
/// </summary>
public sealed record EngineSelectionFacts(
    IReadOnlyList<ExplanationFact>? IntrinsicPriority, IReadOnlyList<ExplanationFact>? ProgrammaticNeed, IReadOnlyList<ExplanationFact>? ChoiceAgainstOthers,
    IReadOnlyList<ExplanationFact>? Constraints, IReadOnlyList<ExplanationFact>? Continuity, bool Truncated);

/// <summary>
/// The data a future screen renders. It carries no text: the sentences come from templates keyed by fact code. It is built from decisions that were
/// stored; an aspect with nothing stored behind it says so, and an engine reason is never attached to a choice the user made.
/// </summary>
public sealed record DecisionExplanation(
    string Schema, string ExerciseId, string? Author, bool EngineReasonApplies, ExplanationBasis Basis,
    IReadOnlyList<ExplanationSection> Sections, IReadOnlyList<DecisionLink> Chain, Guid? EndedBy = null);

public static class DecisionExplanations
{
    public const string Schema = "decision-explanation/1";

    public static DecisionExplanation ForSlot(
        SlotAuthorship slot, DecisionRecord? decision, EngineSelectionFacts? engine, VolumeChange? volume)
    {
        var sections = new List<ExplanationSection>();
        // 1-5: the engine's own reasons exist only while the exercise is still the engine's selection.
        if (slot.EngineReasonApplies)
        {
            sections.Add(Engine(ExplanationAspects.IntrinsicPriority, engine, engine?.IntrinsicPriority));
            sections.Add(Engine(ExplanationAspects.ProgrammaticNeed, engine, engine?.ProgrammaticNeed));
            sections.Add(Engine(ExplanationAspects.ChoiceAgainstOthers, engine, engine?.ChoiceAgainstOthers));
            sections.Add(Engine(ExplanationAspects.Constraints, engine, engine?.Constraints));
            sections.Add(Engine(ExplanationAspects.Continuity, engine, engine?.Continuity));
        }
        else
            foreach (var aspect in ExplanationAspects.EngineReasons) sections.Add(new(aspect, ExplanationBasis.NotApplicable, []));
        sections.Add(VolumeSection(volume));
        sections.Add(ParticipationSection(volume));
        sections.Add(AuthorshipSection(slot, decision));
        sections.Insert(sections.Count - 1, Uncertainty(sections));
        var applicable = sections.Where(s => s.Aspect != ExplanationAspects.Uncertainty && s.Basis != ExplanationBasis.NotApplicable).ToList();
        var basis = applicable.All(s => s.Basis == ExplanationBasis.Demonstrated) ? ExplanationBasis.Demonstrated
            : applicable.All(s => s.Basis == ExplanationBasis.NotRecorded) ? ExplanationBasis.NotRecorded : ExplanationBasis.Partial;
        return new(Schema, slot.ExerciseId, slot.Author, slot.EngineReasonApplies, basis, sections, slot.Chain, slot.EndedBy);
    }

    private static ExplanationSection Engine(string aspect, EngineSelectionFacts? record, IReadOnlyList<ExplanationFact>? facts)
    {
        if (record is null || facts is null) return new(aspect, ExplanationBasis.NotRecorded, []);
        return new(aspect, record.Truncated ? ExplanationBasis.Partial : ExplanationBasis.Demonstrated, facts);
    }

    private static string N(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static ExplanationSection VolumeSection(VolumeChange? volume)
    {
        if (volume is null) return new(ExplanationAspects.VolumeChange, ExplanationBasis.NotRecorded, []);
        var facts = new List<ExplanationFact>();
        foreach (var m in volume.Muscles)
        {
            facts.Add(new("VOLUME.CHANGE", new Dictionary<string, string>
            {
                ["muscle"] = m.Muscle.ToString(), ["before"] = N(m.Before?.TotalEquivalent ?? 0m), ["after"] = N(m.After?.TotalEquivalent ?? 0m), ["difference"] = N(m.TotalDelta),
                ["directSetsDelta"] = m.DirectSetsDelta.ToString(CultureInfo.InvariantCulture), ["directCreditedDelta"] = N(m.DirectCreditedDelta), ["secondaryCreditedDelta"] = N(m.SecondaryCreditedDelta),
                ["responsible"] = string.Join(',', m.Exercises.Select(e => e.ExerciseId)), ["author"] = volume.Author ?? string.Empty
            }));
            foreach (var e in m.Exercises.Where(e => e.ReplacedExerciseId is not null))
                facts.Add(new("VOLUME.CAUSE", new Dictionary<string, string>
                    { ["cause"] = "SWAP", ["muscle"] = m.Muscle.ToString(), ["exerciseId"] = e.ExerciseId, ["replaced"] = e.ReplacedExerciseId!, ["author"] = volume.Author ?? string.Empty }));
        }
        return new(ExplanationAspects.VolumeChange, ExplanationBasis.Demonstrated, facts);
    }

    /// <summary>Participation without an estimated magnitude is stated as such and never as a number: it is not zero and it is not summed.</summary>
    private static ExplanationSection ParticipationSection(VolumeChange? volume)
    {
        if (volume is null) return new(ExplanationAspects.Participation, ExplanationBasis.NotRecorded, []);
        var facts = new List<ExplanationFact>();
        foreach (var m in volume.Muscles)
        {
            if (m.NotEstimatedSetsDelta != 0 || (m.After?.SetsParticipatingNotEstimated ?? 0) > 0 || (m.Before?.SetsParticipatingNotEstimated ?? 0) > 0)
                facts.Add(new("PARTICIPATION.NOT_ESTIMATED", new Dictionary<string, string>
                {
                    ["muscle"] = m.Muscle.ToString(), ["setsBefore"] = (m.Before?.SetsParticipatingNotEstimated ?? 0).ToString(CultureInfo.InvariantCulture),
                    ["setsAfter"] = (m.After?.SetsParticipatingNotEstimated ?? 0).ToString(CultureInfo.InvariantCulture)
                }));
            if ((m.After?.SetsParticipationUnknown ?? 0) > 0 || (m.Before?.SetsParticipationUnknown ?? 0) > 0)
                facts.Add(new("PARTICIPATION.UNKNOWN", new Dictionary<string, string>
                {
                    ["muscle"] = m.Muscle.ToString(), ["setsBefore"] = (m.Before?.SetsParticipationUnknown ?? 0).ToString(CultureInfo.InvariantCulture),
                    ["setsAfter"] = (m.After?.SetsParticipationUnknown ?? 0).ToString(CultureInfo.InvariantCulture)
                }));
        }
        return new(ExplanationAspects.Participation, ExplanationBasis.Demonstrated, facts);
    }

    private static ExplanationSection AuthorshipSection(SlotAuthorship slot, DecisionRecord? decision)
    {
        var facts = new List<ExplanationFact>();
        if (slot.Author is null)
        {
            facts.Add(new("AUTHOR.UNRECORDED", new Dictionary<string, string> { ["exerciseId"] = slot.ExerciseId }));
            return new(ExplanationAspects.Authorship, ExplanationBasis.NotRecorded, facts);
        }
        facts.Add(new("AUTHOR.IS", new Dictionary<string, string> { ["author"] = slot.Author, ["exerciseId"] = slot.ExerciseId }));
        if (decision is { Kind: DecisionKinds.Swap } swap)
        {
            facts.Add(new("AUTHOR.SWAP", new Dictionary<string, string>
            {
                ["from"] = swap.OriginalExerciseId ?? string.Empty, ["to"] = swap.ReplacementExerciseId ?? string.Empty, ["scope"] = swap.Scope ?? string.Empty,
                ["status"] = swap.Status, ["sessionsApplied"] = swap.SessionsApplied.ToString(CultureInfo.InvariantCulture)
            }));
            // The finder's statement about the pair, as it was said then; the three categories stay distinct and none is renamed.
            if (swap.Comparison is { } c)
                facts.Add(new("COMPARISON.FINDER", new Dictionary<string, string>
                {
                    ["matchLevel"] = c.MatchLevel, ["similarity"] = c.Similarity ?? string.Empty, ["lostMuscles"] = string.Join(',', c.LostMuscles),
                    ["lostFunctions"] = string.Join(',', c.LostFunctions), ["lessLoadable"] = c.LessLoadable ? "true" : "false"
                }));
        }
        if (decision is { Kind: DecisionKinds.Addition })
            facts.Add(new("AUTHOR.ADDITION", new Dictionary<string, string> { ["exerciseId"] = decision.ReplacementExerciseId ?? string.Empty }));
        foreach (var link in slot.Chain.Skip(1))
            facts.Add(new("AUTHOR.SUPERSEDED", new Dictionary<string, string> { ["author"] = link.Author, ["kind"] = link.Kind, ["exerciseId"] = link.ReplacementExerciseId ?? string.Empty }));
        if (slot.Chain.Count > 0 && slot.Chain[^1].Basis == SupersedesBasis.EngineSelection)
            facts.Add(new("AUTHOR.SUPERSEDED", new Dictionary<string, string> { ["author"] = VolumeAuthors.Engine, ["kind"] = "selection", ["exerciseId"] = slot.Chain[^1].OriginalExerciseId ?? string.Empty }));
        return new(ExplanationAspects.Authorship, ExplanationBasis.Demonstrated, facts);
    }

    /// <summary>Lists the aspects that exist for this decision but have nothing stored behind them, so a screen says "not recorded" instead of inventing a reason.</summary>
    private static ExplanationSection Uncertainty(IReadOnlyList<ExplanationSection> sections)
    {
        var facts = sections.Where(s => s.Basis is ExplanationBasis.NotRecorded or ExplanationBasis.Partial)
            .Select(s => new ExplanationFact(s.Basis == ExplanationBasis.Partial ? "UNCERTAINTY.PARTIAL" : "UNCERTAINTY.NOT_RECORDED", new Dictionary<string, string> { ["aspect"] = s.Aspect })).ToList();
        return new(ExplanationAspects.Uncertainty, facts.Count == 0 ? ExplanationBasis.NotApplicable : ExplanationBasis.Demonstrated, facts);
    }
}

/// <summary>Who may read explanations. Explanations accompany an automated decision; they never are one, so a manual plan has none to read.</summary>
public enum ExplanationAccess { None, Full, ReadOnlyHistory }

public static class ExplanationPolicy
{
    /// <summary>
    /// Premium with a generated plan reads everything; a lapsed Premium keeps reading what was already recorded for the plan; a Free user, or any user with a
    /// manual plan, receives nothing decision-related (no recommendation hides inside an explanation).
    /// </summary>
    public static ExplanationAccess For(bool premium, bool planGeneratedByEngine, bool lapsed)
    {
        if (!planGeneratedByEngine) return ExplanationAccess.None;
        if (premium) return lapsed ? ExplanationAccess.ReadOnlyHistory : ExplanationAccess.Full;
        return lapsed ? ExplanationAccess.ReadOnlyHistory : ExplanationAccess.None;
    }
}
