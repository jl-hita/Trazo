namespace Trazo.Training;

/// <summary>
/// The one rule for how large a change of load is on the equipment of an exercise (docs/load-progression.md). Three values are kept
/// apart: the steps that exist on the person's equipment (only known through what they have lifted), the step the engine works with,
/// and the load the person can actually put on, which is always one of the first.
///
/// The catalog does not say which plates, dumbbells or stack someone has, so nothing is assumed about them: a step is read from the
/// loads already used and, without enough of them, it is the general default of <see cref="TrainingLoadEstimator.IncrementFor"/>.
/// Every figure here is a product decision, not scientific evidence.
/// </summary>
public static class TrainingLoadStep
{
    /// <summary>Different loads needed before a step is read from them: two loads only give one difference.</summary>
    public const int MinimumDistinctLoads = 3;
    /// <summary>A smaller difference is more likely a way of rounding (pounds written as kilos) than a plate.</summary>
    public const decimal SmallestObservedStepKg = 0.5m;
    /// <summary>The largest step read from the history, and only on equipment that moves in fixed jumps.</summary>
    public const decimal LargestObservedStepKg = 5m;
    private const decimal Tolerance = 0.06m;

    private static readonly HashSet<string> FixedJumpEquipment = new(StringComparer.OrdinalIgnoreCase)
    {
        "dumbbell", "kettlebell", "cable", "leg_press", "leg_curl", "leg_extension", "hack_squat", "pec_deck"
    };

    /// <summary>
    /// Whether the loads of this equipment are set by the maker (dumbbells, stacks), so a step larger than the default can be real. A bar
    /// takes plates, and someone who only ever added large ones can still add the small ones; unknown equipment is treated like a bar.
    /// </summary>
    public static bool HasFixedJumps(string? equipment) =>
        equipment is { Length: > 0 }
        && !equipment.Equals("smith_machine", StringComparison.OrdinalIgnoreCase)
        && (FixedJumpEquipment.Contains(equipment) || equipment.EndsWith("_machine", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The step the loads already used show, or null when they show none: at least <see cref="MinimumDistinctLoads"/> different loads,
    /// all of them a whole number of steps apart. A step larger than the default is only taken on equipment with fixed jumps.
    /// </summary>
    public static decimal? Observed(string? equipment, IEnumerable<decimal> usedLoadsKg)
    {
        ArgumentNullException.ThrowIfNull(usedLoadsKg);
        var loads = usedLoadsKg.Where(load => load > 0).Distinct().Order().ToArray();
        if (loads.Length < MinimumDistinctLoads) return null;
        var step = loads.Zip(loads.Skip(1), (low, high) => high - low).Min();
        if (step < SmallestObservedStepKg || step > LargestObservedStepKg) return null;
        if (step > TrainingLoadEstimator.DefaultLoadIncrementKg && !HasFixedJumps(equipment)) return null;
        return loads.All(load => Math.Abs(load - loads[0] - decimal.Round((load - loads[0]) / step) * step) <= Tolerance) ? step : null;
    }

    /// <summary>The step to work with at a load: the one observed, or the general default.</summary>
    public static decimal For(decimal loadKg, string? equipment, IEnumerable<decimal> usedLoadsKg) =>
        Observed(equipment, usedLoadsKg) ?? TrainingLoadEstimator.IncrementFor(loadKg);
}
