using System.Text.Json;
using Trazo.Application.EngineConfig;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The sixth research round (2026-12-26): the elbow-flexor relations of the rows, the closed-chain curls, the Romanian deadlifts and the calf raises are decided one by one in registry version 9; no class and no
/// value moved; the estimates of relative stimulus are the proposal's contributions as percentages and the priorities are the candidate cells, never combined; the historical registries cannot move.
/// </summary>
public sealed class SixthRoundTests
{
    private static readonly string Root = EngineConfigTestSupport.RepositoryRoot();
    private static string Doc(params string[] parts) => File.ReadAllText(Path.Combine([Root, "docs", .. parts])).ReplaceLineEndings("\n");

    private static readonly string[] RowsReasonable =
    [
        "barbell-row", "chest-supported-db-row", "chest-supported-kettlebell-row", "chest-supported-machine-row", "chest-supported-t-bar-row", "dumbbell-bent-over-row", "kneeling-cable-row",
        "one-arm-seated-cable-row", "pendlay-row", "seated-cable-row", "single-arm-db-row", "t-bar-row"
    ];
    private static readonly string[] RowsWeak = ["band-row", "bent-knee-inverted-row", "inverted-row", "wide-grip-seated-cable-row"];
    private static readonly string[] ClosedChainCurls = ["ball-leg-curl", "banded-standing-curl", "sliding-leg-curl", "trx-hamstring-curl"];
    private static readonly string[] Calves = ["barbell-standing-calf-raise", "bodyweight-calf-raise", "dumbbell-single-leg-calf-raise", "leg-press-calf-raise", "machine-calf-raise", "smith-machine-calf-raise"];

    [Fact]
    public void TheSixteenRowsAreDecidedOneByOneAndTheOnlyDirectLinkIsTheExerciseTheTrialTrained()
    {
        var reg = EvidenceRegistryData.Load(); var v8 = EvidenceRegistryData.LoadVersion(8).Inferences.ToDictionary(i => i.Id);
        Assert.Equal(16, RowsReasonable.Length + RowsWeak.Length);
        foreach (var (ex, fnd) in RowsReasonable.Select(x => (x, "Reasonable")).Concat(RowsWeak.Select(x => (x, "Weak"))))
        {
            var i = reg.Inferences.Single(x => x.Id == $"INF-{ex}-Biceps");
            Assert.Equal(fnd, i.Foundation); Assert.Equal("RelevantSynergist", i.Class); Assert.Equal("Weak", v8[i.Id].Foundation); Assert.Equal(v8[i.Id].Class, i.Class);
            Assert.Contains("quality-review-v9", i.Flags); Assert.Contains("v9 individual review", i.Limitations!); Assert.Equal(9, i.RegistryVersion);
            var link = reg.Evidence.Single(e => e.Id == $"EV-RX-0028-{ex}-Biceps");
            Assert.Equal(ex == "single-arm-db-row" ? "Direct" : "Indirect", link.Nature); Assert.Equal("LongitudinalHypertrophy", link.Dimension); Assert.Contains(link.Id, i.EvidenceIds);
        }
        Assert.Equal(1, reg.Evidence.Count(e => e.SourceId == "RX-0028" && e.Nature == "Direct"));
    }

    [Fact]
    public void TheClosedChainCurlsHaveTheirLinkRelabelledIndirectAndAWeakFoundationAndTheMachineCurlsKeepTheirDirectLink()
    {
        var reg = EvidenceRegistryData.Load(); var v8 = EvidenceRegistryData.LoadVersion(8);
        foreach (var ex in ClosedChainCurls)
        {
            var i = reg.Inferences.Single(x => x.Id == $"INF-{ex}-Hamstrings");
            Assert.Equal("Weak", i.Foundation); Assert.Equal("Reasonable", v8.Inferences.Single(x => x.Id == i.Id).Foundation); Assert.Equal("Principal", i.Class); Assert.Contains("link-relabelled-v9", i.Flags);
            Assert.Equal("Direct", v8.Evidence.Single(e => e.Id == $"EV-REF-0047-{ex}-Hamstrings").Nature);
            Assert.Equal("Indirect", reg.Evidence.Single(e => e.Id == $"EV-REF-0047-{ex}-Hamstrings").Nature);
        }
        foreach (var ex in new[] { "leg-curl", "seated-leg-curl" })
        {
            Assert.Equal("Direct", reg.Evidence.Single(e => e.Id == $"EV-REF-0047-{ex}-Hamstrings").Nature);
            Assert.Equal("Reasonable", reg.Inferences.Single(x => x.Id == $"INF-{ex}-Hamstrings").Foundation);
        }
        var records = DecimalCoefficientProposal.Build(reg, ProposalSet.Derive(reg)).ToDictionary(r => (r.ExerciseId, r.Group));
        foreach (var ex in ClosedChainCurls)
        {
            var r = records[(ex, "Hamstrings")];
            Assert.Equal(1.0m, r.LegacyValue); Assert.Equal(1.0m, r.ProposedValue); Assert.Equal(0.8m, r.ReferenceValue); Assert.Equal(1.0m, r.SufficientOnlyValue);   // the 0.8 of the reference no longer reaches an experiment: the foundation does not allow it
        }
    }

    [Fact]
    public void TheRomanianDeadliftsKeepAnInferenceOfParticipationWithTheProgrammeResultsAsContextOnly()
    {
        var reg = EvidenceRegistryData.Load();
        foreach (var ex in new[] { "romanian-deadlift", "dumbbell-romanian-deadlift" })
        {
            var i = reg.Inferences.Single(x => x.Id == $"INF-{ex}-Glutes");
            Assert.Equal("Reasonable", i.Foundation); Assert.Equal("Principal", i.Class);
            Assert.Contains("reasonable-without-hypertrophy-evidence", i.Flags); Assert.Contains("quality-review-v9", i.Flags);
            foreach (var src in new[] { "REF-0006", "REF-0005" })
            {
                var link = reg.Evidence.Single(e => e.Id == $"EV-{src}-{ex}-Glutes");
                Assert.Equal("NotEvaluated", link.Nature); Assert.Equal("Context", link.Dimension);
            }
            Assert.DoesNotContain(i.EvidenceIds, id => reg.Evidence.Single(e => e.Id == id) is { Dimension: "LongitudinalHypertrophy", Nature: "Direct" or "Indirect" });
        }
    }

    [Fact]
    public void TheCalfRaisesAreReCheckedAndNoFoundationClassOrLinkMovedAndTheOwnersDecisionsStand()
    {
        var reg = EvidenceRegistryData.Load(); var v8 = EvidenceRegistryData.LoadVersion(8);
        foreach (var ex in Calves)
        {
            var now = reg.Inferences.Single(x => x.Id == $"INF-{ex}-Calves"); var was = v8.Inferences.Single(x => x.Id == now.Id);
            Assert.Equal(was.Foundation, now.Foundation); Assert.Equal(was.Class, now.Class); Assert.Equal(was.EvidenceIds, now.EvidenceIds); Assert.Contains("quality-review-v9", now.Flags);
        }
        var records = DecimalCoefficientProposal.Build(reg, ProposalSet.Derive(reg)).ToDictionary(r => (r.ExerciseId, r.Group));
        foreach (var ex in new[] { "seated-calf-raise", "seated-dumbbell-calf-raise" })
        {
            Assert.Equal(1.0m, records[(ex, "Calves")].ProposedValue); Assert.Equal(0.7m, records[(ex, "Calves")].ReferenceValue); Assert.Equal(1.0m, records[(ex, "Calves")].SufficientOnlyValue);
        }
    }

    [Fact]
    public void NoClassNoValueAndNoOtherFoundationMovedBetweenRegistryVersion8And9AndTheLegacyValuesAreTheCatalogSeed()
    {
        var v8 = EvidenceRegistryData.LoadVersion(8).Inferences.ToDictionary(i => i.Id); var reg = EvidenceRegistryData.Load();
        Assert.Equal(v8.Count, reg.Inferences.Count);
        var changed = new List<string>();
        foreach (var i in reg.Inferences)
        {
            Assert.Equal(v8[i.Id].Class, i.Class); Assert.Equal(v8[i.Id].ClassHint, i.ClassHint);
            Assert.True(v8[i.Id].EvidenceIds.All(id => i.EvidenceIds.Contains(id)), i.Id);
            if (v8[i.Id].Foundation != i.Foundation) changed.Add($"{i.Id}:{v8[i.Id].Foundation}>{i.Foundation}");
        }
        var expected = RowsReasonable.Select(x => $"INF-{x}-Biceps:Weak>Reasonable").Concat(["INF-lat-pulldown-Biceps:Weak>Reasonable", "INF-v-bar-lat-pulldown-Biceps:Weak>Reasonable"])
            .Concat(ClosedChainCurls.Select(x => $"INF-{x}-Hamstrings:Reasonable>Weak")).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(expected, changed.OrderBy(x => x, StringComparer.Ordinal).ToList());
        Assert.Equal(18, expected.Count);
        var seed = JsonDocument.Parse(File.ReadAllText(Path.Combine(EngineConfigTestSupport.SeedFolder(), "exercise-catalog.json"))).RootElement.EnumerateArray()
            .ToDictionary(e => e.GetProperty("id").GetString()!, e => e.GetProperty("muscleContributions"));
        var records = DecimalCoefficientProposal.Build(reg, ProposalSet.Derive(reg));
        foreach (var r in records.Where(r => r.LegacyValue is not null && seed.ContainsKey(r.ExerciseId) && seed[r.ExerciseId].TryGetProperty(r.Group, out _)))
            Assert.Equal(seed[r.ExerciseId].GetProperty(r.Group).GetDecimal(), r.LegacyValue!.Value);
        Assert.Equal(0, records.Count(r => r.ProposedValue != r.LegacyValue));
    }

    [Fact]
    public void TheFourNewSourcesAreIdentifiedNotReadInFullAndTheirLinksCarryTheAccessOfTheSource()
    {
        var reg = EvidenceRegistryData.Load(); var v8 = EvidenceRegistryData.LoadVersion(8);
        var added = reg.Sources.Where(s => v8.Sources.All(o => o.Id != s.Id)).ToList();
        Assert.Equal(["RX-0028", "RX-0029", "RX-0030", "RX-0031"], added.Select(s => s.Id).OrderBy(x => x, StringComparer.Ordinal).ToList());
        foreach (var s in added)
        {
            Assert.Equal("Verified", s.Identification); Assert.False(string.IsNullOrEmpty(s.Doi)); Assert.False(string.IsNullOrEmpty(s.Pmid)); Assert.NotEqual("FullText", s.TextAccess);
            foreach (var e in reg.Evidence.Where(e => e.SourceId == s.Id)) Assert.Equal(s.TextAccess, e.DocumentConsulted);
        }
        Assert.Equal("AbstractOnly", added.Single(s => s.Id == "RX-0028").TextAccess);
        Assert.Equal("PartialText", added.Single(s => s.Id == "RX-0029").TextAccess);
        Assert.Equal(reg.Sources.Count(s => s.Doi is not null), reg.Sources.Where(s => s.Doi is not null).Select(s => s.Doi!.ToLowerInvariant()).Distinct().Count());
        Assert.Equal(reg.Sources.Count(s => !string.IsNullOrEmpty(s.Pmid)), reg.Sources.Where(s => !string.IsNullOrEmpty(s.Pmid)).Select(s => s.Pmid).Distinct().Count());
    }

    [Fact]
    public void TheEstimatesAreTheProposalsContributionsAsPercentagesOnTheElevenValuesWithTheirIntervalAndTraceToTheRegistry()
    {
        var (reg, estimates, _) = StimulusEstimates.Build();
        var inferences = reg.Inferences.ToDictionary(i => i.Id);
        var records = DecimalCoefficientProposal.Build(reg, ProposalSet.Derive(reg)).ToDictionary(r => (r.ExerciseId, r.Group));
        Assert.NotEmpty(estimates);
        foreach (var e in estimates)
        {
            var r = records[(e.ExerciseId, e.Group)];
            Assert.Equal((int)(r.ProposedValue!.Value * 100m), e.Percent);
            Assert.InRange(e.Percent, 10, 100); Assert.Equal(0, e.Percent % 10);
            Assert.InRange(e.IntervalLow, 0, 100); Assert.InRange(e.IntervalHigh, 0, 100); Assert.Equal(0, e.IntervalLow % 10); Assert.Equal(0, e.IntervalHigh % 10);
            var inside = e.IntervalLow <= e.Percent && e.Percent <= e.IntervalHigh;
            if (!inside) Assert.False(e.Support == "Supported", e.InferenceId);                                      // a sufficiently founded relation never sits outside its interval
            Assert.Equal(!inside, e.Note.Contains("outside the plausible interval", StringComparison.Ordinal));      // and the table says so
            var i = inferences[e.InferenceId];
            Assert.Equal(i.Foundation, e.Foundation); Assert.Equal(i.Class, e.Class);
            Assert.Equal(ProposalRules.EligibleFoundations.Contains(i.Foundation) ? "Supported" : "Provisional", e.Support);
            foreach (var id in e.References.Concat(e.ReferencesAbstractOnly)) Assert.Contains(reg.Sources, s => s.Id == id);
        }
        Assert.Equal(estimates.Count, estimates.Select(e => (e.ExerciseId, e.Group)).Distinct().Count());
    }

    [Fact]
    public void ThePriorityOfAnEstimateIsTheCandidateCellOrNotGradedAndContributionAndPriorityAreIndependent()
    {
        var (_, estimates, catalog) = StimulusEstimates.Build();
        var primary = catalog.ToDictionary(c => c.Id, c => (IReadOnlyList<string>)c.Primary.ToList(), StringComparer.Ordinal);
        var cells = PriorityCandidateData.HypertrophyCells(primary).ToDictionary(c => (c.ExerciseId, c.Group));
        foreach (var e in estimates)
            Assert.Equal(cells.TryGetValue((e.ExerciseId, e.Group), out var cell) ? cell.Tier.ToString() : "NotGraded", e.Priority);
        Assert.Equal(cells.Count(c => estimates.Any(e => e.ExerciseId == c.Key.ExerciseId && e.Group == c.Key.Group)), estimates.Count(e => e.Priority != "NotGraded"));
        // the same percentage carries every tier: the two are not one scale (the catalogue only has 50 and 100 at present; the model grades the primary groups only)
        Assert.Contains(estimates, e => e.Percent == 100 && e.Priority == "Medium"); Assert.Contains(estimates, e => e.Percent == 100 && e.Priority == "Low"); Assert.Contains(estimates, e => e.Percent == 100 && e.Priority == "NotEvaluated");
        Assert.Contains(estimates, e => e.Percent == 100 && e.Priority == "High");
        Assert.All(estimates.Where(e => e.Percent < 100), e => Assert.Equal("NotGraded", e.Priority));                  // a secondary participation has no intrinsic tier in the model
        foreach (var e in estimates)
        {
            var expected = e.Percent >= 70 ? e.Priority switch { "High" => "Priority", "Medium" or "Low" => "Alternative", _ => "Unclassified" } : "Complementary";
            Assert.Equal(expected, e.Role);
        }
        // every active exercise appears in each of its primary groups
        foreach (var c in catalog.Where(c => c.Active)) foreach (var g in c.Primary.Where(g => !(c.Id == "rowing-machine" || c.Id == "seated-dumbbell-overhead-tricep-extension"))) Assert.Contains(estimates, e => e.ExerciseId == c.Id && e.Group == g);
        // the three that have none are stated in the document with their reason (zero assigned; not in the registry)
        Assert.DoesNotContain(estimates, e => e.ExerciseId == "rowing-machine"); Assert.DoesNotContain(estimates, e => e.ExerciseId == "seated-dumbbell-overhead-tricep-extension");
        // the model grades only the groups of the primary list: no tier for a relation outside the cells
        Assert.DoesNotContain(estimates, e => e.Priority != "NotGraded" && !cells.ContainsKey((e.ExerciseId, e.Group)));
    }

    [Fact]
    public void TheCommittedEstimatesAndThePrioritiesDocumentAreTheOnesTheRegistryAndTheProposalProduce()
    {
        var (reg, estimates, catalog) = StimulusEstimates.Build();
        var json = StimulusEstimates.ToJson(reg, estimates); var md = StimulusEstimates.PrioritiesMarkdown(reg, estimates, catalog);
        Assert.Equal(json, StimulusEstimates.ToJson(reg, StimulusEstimates.Build().Estimates));                    // deterministic
        var other = Environment.GetEnvironmentVariable("TRAZO_STIMULUS_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        var jsonPath = Path.Combine(Root, "docs", "decimal-contributions", "proposal", "STIMULUS-ESTIMATES-V1.json"); var mdPath = Path.Combine(Root, "docs", "decimal-contributions", "HYPERTROPHIC-EXERCISE-PRIORITIES.md");
        if (Environment.GetEnvironmentVariable("TRAZO_STIMULUS_WRITE") == "1") { File.WriteAllText(jsonPath, json); File.WriteAllText(mdPath, md); return; }
        Assert.Equal(json, File.ReadAllText(jsonPath).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(mdPath).ReplaceLineEndings("\n"));
        Assert.Contains(reg.Manifest.Files["inferences.json"], json);
    }

    [Fact]
    public void TheMethodologyAndTheEvaluationDocumentsDefineTheScaleAndQuoteTheEvaluationOfTheFiles()
    {
        var method = Doc("decimal-contributions", "HYPERTROPHIC-STIMULUS-METHODOLOGY.md");
        foreach (var level in new[] { "| 100 % |", "| 70 % |", "| 50 % |", "| 30 % |", "| 10 % |" }) Assert.Contains(level, method);
        foreach (var four in new[] { "A. Relative contribution", "B. Intrinsic hypertrophic potential", "C. Usefulness inside a programme", "D. Selection preferences and constraints" }) Assert.Contains(four, method);
        var eval = Doc("decimal-contributions", "HYPERTROPHIC-STIMULUS-EVALUATION.md");
        var report = Doc("decimal-contributions", "proposal", "EVALUATION-V7.txt");
        var hash = System.Text.RegularExpressions.Regex.Match(report, @"sha256=([0-9a-f]{64})").Groups[1].Value;
        Assert.Contains(hash, eval);
        Assert.Contains("1f18485ab8a3b807", eval);
    }

    [Fact]
    public void TheHistoricalRegistriesCannotMoveAndTheLegacyHashIsTheSameInEveryEvaluation()
    {
        foreach (var v in new[] { 3, 4, 5, 6, 7, 8 })
        {
            var h = EvidenceRegistryData.LoadVersion(v);
            Assert.Equal(v, h.Manifest.RegistryVersion);
            foreach (var (name, hash) in h.Manifest.Files) Assert.Equal(hash, EvidenceRegistryData.Sha256OfText(h.RawFiles[name]));
        }
        string Hash(string file, string tag) => System.Text.RegularExpressions.Regex.Match(Doc("decimal-contributions", "proposal", file), $@"{tag} ([0-9a-f]{{16}})").Groups[1].Value;
        Assert.Equal("1f18485ab8a3b807", Hash("EVALUATION-V7.txt", "A"));
        Assert.Equal("1f18485ab8a3b807", Hash("EVALUATION-V7.txt", "P8"));
        Assert.Equal(Hash("EVALUATION-V6.txt", "P6"), Hash("EVALUATION-V7.txt", "P6"));
    }
}
