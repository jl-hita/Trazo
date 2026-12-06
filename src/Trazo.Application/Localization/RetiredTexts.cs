namespace Trazo.Application.Localization;

/// <summary>
/// Sentences that promised a review nobody does. Explanations stored with them keep their text in the database; whoever reads
/// them gets the current wording instead, in every language.
/// </summary>
internal static class RetiredTexts
{
    private static readonly (string Old, string New)[] Sentences =
    [
        ("Se pausa su progresión y debe revisarlo una persona antes de seguir.",
         "Se pausa su progresión. Si las molestias continúan, sustituye el ejercicio o consulta a un profesional sanitario."),
        ("Esta señal requiere revisión de una persona; no se aplica nada automáticamente.",
         "Con esta señal no se aplica nada automáticamente."),
        ("Se propone revisar una reducción de una serie solo en este ejercicio; requiere aprobación profesional.",
         "Se propone reducir una serie solo en este ejercicio."),
        ("Se propone recuperar una serie (sin superar la dosis original); requiere aprobación profesional.",
         "Se propone recuperar una serie (sin superar la dosis original)."),
        ("No progreses este ejercicio hasta revisar el problema y confirmar que es seguro retomarlo.",
         "No subas este ejercicio hasta que confirmes que ya no duele."),
        ("Esta sesión está pendiente de revisión: se ha quedado sin ejercicios. Añade alguno o sáltala.",
         "Esta sesión se ha quedado sin ejercicios. Añade alguno o sáltala."),
        ("Los press de las sesiones pendientes pasan a un mínimo de repeticiones más alto, con más repeticiones en reserva.",
         "Los press de las sesiones pendientes respetan el mínimo de repeticiones y de repeticiones en reserva previsto para el hombro."),
        ("Hay una señal reciente de dolor.",
         "Hay una señal de dolor."),
        ("La progresión automática queda en pausa hasta revisarlo.",
         "La progresión automática queda en pausa hasta que confirmes que ya no duele."),
        ("No se recupera ninguna serie porque hay dolor pendiente de revisión.",
         "No se recupera ninguna serie porque hay dolor sin resolver."),
        ("No se añade ninguna serie por feedback muscular porque hay dolor pendiente de revisión.",
         "No se añade ninguna serie por feedback muscular porque hay dolor sin resolver."),
    ];

    public static string Replace(string text)
    {
        foreach (var (old, now) in Sentences)
            if (text.Contains(old, StringComparison.Ordinal)) text = text.Replace(old, now, StringComparison.Ordinal);
        return text;
    }
}
