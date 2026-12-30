using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Trazo.Domain.Community;

namespace Trazo.Infrastructure.Community;

/// <summary>The fixed rules of Community, without any access to data.</summary>
public static partial class CommunityRules
{
    public const int Version = 1;
    public const int InviteDays = 7;
    public const int MaxActiveInvites = 10;
    public const int MaxInvitesPerDay = 20;
    public const int MaxGroupsCreatedPerDay = 3;
    public const int MaxChallengesPerMonth = 2;
    /// <summary>A member adds at most this many days a month to a team challenge (about four a week): training more adds nothing.</summary>
    public const int MemberCapDays = 16;
    /// <summary>Weeks with at least one workout for a member to count in a steady-weeks challenge.</summary>
    public const int SteadyWeeksNeeded = 3;
    /// <summary>How long after the month ends late (offline) logs still count before the result is closed.</summary>
    public const int CloseAfterDays = 3;
    /// <summary>The "ending soon" notice goes out in the last days of the month, never for a challenge just created.</summary>
    public const int ReminderDays = 5;
    public const int ReminderMinAgeDays = 2;
    public const int ActivityDays = 30;
    public static readonly int[] Milestones = [10, 25, 50, 100, 200];
    public static readonly TimeSpan KudosPushInterval = TimeSpan.FromHours(12);
    public static readonly TimeSpan ReportRetention = TimeSpan.FromDays(365);

    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    public const int CodeLength = 10;

    public static string NewCode() => RandomNumberGenerator.GetString(Alphabet, CodeLength);

    public static string? NormalizeCode(string? raw)
    {
        if (raw is null || raw.Length > 30) return null;
        var code = raw.Replace(" ", "").Replace("-", "").ToUpperInvariant();
        return code.Length == CodeLength && code.All(Alphabet.Contains) ? code : null;
    }

    public static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    [GeneratedRegex(@"://|www\.|\S@\S|\b[a-z0-9-]{2,}\.(com|net|org|es|io|info|me|app|ly|co)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ContactOrLink();

    /// <summary>A name other people will read: trimmed, single spaced, no control or format characters, no links or e-mail addresses.</summary>
    public static string? CleanText(string? raw, int min, int max)
    {
        if (raw is null || raw.Length > max * 3) return null;
        if (raw.Any(c => char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format)) return null;
        var text = string.Join(' ', raw.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return text.Length >= min && text.Length <= max && !ContactOrLink().IsMatch(text) ? text : null;
    }

    public static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);
    public static DateOnly EndOf(DateOnly month) => month.AddMonths(1).AddDays(-1);

    /// <summary>The targets offered for a kind with this many members. Modest on purpose: none needs training every day.</summary>
    public static IReadOnlyList<int> Targets(string kind, int members)
    {
        var n = Math.Max(members, 2);
        return kind switch
        {
            CommunityChallengeKinds.TeamDays => [n * 6, n * 8, n * 10, n * 12],
            CommunityChallengeKinds.SteadyWeeks => Enumerable.Range(2, n - 1).ToList(),
            CommunityChallengeKinds.SharedGoal => [4, 6, 8, 10, 12],
            _ => []
        };
    }

    public static string StatusOf(CommunityChallenge challenge, DateOnly today) =>
        challenge.AchievedAt is not null ? "achieved" : today > EndOf(challenge.Month) ? "ended" : "active";

    /// <summary>
    /// The group's figure for a challenge. <paramref name="days"/> holds, for each member who shares, the distinct days of the month with
    /// a valid workout. Returns the progress and the figure to reach.
    /// </summary>
    public static (int Progress, int Goal) Progress(string kind, int target, IReadOnlyCollection<IReadOnlyCollection<DateOnly>> days)
    {
        switch (kind)
        {
            case CommunityChallengeKinds.TeamDays:
                return (days.Sum(d => Math.Min(d.Count, MemberCapDays)), target);
            case CommunityChallengeKinds.SteadyWeeks:
                return (days.Count(d => d.Select(Week).Distinct().Count() >= SteadyWeeksNeeded), target);
            case CommunityChallengeKinds.SharedGoal:
                // Everyone who shares, and never fewer than two people: one person alone is not a shared goal.
                return (days.Count(d => d.Count >= target), Math.Max(days.Count, 2));
            default:
                return (0, target);
        }
    }

    /// <summary>
    /// Can the group still get there if every member trains every remaining day? <paramref name="members"/> holds, for each member, what
    /// already counts and whether they share. A shared goal asks only of those who share, once at least two do.
    /// </summary>
    public static bool Reachable(string kind, int target, IReadOnlyCollection<(IReadOnlyCollection<DateOnly> Days, bool Sharing)> members,
        DateOnly today, DateOnly monthEnd)
    {
        var rest = Enumerable.Range(0, Math.Max(monthEnd.DayNumber - today.DayNumber + 1, 0)).Select(today.AddDays).ToList();
        var counted = kind == CommunityChallengeKinds.SharedGoal && members.Count(m => m.Sharing) >= 2 ? members.Where(m => m.Sharing) : members;
        var (progress, goal) = Progress(kind, target, counted.Select(m => (IReadOnlyCollection<DateOnly>)m.Days.Union(rest).ToList()).ToList());
        return progress >= goal;
    }

    private static int Week(DateOnly day) => ISOWeek.GetYear(day.ToDateTime(default)) * 100 + ISOWeek.GetWeekOfYear(day.ToDateTime(default));

    public static string WorkoutKey(Guid member, DateOnly day) => $"w:{member:N}:{day:yyyyMMdd}";
    public static string MilestoneKey(Guid member, int value) => $"m:{member:N}:{value}";
}
