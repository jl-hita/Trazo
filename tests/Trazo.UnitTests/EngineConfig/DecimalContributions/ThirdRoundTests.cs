using System.Text.Json;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The third research round (2026-12-25): what it recorded about UpperBack, Lanza 2024 and the seated calf raises is tied to the seed and to the registry,
/// so a statement in the documents cannot drift from the files it quotes, and the round cannot have changed a real coefficient (every legacy value of the proposal is the catalog's: see ProposalTests).
/// </summary>
public sealed class ThirdRoundTests
{
    private static readonly string Root = EngineConfigTestSupport.RepositoryRoot();

    private static List<(string Id, Dictionary<string, decimal> Contributions)> Seed() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "src", "Trazo.Infrastructure", "Seeds", "exercise-catalog.json"))).RootElement.EnumerateArray()
            .Select(e => (e.GetProperty("id").GetString()!,
                e.GetProperty("muscleContributions").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDecimal())))
            .ToList();

    [Fact]
    public void TheUpperBackDefinitionDocumentQuotesTheSeedAndStaysAProposalPendingApproval()
    {
        var seed = Seed();
        var listed = seed.Where(e => e.Contributions.ContainsKey("UpperBack")).ToList();
        var counted = listed.Where(e => e.Contributions["UpperBack"] > 0m).ToList();
        var doc = File.ReadAllText(Path.Combine(Root, "docs", "decimal-contributions", "research", "UPPERBACK-DEFINITION.md")).ReplaceLineEndings("\n");
        // The figures of the document are the seed's.
        Assert.Contains($"{listed.Count} exercises list it", doc);
        Assert.Equal(21, counted.Count(e => e.Contributions["UpperBack"] == 1m));
        Assert.Equal(5, counted.Count(e => e.Contributions["UpperBack"] == 0.5m));
        Assert.Equal(listed.Count - counted.Count, listed.Count(e => e.Contributions["UpperBack"] == 0m));
        // The exercises whose only counted group is UpperBack are the two shrugs and the Y-raise: the usage that puts the upper trapezius inside the group.
        var only = counted.Where(e => e.Contributions.Where(p => p.Key != "UpperBack").All(p => p.Value == 0m)).Select(e => e.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(["dumbbell-shrug", "incline-bench-y-raise", "shrug"], only);
        // A proposal of the researcher, never a decision of the owner.
        Assert.Contains("proposal of the researcher", doc);
        Assert.Contains("pending the owner's approval", doc);
        Assert.Contains("Nothing in the catalog, the engine or the registry coefficients was changed", doc);
        // The registry says the same of the reading.
        var reg = EvidenceRegistryData.Load();
        Assert.Contains("pending approval", reg.Inferences.Single(i => i.Id == "INF-seated-cable-row-UpperBack").Limitations);
    }

    [Fact]
    public void TheDecisionsOfTheThirdRoundAreInTheRegistryAndNoLegacyValueMoves()
    {
        var reg = EvidenceRegistryData.Load();
        // Lanza 2024: complete abstract only; Direct links only for the bench press itself (the 19 variants were regraded to Indirect).
        var lanza = reg.Sources.Single(s => s.Id == "REF-0009");
        Assert.Equal("AbstractOnly", lanza.TextAccess);
        var links = reg.Evidence.Where(e => e.SourceId == "REF-0009").ToList();
        Assert.All(links.Where(e => e.Nature == "Direct"), e => Assert.Equal("bench-press", e.ExerciseId));
        Assert.Equal(3, links.Count(e => e.Nature == "Direct"));
        Assert.Equal(43, links.Count);
        // The seated calf raises: the magnitude 0.7 is not supported, the foundation is Weak, the flag is on the machine relation; nothing with a sufficient foundation carries a hold.
        foreach (var id in new[] { "INF-seated-calf-raise-Calves", "INF-seated-dumbbell-calf-raise-Calves" })
            Assert.Equal("Weak", reg.Inferences.Single(i => i.Id == id).Foundation);
        Assert.Equal(["INF-seated-calf-raise-Calves"], reg.Inferences.Where(i => i.Flags.Contains("magnitude-not-supported")).Select(i => i.Id).ToArray());
        Assert.Equal("Direct", reg.Evidence.Single(e => e.Id == "EV-RX-0001-standing-calf-raise-Calves").Nature);
        // The new sources carry the state of the text that was consulted and the evidence says the same (the validator also checks it).
        foreach (var id in Enumerable.Range(11, 9).Select(n => $"RX-{n:0000}"))
        {
            var s = reg.Sources.Single(x => x.Id == id);
            Assert.All(reg.Evidence.Where(e => e.SourceId == id), e => Assert.Equal(s.TextAccess, e.DocumentConsulted));
        }
        // EMG and anatomy alone moved no class of the upper back except the seated row, which also has a hypertrophy link of a whole programme.
        foreach (var id in new[] { "INF-barbell-row-UpperBack", "INF-single-arm-db-row-UpperBack", "INF-incline-bench-y-raise-UpperBack", "INF-shrug-UpperBack", "INF-dumbbell-shrug-UpperBack" })
            Assert.Equal("Unknown", reg.Inferences.Single(i => i.Id == id).Class);
        Assert.Equal("Principal", reg.Inferences.Single(i => i.Id == "INF-seated-cable-row-UpperBack").Class);
        // The proposal moves no value and every legacy value is the catalog's.
        var set = ProposalSet.Derive(reg);
        Assert.DoesNotContain(set.Proposals, p => p.Decision == "ProposeChange");
        var seed = Seed().ToDictionary(e => e.Id, e => e.Contributions);
        foreach (var p in set.Proposals.Where(p => p.LegacyValue is not null && p.Decision != "NotEvaluable"))
            Assert.Equal(p.LegacyValue, seed[p.ExerciseId][p.Group]);
    }
}
