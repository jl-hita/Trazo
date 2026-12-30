using System.Runtime.CompilerServices;

namespace Trazo.UnitTests;

internal static class TestSecurityDefaults
{
    /// <summary>Most tests sign staff in without an authenticator; <see cref="SessionSecurityApiTests"/> turns the rule on.</summary>
    [ModuleInitializer]
    internal static void Apply() => Environment.SetEnvironmentVariable("Authentication__RequireStaffTwoFactor", "false");
}
