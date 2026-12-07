using Microsoft.EntityFrameworkCore;
using Trazo.Application.Planning;
using Trazo.Domain.Planning;
using Trazo.Training;

namespace Trazo.Infrastructure.Planning;

/// <summary>
/// What a plan the user wrote gives without Premium: what happened and the safety warnings, never how to change or progress the next
/// session (keeping or repeating a load included).
/// </summary>
public sealed partial class TrainingPlanService
{
    private const string SessionRecordedMessage = "Sesión registrada.";
    private const string PainExerciseWarning =
        "Hay una señal de dolor. No subas este ejercicio hasta que confirmes que ya no duele. Si sigue, consulta a un profesional sanitario.";
    private const string PainSignalText = "Se ha registrado dolor";

    /// <summary>The first sentence of these readings says what happened; what follows it is the recommendation.</summary>
    private static readonly string[] DescribedByFirstSentence =
    [
        "Las tres últimas sesiones muestran", "Se completó menos del 80", "La recuperación insuficiente se repite", "El esfuerzo registrado fue muy alto"
    ];

    /// <summary>A reading of a session (<see cref="TrainingAdaptationPolicy"/>, in Spanish) without its recommendation.</summary>
    private static string DescribeSession(string explanation)
    {
        // The warning about pain is a safety message and the two about the data prescribe nothing: they stay whole.
        if (explanation.Contains(PainSignalText, StringComparison.Ordinal)
            || explanation.StartsWith("Todavía no hay registros", StringComparison.Ordinal)
            || explanation.StartsWith("Hay datos de entrenamiento no válidos", StringComparison.Ordinal))
            return explanation;
        var end = explanation.IndexOf(". ", StringComparison.Ordinal);
        return end > 0 && DescribedByFirstSentence.Any(start => explanation.StartsWith(start, StringComparison.Ordinal))
            ? explanation[..(end + 1)]
            : SessionRecordedMessage;
    }

    /// <summary>The report of a workout without recommendations. It reads the Spanish texts, so it runs before they are translated.</summary>
    private static AdaptationReport DescriptiveOnly(AdaptationReport full) => full with
    {
        // Of the exercise advice only the pain warning stays, with nothing proposed.
        Exercises = full.Exercises
            .Where(e => e.Explanation == PainExerciseWarning || e.Explanation.StartsWith("No se incrementa la carga ni las repeticiones porque se ha declarado dolor", StringComparison.Ordinal))
            .Select(e => e with { Explanation = PainExerciseWarning, NextLoadKg = null, SuggestedRepetitions = null }).ToList(),
        SessionAction = full.SessionAction == nameof(TrainingAdaptationAction.PauseAffectedExerciseAndReview) ? full.SessionAction : "Described",
        SessionExplanation = DescribeSession(full.SessionExplanation),
        Applied = [],
        Notes = full.Notes.Where(n => n.Contains(PainSignalText, StringComparison.Ordinal) || n.StartsWith("Este entrenamiento es anterior", StringComparison.Ordinal)).ToList(),
        Locked = true
    };

    /// <summary>What a row of the history says. <paramref name="summary"/> states the fact, with no advice.</summary>
    private string ExplanationOf(PlanAdaptation row, string summary, bool manual, bool premium)
    {
        if (row.Kind == AcceptedLoadKind && (!manual || premium))
            return string.Format(T("TRAZO propuso {0} kg."), Invariant((decimal?)Recommendation(row.ChangesJson)?["proposedKg"]));
        if (!manual || premium) return Tn(row.Explanation) ?? row.Explanation;
        if (row.Kind == ReviewKind)
        {
            var described = DescribeSession(row.Explanation);
            return Tn(described) ?? described;
        }
        // A manual plan the engine changed before it stopped doing so keeps those rows: without Premium only what was done is told.
        return EngineAdviceKinds.Contains(row.Kind) ? summary : Tn(row.Explanation) ?? row.Explanation;
    }

    private static readonly HashSet<string> EngineAdviceKinds = new(StringComparer.Ordinal)
    {
        "reduction_sets", "muscle_reduce_set", "muscle_add_set", "restore_sets", "raise_reserve", "deload", "hold_progression", LoadUpdateKind, ReentryKind, AcceptedLoadKind
    };

    /// <summary>
    /// Why a load is written. In a plan the user wrote a basis of the engine is advice (older plans have them), so without Premium only
    /// the one of a load they accepted themselves is said.
    /// </summary>
    private string? ShownBasis(string? basis, bool withheld) => withheld && basis != AcceptedLoad.Basis ? null : Tn(basis);

    /// <summary>Whether this account is given no advice about the sessions of that plan: a manual one without Premium.</summary>
    private async Task<bool> WithholdsAdviceAsync(Guid planId, Guid userId, CancellationToken ct) =>
        await db.TrainingPlans.AsNoTracking().AnyAsync(p => p.Id == planId && p.Origin == TrainingPlanOrigin.Manual, ct)
        && !await subscriptions.HasPremiumAsync(userId, ct);

    private AdjustmentView DescriptiveAdjustment(AdjustmentAdvice advice, int? days, int weeksBehind, int overdue)
    {
        var message = advice.Reason switch
        {
            AdjustmentReason.BehindCalendar => string.Format(T("Vas {0} semana(s) por detrás del calendario: puedes mover el programa pendiente a esta semana sin perder ninguna sesión."), weeksBehind),
            AdjustmentReason.LateSessions => advice.SuggestSkip
                ? string.Format(T("Tienes {0} sesiones atrasadas."), overdue)
                : T("Tienes una sesión atrasada: sigue pendiente y es la siguiente; no se pierde nada."),
            AdjustmentReason.AbsenceShort or AdjustmentReason.AbsenceLong or AdjustmentReason.AbsenceVeryLong => T($"Llevas {days} días sin entrenar."),
            AdjustmentReason.RepeatedSkips => T("Has omitido varias de tus últimas sesiones."),
            _ => T("Vas al día: sigue con la siguiente sesión.")
        };
        // Moving the calendar is managing the plan; easing back or rebuilding it would be recommendations.
        var strategy = advice.Strategy == AdjustmentStrategy.Shift ? advice.Strategy : AdjustmentStrategy.Continue;
        return new AdjustmentView(strategy.ToString(), advice.Reason.ToString(), message, 0, advice.CanReschedule, false, CanSkip: true);
    }
}
