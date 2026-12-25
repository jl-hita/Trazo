using System.Text.Json;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The fourth research round (2026-12-25): the owner's decisions on UpperBack, the seated calf raises and the extrapolation vocabulary are tied to the registry and the documents,
/// the consistency findings are pinned, and the historical registries and sets cannot move.
/// </summary>
public sealed class FourthRoundTests
{
    private static readonly string Root = EngineConfigTestSupport.RepositoryRoot();
    private static string Doc(params string[] parts) => File.ReadAllText(Path.Combine([Root, "docs", .. parts])).ReplaceLineEndings("\n");

    private static bool HasLink(EvidenceRegistryData reg, RegistryInference i) => i.EvidenceIds.Any(id => reg.Evidence.First(e => e.Id == id).Nature is "Direct" or "Indirect");

    [Fact]
    public void TheSeatedCableRowIsUnknownBecauseEmgAndAWholeProgrammeResultCannotDeclareAClassAndTheLegacyValueStays()
    {
        var v6 = EvidenceRegistryData.LoadVersion(6).Inferences.Single(i => i.Id == "INF-seated-cable-row-UpperBack");
        Assert.Equal(("Principal", "Weak"), (v6.Class, v6.Foundation));              // the third round, kept in the frozen registry
        var reg = EvidenceRegistryData.Load();
        var now = reg.Inferences.Single(i => i.Id == "INF-seated-cable-row-UpperBack");
        Assert.Equal(("Unknown", "Insufficient", "Principal"), (now.Class, now.Foundation, now.ClassHint));
        Assert.Contains("emg-alone-cannot-declare-principal", now.Flags);
        Assert.Contains("definition approved by the owner", now.Limitations!);
        Assert.Equal(1.0m, ProposalSet.Derive(reg).Inputs.Single(x => x.ExerciseId == "seated-cable-row" && x.Group == "UpperBack").LegacyValue);
        // A whole-programme growth link (Rønnestad 2007) is context: no relation rests its class on it alone.
        Assert.DoesNotContain(reg.Inferences, i => i.Class != "Unknown" && i.EvidenceIds.Count > 0 && i.EvidenceIds.All(id => reg.Evidence.First(e => e.Id == id).SourceId == "RX-0017"));
    }

    [Fact]
    public void ARelationWithASufficientFoundationAndNoEvidenceLinkIsLabelledAndCanNeverMoveAValue()
    {
        var reg = EvidenceRegistryData.LoadVersion(7);        // the state of the fourth round, kept frozen; the fifth round resolved the 28 (see FifthRoundTests)
        var expected = reg.Inferences.Where(i => ProposalRules.EligibleFoundations.Contains(i.Foundation) && !HasLink(reg, i)).Select(i => i.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var labelled = reg.Inferences.Where(i => i.Flags.Contains("foundation-without-link")).Select(i => i.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(28, expected.Count);
        Assert.Equal(expected, labelled);
        Assert.All(reg.Inferences.Where(i => labelled.Contains(i.Id)), i => Assert.False(ProposalRules.Traceable(reg, i), i.Id));
        // The seated calf raises carry the owner's decision and keep the inherited value.
        foreach (var id in new[] { "INF-seated-calf-raise-Calves", "INF-seated-dumbbell-calf-raise-Calves" })
        {
            var i = reg.Inferences.Single(x => x.Id == id);
            Assert.Contains("owner-decision-2026-12-25", i.Flags);
            Assert.Contains("0.4 is not adopted", i.Limitations!);
            Assert.Contains("0.7 is withdrawn", i.Limitations!);
        }
    }

    [Fact]
    public void TheCalvesGroupIsUnchangedInTheCatalogAndTheRegistryKeepsEveryMuscleOfTheTrial()
    {
        var seed = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "src", "Trazo.Infrastructure", "Seeds", "exercise-catalog.json"))).RootElement.EnumerateArray()
            .Where(e => e.GetProperty("muscleContributions").TryGetProperty("Calves", out var c) && c.GetDecimal() > 0m).Select(e => e.GetProperty("id").GetString()!).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(9, seed.Length);
        Assert.Contains("seated-calf-raise", seed); Assert.Contains("seated-dumbbell-calf-raise", seed);
        var reg = EvidenceRegistryData.Load();
        foreach (var id in new[] { "EV-RX-0001-seated-calf-raise-Calves", "EV-RX-0001-standing-calf-raise-Calves" })
        {
            var d = reg.Evidence.Single(e => e.Id == id).Design!;
            foreach (var n in new[] { "+12.4 % / +1.7 %", "+9.2 % / +0.6 %", "+2.1 % / +2.9 %", "+5.6 % / +2.1 %" }) Assert.Contains(n, d);
        }
        Assert.Equal("AbstractOnly", reg.Sources.Single(s => s.Id == "RX-0020").TextAccess);
        Assert.Empty(reg.Evidence.Where(e => e.SourceId == "RX-0020"));              // the abstract does not say whether the knee was flexed: no relation is linked
        Assert.Contains("0.4", Doc("decimal-contributions", "research", "CALVES-REGIONAL.md"));
        Assert.Contains("Recommendation: **B**", Doc("decimal-contributions", "research", "CALVES-REGIONAL.md"));
    }

    [Fact]
    public void LanzaStaysAnAbstractAndTheDocumentsDoNotPresentItAsReadInFull()
    {
        var reg = EvidenceRegistryData.Load();
        var lanza = reg.Sources.Single(s => s.Id == "REF-0009");
        Assert.Equal("AbstractOnly", lanza.TextAccess);
        Assert.Contains("Fourth round", lanza.TextAccessNote!);
        Assert.All(reg.Evidence.Where(e => e.SourceId == "REF-0009"), e => Assert.Equal("AbstractOnly", e.DocumentConsulted));
        Assert.Equal(3, reg.Evidence.Count(e => e.SourceId == "REF-0009" && e.Nature == "Direct"));
    }

    [Fact]
    public void TheExtrapolationExamplesAreRelationsOfTheRegistryLinkedToTheSourceTheyName()
    {
        var reg = EvidenceRegistryData.Load();
        var examples = new (string Source, string Exercise, string Group, string Nature)[]
        {
            ("REF-0009", "bench-press", "Chest", "Direct"), ("REF-0009", "paused-bench-press", "Chest", "Indirect"), ("REF-0009", "incline-bench-press", "Chest", "Indirect"),
            ("REF-0009", "db-bench-press", "Chest", "Indirect"), ("REF-0009", "smith-machine-bench-press", "Chest", "Indirect"), ("REF-0009", "chest-press-machine", "Chest", "Indirect"),
            ("RX-0001", "seated-dumbbell-calf-raise", "Calves", "Indirect"), ("RX-0006", "cable-fly", "Chest", "Indirect"), ("RX-0006", "machine-chest-fly", "Chest", "Indirect"),
            ("RX-0006", "pec-deck", "Chest", "Indirect"), ("RX-0004", "overhead-tricep-extension", "Triceps", "Indirect"), ("RX-0004", "tricep-pushdown", "Triceps", "Indirect"),
            ("RX-0005", "lat-pulldown", "Biceps", "Direct"), ("RX-0005", "pull-up", "Biceps", "Indirect"), ("RX-0005", "chin-ups", "Biceps", "Indirect"), ("RX-0005", "v-bar-lat-pulldown", "Biceps", "Indirect"),
            ("REF-0012", "romanian-deadlift", "Hamstrings", "Indirect"), ("REF-0043", "dumbbell-romanian-deadlift", "Hamstrings", "Indirect"), ("RX-0017", "seated-cable-row", "UpperBack", "Indirect")
        };
        foreach (var (source, exercise, group, nature) in examples)
            Assert.Contains(reg.Evidence, e => e.SourceId == source && e.ExerciseId == exercise && e.Group == group && e.Nature == nature && e.Dimension == "LongitudinalHypertrophy");
        var doc = Doc("decimal-contributions", "research", "EXTRAPOLATION-CATEGORIES.md");
        foreach (var rule in new[] { "not an evidence level", "not a coefficient", "does not set the class", "does not change F12.3", "does not imply hypertrophic equivalence" })
            Assert.Contains(rule, doc);
        // The vocabulary adds no field to the registry and no category to the rule.
        Assert.DoesNotContain("extrapolation\"", reg.RawFiles["evidence.json"].Replace("extrapolation-", ""));
    }

    [Fact]
    public void TheUpperBackDefinitionIsApprovedAndNamesTheStructuresInAndOutOfTheGroup()
    {
        var doc = Doc("decimal-contributions", "research", "UPPERBACK-DEFINITION.md");
        Assert.Contains("option A approved by the owner on 2026-12-25", doc);
        foreach (var s in new[] { "upper, middle and lower trapezius", "major and minor rhomboids", "latissimus dorsi", "posterior deltoid", "serratus anterior", "erector spinae", "not a homogeneous anatomical muscle", "contribution to the aggregate group" })
            Assert.Contains(s, doc);
        Assert.DoesNotContain("pending the owner", doc);
    }

    [Fact]
    public void TheHistoricalRegistriesAndTheLegacySetCannotMove()
    {
        foreach (var v in new[] { 3, 4, 5, 6, 7, 8, 9 })
        {
            var h = EvidenceRegistryData.LoadVersion(v);
            Assert.Equal(v, h.Manifest.RegistryVersion);
            foreach (var (name, hash) in h.Manifest.Files) Assert.Equal(hash, EvidenceRegistryData.Sha256OfText(h.RawFiles[name]));
        }
        Assert.Equal(10, EvidenceRegistryData.Load().Manifest.RegistryVersion);
        // The legacy set hash printed by every evaluation is the same and the conservative variant is the legacy set.
        string Hash(string file, string tag) => System.Text.RegularExpressions.Regex.Match(Doc("decimal-contributions", "proposal", file), $@"{tag} ([0-9a-f]{{16}})").Groups[1].Value;
        Assert.Equal("1f18485ab8a3b807", Hash("EVALUATION-V4.txt", "A"));
        Assert.Equal("1f18485ab8a3b807", Hash("EVALUATION-V5.txt", "A"));
        Assert.Equal("1f18485ab8a3b807", Hash("EVALUATION-V5.txt", "P6"));
        Assert.Equal(Hash("EVALUATION-V4.txt", "P4"), Hash("EVALUATION-V5.txt", "P5"));
    }
}
