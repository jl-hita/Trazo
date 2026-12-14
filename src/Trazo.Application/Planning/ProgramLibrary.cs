using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// A prebuilt program: a ready-made profile for the one generator (there is no second engine). The user's equipment,
/// limitations and exclusions still decide the exercises, and the plan is customised like any generated one.
/// </summary>
public sealed record ProgramRecipe(
    string Id, string Name, string Description, TrainingExperience MinimumExperience, TrainingProgramSplit Split,
    PlanSchedulingMode SchedulingMode, int SessionsPerWeek, int SessionMinutes, int TotalWeeks,
    IReadOnlyList<TrainingMuscleGroup> Emphasised,
    IReadOnlyList<TrainingMuscleGroup>? Maintained = null,
    int MinimumSessionMinutes = PlanProfileParser.MinimumSessionMinutes,
    int StrategyVersion = 1,
    bool Density = false,
    bool? PreferPairableExercises = null,
    TrainingGoal Goal = TrainingGoal.Hypertrophy,
    // Above zero, the person chooses which muscles (one to this many) the program emphasises.
    int MaximumChosenMuscles = 0)
{
    /// <summary>What a plan started from this recipe keeps to generate its later blocks.</summary>
    public ProgramStrategy Strategy => new(Id, StrategyVersion, MinimumSessionMinutes, Density, PreferPairableExercises);

    /// <summary>The training days proposed when the user chooses none.</summary>
    public IReadOnlyList<DayOfWeek> DefaultDays => SessionsPerWeek switch
    {
        2 => [DayOfWeek.Monday, DayOfWeek.Thursday],
        3 => [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
        4 => [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday],
        5 => [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday],
        _ => [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday]
    };
}

/// <summary>
/// The prebuilt programs (docs/programs.md). All are Premium, like every generated plan. Goals, durations, levels and
/// priorities are product choices, not demonstrated recommendations.
/// </summary>
public static class ProgramLibrary
{
    /// <summary>
    /// The seed of a ready-made program, for its sheet and for the plan it starts: what is shown before accepting is what is received,
    /// and a program looks the same each time it is read (INC-081).
    /// </summary>
    public const int Seed = 1;

    private const string FullBody = "Cada sesión trabaja todo el cuerpo: cada músculo se entrena varias veces por semana.";
    private const string UpperLower = "Alterna sesiones de torso y de pierna: cada músculo se entrena unas dos veces por semana.";
    private const string PushPullLegs = "Reparte la semana en empuje, tirón y pierna.";

    public static IReadOnlyList<ProgramRecipe> All { get; } =
    [
        Recipe("beginner-2", "Iniciación · 2 días",
            "Dos sesiones de cuerpo completo para empezar, con un esfuerzo moderado y margen para aprender la técnica.",
            TrainingExperience.Beginner, TrainingProgramSplit.FullBody, 2, 45),
        Recipe("full-body-3", "Cuerpo completo · 3 días", FullBody, TrainingExperience.Beginner, TrainingProgramSplit.FullBody, 3, 60),
        Recipe("strength-3", "Fuerza · 3 días",
            "Tres sesiones de cuerpo completo para levantar cada vez más carga en los ejercicios principales, con pocas repeticiones y descansos largos.",
            TrainingExperience.Intermediate, TrainingProgramSplit.FullBody, 3, 60) with { Goal = TrainingGoal.Strength },
        Recipe("upper-lower-4", "Torso/pierna · 4 días", UpperLower, TrainingExperience.Intermediate, TrainingProgramSplit.UpperLower, 4, 60),
        Recipe("upper-lower-5", "Torso/pierna en rotación · 5 días", "Torso y pierna en rotación, sin días fijos: la semana siguiente continúa donde lo dejaste.",
            TrainingExperience.Intermediate, TrainingProgramSplit.UpperLower, 5, 60, mode: PlanSchedulingMode.Sequence),
        Recipe("push-pull-legs-6", "Empuje/tirón/pierna · 6 días", PushPullLegs, TrainingExperience.Intermediate, TrainingProgramSplit.PushPullLegs, 6, 45),
        Recipe("muscle-focus-4", "Especialización · 4 días",
            "Torso/pierna con más series para hasta tres músculos que elijas. El resto conserva su objetivo normal, aunque alguno puede recibir algo menos si no cabe en la sesión.",
            TrainingExperience.Intermediate, TrainingProgramSplit.UpperLower, 4, 75) with
            { MaximumChosenMuscles = TrainingMusclePriorityPlanner.MaximumEmphasizedMuscles },
        Recipe("advanced-hybrid-5", "Hipertrofia avanzada · 5 días", "Torso y pierna, y después empuje, pierna y tirón: cinco sesiones distintas.",
            TrainingExperience.Advanced, TrainingProgramSplit.Hybrid, 5, 75),
        Recipe("low-volume-2", "Bajo volumen · 2 días",
            "Dos sesiones de cuerpo completo de 45 minutos con objetivos reducidos de series para todos los grupos musculares principales. Una alternativa de menor volumen y frecuencia; no prescribe el fallo absoluto ni convierte las técnicas intensivas en obligatorias.",
            TrainingExperience.Intermediate, TrainingProgramSplit.FullBody, 2, 45,
            maintained: [TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.UpperBack,
                TrainingMuscleGroup.Deltoids, TrainingMuscleGroup.Biceps, TrainingMuscleGroup.Triceps,
                TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Hamstrings, TrainingMuscleGroup.Glutes,
                TrainingMuscleGroup.Calves]),
        Recipe("intermediate-density-3", "Densidad intermedia · 3 días",
            "Tres sesiones cortas de cuerpo completo. Usa superseries compatibles para ahorrar tiempo sin alterar la selección de los ejercicios principales ni exigir técnicas intensivas.",
            TrainingExperience.Intermediate, TrainingProgramSplit.FullBody, 3, 45, minimumSessionMinutes: 40) with
            { Density = true, PreferPairableExercises = false },
        Recipe("advanced-density-3", "Densidad avanzada · 3 días",
            "Tres sesiones cortas de cuerpo completo para usuarios avanzados. Cuando el material lo permite, alterna en superseries ejercicios que no compiten entre sí, como pecho y espalda. Solo de forma ocasional añade una técnica intensiva a un aislamiento, sin llevarte al fallo absoluto. En ese tiempo no se alcanza todo el volumen de un programa largo: se priorizan las series de calidad.",
            TrainingExperience.Advanced, TrainingProgramSplit.FullBody, 3, 35, minimumSessionMinutes: 30) with
            { Density = true, PreferPairableExercises = true }
    ];

    private static ProgramRecipe Recipe(
        string id, string name, string description, TrainingExperience minimum, TrainingProgramSplit split, int sessions, int minutes,
        TrainingMuscleGroup[]? emphasised = null, PlanSchedulingMode mode = PlanSchedulingMode.Calendar,
        TrainingMuscleGroup[]? maintained = null, int minimumSessionMinutes = PlanProfileParser.MinimumSessionMinutes) =>
        new(id, name, description, minimum, split, mode, sessions, minutes, 12, emphasised ?? [], maintained ?? [], minimumSessionMinutes);

    public static ProgramRecipe? Find(string id) => All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    public const string NotFound = "El programa no existe.";
    public const string MoreExperience = "Este programa requiere más experiencia.";
    public const string DaysMustMatch = "Elige tantos días como sesiones tiene el programa.";
    public const string ChooseMuscles = "Elige de uno a tres músculos para especializar.";
    private const string Emphasize = "emphasize";

    /// <summary>
    /// The profile request of a program: the recipe fixes what makes it that program; the person's level, days, time, equipment,
    /// limitations and start stay theirs. Returns the field and message of what does not fit.
    /// </summary>
    public static (PlanProfileInput Input, (string Field, string Message)? Problem) Request(ProgramRecipe recipe, PlanProfileInput own)
    {
        var experience = own.Experience;
        if (string.IsNullOrWhiteSpace(experience)) experience = recipe.MinimumExperience.ToString();
        (string, string)? problem = null;
        if (Enum.TryParse<TrainingExperience>(experience, true, out var level) && level < recipe.MinimumExperience)
            problem = ("experience", MoreExperience);
        var sequence = recipe.SchedulingMode == PlanSchedulingMode.Sequence;
        var days = sequence ? null
            : own.TrainingDays is { Length: > 0 } chosen ? chosen
            : recipe.DefaultDays.Select(d => d.ToString()).ToArray();
        if (days is not null && days.Distinct(StringComparer.OrdinalIgnoreCase).Count() != recipe.SessionsPerWeek)
            problem ??= ("trainingDays", DaysMustMatch);
        var priorities = recipe.Emphasised.ToDictionary(m => m.ToString(), _ => Emphasize);
        foreach (var muscle in recipe.Maintained ?? [])
            priorities[muscle.ToString()] = "maintain";
        if (recipe.MaximumChosenMuscles > 0)
        {
            // Only the emphasis is the person's to choose; the profile parser checks the muscle names.
            foreach (var (muscle, priority) in own.MusclePriorities ?? new Dictionary<string, string>())
                if (string.Equals(priority?.Trim(), Emphasize, StringComparison.OrdinalIgnoreCase)) priorities[muscle] = Emphasize;
            if (priorities.Count == 0 || priorities.Count > recipe.MaximumChosenMuscles)
                problem ??= ("musclePriorities", ChooseMuscles);
        }
        return (own with
        {
            Goal = recipe.Goal.ToString(), Experience = experience, Split = recipe.Split.ToString(),
            SchedulingMode = recipe.SchedulingMode.ToString(), SessionsPerPeriod = sequence ? recipe.SessionsPerWeek : null,
            TrainingDays = days, MaxSessionMinutes = own.MaxSessionMinutes ?? recipe.SessionMinutes,
            TotalWeeks = own.TotalWeeks ?? recipe.TotalWeeks,
            MusclePriorities = priorities
        }, problem);
    }
}

/// <summary>
/// A program as listed. <c>Locked</c> says the person needs Premium to start it. <c>SessionMinutes</c> is the maximum the program
/// plans with (in a sheet, the one the person chose), not a duration; <c>SessionsMayExceedMaximum</c> says that the sessions of
/// this program can be estimated longer than that maximum (dense programs), so it must not be presented as their length.
/// </summary>
public sealed record ProgramView(
    string Id, string Name, string Description, string MinimumExperience, int SessionsPerWeek, string SchedulingMode, string Split,
    int SessionMinutes, int TotalWeeks, IReadOnlyList<string> EmphasisedMuscles, bool Locked,
    int MinimumSessionMinutes = PlanProfileParser.MinimumSessionMinutes,
    string Goal = nameof(TrainingGoal.Hypertrophy), int MaximumChosenMuscles = 0, bool SessionsMayExceedMaximum = false);

public sealed record ProgramMuscleSets(string Muscle, decimal WeeklySets);

public sealed record ProgramSampleExercise(string ExerciseId, string Name, int Sets, int MinRepetitions, int MaxRepetitions);

public sealed record ProgramSampleSession(string Title, int EstimatedDurationMinutes, IReadOnlyList<ProgramSampleExercise> Exercises);

/// <summary>
/// What a program looks like before starting it, for the person's equipment: the equipment it would use, the weekly sets per
/// muscle of a normal week, how long its sessions are, the main muscles nothing would train and one sample session. Nothing
/// is stored and no other session is served.
/// </summary>
public sealed record ProgramSheetView(
    ProgramView Program, IReadOnlyList<string> Equipment, IReadOnlyList<ProgramMuscleSets> WeeklySets, ProgramSampleSession SampleSession,
    int ShortestSessionMinutes = 0, int LongestSessionMinutes = 0, IReadOnlyList<string>? UntrainedMuscles = null);
