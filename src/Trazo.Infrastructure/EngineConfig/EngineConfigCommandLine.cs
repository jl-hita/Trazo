namespace Trazo.Infrastructure.EngineConfig;

/// <summary>
/// The words of <c>--engine-config</c>. Written apart from Program.cs so the tests can drive it. It knows no role, no actor and no authorization: those options existed in an
/// earlier draft and are now REFUSED by name, so an old script (or a person who types one) is told why, instead of the option being quietly ignored.
/// </summary>
public static class EngineConfigCommandLine
{
    private static readonly string[] Retired = ["--role", "--actor", "--authorization", "--authorization-reference", "--owner", "--operator", "--allow-production", "--force"];
    private static readonly string[] WithValue =
        ["--config", "--manifest-hash", "--expected-active", "--reference", "--activation-id", "--reason", "--expect-manifest-hash"];
    private static readonly string[] Flags = ["--execute", "--to-previous"];

    public sealed record Parsed(string Command, IReadOnlyDictionary<string, string> Values, bool Execute, bool ToPrevious, IReadOnlyList<string> Errors)
    {
        public string? Option(string name) => Values.GetValueOrDefault(name);
    }

    public static Parsed Parse(IReadOnlyList<string> args)
    {
        var errors = new List<string>();
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var execute = false;
        var toPrevious = false;
        var start = args.ToList().IndexOf("--engine-config");
        var command = start >= 0 && start + 1 < args.Count && !args[start + 1].StartsWith("--", StringComparison.Ordinal) ? args[start + 1] : "";
        for (var i = start + 1 + (command.Length > 0 ? 1 : 0); start >= 0 && i < args.Count; i++)
        {
            var a = args[i];
            if (Retired.Contains(a, StringComparer.OrdinalIgnoreCase))
                errors.Add($"V-X06 {a} does not exist: the command line cannot tell who runs it, so nothing typed here (a role, an actor, an authorization) is believed. " +
                           "Writes are only allowed on a disposable rehearsal database; see docs/f9-implementation.md");
            else if (a == "--engine-config") continue;
            else if (a == "--execute") execute = true;
            else if (a == "--to-previous") toPrevious = true;
            else if (WithValue.Contains(a, StringComparer.Ordinal))
            {
                if (i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal)) values[a] = args[++i];
                else errors.Add($"{a} needs a value");
            }
            else if (a.StartsWith("--", StringComparison.Ordinal) && !Flags.Contains(a)) errors.Add($"unknown option {a}");
        }
        return new(command, values, execute, toPrevious, errors);
    }
}
