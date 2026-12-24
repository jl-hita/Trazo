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

    public static ContributionBand BandOf(decimal value) =>
        IsPrincipal(value) ? ContributionBand.Principal : IsRelevant(value) ? ContributionBand.Relevant : HasAny(value) ? ContributionBand.Small : ContributionBand.None;
}
