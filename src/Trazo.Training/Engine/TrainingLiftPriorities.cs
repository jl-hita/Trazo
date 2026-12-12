namespace Trazo.Training;

/// <summary>
/// The lifts a person wants to get stronger at (F2-04, D-P05a). It is a statement about movement families, not about named exercises and
/// not about the place an exercise has in a session: the engine finds, for each family, the sessions of the week that train it and makes
/// the family's best loadable exercise the lift the session is built around in some of them. Nothing here raises the weekly volume of any
/// muscle: it changes which sessions a lift leads, and with what dose, not how many sets the week holds.
/// </summary>
public static class TrainingLiftPriorities
{
    /// <summary>The families that can be declared. Pulls are left out until a professional criterion says how a row or a pull-up is prioritised.</summary>
    public static readonly IReadOnlyList<TrainingMovementPattern> Eligible =
    [
        TrainingMovementPattern.Squat, TrainingMovementPattern.Hinge,
        TrainingMovementPattern.HorizontalPush, TrainingMovementPattern.VerticalPush
    ];

    /// <summary>The most families declared at once. Product limit: a third one dilutes the specific dose of the others.</summary>
    public const int MaximumFamilies = 2;

    /// <summary>
    /// The sessions of a week that train one family heavily. Product limits for recovery (professional consensus, not a measured figure):
    /// two spaced exposures for the squat and the presses, one for the hinge, which costs the most to recover from.
    /// </summary>
    public static int MaximumHeavySessionsPerWeek(TrainingMovementPattern family) => family == TrainingMovementPattern.Hinge ? 1 : 2;

    /// <summary>Goals that can declare priorities. General fitness does not train at the loads that make a lift specific.</summary>
    public static bool Allows(TrainingGoal goal) => goal is TrainingGoal.Strength or TrainingGoal.Hypertrophy;

    /// <summary>The families a plan really applies: eligible, declared once, at most <see cref="MaximumFamilies"/>, and only where the goal allows them.</summary>
    public static IReadOnlyList<TrainingMovementPattern> Normalise(TrainingGoal goal, IEnumerable<TrainingMovementPattern>? declared) =>
        !Allows(goal) ? [] : (declared ?? []).Where(Eligible.Contains).Distinct().Take(MaximumFamilies).ToArray();

    /// <summary>
    /// Whether an exercise is the free barbell version of its family, which is what "my squat" or "my bench" usually means. It is read from
    /// the metadata of the exercise (barbell, both sides at once), never from its name, and only for a declared family.
    /// </summary>
    public static bool IsFreeBarbellLift(TrainingExerciseCandidate candidate) =>
        !candidate.IsUnilateral && candidate.RequiredEquipment.Contains("barbell", StringComparer.OrdinalIgnoreCase);

    /// <summary>What was decided for one week of sessions.</summary>
    /// <param name="Lead">For each session of the unit, the family whose lift builds it, or null.</param>
    /// <param name="Warnings">What the person asked for and the plan cannot give, in the words shown with the plan.</param>
    public sealed record Allocation(IReadOnlyList<TrainingMovementPattern?> Lead, IReadOnlyList<string> Warnings)
    {
        public static Allocation None(int sessions) => new(new TrainingMovementPattern?[sessions], []);
        public bool Leads(TrainingMovementPattern pattern) => Lead.Contains(pattern);
    }

    /// <summary>
    /// Chooses, for every priority family, up to <see cref="MaximumHeavySessionsPerWeek"/> sessions of the unit it leads. Sessions are chosen by
    /// the families they contain, never by the exercises' position. A session has one lead, so two families never share one.
    /// </summary>
    /// <param name="sessions">The families each session of the unit trains.</param>
    /// <param name="priorities">The declared families, already normalised.</param>
    /// <param name="canLead">Whether the profile has an exercise of the family that takes heavy loads (equipment, level, limitations).</param>
    public static Allocation Allocate(
        IReadOnlyList<IReadOnlyList<TrainingMovementPattern>> sessions,
        IReadOnlyList<TrainingMovementPattern> priorities,
        Func<TrainingMovementPattern, bool> canLead)
    {
        var lead = new TrainingMovementPattern?[sessions.Count];
        var warnings = new List<string>();
        var wanted = new List<(TrainingMovementPattern Family, List<int> Sessions)>();
        foreach (var family in priorities)
        {
            var name = Name(family);
            var holding = Enumerable.Range(0, sessions.Count).Where(i => sessions[i].Contains(family)).ToList();
            if (!canLead(family))
            {
                warnings.Add($"Prioridad {name}: ningún ejercicio de esa familia admite carga alta con el material, el nivel y las limitaciones indicadas; se entrena como el resto, sin dosis específica.");
                continue;
            }
            if (holding.Count == 0)
            {
                warnings.Add($"Prioridad {name}: la distribución semanal elegida no la incluye en ninguna sesión; con más días o otra distribución tendría exposición específica.");
                continue;
            }
            wanted.Add((family, Spread(holding)));
        }
        // Families take turns, the one with fewer sessions to choose from first, so that neither is left without one needlessly.
        var taken = new HashSet<int>();
        var given = wanted.ToDictionary(w => w.Family, _ => 0);
        var inOrder = wanted.OrderBy(w => w.Sessions.Count).ToList();
        for (var round = 0; round < 2; round++)
            foreach (var (family, spread) in inOrder)
            {
                if (given[family] > round || given[family] >= MaximumHeavySessionsPerWeek(family)) continue;
                var free = spread.Where(i => !taken.Contains(i)).Cast<int?>().FirstOrDefault();
                if (free is not { } session) continue;
                lead[session] = family;
                taken.Add(session);
                given[family]++;
            }
        foreach (var (family, spread) in wanted)
        {
            var name = Name(family);
            if (given[family] == 0)
                warnings.Add($"Prioridad {name}: sus sesiones están ocupadas por la otra prioridad; no recibe exposición específica con esta distribución.");
            else if (given[family] == 1 && MaximumHeavySessionsPerWeek(family) > 1)
                warnings.Add($"Prioridad {name}: solo una sesión a la semana puede dedicarse a ella con esta distribución; una frecuencia de dos exposiciones semanales suele dar mejor práctica del movimiento.");
        }
        return new(lead, warnings);
    }

    /// <summary>The sessions that hold a family, ordered so that the first two are as far apart as the week allows.</summary>
    private static List<int> Spread(List<int> holding)
    {
        if (holding.Count <= 2) return holding;
        var far = holding[^1];
        return [holding[0], far, .. holding.Skip(1).Where(i => i != far)];
    }

    private static string Name(TrainingMovementPattern family) => family switch
    {
        TrainingMovementPattern.Squat => "de la sentadilla",
        TrainingMovementPattern.Hinge => "de la bisagra de cadera (peso muerto)",
        TrainingMovementPattern.HorizontalPush => "del press horizontal",
        TrainingMovementPattern.VerticalPush => "del press vertical",
        _ => family.ToString()
    };
}
