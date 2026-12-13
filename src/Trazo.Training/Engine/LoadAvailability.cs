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
/// The loads somebody can really put on one exercise with their equipment, in kilograms and counted the way they log them (per hand,
/// total, stack mark). It is the only thing a next load may be a number from: nothing is read from the history or the kind of
/// equipment. Nothing feeds it yet, so it is <see cref="Unknown"/> for every user.
/// </summary>
public sealed class LoadAvailability
{
    private readonly decimal[] _loads;

    private LoadAvailability(decimal[] loads) => _loads = loads;

    public static LoadAvailability Unknown { get; } = new([]);

    public static LoadAvailability Of(IEnumerable<decimal> loadsKg)
    {
        ArgumentNullException.ThrowIfNull(loadsKg);
        return new(loadsKg.Where(load => load > 0).Distinct().Order().ToArray());
    }

    /// <summary>
    /// Whether this says anything about somebody lifting <paramref name="loadKg"/>. A load that is not among them means they are
    /// another set of loads (another machine, total instead of per hand, other units), and nothing is taken from them.
    /// </summary>
    /// <summary>The lightest of them: what to start with when none is on yet. Null when not known.</summary>
    public decimal? Smallest => _loads.Length == 0 ? null : _loads[0];

    public bool Covers(decimal loadKg) => _loads.Contains(loadKg);

    public decimal? NextAbove(decimal loadKg) => Covers(loadKg) ? _loads.Where(x => x > loadKg).Cast<decimal?>().FirstOrDefault() : null;

    public decimal? NextBelow(decimal loadKg) => Covers(loadKg) ? _loads.Where(x => x < loadKg).Cast<decimal?>().LastOrDefault() : null;

    /// <summary>The heaviest of them that is not above <paramref name="loadKg"/>.</summary>
    public decimal? AtOrBelow(decimal loadKg) => _loads.Where(x => x <= loadKg).Cast<decimal?>().LastOrDefault();
}
