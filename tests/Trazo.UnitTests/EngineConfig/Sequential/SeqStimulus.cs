using Trazo.Domain.Training;

namespace Trazo.UnitTests.EngineConfig.Sequential;

// F5.9 copy of the F5.8 judgement, kept independent of #409 (test-only on purpose: the catalog's coefficients are read by an allow-listed set of product files and this is not one of them): how much two exercises overlap in what they stimulate, read ONLY from the catalog fields that state it (muscle contributions, stated functions, pattern, mechanic,
// emphasis). It is a description for the evaluation, not a rule of the engine: nothing selects with it, no coefficient is changed and it is not part of the candidate set.
// It never claims what the catalog does not say: when the data to judge is missing the relation is NotEvaluable, and every pair says which dimensions it could not read.

internal enum StimulusRelation { SameExercise, VeryCloseVariant, MechanicalVariant, PartialOverlap, Complementary, Distinct, NotEvaluable }

internal sealed record StimulusDescriptor(
    string Id, string Pattern, string Mechanic, IReadOnlyDictionary<string, decimal> Contributions, IReadOnlyDictionary<string, string> Functions, IReadOnlyList<string> Emphasis)
{
    public static StimulusDescriptor Of(ExerciseCatalogItem item) => new(
        item.Id, item.MovementPattern, item.Mechanic,
        item.MuscleContributions.Where(c => c.Value > 0m).ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal),
        new Dictionary<string, string>(item.MuscleFunctions, StringComparer.Ordinal),
        item.Emphasis.OrderBy(e => e, StringComparer.Ordinal).ToArray());

    public IReadOnlyList<string> Primary => Contributions.Where(c => c.Value >= 1m).Select(c => c.Key).OrderBy(g => g, StringComparer.Ordinal).ToArray();
}

internal sealed record StimulusJudgement(StimulusRelation Relation, decimal Overlap, IReadOnlyList<string> Reasons, IReadOnlyList<string> NotEvaluated);

internal static class StimulusRedundancy
{
    /// <summary>Weighted overlap at or above which two exercises with the same pattern, mechanic and primary muscles are called very close variants. A descriptive cut, not a validated one.</summary>
    public const decimal VeryCloseOverlap = 0.9m;

    /// <summary>Weighted overlap below which a pair that shares a muscle is called complementary when the catalog states they serve it differently.</summary>
    public const decimal ComplementaryCeiling = 0.5m;

    /// <summary>What the catalog has no field for, and the judgement therefore cannot read. Declared on every pair so that no relation is presented as complete.</summary>
    public static readonly IReadOnlyList<string> UnreadableDimensions = ["resistance-profile", "range-of-motion", "muscle-length-at-peak-tension"];

    public static StimulusJudgement Judge(StimulusDescriptor a, StimulusDescriptor b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var unread = new List<string>(UnreadableDimensions);
        if (string.Equals(a.Id, b.Id, StringComparison.Ordinal)) return new(StimulusRelation.SameExercise, 1m, ["same-id"], unread);
        if (a.Contributions.Count == 0 || b.Contributions.Count == 0)
            return new(StimulusRelation.NotEvaluable, 0m, ["contributions-not-stated:" + (a.Contributions.Count == 0 ? a.Id : b.Id)], unread);

        var groups = a.Contributions.Keys.Union(b.Contributions.Keys, StringComparer.Ordinal).OrderBy(g => g, StringComparer.Ordinal).ToArray();
        var min = groups.Sum(g => Math.Min(a.Contributions.GetValueOrDefault(g), b.Contributions.GetValueOrDefault(g)));
        var max = groups.Sum(g => Math.Max(a.Contributions.GetValueOrDefault(g), b.Contributions.GetValueOrDefault(g)));
        var overlap = max == 0m ? 0m : Math.Round(min / max, 3, MidpointRounding.AwayFromZero);
        var sharedPrimary = a.Primary.Intersect(b.Primary, StringComparer.Ordinal).ToArray();
        var reasons = new List<string> { $"overlap={overlap.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}", "shared-primary=" + (sharedPrimary.Length == 0 ? "none" : string.Join("+", sharedPrimary)) };
        if (min == 0m) return new(StimulusRelation.Distinct, 0m, reasons, unread);

        var functionsKnown = a.Functions.Count > 0 && b.Functions.Count > 0;
        if (!functionsKnown) unread.Add("muscle-functions-not-stated");
        var sharedKeys = a.Functions.Keys.Intersect(b.Functions.Keys, StringComparer.Ordinal).ToArray();
        var functionsDiffer = functionsKnown && sharedKeys.Any(k => !string.Equals(a.Functions[k], b.Functions[k], StringComparison.Ordinal));
        var emphasisDiffer = a.Emphasis.Count > 0 && b.Emphasis.Count > 0 && !a.Emphasis.SequenceEqual(b.Emphasis, StringComparer.Ordinal);
        if (functionsDiffer) reasons.Add("stated-functions-differ");
        if (emphasisDiffer) reasons.Add("stated-emphasis-differs");

        var samePattern = string.Equals(a.Pattern, b.Pattern, StringComparison.Ordinal);
        var sameMechanic = string.Equals(a.Mechanic, b.Mechanic, StringComparison.Ordinal);
        var samePrimarySet = a.Primary.SequenceEqual(b.Primary, StringComparer.Ordinal);
        reasons.Add(samePattern ? "same-pattern" : "different-pattern");
        reasons.Add(sameMechanic ? "same-mechanic" : "different-mechanic");

        if (overlap >= VeryCloseOverlap && samePattern && sameMechanic && samePrimarySet && !functionsDiffer && !emphasisDiffer && functionsKnown)
            return new(StimulusRelation.VeryCloseVariant, overlap, reasons, unread);
        // F5.10: nearly the same muscles and a stated mechanical difference (pattern, mechanic, emphasis or function): a different variant, not a close one.
        if (overlap >= VeryCloseOverlap && samePrimarySet && (!samePattern || !sameMechanic || functionsDiffer || emphasisDiffer)) return new(StimulusRelation.MechanicalVariant, overlap, reasons, unread);
        if (overlap < ComplementaryCeiling || functionsDiffer || emphasisDiffer) return new(StimulusRelation.Complementary, overlap, reasons, unread);
        return new(StimulusRelation.PartialOverlap, overlap, reasons, unread);
    }
}
