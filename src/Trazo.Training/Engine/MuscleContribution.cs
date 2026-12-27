namespace Trazo.Training;

/// <summary>The band a muscle contribution falls in (D-3 of the decimal-contribution work).</summary>
public enum ContributionBand
{
    /// <summary>0.0: the muscle does not take part.</summary>
    None,
    /// <summary>Above 0 and below 0.5: a small contribution.</summary>
    Small,
    /// <summary>0.5 up to, not including, 0.7: a relevant contribution.</summary>
    Relevant,
    /// <summary>0.7 to 1.0: a principal contribution.</summary>
    Principal
}

/// <summary>What a contribution set says about one muscle of one exercise (V-X): a relation that is not there is not a relation that was evaluated as zero.</summary>
public enum RelationState
{
    /// <summary>The set has no row for the muscle: nothing was evaluated. The catalog lists give the default (1 for a primary, 0.5 for an effective secondary) and any other muscle does not take part.</summary>
    NotStated,
    /// <summary>The set states 0: the muscle was evaluated and does not count, whatever the lists say.</summary>
    StatedZero,
    /// <summary>The set states a value above 0: the muscle counts, whether or not the catalog lists name it.</summary>
    StatedPositive,
    /// <summary>
    /// The muscle takes part but the model has no reliable magnitude for it (F12.19). It counts nothing, it is NOT a stated zero (a zero says the muscle was evaluated and does not count) and the default
    /// of the lists does not apply. It is a different thing from NotStated (nothing was evaluated, so nothing is claimed either way).
    /// </summary>
    ParticipatesMagnitudeNotEstimated,
    /// <summary>
    /// The configuration states that it is NOT KNOWN whether the muscle takes part (F12.20, D-129). It counts nothing, it is not a stated zero (a zero says the muscle was evaluated and does not take part) and the default of the
    /// lists does not apply. It differs from NotStated (the set says nothing at all) in that somebody looked and could not tell; and from ParticipatesMagnitudeNotEstimated in that the participation itself is open.
    /// </summary>
    ParticipationUnknown
}

/// <summary>
/// The reading of one muscle of one exercise, kept apart in its five questions: is there a relation, is it zero, how big is it, is the muscle primary by role, and is
/// there anything to read at all. <see cref="Value"/> is what one set counts (0 when it does not count).
/// </summary>
public readonly record struct ContributionReading(RelationState State, decimal Value, ContributionBand Band, bool IsPrimaryRole, bool IsListedSecondary)
{
    /// <summary>True when the muscle takes part in the effective volume.</summary>
    public bool Counts => MuscleContribution.HasAny(Value);
    /// <summary>True when the set has nothing to say about the muscle (no row), so the value is a default of the lists and not an evaluation.</summary>
    public bool IsDefault => State == RelationState.NotStated;
}

/// <summary>
/// What a muscle contribution means, in one place. A contribution is the fraction of one hard set that counts for one muscle in weekly
/// effective volume (<see cref="TrainingStimulus"/>); the decisions that depend on how big it is are named here, with ONE definition of each threshold:
/// <list type="table">
/// <item><term>0.0</term><description>no contribution: <see cref="HasAny"/> is false.</description></item>
/// <item><term>0.1 to 0.4</term><description>small: <see cref="HasAny"/> only.</description></item>
/// <item><term>0.5 to 0.6</term><description>relevant: <see cref="IsRelevant"/> from 0.5 (<see cref="RelevantMinimum"/>).</description></item>
/// <item><term>0.7 to 1.0</term><description>principal: <see cref="IsPrincipal"/> from 0.7 (<see cref="PrincipalMinimum"/>).</description></item>
/// </list>
/// For the legacy values 0, 0.5 and 1 every predicate gives exactly the answer of the comparison it replaced (<c>&gt; 0</c>, <c>&gt;= 0.5</c> and <c>&gt;= 1</c> read on the three legacy values).
///
/// These are questions about the SIZE of a coefficient. They are not the primary-muscle role of an exercise (a classification of the catalog, read from
/// its primary list: <c>PrimaryMuscleRole</c>), not the evidence class of a relation, and not a weight a consumer chooses for itself. A consumer that adds,
/// multiplies or divides by the coefficient keeps reading the coefficient: it is continuous in the value and has no threshold to name.
///
/// The predicates are total: they never throw and answer for any decimal (a value above 1 is principal, a value below 0 is nothing). Whether a value may be
/// stored at all is a different question, answered by <see cref="OnScale"/>.
/// </summary>
public static class MuscleContribution
{
    /// <summary>First value that is a relevant contribution (an indirect set counts: 0.5 is the legacy secondary).</summary>
    public const decimal RelevantMinimum = 0.5m;

    /// <summary>First value that is a principal contribution (the lower edge of the principal band).</summary>
    public const decimal PrincipalMinimum = 0.7m;

    /// <summary>The step of the scale: 0.1.</summary>
    public const decimal Step = 0.1m;

    /// <summary>A value of the contribution scale: 0.0 to 1.0 in steps of 0.1. Written forms of one number (0.5, 0.50, 1, 1.0) are equal. Never true for a value that is not a multiple of 0.1 (0.15, 0.25, 0.33).</summary>
    public static bool OnScale(decimal value) => value is >= 0m and <= 1m && decimal.Round(value, 1) == value;

    /// <summary>The muscle takes part: any contribution above zero.</summary>
    public static bool HasAny(decimal value) => value > 0m;

    /// <summary>The contribution is relevant: 0.5 or more.</summary>
    public static bool IsRelevant(decimal value) => value >= RelevantMinimum;

    /// <summary>The contribution is principal: 0.7 or more. It says nothing about the exercise's primary-muscle role.</summary>
    public static bool IsPrincipal(decimal value) => value >= PrincipalMinimum;

    /// <summary>
    /// Why a value may not be stored in a contribution set (null when it may): one definition for every layer. A decimal cannot be NaN or infinite; a text or a number
    /// that does not fit a decimal is refused where it is read.
    /// </summary>
    public static string? Refusal(decimal value)
    {
        // Invariant culture: the reason is compared and stored in reports, so it must read the same on every machine.
        var text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return value < 0m || value > 1m ? $"{text} is outside 0..1" : !OnScale(value) ? $"{text} is not a multiple of {Step.ToString(System.Globalization.CultureInfo.InvariantCulture)}" : null;
    }

    public static ContributionBand BandOf(decimal value) =>
        IsPrincipal(value) ? ContributionBand.Principal : IsRelevant(value) ? ContributionBand.Relevant : HasAny(value) ? ContributionBand.Small : ContributionBand.None;
}
