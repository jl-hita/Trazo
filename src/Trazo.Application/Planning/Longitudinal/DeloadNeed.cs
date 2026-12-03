using Trazo.Domain.Planning;

namespace Trazo.Application.Planning.Longitudinal;

/// <summary>What the training block before a scheduled deload left behind.</summary>
/// <param name="Rows">Observations of that block, every muscle and week.</param>
/// <param name="TroubleReported">Pain, or a session missed or cut short for fatigue or illness.</param>
/// <param name="EngineEasedOff">The adaptation already had to take work or effort away in that block.</param>
/// <param name="WeeksSinceDeload">Training weeks since the last deload really done, that block included.</param>
/// <param name="NextBlockWeeks">Training weeks that would follow before the next scheduled deload.</param>
public sealed record DeloadEvidence(
    IReadOnlyList<MuscleWeekObservation> Rows, bool TroubleReported, bool EngineEasedOff, int WeeksSinceDeload, int NextBlockWeeks);

/// <summary>
/// Whether an automatically placed deload can be left out. Training goes on only with positive evidence that nothing calls for rest:
/// enough weeks recorded, almost all the work done, no fatigue, pain, discomfort or falling performance, and the user answering how
/// the work felt. Silence is not evidence, so by default the deload stays. A deload is never left out twice in a row, because the
/// number of training weeks without one is capped. All the figures are product values; the literature gives no threshold, and expert
/// consensus (Bell et al. 2023) places deloads by need as well as by calendar.
/// </summary>
public static class DeloadNeed
{
    public const int MinimumValidWeeks = 3;
    public const decimal MinimumAdherence = 0.9m;
    public const decimal MaximumDecliningShare = 0.1m;
    public const int MinimumAnswers = 6;
    public const int MaximumWeeksWithoutDeload = 8;

    public const string SkippedExplanation =
        "Se omite la semana de descarga: en el bloque anterior completaste el trabajo sin fatiga, dolor ni molestias y el rendimiento aguantó. La siguiente descarga sigue en su sitio.";

    public static bool CanSkip(DeloadEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        if (evidence.TroubleReported || evidence.EngineEasedOff) return false;
        if (evidence.WeeksSinceDeload + 1 + evidence.NextBlockWeeks > MaximumWeeksWithoutDeload) return false;

        var rows = evidence.Rows.Where(r => !r.IsDeload).ToList();
        // A week counts when most of its muscles were really trained and recorded.
        var validWeeks = rows.GroupBy(r => r.Period).Count(week => week.Count(r => r.Quality == "valid") * 2 > week.Count());
        if (validWeeks < MinimumValidWeeks) return false;

        var prescribed = rows.Sum(r => r.PrescribedSets);
        if (prescribed <= 0m || rows.Sum(r => r.PerformedSets) / prescribed < MinimumAdherence) return false;
        if (rows.Any(r => r.PainSessions > 0 || r.DiscomfortAnswers > 0 || BlockAssessor.IsFatigued(r) || BlockAssessor.IsUnfavorable(r)))
            return false;

        var compared = rows.Where(r => r.PerformanceChangePercent is not null).ToList();
        if (compared.Count == 0 || compared.Count(BlockAssessor.IsDeclining) > compared.Count * MaximumDecliningShare) return false;
        return rows.Sum(r => r.FeedbackAnswers) >= MinimumAnswers;
    }
}
