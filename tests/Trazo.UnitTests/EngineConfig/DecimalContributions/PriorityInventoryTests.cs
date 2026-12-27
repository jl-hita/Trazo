using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The priority inventory of the research of 2026-12-25 (docs/decimal-contributions/research) is a record, not a generator: these tests tie it to the sensitivity report, the registry of versions 3 and 4
/// and the proposal of edition 2, so a figure in it cannot drift from the files it quotes, and tie the registry history to the rule "the earlier conclusion is kept".
/// </summary>
public sealed class PriorityInventoryTests
{
    private static readonly string Docs = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs");
    private static JsonElement Inventory() => JsonDocument.Parse(File.ReadAllText(Path.Combine(Docs, "decimal-contributions", "research", "PRIORITY-INVENTORY.json"))).RootElement.GetProperty("relations");

    private static JsonElement InventoryV2() => JsonDocument.Parse(File.ReadAllText(Path.Combine(Docs, "decimal-contributions", "research", "PRIORITY-INVENTORY-V2.json"))).RootElement.GetProperty("relations");

    private static Dictionary<string, (int Down, int Up)> Sensitivity()
    {
        var rx = new Regex(@"^(\S+/\S+)\s+[\d.]+\s+\w+\s+[\d.]+\s+\d+\s+(\d+)/\d+\s+(?:(\d+)/\d+|-)\s*$", RegexOptions.Multiline);
        var text = File.ReadAllText(Path.Combine(Docs, "decimal-contributions", "proposal", "SENSITIVITY.txt")).ReplaceLineEndings("\n");
        var rows = new Dictionary<string, (int, int)>();
        foreach (Match m in rx.Matches(text)) rows.TryAdd(m.Groups[1].Value, (int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0));
        return rows;
    }

    [Fact]
    public void TheInventoryListsExactlyTheRelationsThatMoveMoreThanTwentyPlansAndItsFiguresAreTheOnesOfTheFiles()
    {
        var sens = Sensitivity();
        var expected = sens.Where(p => Math.Max(p.Value.Down, p.Value.Up) > 20).Select(p => p.Key).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var listed = Inventory().EnumerateArray().Select(r => r.GetProperty("relation").GetString()!).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(35, listed.Count);
        Assert.Equal(expected, listed);
        var v3 = EvidenceRegistryData.LoadVersion(3); var v4 = EvidenceRegistryData.LoadVersion(4);
        var proposal = JsonDocument.Parse(File.ReadAllText(Path.Combine(Docs, "decimal-contributions", "proposal", "COEFFICIENTS-V2.json"))).RootElement.GetProperty("relations").EnumerateArray()
            .ToDictionary(r => r.GetProperty("ExerciseId").GetString() + "/" + r.GetProperty("Group").GetString());
        foreach (var r in Inventory().EnumerateArray())
        {
            var key = r.GetProperty("relation").GetString()!; var (ex, group) = (key.Split('/')[0], key.Split('/')[1]);
            Assert.Equal(Math.Max(sens[key].Down, sens[key].Up), r.GetProperty("plansOneTenth").GetInt32());
            var i3 = v3.Inferences.Single(i => i.ExerciseId == ex && i.Group == group); var i4 = v4.Inferences.Single(i => i.ExerciseId == ex && i.Group == group);
            Assert.Equal(i3.Foundation, r.GetProperty("foundationV3").GetString()); Assert.Equal(i4.Foundation, r.GetProperty("foundation").GetString());
            Assert.Equal(i4.Class, r.GetProperty("class").GetString()); Assert.Equal(i4.EvidenceState, r.GetProperty("evidenceState").GetString()); Assert.Equal(i3.EvidenceState, r.GetProperty("evidenceStateV3").GetString());
            Assert.Equal(!ProposalRules.EligibleFoundations.Contains(i3.Foundation), r.GetProperty("belowThresholdV3").GetBoolean());
            var p = proposal[key];
            // Conclusion B (the evidence allows proposing a change) is exactly where the proposal moves the value; no other conclusion moves one.
            var moves = p.GetProperty("ProposedValue").GetDecimal() != p.GetProperty("LegacyValue").GetDecimal();
            Assert.Equal(r.GetProperty("conclusion").GetString() == "B", moves);
            Assert.Contains(r.GetProperty("conclusion").GetString(), new[] { "A", "B", "C", "D", "E" });
            // A relation below the threshold never reaches conclusion A or B: the foundation is what the rule asks for.
            if (r.GetProperty("belowThreshold").GetBoolean()) Assert.DoesNotContain(r.GetProperty("conclusion").GetString(), new[] { "A", "B" });
        }
        Assert.Equal(16, Inventory().EnumerateArray().Count(r => r.GetProperty("belowThresholdV3").GetBoolean()));
    }

    [Fact]
    public void EveryInferenceRevisedInVersion4KeepsItsEarlierConclusionAndEverySourceReadFromAnOpenCopyStatesWhatWasRead()
    {
        var folder = EvidenceRegistryData.Folder();
        var v3 = EvidenceRegistryData.LoadVersion(3); var v4 = EvidenceRegistryData.LoadVersion(4);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "inferences.json")));
        var revised = doc.RootElement.EnumerateArray().Where(i => i.GetProperty("registryVersion").GetInt32() == 4).ToList();
        Assert.NotEmpty(revised);
        foreach (var i in revised)
        {
            var id = i.GetProperty("id").GetString()!;
            var previous = i.GetProperty("previous");
            Assert.True(previous.GetArrayLength() >= 1, id);
            var first = previous[0]; var old = v3.Inferences.Single(x => x.Id == id);
            Assert.Equal(old.Foundation, first.GetProperty("foundation").GetString()); Assert.Equal(old.Class, first.GetProperty("class").GetString()); Assert.Equal(old.EvidenceState, first.GetProperty("evidenceState").GetString());
            Assert.Equal(old.Limitations, first.GetProperty("limitations").GetString());
        }
        // The relations the research did not touch are byte for byte what version 3 said.
        foreach (var i in v4.Inferences.Where(i => i.RegistryVersion != 4)) Assert.Equal(v3.Inferences.Single(x => x.Id == i.Id).EvidenceIds, i.EvidenceIds);
        foreach (var s in v4.Sources)
        {
            var old = v3.Sources.FirstOrDefault(x => x.Id == s.Id);
            if (old is { TextAccess: "AbstractOnly" } && s.TextAccess != "AbstractOnly") { Assert.False(string.IsNullOrWhiteSpace(s.TextAccessNote), s.Id); Assert.Equal("2026-12-25", s.VerifiedOn); }
            // Nothing is promoted to FullText without a statement of what was read.
            if (old is not null && old.TextAccess != s.TextAccess) Assert.NotEqual("FullText", s.TextAccess);
        }
    }

    [Fact]
    public void TheSecondInventoryReadsRegistryVersion5AgainstVersions4And3AndItsFiguresAreTheOnesOfTheFiles()
    {
        var sens = Sensitivity();
        var expected = sens.Where(p => Math.Max(p.Value.Down, p.Value.Up) > 20).Select(p => p.Key).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var listed = InventoryV2().EnumerateArray().Select(r => r.GetProperty("relation").GetString()!).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(35, listed.Count);
        Assert.Equal(expected, listed);
        var v3 = EvidenceRegistryData.LoadVersion(3); var v4 = EvidenceRegistryData.LoadVersion(4); var v5 = EvidenceRegistryData.LoadVersion(5);
        var proposal = JsonDocument.Parse(File.ReadAllText(Path.Combine(Docs, "decimal-contributions", "proposal", "COEFFICIENTS-V3.json"))).RootElement.GetProperty("relations").EnumerateArray()
            .ToDictionary(r => r.GetProperty("ExerciseId").GetString() + "/" + r.GetProperty("Group").GetString());
        foreach (var r in InventoryV2().EnumerateArray())
        {
            var key = r.GetProperty("relation").GetString()!; var (ex, group) = (key.Split('/')[0], key.Split('/')[1]);
            Assert.Equal(Math.Max(sens[key].Down, sens[key].Up), r.GetProperty("plansOneTenth").GetInt32());
            var i3 = v3.Inferences.Single(i => i.ExerciseId == ex && i.Group == group); var i4 = v4.Inferences.Single(i => i.ExerciseId == ex && i.Group == group); var i5 = v5.Inferences.Single(i => i.ExerciseId == ex && i.Group == group);
            Assert.Equal(i3.Foundation, r.GetProperty("foundationV3").GetString()); Assert.Equal(i4.Foundation, r.GetProperty("foundationV4").GetString()); Assert.Equal(i5.Foundation, r.GetProperty("foundation").GetString());
            Assert.Equal(i5.Class, r.GetProperty("class").GetString()); Assert.Equal(i4.Class, r.GetProperty("classV4").GetString()); Assert.Equal(i5.EvidenceState, r.GetProperty("evidenceState").GetString()); Assert.Equal(i4.EvidenceState, r.GetProperty("evidenceStateV4").GetString()); Assert.Equal(i3.EvidenceState, r.GetProperty("evidenceStateV3").GetString());
            Assert.Equal(!ProposalRules.EligibleFoundations.Contains(i3.Foundation), r.GetProperty("belowThresholdV3").GetBoolean()); Assert.Equal(!ProposalRules.EligibleFoundations.Contains(i5.Foundation), r.GetProperty("belowThreshold").GetBoolean());
            var p = proposal[key];
            // Conclusion B (the evidence allows proposing a change) is exactly where the proposal moves the value; no other conclusion moves one.
            var moves = p.GetProperty("ProposedValue").GetDecimal() != p.GetProperty("LegacyValue").GetDecimal();
            Assert.Equal(r.GetProperty("conclusion").GetString() == "B", moves);
            Assert.Contains(r.GetProperty("conclusion").GetString(), new[] { "A", "B", "C", "D", "E" });
            // A relation below the threshold never reaches conclusion A or B: the foundation is what the rule asks for.
            if (r.GetProperty("belowThreshold").GetBoolean()) Assert.DoesNotContain(r.GetProperty("conclusion").GetString(), new[] { "A", "B" });
        }
        Assert.Equal(16, InventoryV2().EnumerateArray().Count(r => r.GetProperty("belowThresholdV3").GetBoolean()));
    }
}
