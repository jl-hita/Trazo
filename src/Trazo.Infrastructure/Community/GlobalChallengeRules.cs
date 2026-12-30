using System.Globalization;
using Trazo.Domain.Community;

namespace Trazo.Infrastructure.Community;

/// <summary>The fixed rules of the global challenges, without any access to data.</summary>
public static class GlobalChallengeRules
{
    public const string TrainingDays = "training_days";
    public const string ActiveWeeks = "active_weeks";
    public const string CardioDays = "cardio_days";
    public const string CardioMinutes = "cardio_minutes";
    public const string CardioKm = "cardio_km";
    public static readonly string[] Metrics = [TrainingDays, ActiveWeeks, CardioDays, CardioMinutes, CardioKm];

    /// <summary>The motifs of the badges. The app and the console draw the same ones.</summary>
    public static readonly string[] Icons =
    [
        "flame", "bolt", "mountain", "sun", "moon", "snowflake", "leaf", "flower", "drop", "wave", "tree", "star", "heart", "shield", "trophy",
        "medal", "crown", "flag", "target", "diamond", "dumbbell", "kettlebell", "bike", "shoe", "swim", "compass", "calendar", "clock",
        "rocket", "anchor"
    ];
    public static readonly string[] Colors = ["blue", "green", "red", "orange", "purple", "teal", "pink", "slate"];

    /// <summary>What a day can add at most: training without measure earns nothing extra.</summary>
    public const int DayCapMinutes = 120;
    public const int DayCapMeters = 100_000;
    public const int MaxDays = 366;

    public readonly record struct Cardio(DateOnly Day, int Minutes, int Meters);

    public static int[] Targets(CommunityGlobalChallenge c) =>
        new[] { c.Target1, c.Target2 ?? 0, c.Target3 ?? 0 }.Where(t => t > 0).ToArray();

    public static int LevelOf(int progress, IEnumerable<int> targets) => targets.Count(t => progress >= t);

    /// <param name="metric">What is counted.</param>
    /// <param name="minPerWeek">Training days a week needs, for active weeks.</param>
    /// <param name="trainingDays">Distinct days of the period with a valid workout.</param>
    /// <param name="cardio">Cardio of the period.</param>
    public static int Progress(string metric, int minPerWeek, IReadOnlyCollection<DateOnly> trainingDays, IReadOnlyCollection<Cardio> cardio) => metric switch
    {
        TrainingDays => trainingDays.Distinct().Count(),
        ActiveWeeks => trainingDays.Distinct().GroupBy(Week).Count(w => w.Count() >= minPerWeek),
        CardioDays => cardio.Select(c => c.Day).Distinct().Count(),
        CardioMinutes => cardio.GroupBy(c => c.Day).Sum(d => Math.Min(d.Sum(c => c.Minutes), DayCapMinutes)),
        CardioKm => cardio.GroupBy(c => c.Day).Sum(d => Math.Min(d.Sum(c => c.Meters), DayCapMeters)) / 1000,
        _ => 0
    };

    /// <summary>The most anybody could reach in the period: a target above it is a mistake.</summary>
    public static int Ceiling(string metric, int minPerWeek, DateOnly start, DateOnly end)
    {
        var days = Enumerable.Range(0, end.DayNumber - start.DayNumber + 1).Select(start.AddDays).ToList();
        return metric switch
        {
            CardioMinutes => days.Count * DayCapMinutes,
            CardioKm => days.Count * DayCapMeters / 1000,
            _ => Progress(metric, minPerWeek, days, days.Select(d => new Cardio(d, 0, 0)).ToList())
        };
    }

    private static int Week(DateOnly day) => ISOWeek.GetYear(day.ToDateTime(default)) * 100 + ISOWeek.GetWeekOfYear(day.ToDateTime(default));
}
