namespace Trazo.Application.Energy;

public sealed record BodyData(decimal WeightKg, int? HeightCm, string? Sex, int? Age);

/// <summary>Total energy of an activity (resting included) with its range, and the part above resting.</summary>
public sealed record EnergyEstimate(int Kcal, int LowKcal, int HighKcal, int ActiveKcal, int Minutes);

/// <summary>One block of strength work: sets of one exercise, with the rest that follows each.</summary>
public sealed record StrengthWork(int Sets, int Repetitions, int RestSeconds, string? MovementPattern, bool Bodyweight, bool Unilateral, bool Superset);

/// <summary>
/// An approximation of the energy spent, from the 2024 Compendium of Physical Activities (METs) and the ACSM walking and running
/// equations. The load lifted is not an input: over a whole session its effect is small. See docs/energy-estimate.md.
/// </summary>
public static class EnergyCalculator
{
    public const string Method = "met-2024.2";
    public const decimal Margin = 0.15m;

    private const double SecondsPerRepetition = 3.5;
    private const int MaxCountedRestSeconds = 180;
    private const double CyclingEfficiency = 0.23;

    public static EnergyEstimate? Strength(BodyData body, IReadOnlyList<StrengthWork> work, int warmupSets)
    {
        double seconds = 0, metSeconds = 0;
        foreach (var w in work.Where(w => w.Sets > 0))
        {
            var set = Math.Max(1, w.Repetitions) * SecondsPerRepetition * (w.Unilateral ? 2 : 1) + Math.Clamp(w.RestSeconds, 0, MaxCountedRestSeconds);
            var met = w.Superset ? 5.8 : w.Bodyweight ? 3.0 : w.MovementPattern is "Squat" or "Hinge" or "SingleLeg" ? 5.0 : 3.5;
            seconds += set * w.Sets;
            metSeconds += set * w.Sets * met;
        }
        if (seconds == 0) return null;
        var warmup = Math.Max(0, warmupSets) * 90.0;
        seconds += warmup;
        metSeconds += warmup * 3.5;
        return FromMet(body, metSeconds / seconds, seconds / 60);
    }

    /// <summary>Kind: run, walk, bike or swim. Without a distance (or watts) the effort chosen by the user decides.</summary>
    public static EnergyEstimate Cardio(BodyData body, string kind, int minutes, int? distanceMeters, int? watts, string? stroke, bool hard, string? bikeType = null)
    {
        double? metresPerMinute = distanceMeters is > 0 ? (double)distanceMeters.Value / minutes : null;
        if (kind == "bike" && watts is > 0)
        {
            var kcal = watts.Value * minutes * 60 / 1000.0 / 4.184 / CyclingEfficiency;
            return Estimate(kcal, kcal - RestingPerHour(body) * minutes / 60, minutes);
        }
        if (kind is "run" or "walk" && metresPerMinute is { } v)
        {
            // Below about 7 km/h the running equation does not apply.
            var vo2 = 3.5 + (kind == "run" && v >= 117 ? 0.2 : 0.1) * v;
            var kcal = vo2 * (double)body.WeightKg / 1000 * 5 * minutes;
            return Estimate(kcal, kcal * (vo2 - 3.5) / vo2, minutes);
        }
        var met = kind switch
        {
            "run" => hard ? 10.5 : 7.5,
            "walk" => hard ? 4.8 : 3.5,
            "bike" => CyclingMet(bikeType, metresPerMinute is { } speed ? speed * 0.06 : null, hard),
            _ => SwimmingMet(stroke, metresPerMinute, hard)
        };
        return FromMet(body, met, minutes);
    }

    private static double CyclingMet(string? bikeType, double? kmh, bool hard)
    {
        // Speed is useful only on broadly comparable surfaces; use effort categories for MTB, e-bikes and stationary bikes.
        return bikeType switch
        {
            "mountain" => hard ? 10.5 : 8.5,
            "electric" => hard ? 6.8 : 4.5,
            "stationary" => hard ? 10.0 : 7.0,
            "urban" => kmh is { } urbanSpeed
                ? urbanSpeed < 16 ? 4.0 : urbanSpeed < 19 ? 6.0 : urbanSpeed < 22.5 ? 7.5 : hard ? 9.0 : 8.0
                : hard ? 7.5 : 5.5,
            _ => kmh is { } roadSpeed ? roadSpeed switch
            {
                < 16 => 4.0, < 19 => 6.8, < 22.5 => 8.0, < 25.7 => 10.0, < 32 => 12.0, _ => 16.8
            } : hard ? 9.0 : 5.8
        };
    }

    private static double SwimmingMet(string? stroke, double? metresPerMinute, bool hard) => stroke switch
    {
        "backstroke" => hard ? 9.5 : 4.8,
        "breaststroke" => hard ? 10.3 : 5.3,
        "butterfly" => 13.8,
        _ => metresPerMinute is { } v ? v < 41 ? 5.8 : v < 57 ? 8.0 : 10.5 : hard ? 9.8 : 5.8
    };

    // One MET is the person's resting expenditure: from Harris-Benedict when height, sex and age are known, else 1 kcal per kg and hour.
    private static double RestingPerHour(BodyData body)
    {
        var kg = (double)body.WeightKg;
        if (body.HeightCm is not { } cm || body.Age is not { } age || body.Sex is not ("female" or "male")) return kg;
        var daily = body.Sex == "male"
            ? 66.4730 + 5.0033 * cm + 13.7516 * kg - 6.7550 * age
            : 655.0955 + 1.8496 * cm + 9.5634 * kg - 4.6756 * age;
        return daily > 0 ? daily / 24 : kg;
    }

    private static EnergyEstimate FromMet(BodyData body, double met, double minutes)
    {
        var resting = RestingPerHour(body) * minutes / 60;
        return Estimate(met * resting, (met - 1) * resting, minutes);
    }

    private static EnergyEstimate Estimate(double kcal, double active, double minutes) => new(
        Round(kcal), Round(kcal * (double)(1 - Margin)), Round(kcal * (double)(1 + Margin)), Round(Math.Max(0, active)), Round(minutes));

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
