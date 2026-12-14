namespace Trazo.Training;

/// <summary>What a piece of equipment does in an exercise.</summary>
public enum TrainingImplementRole
{
    /// <summary>A bar loaded with plates and held or carried: the lift can be progressed as a barbell lift.</summary>
    Barbell,
    /// <summary>A machine that provides the resistance along its own path.</summary>
    Machine,
    Cable,
    /// <summary>A weight moved freely, or the pivot that guides one (a landmine).</summary>
    FreeWeight,
    Elastic,
    /// <summary>A bench, rack, bar or station that holds the body or the implement and adds no load of its own.</summary>
    Support,
    /// <summary>A handle or attachment: it changes the grip, never what resists.</summary>
    Attachment,
    /// <summary>Cardio equipment: listed and logged, never planned.</summary>
    Cardio
}

/// <summary>
/// The role of every piece of equipment of the catalog's closed vocabulary, declared here once. It is a fact about the
/// implement, not about any exercise: a test keeps it complete, so a new implement cannot go unclassified.
/// </summary>
public static class TrainingImplements
{
    private static readonly Dictionary<string, TrainingImplementRole> Roles = Build(
        (TrainingImplementRole.Barbell, ["barbell", "trap-bar", "hex-bar", "safety-bar"]),
        (TrainingImplementRole.Machine,
        [
            "machine", "ab-crunch-machine", "assisted-pull-up-machine", "back-extension-machine", "bicep-curl-machine",
            "chest-fly-machine", "chest-press-machine", "hack-squat-machine", "hip-abduction-machine", "hip-adduction-machine",
            "hip-thrust-machine", "lat-pulldown-machine", "leg-curl-machine", "leg-extension-machine", "leg-press-machine",
            "pec-deck", "plate-loaded-lateral-raise-machine", "reverse-fly-machine", "seated-calf-raise-machine",
            "seated-row-machine", "shoulder-press-machine", "smith-machine", "standing-calf-raise-machine"
        ]),
        (TrainingImplementRole.Cable, ["cable"]),
        (TrainingImplementRole.FreeWeight,
        [
            "dumbbell", "dumbbells", "kettlebell", "ez-bar", "weight-plate", "plate", "medicine-ball", "sandbag", "landmine"
        ]),
        (TrainingImplementRole.Elastic, ["resistance-band", "band", "suspension-trainer", "trx", "rings"]),
        (TrainingImplementRole.Support,
        [
            "ab-wheel", "bench", "box", "captains-chair", "chair", "dip-station", "glute-ham-developer", "mat",
            "power-rack", "preacher-curl-bench", "pull-up-bar", "rack", "squat-rack", "stability-ball", "step", "wall"
        ]),
        (TrainingImplementRole.Attachment, ["low-row-bar", "t-bar-row-handle"]),
        (TrainingImplementRole.Cardio, ["rower"]));

    /// <summary>The declared role of a normalised equipment token; null for one outside the vocabulary.</summary>
    public static TrainingImplementRole? RoleOf(string token) => Roles.TryGetValue(token, out var role) ? role : null;

    private static Dictionary<string, TrainingImplementRole> Build(params (TrainingImplementRole Role, string[] Tokens)[] groups) =>
        groups.SelectMany(g => g.Tokens.Select(token => (token, g.Role)))
            .ToDictionary(p => p.token, p => p.Role, StringComparer.OrdinalIgnoreCase);
}
