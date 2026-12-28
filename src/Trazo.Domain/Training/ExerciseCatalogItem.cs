namespace Trazo.Domain.Training;

/// <summary>
/// Exercise catalog entry. Seeded entries are inserted only when their stable ID is absent,
/// so subsequent application starts never overwrite administrator curation.
/// </summary>
public sealed class ExerciseCatalogItem
{
    public required string Id { get; set; }
    public required string Source { get; set; }
    public required string NameEn { get; set; }
    public required string NameEs { get; set; }
    public required string DescriptionEs { get; set; }
    public string[] InstructionsEs { get; set; } = [];
    public string[] TipsEs { get; set; } = [];
    public required string ForceType { get; set; }
    public required string Mechanic { get; set; }
    public required string Difficulty { get; set; }
    public string? Equipment { get; set; }
    public required string BodyPart { get; set; }
    public double Met { get; set; }
    public bool IsUnilateral { get; set; }
    public bool IsBodyweight { get; set; }
    /// <summary>What the weight of a set means: <c>External</c>, <c>Bodyweight</c>, <c>BodyweightLoadable</c> or <c>Assisted</c> (names of <c>TrainingLoadMode</c>).</summary>
    public string LoadMode { get; set; } = "External";

    /// <summary>
    /// How many dumbbells carry the load of one set: 2 when the person holds one in each hand (the weight of a set is the weight of EACH one), 1 when a single dumbbell is used,
    /// however it is held. Null: the exercise is not loaded with dumbbells, or nobody has classified it yet (never assumed). See docs/dumbbell-load-convention.md.
    /// </summary>
    public int? DumbbellCount { get; set; }

    /// <summary>
    /// Whether the exercise is the lift people mean by its movement family (<c>Reference</c>: back squat, deadlift, bench press, overhead
    /// press), a barbell variation of it (<c>Variation</c>) or neither (empty). Names of <c>LiftSpecificity</c>.
    /// </summary>
    public string LiftSpecificity { get; set; } = "";
    public required string MovementPattern { get; set; }
    public string[] PrimaryMuscles { get; set; } = [];
    public string[] SecondaryMuscles { get; set; } = [];
    public required string MinimumExperience { get; set; }
    public string[] SuitableGoals { get; set; } = [];
    public string[] RequiredEquipment { get; set; } = [];
    public int SelectionPriority { get; set; }
    /// <summary>The secondary muscles the exercise stimulates enough to count a set.</summary>
    public string[] EffectiveSecondaryMuscles { get; set; } = [];
    /// <summary>
    /// How much one set counts for each muscle the exercise lists (1 primary, a fraction or 0 secondary). Empty for exercises nobody
    /// has graded: the engine then counts 1 for primary and half for the effective secondary muscles.
    /// </summary>
    public Dictionary<string, decimal> MuscleContributions { get; set; } = [];
    /// <summary>
    /// The functions of its muscles the exercise serves ("LateralDeltoid": "Direct"; names of <c>TrainingMuscleFunction</c> and
    /// <c>TrainingFunctionRole</c>). Used to judge coverage; it never adds sets. Empty when nobody has stated any.
    /// </summary>
    public Dictionary<string, string> MuscleFunctions { get; set; } = [];
    /// <summary>Where hypertrophy prescriptions start (a programming preference, not a demonstrated optimum). Null when not stated.</summary>
    public int? PreferredMinRepetitions { get; set; }
    public int? PreferredMaxRepetitions { get; set; }
    /// <summary>The wider range hypertrophy prescriptions of this exercise stay in. Null when not stated.</summary>
    public int? AllowedMinRepetitions { get; set; }
    public int? AllowedMaxRepetitions { get; set; }
    /// <summary>Parts of a muscle group the plan reserves direct work for (for example <c>LateralDeltoid</c>).</summary>
    public string[] Emphasis { get; set; } = [];
    /// <summary>Body areas for which the exercise is avoided when the user declares a limitation there.</summary>
    public string[] LimitationAreas { get; set; } = [];
    /// <summary>The set techniques the exercise admits (names of <c>TrainingTechniqueType</c>).</summary>
    public string[] AllowedTechniques { get; set; } = [];
    /// <summary>Somebody checked the planning metadata: only then is the exercise planned automatically.</summary>
    public bool MetadataReviewed { get; set; }
    public int SeedVersion { get; set; }
    /// <summary>Inactive exercises are hidden from the public catalog and from plan generation.</summary>
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
