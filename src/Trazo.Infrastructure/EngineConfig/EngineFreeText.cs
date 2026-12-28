using System.Text.RegularExpressions;

namespace Trazo.Infrastructure.EngineConfig;

/// <summary>
/// The free text an operator types when governing the engine (a reason, a reference to a decision or incident) ends up in append-only tables that are
/// deliberately not deleted with an account. The one kind of personal data that is recognisable with certainty in a sentence is an email address, so it is
/// replaced before the text is stored. Anything else a person might type (a name, a phone number) cannot be recognised reliably and is covered by the panel's
/// instruction not to write personal data and by the documented retention decision (docs/engine-governance.md).
/// </summary>
public static partial class EngineFreeText
{
    public const string EmailPlaceholder = "[email removed]";

    public static string Redact(string? text) => string.IsNullOrEmpty(text) ? string.Empty : EmailPattern().Replace(text, EmailPlaceholder);

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 250)]
    private static partial Regex EmailPattern();
}
