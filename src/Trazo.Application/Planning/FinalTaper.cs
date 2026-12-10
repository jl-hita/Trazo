using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// The last week of a strength plan that ends in intensification: the same loads, repetitions and effort with about half the sets,
/// so that fatigue goes down and the strength built shows. Reducing volume and keeping intensity for up to two weeks is what the
/// tapering literature of maximal strength supports (Travis et al. 2020, Sports 8:125); the exact rounding is a product choice.
/// </summary>
public static class FinalTaper
{
    private const int MainLiftMinimumSets = 2;

    public static string Objective =>
        "Cargas más altas y repeticiones bajas en los básicos. La última semana del plan mantiene las cargas con la mitad de series para llegar descansado.";

    public static bool Applies(PlanProfile profile, MesocycleSlot slot) =>
        slot.PhaseType == IntensificationPhase.PhaseType && slot.EndWeek == profile.TotalWeeks;

    public static IReadOnlyList<TrainingExercisePrescription> Apply(IReadOnlyList<TrainingExercisePrescription> exercises) =>
        exercises.Select(e =>
        {
            var half = (e.Sets + 1) / 2;
            var minimum = TrainingWarmupRamp.Applies(e.MaxRepetitions, e.RestSeconds, e.Role) ? MainLiftMinimumSets : 1;
            return e with { Sets = Math.Min(e.Sets, Math.Max(minimum, half)) };
        }).ToList();
}
