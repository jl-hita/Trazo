using System.Text.RegularExpressions;
using Trazo.UnitTests.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// F13 volume integration. The two non-numeric states (participation without an estimated magnitude, participation unknown) travel as a pair: a place that copies one into a prescription
/// and forgets the other turns an unknown participation into a plain absence. This guard makes that omission a failing test instead of a silent default.
/// </summary>
public sealed class VolumeStateCarryTests
{
    private static IEnumerable<string> Sources() =>
        Directory.EnumerateFiles(Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"));

    [Fact]
    public void EverySiteThatCarriesParticipationWithoutMagnitudeCarriesTheUnknownStateToo()
    {
        var offenders = new List<string>();
        foreach (var file in Sources())
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"ParticipatingWithoutMagnitude:\s"))
            {
                var end = text.IndexOf(';', m.Index);
                var statement = text.Substring(m.Index, (end < 0 ? text.Length : end) - m.Index);
                if (!statement.Contains("ParticipationUnknown", StringComparison.Ordinal))
                    offenders.Add($"{Path.GetFileName(file)}:{text.Take(m.Index).Count(c => c == '\n') + 1}");
            }
        }
        Assert.Empty(offenders);
    }
}
