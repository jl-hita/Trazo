using Trazo.Domain.Planning;

namespace Trazo.Application.Planning.Longitudinal;

/// <summary>
/// Reads the observations of one muscle block by block. Deterministic counts and the rules of <see cref="LongitudinalPolicy"/>; no fitted
/// model and no confidence score. A block is only "unfavorable" when several weeks show falling performance together with fatigue or
/// sets under the prescribed repetitions; one signal alone is never enough. Soreness, body weight and other users are never read.
/// What it cannot tell, and does not pretend to: whether a muscle grew. Performance is a signal of the lifts it was measured on.
/// </summary>
public static class BlockAssessor
{
    /// <param name="blocks">The blocks of the muscle in chronological order; deload blocks are skipped.</param>
    public static IReadOnlyList<BlockSummary> Summaries(IReadOnlyList<BlockEvidence> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        return blocks.Where(b => !b.IsDeload).Select(Summarize).ToList();
    }

    public static BlockSummary Summarize(BlockEvidence block)
    {
        var periods = block.Periods.Where(p => !p.IsDeload).OrderBy(p => p.Period).ToList();
        var valid = ValidPeriods(periods);
        var counted = periods.Where(p => p.Quality is "valid" or "partial").ToList();
        var unfavorable = valid.Count(IsUnfavorable);
        var verdict = BlockVerdict.Insufficient;
        if (valid.Count >= LongitudinalPolicy.MinimumValidPeriods)
            verdict = unfavorable >= LongitudinalPolicy.RepeatedUnfavorablePeriods ? BlockVerdict.Unfavorable : BlockVerdict.Stable;
        // Attendance counts the weeks with no workout at all, which the other readings leave out.
        var expected = periods.Where(p => p.Quality is "valid" or "partial" || p.Reason == "no_valid_exposure").ToList();
        var prescribed = expected.Sum(p => p.PrescribedSets);
        var adherence = prescribed <= 0m ? 0m : Math.Round(Math.Min(1m, expected.Sum(p => p.PerformedSets) / prescribed), 2);
        var compared = valid.Where(p => p.PerformanceChangePercent is not null).ToList();
        var samples = compared.Sum(p => p.PerformanceSamples);
        decimal? change = compared.Count == 0 ? null : Math.Round(compared.Average(p => p.PerformanceChangePercent!.Value), 2);
        var answers = valid.Sum(p => p.FeedbackAnswers);
        var fatigued = valid.Count(IsFatigued);
        var state = Classify(valid.Count, adherence, change, fatigued, unfavorable);
        var confidence = valid.Count >= LongitudinalPolicy.HighConfidencePeriods && samples >= LongitudinalPolicy.HighConfidenceSamples
                && answers >= LongitudinalPolicy.HighConfidenceAnswers ? ResponseConfidence.High
            : valid.Count >= LongitudinalPolicy.MinimumValidPeriods && samples >= LongitudinalPolicy.ModerateConfidenceSamples
                ? ResponseConfidence.Moderate : ResponseConfidence.Low;
        return new BlockSummary(
            block.PlanId, block.Sequence, valid.Count, counted.Count - valid.Count, valid.Count(IsDeclining), unfavorable, valid.Count(IsFatigued),
            counted.Count == 0 ? 0m : Math.Round(counted.Average(p => p.PerformedSets), 1),
            counted.Count == 0 ? 0m : Math.Round(counted.Average(p => p.PrescribedSets), 1),
            periods.Count == 0 ? 0 : periods.Min(p => p.Period), periods.Count == 0 ? 0 : periods.Max(p => p.Period),
            periods.Any(p => p.PainSessions > 0), verdict,
            change, samples, answers, valid.Sum(p => p.LowStimulusAnswers), valid.Sum(p => p.DiscomfortAnswers), adherence, state, confidence);
    }

    private static ResponseState Classify(int validPeriods, decimal adherence, decimal? change, int fatigued, int unfavorable)
    {
        if (adherence > 0m && adherence < LongitudinalPolicy.LowAdherenceRatio) return ResponseState.LowAdherence;
        if (validPeriods < LongitudinalPolicy.MinimumValidPeriods) return ResponseState.InsufficientData;
        if (change is not { } value) return ResponseState.NotComparable;
        var tired = unfavorable >= LongitudinalPolicy.RepeatedUnfavorablePeriods || fatigued >= LongitudinalPolicy.RepeatedUnfavorablePeriods;
        return value >= LongitudinalPolicy.ProgressingPercent
            ? tired ? ResponseState.ProgressingWithFatigue : ResponseState.ProgressingWellTolerated
            : tired ? ResponseState.StalledWithFatigue : ResponseState.StalledWellTolerated;
    }

    /// <summary>The periods a reading may rest on: valid ones, never a deload. The shadow carry reads the same population.</summary>
    public static List<MuscleWeekObservation> ValidPeriods(IEnumerable<MuscleWeekObservation> periods) =>
        periods.Where(p => !p.IsDeload && p.Quality == "valid").ToList();

    public static bool IsDeclining(MuscleWeekObservation p) => p.PerformanceChangePercent is { } c && c <= LongitudinalPolicy.DecliningPercent;

    public static bool IsFatigued(MuscleWeekObservation p) => p.FatigueSignals >= LongitudinalPolicy.FatigueSignalsForFatiguedPeriod;

    private static decimal BelowRangeShare(MuscleWeekObservation p) => p.CompletedSets <= 0 ? 0m : p.BelowRangeSets / (decimal)p.CompletedSets;

    /// <summary>Bad period: performance down together with fatigue or with sets falling under the repetition range.</summary>
    public static bool IsUnfavorable(MuscleWeekObservation p) =>
        IsDeclining(p) && (IsFatigued(p) || BelowRangeShare(p) >= LongitudinalPolicy.BelowRangeShareForStruggle);
}
