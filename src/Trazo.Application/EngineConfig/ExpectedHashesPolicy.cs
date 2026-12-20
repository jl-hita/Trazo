namespace Trazo.Application.EngineConfig;

/// <summary>What <c>EngineConfig:RequireExpectedHashes</c> says. <see cref="Invalid"/> is never read as "not required".</summary>
public enum RequireHashesSetting { NotRequired, Required, Invalid }

/// <summary>
/// The one reading of <c>EngineConfig:RequireExpectedHashes</c> (environment form <c>EngineConfig__RequireExpectedHashes</c>), shared by the capture and
/// by readiness. Admitted values: <c>true</c> and <c>false</c>, without regard to case, with nothing around them. A missing setting means
/// "not required" (the behaviour before the setting existed: the protection is turned on by setting it, and the deployment strict smoke fails
/// when the hashes are not configured). Anything else — an empty value, spaces, <c>1</c>, <c>0</c>, <c>yes</c>, <c>no</c>, <c>on</c>, <c>off</c>,
/// a typo — is <see cref="RequireHashesSetting.Invalid"/>: it is an error that stops the capture before anything is sealed and makes readiness
/// fail, never a silent "false".
/// </summary>
public static class ExpectedHashesPolicy
{
    public static RequireHashesSetting Parse(string? value)
    {
        if (value is null) return RequireHashesSetting.NotRequired;
        if (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)) return RequireHashesSetting.Required;
        if (string.Equals(value, "false", StringComparison.OrdinalIgnoreCase)) return RequireHashesSetting.NotRequired;
        return RequireHashesSetting.Invalid;
    }

    /// <summary>The message for the log and the capture report. It never repeats the value (it may be anything).</summary>
    public const string InvalidMessage =
        "EngineConfig:RequireExpectedHashes (EngineConfig__RequireExpectedHashes) must be exactly 'true' or 'false' (any case, no spaces); another value, including an empty one, is not accepted and nothing is sealed.";
}
