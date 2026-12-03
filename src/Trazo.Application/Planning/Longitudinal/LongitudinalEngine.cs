using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Application.Planning.Longitudinal;

/// <summary>A weekly target a previous block of the plan really used for a muscle.</summary>
/// <param name="Baseline">The plan's own target when that decision was taken; a dose above an older, different baseline was never earned.</param>
public sealed record AppliedTarget(int MesocycleSequence, string Muscle, decimal Sets, decimal? Baseline = null);

public sealed record LongitudinalResult(
    IReadOnlyDictionary<TrainingMuscleGroup, decimal> LearnedTargets, IReadOnlyList<VolumeDecision> Decisions);

/// <summary>
/// The whole longitudinal decision for one new block, as a pure function of data already loaded. It reads only the finished blocks of
/// THIS plan: a new plan starts from its own baseline and never from decisions taken in another plan. The infrastructure only loads the
/// observations and stores the result; the tests run this very function.
/// </summary>
public static class LongitudinalEngine
{
    public static LongitudinalResult Propose(
        Guid planId,
        int slotSequence,
        IReadOnlyList<TrainingMuscleBaseline> baselines,
        IReadOnlyList<MuscleWeekObservation> observations,
        IReadOnlyList<AppliedTarget> applied)
    {
        var decisions = new List<VolumeDecision>();
        var learned = new Dictionary<TrainingMuscleGroup, decimal>();
        var increases = 0;
        // Emphasised muscles are offered an increase first.
        foreach (var baseline in baselines.OrderByDescending(b => b.Priority == TrainingMusclePriority.Emphasize))
        {
            var muscle = baseline.Muscle.ToString();
            var blocks = observations
                .Where(o => o.PlanId == planId && o.Muscle == muscle && o.MesocycleSequence < slotSequence)
                .GroupBy(o => o.MesocycleSequence).OrderBy(g => g.Key)
                .Select(g => new BlockEvidence(planId, g.Key, g.Any(o => o.IsDeload), g.OrderBy(o => o.Period).ToList()))
                .ToList();
            var earlier = applied.Where(a => a.Muscle == muscle && a.MesocycleSequence < slotSequence)
                .OrderByDescending(a => a.MesocycleSequence).FirstOrDefault();
            var previous = earlier?.Sets;
            // The first block of a plan has nothing to read and no earlier target: it is the plain baseline.
            if (blocks.Count == 0 && previous is null) continue;
            var summaries = BlockAssessor.Summaries(blocks);
            var doses = summaries.Select(s => applied.FirstOrDefault(a => a.Muscle == muscle && a.MesocycleSequence == s.Sequence)?.Sets
                ?? baseline.Target).ToList();
            var decision = LongitudinalVolumePlanner.Decide(
                baseline, previous, summaries, doses, increases < LongitudinalPolicy.MaximumIncreasesPerBlock, earlier?.Baseline);
            if (decision.Action == VolumeAction.Increase) increases++;
            if (decision.LearnedTarget is { } target) learned[baseline.Muscle] = target;
            decisions.Add(decision);
        }
        return new LongitudinalResult(learned, decisions);
    }
}
