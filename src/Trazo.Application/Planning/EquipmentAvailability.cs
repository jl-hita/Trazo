namespace Trazo.Application.Planning;

/// <summary>What the equipment list of a profile says about the person's material. The list stays a list of strings (no schema change); the meaning is in the contract below.</summary>
public enum EquipmentState
{
    /// <summary>The list is empty: nobody said anything (a plan created before the question existed, or a client that did not ask). The generator applies no filter, as it always has.</summary>
    Unspecified,
    /// <summary>The list is exactly <c>["any"]</c>: the person said everything can be used. The generator applies no filter, and the trace can say it was a statement and not a silence.</summary>
    Unrestricted,
    /// <summary>The list is exactly <c>["none"]</c>: the person has no material. Only exercises that need none remain.</summary>
    None,
    /// <summary>The list names the material the person has: exactly those items are available.</summary>
    Allowed
}

/// <summary>
/// D-29. Four states of the PERSON'S answer, told apart without a migration: an empty list never means "has nothing" and "has nothing" never means "unknown".
/// "Not evaluated" is deliberately NOT a fifth state of the person: it describes an evaluation that did not apply the material filter, so it belongs to the
/// observation (the trace already has a not-evaluated state), not to the profile. A client that sends nothing keeps the behaviour it always had.
/// </summary>
public static class EquipmentAvailability
{
    /// <summary>The entry that stands for being able to use everything. Never the name of a piece of equipment.</summary>
    public const string Unrestricted = "any";

    public static EquipmentState Of(IReadOnlyList<string>? equipment)
    {
        if (equipment is null || equipment.Count == 0) return EquipmentState.Unspecified;
        if (equipment.Count == 1 && string.Equals(equipment[0], Unrestricted, StringComparison.Ordinal)) return EquipmentState.Unrestricted;
        if (equipment.Count == 1 && string.Equals(equipment[0], PlanProfileParser.NoEquipment, StringComparison.Ordinal)) return EquipmentState.None;
        return EquipmentState.Allowed;
    }

    /// <summary>Whether the generator will filter exercises by material for this list. Unspecified and unrestricted never filter.</summary>
    public static bool Filters(IReadOnlyList<string>? equipment) => Of(equipment) is EquipmentState.None or EquipmentState.Allowed;
}
