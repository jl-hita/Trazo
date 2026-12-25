using System.Text.Json;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The fifth research round (2026-12-25): the 28 inferences that had a Reasonable foundation and no evidence link are decided one by one, no sufficient foundation is left without a traceable link,
/// no class and no value moved, the documents name every decision and the historical registries cannot move.
/// </summary>
public sealed class FifthRoundTests
{
    private static readonly string Root = EngineConfigTestSupport.RepositoryRoot();
    private static string Doc(params string[] parts) => File.ReadAllText(Path.Combine([Root, "docs", .. parts])).ReplaceLineEndings("\n");
    private static bool HasLink(EvidenceRegistryData reg, RegistryInference i) => i.EvidenceIds.Any(id => reg.Evidence.First(e => e.Id == id).Nature is "Direct" or "Indirect");

    private static readonly string[] BicepsRows =
    [
        "band-row", "barbell-row", "bent-knee-inverted-row", "chest-supported-db-row", "chest-supported-kettlebell-row", "chest-supported-machine-row", "chest-supported-t-bar-row", "dumbbell-bent-over-row",
        "inverted-row", "kneeling-cable-row", "one-arm-seated-cable-row", "pendlay-row", "seated-cable-row", "single-arm-db-row", "t-bar-row", "wide-grip-seated-cable-row"
    ];
    private static readonly string[] Curls = ["barbell-curl", "cable-curl", "dumbbell-curl", "incline-db-curl", "machine-bicep-curl", "preacher-curl"];
    private static readonly string[] KneeExtendedCalves = ["barbell-standing-calf-raise", "dumbbell-single-leg-calf-raise", "leg-press-calf-raise", "machine-calf-raise", "smith-machine-calf-raise"];

    [Fact]
    public void TheTwentyEightRelationsOfTheFourthRoundAreEachDecidedAndNoneKeepsTheLabelOrALooseFoundation()
    {
        var v7 = EvidenceRegistryData.LoadVersion(7);
        var was = v7.Inferences.Where(i => i.Flags.Contains("foundation-without-link")).Select(i => i.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(28, was.Count);
        var expected = BicepsRows.Select(x => $"INF-{x}-Biceps").Concat(Curls.Select(x => $"INF-{x}-Biceps")).Concat(KneeExtendedCalves.Select(x => $"INF-{x}-Calves")).Append("INF-bodyweight-calf-raise-Calves").OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(expected, was);
        var reg = EvidenceRegistryData.LoadVersion(8);
        Assert.DoesNotContain(reg.Inferences, i => i.Flags.Contains("foundation-without-link"));
        foreach (var id in was)
        {
            var now = reg.Inferences.Single(i => i.Id == id); var before = v7.Inferences.Single(i => i.Id == id);
            Assert.Contains("quality-review-v8", now.Flags);
            Assert.Contains("v8 individual review", now.Limitations!);
            Assert.DoesNotContain("decision of the owner (no value effect)", now.Limitations!);
            Assert.Equal(before.Class, now.Class);
            Assert.Equal(8, now.RegistryVersion);
        }
        foreach (var x in BicepsRows)
        {
            var i = reg.Inferences.Single(y => y.Id == $"INF-{x}-Biceps");
            Assert.Equal("Weak", i.Foundation); Assert.Contains("foundation-lowered-v8", i.Flags); Assert.Equal("RelevantSynergist", i.Class);
        }
        foreach (var x in Curls.Select(x => $"INF-{x}-Biceps").Concat(KneeExtendedCalves.Select(x => $"INF-{x}-Calves")))
        {
            var i = reg.Inferences.Single(y => y.Id == x);
            Assert.Equal("Reasonable", i.Foundation); Assert.Contains("evidence-added-v8", i.Flags); Assert.True(HasLink(reg, i), x); Assert.Equal("Principal", i.Class);
        }
        Assert.Equal("Weak", reg.Inferences.Single(i => i.Id == "INF-bodyweight-calf-raise-Calves").Foundation);
    }

    [Fact]
    public void EveryRelationWithASufficientFoundationHasATraceableLinkAndTheOnlyOnesWithoutHypertrophyEvidenceAreLabelled()
    {
        var reg = EvidenceRegistryData.LoadVersion(8);
        Assert.All(reg.Inferences.Where(i => ProposalRules.EligibleFoundations.Contains(i.Foundation)), i => Assert.True(HasLink(reg, i), i.Id));
        var noHypertrophy = reg.Inferences.Where(i => ProposalRules.EligibleFoundations.Contains(i.Foundation)
            && !i.EvidenceIds.Any(id => reg.Evidence.First(e => e.Id == id) is { Dimension: "LongitudinalHypertrophy", Nature: "Direct" or "Indirect" })).Select(i => i.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(["INF-dumbbell-romanian-deadlift-Glutes", "INF-romanian-deadlift-Glutes"], noHypertrophy);
        Assert.All(noHypertrophy, id => Assert.Contains("reasonable-without-hypertrophy-evidence", reg.Inferences.Single(i => i.Id == id).Flags));
        // A link of context or EMG is never a hypertrophy link: the single-arm row's acute swelling is NotEvaluated.
        var row = reg.Evidence.Single(e => e.Id == "EV-RX-0027-single-arm-db-row-Biceps");
        Assert.Equal(("Context", "NotEvaluated", "AbstractOnly"), (row.Dimension, row.Nature, row.DocumentConsulted));
    }

    [Fact]
    public void NoClassAndNoCoefficientMovedBetweenRegistryVersion7And8AndTheOnlyFoundationChangesAreTheSeventeenDecided()
    {
        var v7 = EvidenceRegistryData.LoadVersion(7).Inferences.ToDictionary(i => i.Id); var reg = EvidenceRegistryData.LoadVersion(8);
        Assert.Equal(v7.Count, reg.Inferences.Count);
        Assert.All(reg.Inferences, i => { Assert.Equal(v7[i.Id].Class, i.Class); Assert.Equal(v7[i.Id].ClassHint, i.ClassHint); });
        var changed = reg.Inferences.Where(i => i.Foundation != v7[i.Id].Foundation).Select(i => i.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(BicepsRows.Select(x => $"INF-{x}-Biceps").Append("INF-bodyweight-calf-raise-Calves").OrderBy(x => x, StringComparer.Ordinal).ToList(), changed);
        Assert.All(changed, id => { Assert.Equal("Reasonable", v7[id].Foundation); Assert.Equal("Weak", reg.Inferences.Single(i => i.Id == id).Foundation); });
        // Edition 6 keeps every inherited value, and the legacy values are the values of the catalog seed.
        var catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "src", "Trazo.Infrastructure", "Seeds", "exercise-catalog.json"))).RootElement.EnumerateArray().ToDictionary(e => e.GetProperty("id").GetString()!, e => e.GetProperty("muscleContributions"));
        foreach (var r in DecimalCoefficientProposal.Build(reg, ProposalSet.Derive(reg)).Where(r => r.LegacyValue is not null && catalog.ContainsKey(r.ExerciseId) && catalog[r.ExerciseId].TryGetProperty(r.Group, out _)))
        {
            Assert.Equal(catalog[r.ExerciseId].GetProperty(r.Group).GetDecimal(), r.LegacyValue);
            Assert.Equal(r.LegacyValue, r.ProposedValue);
        }
    }

    [Fact]
    public void TheNewSourcesAreIdentifiedAndNoneIsPresentedAsReadInFullAndTheOpenTextsReadArePartial()
    {
        var reg = EvidenceRegistryData.LoadVersion(8);
        foreach (var id in new[] { "RX-0021", "RX-0022", "RX-0023", "RX-0024", "RX-0025", "RX-0026", "RX-0027" })
        {
            var s = reg.Sources.Single(x => x.Id == id);
            Assert.Equal("Verified", s.Identification); Assert.False(string.IsNullOrEmpty(s.Doi)); Assert.False(string.IsNullOrEmpty(s.Pmid));
            Assert.NotEqual("FullText", s.TextAccess);
            Assert.All(reg.Evidence.Where(e => e.SourceId == id), e => Assert.Equal(s.TextAccess, e.DocumentConsulted));
        }
        Assert.Equal(["PartialText", "PartialText", "PartialText"], new[] { "RX-0022", "RX-0023", "RX-0024" }.Select(id => reg.Sources.Single(s => s.Id == id).TextAccess).ToArray());
        Assert.Equal("PartialText", reg.Sources.Single(s => s.Id == "REF-0016").TextAccess);
        Assert.Equal("PartialText", reg.Sources.Single(s => s.Id == "RX-0019").TextAccess);
        var lanza = reg.Sources.Single(s => s.Id == "REF-0009");
        Assert.Equal("AbstractOnly", lanza.TextAccess); Assert.Contains("Fifth round", lanza.TextAccessNote!);
        Assert.Equal(3, reg.Evidence.Count(e => e.SourceId == "REF-0009" && e.Nature == "Direct"));
        // No source is repeated by DOI or PMID.
        Assert.Equal(reg.Sources.Count(s => !string.IsNullOrEmpty(s.Doi)), reg.Sources.Where(s => !string.IsNullOrEmpty(s.Doi)).Select(s => s.Doi!.ToLowerInvariant()).Distinct().Count());
        Assert.Equal(reg.Sources.Count(s => !string.IsNullOrEmpty(s.Pmid)), reg.Sources.Where(s => !string.IsNullOrEmpty(s.Pmid)).Select(s => s.Pmid).Distinct().Count());
    }

    [Fact]
    public void TheReviewDocumentsNameEveryRelationAndTheCountsOfTheRegistry()
    {
        var reg = EvidenceRegistryData.LoadVersion(8);
        var quality = Doc("decimal-contributions", "research", "INFERENCE-QUALITY-REVIEW.md");
        foreach (var i in reg.Inferences.Where(i => i.Flags.Contains("quality-review-v8"))) Assert.Contains($"| {i.ExerciseId} / {i.Group} |", quality);
        Assert.Equal(30, reg.Inferences.Count(i => i.Flags.Contains("quality-review-v8")));
        var priority = Doc("decimal-contributions", "research", "EVIDENCE-PRIORITY-REVIEW.md");
        Assert.Contains($"{reg.Sources.Count(s => s.TextAccess == "AbstractOnly")} sources are read as abstract only", priority);
        foreach (var id in new[] { "REF-0009", "RX-0005", "REF-0015", "RX-0014", "RX-0006" }) Assert.Contains(id, priority);
        foreach (var id in new[] { "RX-0021", "RX-0022", "RX-0023", "RX-0024", "RX-0025", "RX-0026", "RX-0027" }) Assert.Contains(id, priority);
    }

    [Fact]
    public void TheHistoricalRegistriesAndTheSetsCannotMoveAndTheLegacyHashIsTheSameInEveryEvaluation()
    {
        foreach (var v in new[] { 3, 4, 5, 6, 7, 8, 9 })
        {
            var h = EvidenceRegistryData.LoadVersion(v);
            Assert.Equal(v, h.Manifest.RegistryVersion);
            foreach (var (name, hash) in h.Manifest.Files) Assert.Equal(hash, EvidenceRegistryData.Sha256OfText(h.RawFiles[name]));
        }
        Assert.Equal(10, EvidenceRegistryData.Load().Manifest.RegistryVersion);
        string Hash(string file, string tag) => System.Text.RegularExpressions.Regex.Match(Doc("decimal-contributions", "proposal", file), $@"{tag} ([0-9a-f]{{16}})").Groups[1].Value;
        Assert.Equal("1f18485ab8a3b807", Hash("EVALUATION-V6.txt", "A"));
        Assert.Equal("1f18485ab8a3b807", Hash("EVALUATION-V6.txt", "P7"));
        Assert.Equal(Hash("EVALUATION-V5.txt", "P5"), Hash("EVALUATION-V6.txt", "P5"));
        Assert.Equal(Hash("EVALUATION-V6.txt", "P5"), Hash("EVALUATION-V6.txt", "P6"));
    }
}
