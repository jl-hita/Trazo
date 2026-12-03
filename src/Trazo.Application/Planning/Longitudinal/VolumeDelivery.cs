using Trazo.Training;

namespace Trazo.Application.Planning.Longitudinal;

/// <summary>
/// A raised target is only a target: session time, the ceilings or the exercises of the plan may leave the block exactly as it was.
/// Each raise is checked against the block generated without it, so a set is never announced that is not programmed.
/// </summary>
public static class VolumeDelivery
{
    public const string NotDeliveredReason =
        "Se mantiene el volumen de {0} ({1} series semanales): tocaba probar una serie más, pero no cabe en el tiempo o los límites de tus sesiones.";

    /// <param name="learned">The targets the block would be generated with.</param>
    /// <param name="raises">Muscles raised in this block, with the dose they came from and the plan's own target.</param>
    /// <returns>The muscles whose raise adds no work to the block.</returns>
    public static IReadOnlyList<TrainingMuscleGroup> Undelivered(
        IReadOnlyDictionary<TrainingMuscleGroup, decimal> learned,
        IReadOnlyList<(TrainingMuscleGroup Muscle, decimal Previous, decimal Baseline)> raises,
        Func<IReadOnlyDictionary<TrainingMuscleGroup, decimal>, MesocycleGeneration> generate)
    {
        if (raises.Count == 0) return [];
        var with = generate(learned);
        var result = new List<TrainingMuscleGroup>();
        foreach (var (muscle, previous, baseline) in raises)
        {
            var targets = learned.ToDictionary(p => p.Key, p => p.Value);
            if (previous == baseline) targets.Remove(muscle);
            else targets[muscle] = previous;
            if (!with.Succeeded || Sets(with, muscle) <= Sets(generate(targets), muscle)) result.Add(muscle);
        }
        return result;
    }

    private static decimal Sets(MesocycleGeneration generation, TrainingMuscleGroup muscle) =>
        !generation.Succeeded ? 0m : generation.Sessions.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson))
            .Sum(e => e.Sets * e.Contributions().GetValueOrDefault(muscle));
}
