using System.Globalization;
using System.Text;

namespace Trazo.Application.Planning;

/// <summary>
/// Which catalog exercise a name written by another app means. Only certain matches are given: the same words in any order, or a known other
/// name. Anything else is left for the person to choose, since a wrong guess would mix the history of two exercises.
/// </summary>
public sealed class ExerciseNameMatcher
{
    /// <summary>Other apps' names (already reduced to words) for a catalog exercise.</summary>
    private static readonly (string Name, string Id)[] Aliases =
    [
        ("squat barbell", "squat"), ("squat", "squat"), ("back squat barbell", "squat"),
        ("bicep curl barbell", "barbell-curl"), ("bicep curl dumbbell", "dumbbell-curl"), ("bicep curl cable", "cable-curl"),
        ("strict military press barbell", "ohp"), ("military press barbell", "ohp"), ("overhead press barbell", "ohp"), ("shoulder press barbell", "ohp"),
        ("chest fly dumbbell", "db-fly"), ("chest fly machine", "machine-chest-fly"), ("chest fly cable", "cable-fly"),
        ("tricep rope pushdown", "tricep-pushdown"), ("tricep pushdown cable straight bar", "tricep-pushdown"), ("tricep pushdown cable rope", "tricep-pushdown"),
        ("lat pulldown cable", "lat-pulldown"), ("seated row cable", "seated-cable-row"), ("reverse fly dumbbell", "dumbbell-reverse-fly"),
        ("lying leg curl machine", "leg-curl"), ("bent over row barbell", "barbell-row"), ("bent over row dumbbell", "dumbbell-bent-over-row"),
        ("skullcrusher barbell", "skull-crusher"), ("skull crusher barbell", "skull-crusher"), ("hip adductor machine", "hip-adduction"),
        ("hip abductor machine", "hip-abduction"), ("walking lunge dumbbell", "walking-lunge"), ("hammer curl dumbbell", "hammer-curl"),
        ("lateral raise dumbbell", "lateral-raise"), ("lunge walking dumbbell", "walking-lunge"), ("romanian deadlift dumbbell", "dumbbell-romanian-deadlift"),
    ];

    /// <summary>Words that add nothing when no exercise is named with them: the plain name already means that implement.</summary>
    private static readonly string[] Droppable = ["barbell", "cable", "machine", "bodyweight", "weighted"];

    private readonly Dictionary<string, string> _index = new(StringComparer.Ordinal);

    /// <param name="catalog">Each exercise with every name it is known by.</param>
    public ExerciseNameMatcher(IEnumerable<(string Id, IReadOnlyList<string> Names)> catalog)
    {
        var known = catalog.ToList();
        foreach (var (id, names) in known)
            foreach (var name in names)
                _index.TryAdd(Key(name), id);
        var ids = known.Select(k => k.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var (name, id) in Aliases)
            if (ids.Contains(id)) _index.TryAdd(Key(name), id);
    }

    public string? Match(string name)
    {
        var key = Key(name);
        if (key.Length == 0) return null;
        if (_index.TryGetValue(key, out var id)) return id;
        var shorter = string.Join(' ', key.Split(' ').Where(w => !Droppable.Contains(w)));
        return shorter.Length > 0 && shorter != key && _index.TryGetValue(shorter, out id) ? id : null;
    }

    /// <summary>The words of a name, without accents, punctuation or plurals, in alphabetical order.</summary>
    private static string Key(string name)
    {
        var plain = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                plain.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        var text = " " + string.Join(' ', plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)) + " ";
        text = text.Replace(" pullup ", " pull up ").Replace(" pushup ", " push up ").Replace(" chinup ", " chin up ")
            .Replace(" pulldowns ", " pulldown ").Replace(" db ", " dumbbell ").Replace(" bb ", " barbell ");
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Length > 2 && w.EndsWith('s') && !w.EndsWith("ss", StringComparison.Ordinal) ? w[..^1] : w)
            .Order(StringComparer.Ordinal);
        return string.Join(' ', words);
    }
}
