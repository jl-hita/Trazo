using Trazo.Training;

namespace Trazo.Application.Planning.Longitudinal;

/// <summary>
/// A raise of a weekly target (a set more, or a set given back) must not take up what an open pain hold keeps from going up. Pain
/// about a whole session stops every raise. Pain on an exercise stops only a raise that would give that exercise more sets: each is
/// checked against the block generated without it, so a raise that lands on other exercises of the same muscle goes ahead.
/// </summary>
public static class PainSafeRaises
{
    public const string HeldReason =
        "Se mantiene el volumen de {0} ({1} series semanales): hay un dolor que no has confirmado como resuelto y la serie de más lo cargaría.";

    /// <param name="learned">The targets the block would be generated with.</param>
    /// <param name="raises">Muscles whose target goes up in this block, with the dose they came from and the plan's own target.</param>
    /// <param name="sessionPain">Pain about a whole session is still held.</param>
    /// <param name="heldExercises">The exercises with an open pain hold.</param>
    /// <returns>The muscles whose raise must not happen.</returns>
    public static IReadOnlyList<TrainingMuscleGroup> Blocked(
        IReadOnlyDictionary<TrainingMuscleGroup, decimal> learned,
        IReadOnlyList<(TrainingMuscleGroup Muscle, decimal Previous, decimal Baseline)> raises,
        bool sessionPain, IReadOnlySet<string> heldExercises,
        Func<IReadOnlyDictionary<TrainingMuscleGroup, decimal>, MesocycleGeneration> generate)
    {
        if (raises.Count == 0) return [];
        if (sessionPain) return raises.Select(r => r.Muscle).ToList();
        if (heldExercises.Count == 0) return [];

        var targets = learned.ToDictionary(p => p.Key, p => p.Value);
        var blocked = new List<TrainingMuscleGroup>();
        // Taking one raise out can move sets around, so the others are looked at again until none adds to a held exercise.
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var raise in raises.Where(r => !blocked.Contains(r.Muscle)))
            {
                var without = Without(targets, raise);
                if (!AddsToHeld(generate(targets), generate(without), heldExercises)) continue;
                blocked.Add(raise.Muscle);
                targets = without;
                changed = true;
            }
        }
        // Together the ones left may still add what none adds alone.
        var plain = raises.Aggregate(learned.ToDictionary(p => p.Key, p => p.Value), Without);
        return AddsToHeld(generate(targets), generate(plain), heldExercises) ? raises.Select(r => r.Muscle).ToList() : blocked;
    }

    private static Dictionary<TrainingMuscleGroup, decimal> Without(
        Dictionary<TrainingMuscleGroup, decimal> targets, (TrainingMuscleGroup Muscle, decimal Previous, decimal Baseline) raise)
    {
        var result = new Dictionary<TrainingMuscleGroup, decimal>(targets);
        if (raise.Previous == raise.Baseline) result.Remove(raise.Muscle);
        else result[raise.Muscle] = raise.Previous;
        return result;
    }

    private static bool AddsToHeld(MesocycleGeneration with, MesocycleGeneration without, IReadOnlySet<string> held)
    {
        if (!with.Succeeded) return false;
        var before = Sets(without, held);
        return Sets(with, held).Any(pair => pair.Value > before.GetValueOrDefault(pair.Key));
    }

    /// <summary>Sets of each held exercise in each week of the block.</summary>
    private static Dictionary<(int Week, string Exercise), int> Sets(MesocycleGeneration generation, IReadOnlySet<string> held) =>
        !generation.Succeeded ? [] : generation.Sessions
            .SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson).Select(e => (s.WeekNumber, Exercise: e)))
            .Where(x => held.Contains(x.Exercise.ExerciseId, StringComparer.OrdinalIgnoreCase))
            .GroupBy(x => (x.WeekNumber, x.Exercise.ExerciseId))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Exercise.Sets));
}
