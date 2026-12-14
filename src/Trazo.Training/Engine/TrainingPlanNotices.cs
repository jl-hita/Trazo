namespace Trazo.Training;

/// <summary>
/// What a generated block could not do as asked, in the words shown to the person who trains. The generation records the codes,
/// which do not depend on a language, and the plan view turns them into sentences. The detailed warnings of the quality report
/// stay for professionals.
/// </summary>
public static class TrainingPlanNotices
{
    public const string MovementMissing = "movement_missing";
    public const string MovementUnsuited = "movement_unsuited";
    public const string LiftPriority = "lift_priority";

    /// <summary>The sentence of a code, or null for one this version does not know.</summary>
    public static string? Text(string code) => code switch
    {
        MovementMissing => "Con el material, el nivel y las exclusiones o limitaciones indicadas, algún movimiento previsto no tiene ejercicio compatible: el plan lo omite o lo cambia por uno parecido.",
        MovementUnsuited => "Para algún movimiento no hay un ejercicio pensado para tu objetivo con lo indicado: se usa el mejor disponible, que puede no admitir mucha carga.",
        LiftPriority => "Alguna prioridad de levantamiento no se puede trabajar como se pidió con el material, el nivel, las limitaciones o la distribución elegida.",
        _ => null
    };
}
