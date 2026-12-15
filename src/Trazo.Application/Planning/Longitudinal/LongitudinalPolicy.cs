using Trazo.Training;

namespace Trazo.Application.Planning.Longitudinal;

/// <summary>
/// Every limit of the longitudinal layer, in one place. They are PRODUCT limits chosen to be conservative and easy to explain;
/// none of them is a physiological threshold and none was measured. Changing one means bumping <see cref="Version"/>: every
/// decision records the version it was made with.
///
/// What this layer does, and what it deliberately does not do:
/// - It records, per muscle and per week, what was prescribed, what was done and which unfavourable signals appeared (observations).
/// - It can LOWER the weekly target of a muscle when repeated weeks show falling performance together with fatigue or sets under the
///   repetition range, and it gives the reduction back (never above the plan's own target) when a later block no longer shows that.
/// - It may RAISE a weekly target above the plan's own, one set at a time and at most <see cref="MaximumAboveBaselineSets"/>, only after
///   two consecutive blocks at the same dose in which performance stalled, almost every set was done, nothing showed fatigue, pain or
///   discomfort AND the user answered that the work felt low. A better performance never raises a dose, and neither does silence.
///   The extra volume is taken back as soon as a block shows fatigue, pain or poor attendance.
/// - Pain always prevails: while pain is recorded in the recent blocks nothing is given back and nothing is learned from those sessions.
/// The weekly volume itself (the baseline) is decided by the priority planner and the allocator; this layer cannot move it outside the
/// band from <see cref="MaximumBelowBaselineSets"/> sets under the baseline (never under its floor) to the increase ceiling above it.
/// </summary>
public static class LongitudinalPolicy
{
    public const string Version = "longitudinal-3.1";

    // ---- Quality of an exposure
    /// <summary>A muscle worked with fewer effective sets than this in a session did not get a real exposure (same limit as <c>LoadMetrics</c>).</summary>
    public const decimal MeaningfulSets = 2m;
    /// <summary>More days than this without any workout make the next one a re-entry: it counts for volume but not for performance or fatigue.</summary>
    public const int AbsenceDays = 14;
    /// <summary>A workout registered this many days after it happened has an unreliable date: it is not used to learn.</summary>
    public const int LateRegistrationDays = 14;
    /// <summary>Two exposures of the same exercise further apart than this are not compared.</summary>
    public const int ComparableGapDays = 28;
    /// <summary>A period in which less than this share of the prescribed sets was done is partial evidence.</summary>
    public const decimal PartialCompletionRatio = 0.6m;

    // ---- Reading a period
    /// <summary>
    /// A fall counts only from about one repetition of the indicator (Epley: one repetition is 2.4 % to 3.3 % of the estimate between 1
    /// and 12 repetitions). Below it the repetitions, the reserve written down and the day itself explain the difference. It is the
    /// resolution of the measurement, not a physiological threshold; a rise is read with the same caution elsewhere (<see cref="ProgressingPercent"/>
    /// is the average of a whole block, which smooths the noise of single weeks).
    /// </summary>
    public const decimal DecliningPercent = -3m;
    public const decimal HighSessionRpe = 9m;
    public const int FatigueSignalsForFatiguedPeriod = 2;
    public const decimal BelowRangeShareForStruggle = 0.3m;

    // ---- Evidence needed
    /// <summary>Valid periods of a block needed before it can say anything.</summary>
    public const int MinimumValidPeriods = 3;
    /// <summary>Unfavourable periods of a block needed before it counts as a repeated pattern (one bad week is never enough).</summary>
    public const int RepeatedUnfavorablePeriods = 2;

    // ---- Size of a change
    /// <summary>Largest change of the weekly target between two consecutive blocks.</summary>
    public const decimal StepSets = 1m;
    public const decimal MaximumBelowBaselineSets = 3m;

    // ---- Response and confidence
    /// <summary>Average change between comparable exposures from which a block counts as progressing.</summary>
    public const decimal ProgressingPercent = 0.5m;
    public const decimal LowAdherenceRatio = 0.8m;
    public const int ModerateConfidenceSamples = 3;
    public const int HighConfidencePeriods = 4;
    public const int HighConfidenceSamples = 6;
    public const int HighConfidenceAnswers = 3;

    // ---- Raising a dose
    public const decimal MaximumAboveBaselineSets = TrainingMusclePriorityPlanner.MaximumLearnedIncreaseSets;
    public const int BlocksNeededToIncrease = 2;
    public const decimal IncreaseAdherenceRatio = 0.9m;
    public const int IncreaseMinimumAnswers = 2;
    public const decimal IncreaseLowStimulusShare = 0.5m;
    /// <summary>Muscles that may go up in the same new block: session time is shared, and a change must stay attributable.</summary>
    public const int MaximumIncreasesPerBlock = 2;
}
