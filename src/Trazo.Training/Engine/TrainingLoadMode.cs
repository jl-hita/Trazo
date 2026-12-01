namespace Trazo.Training;

/// <summary>
/// What the weight of a set means for an exercise. It decides whether the app asks for a weight and how the engine reads it.
/// </summary>
public enum TrainingLoadMode
{
    /// <summary>The load that is moved (barbell, dumbbell, machine): the weight is required.</summary>
    External = 0,

    /// <summary>No load: the person moves their own body. The weight is not asked for, and progress is in repetitions.</summary>
    Bodyweight = 1,

    /// <summary>The body plus an optional added load. Empty or zero means "just my body"; any other value is the added load.</summary>
    BodyweightLoadable = 2,

    /// <summary>The weight is the help taken off the body (assisted pull-up machine): less help is progress.</summary>
    Assisted = 3
}

/// <summary>Reading and rules of <see cref="TrainingLoadMode"/>.</summary>
public static class TrainingLoadModes
{
    public static TrainingLoadMode Parse(string? value) =>
        Enum.TryParse<TrainingLoadMode>(value, ignoreCase: false, out var mode) && Enum.IsDefined(mode) ? mode : TrainingLoadMode.External;

    /// <summary>The mode an exercise gets when nobody states one: a bodyweight exercise moves no external load.</summary>
    public static TrainingLoadMode Default(bool isBodyweight) => isBodyweight ? TrainingLoadMode.Bodyweight : TrainingLoadMode.External;

    /// <summary>The app shows a weight field for these modes (optional for <see cref="TrainingLoadMode.BodyweightLoadable"/>).</summary>
    public static bool AsksForWeight(TrainingLoadMode mode) => mode != TrainingLoadMode.Bodyweight;
}
