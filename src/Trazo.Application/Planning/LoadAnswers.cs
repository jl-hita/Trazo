using System.Text.Json;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// What the person answers when asked for the next weight they have, as the app sends it with the log of the workout. No
/// <paramref name="NextKg"/> means they do not know. Weights are kilograms, counted the way the sets are logged.
/// </summary>
public sealed record LoadAnswerRequest(string? ExerciseId, decimal? FromKg, string? Direction, decimal? NextKg = null);

/// <summary>A valid answer, as it is kept with the workout it was given in.</summary>
public sealed record LoadAnswer(string ExerciseId, decimal FromKg, bool Heavier, decimal? NextKg);

/// <summary>An answer and when the workout it came with happened.</summary>
public sealed record DatedLoadAnswer(LoadAnswer Answer, DateTimeOffset At, DateTimeOffset LoggedAt);

/// <summary>The load one workout of one exercise was really done with.</summary>
public sealed record WorkedLoad(string ExerciseId, DateTimeOffset At, decimal LoadKg);

/// <summary>
/// The question the app may ask about an exercise: the next weight above (or below) <paramref name="FromKg"/>.
/// <paramref name="RecommendableKg"/> is the heaviest answer that can be proposed at once (null going down) and
/// <paramref name="PlausibleKg"/> the furthest one that is taken as an answer at all.
/// </summary>
public sealed record LoadQuestionView(decimal FromKg, string Direction, decimal? RecommendableKg, decimal PlausibleKg);

/// <summary>The rules of those answers: what is accepted and for how long it still says something.</summary>
public static class LoadAnswers
{
    public const string Heavier = "heavier";
    public const string Lighter = "lighter";
    public const int Maximum = 30;
    private const decimal MaximumKg = 1000m;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// The furthest next weight taken as an answer: beyond it the value is as likely a typing mistake or pounds written as kilos
    /// (the proportion and difference of <see cref="LoadJump"/>, both ways).
    /// </summary>
    public static decimal PlausibleKg(decimal fromKg, bool heavier) => heavier
        ? Math.Min(MaximumKg, Math.Max(fromKg * LoadJump.Proportion, fromKg + LoadJump.MinimumDifferenceKg))
        : Math.Max(0m, Math.Min(decimal.Round(fromKg / LoadJump.Proportion, 2, MidpointRounding.ToPositiveInfinity), fromKg - LoadJump.MinimumDifferenceKg));

    public static LoadQuestionView Question(decimal fromKg, bool heavier) => new(
        fromKg, heavier ? Heavier : Lighter,
        heavier ? decimal.Round(fromKg * (1 + TrainingExerciseProgressionEngine.DefaultMaximumLoadIncreasePercent / 100m), 2, MidpointRounding.ToZero) : null,
        PlausibleKg(fromKg, heavier));

    /// <summary>
    /// The answers of a log that say something. One that is not usable is left out without refusing the workout: a question never
    /// stands between somebody and saving what they did.
    /// </summary>
    public static IReadOnlyList<LoadAnswer> Parse(IReadOnlyList<LoadAnswerRequest?>? requests)
    {
        var result = new Dictionary<(string, decimal, bool), LoadAnswer>();
        foreach (var request in (requests ?? []).Take(Maximum))
        {
            var id = request?.ExerciseId?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(id) || id.Length > 100 || request!.FromKg is not { } from || from <= 0 || from > MaximumKg) continue;
            var direction = request.Direction?.Trim().ToLowerInvariant();
            if (direction is not (Heavier or Lighter)) continue;
            var heavier = direction == Heavier;
            if (request.NextKg is { } next && !Usable(from, next, heavier)) continue;
            result[(id, from, heavier)] = new LoadAnswer(id, from, heavier, request.NextKg);
        }
        return result.Values.ToList();
    }

    private static bool Usable(decimal from, decimal next, bool heavier) =>
        next > 0 && next == decimal.Round(next, 2)
        && (heavier ? next > from && next <= PlausibleKg(from, true) : next < from && next >= PlausibleKg(from, false));

    public static string? Serialize(IReadOnlyList<LoadAnswer> answers) =>
        answers.Count == 0 ? null : JsonSerializer.Serialize(answers, Json);

    public static IReadOnlyList<LoadAnswer> Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<LoadAnswer>>(json, Json) ?? []; }
        catch (JsonException) { return []; }
    }

    /// <summary>
    /// The answers that still say something, the latest for each exercise, load and direction. One stops counting when it is older than
    /// a long break (<see cref="StaleHistory"/>) or once a workout of the exercise, from the one it came with on, was done with a load
    /// that is neither the one asked about nor the answer: that is another machine, another gym, or a situation that has moved on.
    /// </summary>
    public static IReadOnlyList<DatedLoadAnswer> Current(
        IEnumerable<DatedLoadAnswer> answers, IEnumerable<WorkedLoad> worked, DateTimeOffset now)
    {
        var done = worked.ToLookup(w => w.ExerciseId, StringComparer.OrdinalIgnoreCase);
        return answers
            .GroupBy(a => (a.Answer.ExerciseId.ToLowerInvariant(), a.Answer.FromKg, a.Answer.Heavier))
            .Select(g => g.OrderByDescending(a => a.At).ThenByDescending(a => a.LoggedAt).First())
            .Where(a => !StaleHistory.IsStale(a.At, now)
                        && done[a.Answer.ExerciseId].Where(w => w.At >= a.At)
                            .All(w => w.LoadKg == a.Answer.FromKg || w.LoadKg == a.Answer.NextKg))
            .ToList();
    }
}
