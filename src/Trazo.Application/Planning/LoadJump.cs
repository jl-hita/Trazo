namespace Trazo.Application.Planning;

/// <summary>
/// A load far above the one before is as likely a typing mistake (200 for 20, pounds for kilos) as a real change (another machine,
/// another gym). Until a second workout repeats it, nothing is built on it: the history keeps what was written and the previous load
/// stays the reference. Only upwards, because starting from a lower load is harmless. The proportion and the difference are product
/// values.
/// </summary>
public static class LoadJump
{
    public const decimal Proportion = 1.5m;
    public const decimal MinimumDifferenceKg = 10m;

    public static bool IsUnconfirmed(decimal latest, decimal previous) =>
        previous > 0m && latest > previous * Proportion && latest - previous >= MinimumDifferenceKg;
}
