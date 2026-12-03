using System.Text.Json;
using Trazo.Training;

namespace Trazo.Application.Planning.Longitudinal;

/// <summary>Spanish names of the muscle groups for the explanations the user reads.</summary>
public static class MuscleNames
{
    public static string Es(string muscle) => muscle switch
    {
        "Chest" => "pecho",
        "Lats" => "dorsales",
        "UpperBack" => "espalda alta",
        "Deltoids" => "hombros",
        "Biceps" => "bíceps",
        "Triceps" => "tríceps",
        "Quadriceps" => "cuádriceps",
        "Hamstrings" => "isquiosurales",
        "Glutes" => "glúteos",
        "Calves" => "gemelos",
        _ => muscle.ToLowerInvariant()
    };
}

/// <summary>
/// Decides, for one muscle and one new block, whether its weekly target stays or moves one set. Each outcome has one cause and says it:
/// - <b>Decrease</b>: the last block with enough weeks showed a repeated pattern of falling performance with fatigue; or the dose is
///   above the plan's own and the last block showed pain, discomfort, fatigue or poor attendance.
/// - <b>Restore</b>: an earlier reduction is given back one step because the last block no longer shows that pattern; never above the
///   plan's own target, and never while pain is recorded in the recent blocks.
/// - <b>Increase</b>: see <see cref="LongitudinalPolicy"/>: two blocks at the same dose, stalled, well tolerated, attended and reported as
///   too little. A hypothesis to test, not a finding: the next block is judged like any other.
/// - <b>Hold</b>: the evidence was read and the target stays.
/// - <b>Abstain</b>: there is not enough evidence to read; the target stays EXACTLY as the previous block had it.
/// </summary>
public static class LongitudinalVolumePlanner
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The highest weekly target a muscle may learn: never above 20 sets, and a maintained muscle never goes up.</summary>
    public static decimal Ceiling(TrainingMuscleBaseline baseline) => TrainingMusclePriorityPlanner.LearnedCeiling(baseline);

    /// <param name="previousApplied">The weekly target the previous block of this plan used for the muscle, or null when none.</param>
    /// <param name="blocks">Summaries of the finished non-deload blocks of this plan for the muscle, oldest first.</param>
    /// <param name="doses">The weekly target each of those blocks used, aligned with <paramref name="blocks"/>; null when unknown, and then nothing is raised.</param>
    /// <param name="increaseAllowed">False when the new block already has as many increases as it may take.</param>
    public static VolumeDecision Decide(
        TrainingMuscleBaseline baseline, decimal? previousApplied, IReadOnlyList<BlockSummary> blocks,
        IReadOnlyList<decimal>? doses = null, bool increaseAllowed = true, decimal? previousBaseline = null)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(blocks);
        var muscle = baseline.Muscle.ToString();
        var name = MuscleNames.Es(muscle);
        var floor = Math.Min(baseline.Target, Math.Max(baseline.Floor, baseline.Target - LongitudinalPolicy.MaximumBelowBaselineSets));
        var ceiling = Ceiling(baseline);
        // The previous dose, held inside the band this baseline allows (the baseline may have moved since: priorities, days).
        // A dose above the plan's target only stands if it was raised from this same target.
        var previous = Math.Clamp(previousApplied ?? baseline.Target, floor, previousBaseline == baseline.Target ? ceiling : baseline.Target);
        var last = blocks.LastOrDefault(b => b.Verdict != BlockVerdict.Insufficient);
        var pain = blocks.TakeLast(2).Any(b => b.Pain);

        VolumeDecision Make(VolumeAction action, decimal proposed, string reason) => new(
            muscle, action, baseline.Target, previous, proposed, last?.FirstPeriod ?? 0, last?.LastPeriod ?? 0, reason, Signals(baseline, floor, previous, last, pain));

        // Extra volume has to keep justifying itself: it goes at the first sign against it, even from a block too short to be judged.
        var latest = blocks.LastOrDefault();
        if (previous > baseline.Target && latest is not null && (latest.Pain || latest.DiscomfortAnswers > 0 || latest.Verdict == BlockVerdict.Unfavorable
                || latest.State is ResponseState.LowAdherence or ResponseState.ProgressingWithFatigue or ResponseState.StalledWithFatigue))
        {
            var back = previous - LongitudinalPolicy.StepSets;
            return Make(VolumeAction.Decrease, back,
                $"Se quita una serie semanal añadida de {name} (de {previous:0} a {back:0}) porque el último bloque mostró fatiga, molestias o poca asistencia con el volumen subido.");
        }

        if (last is null)
            return Make(VolumeAction.Abstain, previous,
                $"No hay semanas válidas suficientes para leer cómo va {name}: el volumen se queda como estaba ({previous:0} series semanales).");

        if (last.Verdict == BlockVerdict.Unfavorable)
        {
            var lowered = Math.Max(previous - LongitudinalPolicy.StepSets, floor);
            return lowered < previous
                ? Make(VolumeAction.Decrease, lowered,
                    $"Se baja una serie semanal de {name} (de {previous:0} a {lowered:0}) porque en {last.UnfavorablePeriods} semanas del bloque anterior el rendimiento bajó junto con señales de fatiga o series por debajo del rango.")
                : Make(VolumeAction.Hold, previous,
                    $"Se mantiene {name} en su mínimo ({previous:0} series semanales) aunque se repiten señales de fatiga: no se baja más de forma automática.");
        }

        if (previous < baseline.Target)
        {
            if (pain)
                return Make(VolumeAction.Hold, previous,
                    $"Se mantiene {name} en {previous:0} series semanales: se registró dolor en los últimos bloques y el dolor impide devolver volumen automáticamente.");
            var restored = Math.Min(previous + LongitudinalPolicy.StepSets, baseline.Target);
            return Make(VolumeAction.Restore, restored,
                $"Se devuelve una serie semanal de {name} (de {previous:0} a {restored:0}, sin pasar de las {baseline.Target:0} de tu plan) porque el último bloque ya no muestra fatiga con bajada de rendimiento.");
        }

        if (increaseAllowed && previous < ceiling && !pain && CanIncrease(blocks, doses, previous))
        {
            var raised = previous + LongitudinalPolicy.StepSets;
            return Make(VolumeAction.Increase, raised,
                $"Se añade una serie semanal de {name} (de {previous:0} a {raised:0}) para probar: en los dos últimos bloques el rendimiento no subió, completaste el trabajo sin fatiga ni molestias y respondiste que te parecía poco.");
        }

        return Make(VolumeAction.Hold, previous,
            $"Se mantiene el volumen de {name} ({previous:0} series semanales): no hay señales que lo cambien. El volumen no sube por una mejora de rendimiento.");
    }

    private static bool CanIncrease(IReadOnlyList<BlockSummary> blocks, IReadOnlyList<decimal>? doses, decimal previous)
    {
        const int needed = LongitudinalPolicy.BlocksNeededToIncrease;
        if (doses is null || doses.Count != blocks.Count || blocks.Count < needed) return false;
        for (var i = blocks.Count - needed; i < blocks.Count; i++)
        {
            var b = blocks[i];
            // A block that never held its target cannot say the target is too little.
            if (b.PrescribedSets < previous - LongitudinalPolicy.StepSets) return false;
            if (doses[i] != previous || b.Verdict != BlockVerdict.Stable || b.State != ResponseState.StalledWellTolerated
                || b.Confidence == ResponseConfidence.Low || b.Adherence < LongitudinalPolicy.IncreaseAdherenceRatio
                || b.Pain || b.DiscomfortAnswers > 0 || b.FeedbackAnswers < LongitudinalPolicy.IncreaseMinimumAnswers
                || b.LowStimulusAnswers < b.FeedbackAnswers * LongitudinalPolicy.IncreaseLowStimulusShare)
                return false;
        }
        return true;
    }

    private static string Signals(TrainingMuscleBaseline baseline, decimal floor, decimal previous, BlockSummary? last, bool pain) =>
        JsonSerializer.Serialize(new
        {
            priority = baseline.Priority.ToString(),
            floor,
            previous,
            verdict = last?.Verdict.ToString(),
            validPeriods = last?.ValidPeriods,
            partialPeriods = last?.PartialPeriods,
            decliningPeriods = last?.DecliningPeriods,
            unfavorablePeriods = last?.UnfavorablePeriods,
            fatiguedPeriods = last?.FatiguedPeriods,
            performedSets = last?.PerformedSets,
            prescribedSets = last?.PrescribedSets,
            painInRecentBlocks = pain,
            response = last?.State.ToString(),
            confidence = last?.Confidence.ToString(),
            adherence = last?.Adherence,
            performanceChangePercent = last?.PerformanceChangePercent,
            performanceSamples = last?.PerformanceSamples,
            feedbackAnswers = last?.FeedbackAnswers,
            lowStimulusAnswers = last?.LowStimulusAnswers,
            policy = LongitudinalPolicy.Version
        }, Json);
}
