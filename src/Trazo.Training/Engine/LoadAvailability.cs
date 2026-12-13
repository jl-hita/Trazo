namespace Trazo.Training;

/// <summary>What can be said about the next load when no number is given.</summary>
public static class TrainingLoadGuidance
{
    /// <summary>The next heavier load there is (or, with assistance, the next level with less help).</summary>
    public const string NextAvailable = "next_available";

    /// <summary>A lighter load than the last one used.</summary>
    public const string LowerAvailable = "lower_available";
}

/// <summary>
/// The load the person says comes next after <paramref name="FromKg"/> in one direction: the next one above it when
/// <paramref name="Heavier"/>, the next one below it otherwise. It says nothing about any other load.
/// </summary>
public sealed record NextLoadAnswer(decimal FromKg, bool Heavier, decimal NextKg);

/// <summary>
/// What is known about the loads somebody can really put on one exercise, in kilograms and counted the way they log them (per hand,
/// total, stack mark). It is the only thing a next load may be a number from: nothing is read from the history or the kind of
/// equipment. It is either a whole set of loads or single answers about what comes next after one load (see
/// <see cref="NextLoadAnswer"/>), which are never read the other way round nor carried to another load.
/// </summary>
public sealed class LoadAvailability
{
    private readonly decimal[] _loads;
    private readonly Dictionary<(decimal From, bool Heavier), decimal> _next;

    private LoadAvailability(decimal[] loads, Dictionary<(decimal, bool), decimal> next) => (_loads, _next) = (loads, next);

    public static LoadAvailability Unknown { get; } = new([], []);

    public static LoadAvailability Of(IEnumerable<decimal> loadsKg)
    {
        ArgumentNullException.ThrowIfNull(loadsKg);
        return new(loadsKg.Where(load => load > 0).Distinct().Order().ToArray(), []);
    }

    /// <summary>Single answers; the last one about the same load and direction wins. One that does not go that way is left out.</summary>
    public static LoadAvailability Answered(IEnumerable<NextLoadAnswer> answers)
    {
        ArgumentNullException.ThrowIfNull(answers);
        var next = new Dictionary<(decimal, bool), decimal>();
        foreach (var a in answers)
            if (a.FromKg > 0 && a.NextKg > 0 && (a.Heavier ? a.NextKg > a.FromKg : a.NextKg < a.FromKg))
                next[(a.FromKg, a.Heavier)] = a.NextKg;
        return new([], next);
    }

    /// <summary>What to start with when none is on yet. Null when not known, which single answers never say.</summary>
    public decimal? Smallest => _loads.Length == 0 ? null : _loads[0];

    /// <summary>
    /// Whether this says anything about somebody lifting <paramref name="loadKg"/>. A load that is not among them means they are
    /// another set of loads (another machine, total instead of per hand, other units), and nothing is taken from them.
    /// </summary>
    public bool Covers(decimal loadKg) => _loads.Contains(loadKg) || _next.ContainsKey((loadKg, true)) || _next.ContainsKey((loadKg, false));

    public decimal? NextAbove(decimal loadKg) =>
        _next.TryGetValue((loadKg, true), out var said) ? said
        : _loads.Contains(loadKg) ? _loads.Where(x => x > loadKg).Cast<decimal?>().FirstOrDefault() : null;

    public decimal? NextBelow(decimal loadKg) =>
        _next.TryGetValue((loadKg, false), out var said) ? said
        : _loads.Contains(loadKg) ? _loads.Where(x => x < loadKg).Cast<decimal?>().LastOrDefault() : null;

    /// <summary>
    /// The heaviest of a whole set that is not above <paramref name="loadKg"/>. Null with single answers: they are read only from the
    /// load they were given about.
    /// </summary>
    public decimal? AtOrBelow(decimal loadKg) => _loads.Where(x => x <= loadKg).Cast<decimal?>().LastOrDefault();
}
