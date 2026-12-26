using System.Globalization;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>The twelfth research round (F12.19): the volume-coherence evaluation. The report is compared with the committed file, or written with TRAZO_F1219_WRITE=1, or written to TRAZO_F1219_OUT for the cross-process check.</summary>
public sealed class ThirteenthRoundTests
{
    private static string Committed => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "proposal", "EVALUATION-V13.txt");

    [Fact]
    public void TheEvaluationIsDeterministicAndMatchesTheCommittedFile()
    {
        var text = ProposalEvaluationV13.Report();
        var other = Environment.GetEnvironmentVariable("TRAZO_F1219_OUT");
        if (!string.IsNullOrEmpty(other)) { Directory.CreateDirectory(other); File.WriteAllText(Path.Combine(other, "EVALUATION-V13.txt"), text); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_F1219_WRITE") == "1") { File.WriteAllText(Committed, text); return; }
        Assert.Equal(text, File.ReadAllText(Committed).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void TheEvaluationDoesNotDependOnTheCurrentCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = new CultureInfo("es-ES"); Assert.Equal(ProposalEvaluationV13.Report(), File.ReadAllText(Committed).ReplaceLineEndings("\n")); }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void TheEvaluationProvesTheInvariantsItClaims()
    {
        var text = ProposalEvaluationV13.Report();
        // every plan of every variant: the breakdown reconciles with the engine's one definition of volume
        foreach (var line in text.Split('\n').SkipWhile(l => !l.StartsWith("variant\tplans", StringComparison.Ordinal)).Skip(1).TakeWhile(l => l.Contains('\t', StringComparison.Ordinal)))
            Assert.Equal("0", line.Split('\t')[7]);
        Assert.Contains("all eight consumers read the state: True", text, StringComparison.Ordinal);
        Assert.Contains("T1  Ready", text, StringComparison.Ordinal);
        Assert.Contains("transition complete: False", text, StringComparison.Ordinal);                        // T2, T4 and T7 are still open: nothing is switched
        Assert.Contains("differences: none", text, StringComparison.Ordinal);                                 // B by state = B by removal
        Assert.Contains("replacement that inherited a state of the original (must be 0): 0", text, StringComparison.Ordinal);
        var swaps = text.Split('\n').Single(l => l.StartsWith("swaps made:", StringComparison.Ordinal));
        var made = int.Parse(swaps.Split(' ')[2].TrimEnd(';'), CultureInfo.InvariantCulture);
        Assert.True(made > 100);
        Assert.Contains($"reconciles with the engine's volume (every muscle, parts sum to the change): {made} of {made}", text, StringComparison.Ordinal);
        Assert.Contains($"author kept as given (user vs engine): {made} of {made}", text, StringComparison.Ordinal);
    }
}
