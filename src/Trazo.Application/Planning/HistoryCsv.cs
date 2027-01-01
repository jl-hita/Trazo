using System.Globalization;
using System.Text;

namespace Trazo.Application.Planning;

public sealed record HistorySet(string Exercise, int SetNumber, decimal? WeightKg, int Repetitions, decimal? Rir);

/// <param name="StartedAt">Local time of the person, as the file gives it (no zone).</param>
public sealed record HistoryWorkout(DateTime StartedAt, string Title, IReadOnlyList<HistorySet> Sets);

/// <param name="SkippedSets">Rows left out: warm-ups, sets with no repetitions (time or distance) and rows that cannot be read.</param>
public sealed record ParsedHistory(string Source, IReadOnlyList<HistoryWorkout> Workouts, int SkippedSets);

/// <summary>Reads the workout exports of Strong and Hevy. Columns are found by their header, so their order and any extra ones do not matter.</summary>
public static class HistoryCsv
{
    public const int MaxSets = 100_000;
    public const int MaxNameLength = 120;
    private const decimal KgPerPound = 0.45359237m;

    private static readonly string[] HevyDates = ["d MMM yyyy, HH:mm", "d MMM yyyy HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ssK"];
    private static readonly string[] StrongDates = ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd"];

    /// <param name="pounds">The unit of a Strong file that does not say it.</param>
    /// <returns>Null when the text is not one of the two exports, or it holds more sets than the limit.</returns>
    public static ParsedHistory? Parse(string text, bool pounds)
    {
        using var rows = Rows(text.TrimStart('﻿')).GetEnumerator();
        if (!rows.MoveNext()) return null;
        var header = rows.Current.Select(h => h.Trim().ToLowerInvariant()).ToList();
        int Column(params string[] names) => names.Select(n => header.IndexOf(n)).FirstOrDefault(i => i >= 0, -1);

        var hevy = Column("exercise_title") >= 0;
        var (date, title, exercise, reps, set) = hevy
            ? (Column("start_time"), Column("title"), Column("exercise_title"), Column("reps"), Column("set_type"))
            : (Column("date"), Column("workout name", "workout"), Column("exercise name", "exercise"), Column("reps"), Column("set order", "set"));
        if (date < 0 || exercise < 0 || reps < 0 || set < 0) return null;
        var kilos = Column("weight_kg");
        var lbs = Column("weight_lbs");
        var weight = hevy ? (kilos >= 0 ? kilos : lbs) : Column("weight", "weight (kg)", "weight (lb)", "weight (lbs)");
        var unit = Column("weight unit");
        var headerPounds = hevy ? kilos < 0 && lbs >= 0 : header.Contains("weight (lb)") || header.Contains("weight (lbs)") || (pounds && !header.Contains("weight (kg)"));
        var rpe = Column("rpe");

        var workouts = new Dictionary<(DateTime, string), List<HistorySet>>();
        var numbers = new Dictionary<(DateTime, string, string), int>();
        var skipped = 0;
        var total = 0;
        while (rows.MoveNext())
        {
            var row = rows.Current;
            string Cell(int i) => i >= 0 && i < row.Count ? row[i].Trim() : "";
            if (row.Count == 1 && row[0].Length == 0) continue;
            var kind = Cell(set).ToLowerInvariant();
            // Strong writes rest timers and notes as rows of their own.
            if (!hevy && kind is "rest timer" or "note") continue;
            var name = Cut(Cell(exercise));
            if (!DateTime.TryParseExact(Cell(date), hevy ? HevyDates : StrongDates, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var started)
                || name.Length == 0 || kind is "warmup" or "w"
                || Number(Cell(reps)) is not ({ } count and >= 1 and <= 1000))
            {
                skipped++;
                continue;
            }
            if (++total > MaxSets) return null;

            var inPounds = unit >= 0 && Cell(unit).Length > 0 ? Cell(unit).StartsWith("lb", StringComparison.OrdinalIgnoreCase) : headerPounds;
            decimal? kg = Number(Cell(weight)) is { } w && w > 0 && w <= 2000 ? Math.Round(inPounds ? w * KgPerPound : w, 2) : null;
            decimal? rir = Number(Cell(rpe)) is { } effort && effort >= 5 && effort <= 10 ? 10 - effort : null;
            var heading = Cut(Cell(title));
            var key = (started, heading);
            if (!workouts.TryGetValue(key, out var sets)) workouts[key] = sets = [];
            var counter = (started, heading, name);
            numbers[counter] = numbers.GetValueOrDefault(counter) + 1;
            sets.Add(new HistorySet(name, numbers[counter], kg, (int)count, rir));
        }
        return new ParsedHistory(hevy ? "hevy" : "strong",
            workouts.Select(w => new HistoryWorkout(w.Key.Item1, w.Key.Item2, w.Value)).OrderBy(w => w.StartedAt).ToList(), skipped);
    }

    private static string Cut(string value) => value.Length <= MaxNameLength ? value : value[..MaxNameLength];

    private static decimal? Number(string value) =>
        decimal.TryParse(value.Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>RFC 4180 rows; the separator (comma or semicolon) is read from the first line.</summary>
    private static IEnumerable<List<string>> Rows(string text)
    {
        var firstLine = text.AsSpan(0, text.IndexOf('\n') is var end and >= 0 ? end : text.Length);
        var separator = firstLine.Count(';') > firstLine.Count(',') ? ';' : ',';
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c != '"') field.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else quoted = false;
            }
            else if (c == '"' && field.Length == 0) quoted = true;
            else if (c == separator) { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\n')
            {
                row.Add(field.ToString()); field.Clear();
                yield return row;
                row = [];
            }
            else if (c != '\r') field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); yield return row; }
    }
}
