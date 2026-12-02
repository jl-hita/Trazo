namespace Trazo.Training;

/// <summary>
/// Approach sets of a heavy low-repetition lift: steps up to the working weight instead of a couple of very easy sets.
/// Loads are percentages of the working weight, so the text stays right when the working weight changes later. Ramping up before
/// heavy work is common strength-coaching practice; the exact steps are an internal product convention, not a guideline figure.
/// </summary>
public static class TrainingWarmupRamp
{
    public const int MaximumSets = 4;
    private const int HeavyMaximumRepetitions = 6;
    private const int HeavyMinimumRestSeconds = 180;
    // Beginners rest 180 s on their main lift and do heavier work further from failure: one step fewer.
    private const int LongRampMinimumRestSeconds = 240;
    // The fixed warm-up allowance of the session estimate already covers two approach sets.
    private const int AllowedSets = 2;
    private const int SecondsPerExtraSet = 90;

    /// <summary>Only the main lifts of strength plans are prescribed this low with this much rest.</summary>
    public static bool Applies(int maxRepetitions, int restSeconds) =>
        maxRepetitions <= HeavyMaximumRepetitions && restSeconds >= HeavyMinimumRestSeconds;

    public static (int Sets, string Note) For(int restSeconds)
    {
        var (sets, steps) = restSeconds >= LongRampMinimumRestSeconds
            ? (4, "40 % × 5, 60 % × 3, 75 % × 2, 85 % × 1")
            : (3, "50 % × 5, 65 % × 3, 80 % × 2");
        return (sets, $"Series de aproximación hasta el peso de trabajo (porcentaje × repeticiones): {steps}. Descansa 1-2 minutos entre ellas. No cuentan como series de trabajo.");
    }

    public static decimal ExtraSeconds(int maxRepetitions, int restSeconds) =>
        Applies(maxRepetitions, restSeconds) ? (For(restSeconds).Sets - AllowedSets) * SecondsPerExtraSet : 0;
}
