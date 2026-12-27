using System.Text.Json;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// The seventh research round (2026-12-26): Gentil 2013 and Gentil 2015 are two papers counted as one body of evidence, the pulldown family and the adductor relations are reviewed one by one, no class, link,
/// foundation or value moved, the estimates of version 2 are the proposal's contributions as percentages and the roles are a function of the priority tier alone, the zeros are told apart, and the historical
/// registries and the first version of the estimates cannot move.
/// </summary>
public sealed class SeventhRoundTests
{
    private static readonly string Root = EngineConfigTestSupport.RepositoryRoot();
    private static string Doc(params string[] parts) => File.ReadAllText(Path.Combine([Root, "docs", .. parts])).ReplaceLineEndings("\n");
    private static readonly string[] Pulls = ["lat-pulldown", "v-bar-lat-pulldown", "pull-up", "chin-ups"];

    [Fact]
    public void GentilTwentyThirteenAndTwentyFifteenAreTwoPapersWithTheirOwnIdentifiersAndAreCountedAsOneBodyOfEvidence()
    {
        var reg = EvidenceRegistryData.Load();
        var a = reg.Sources.Single(s => s.Id == "RX-0005"); var b = reg.Sources.Single(s => s.Id == "RX-0029");
        Assert.Equal((2013, "10.1139/apnm-2012-0176", "23537028"), (a.Year, a.Doi, a.Pmid));
        Assert.Equal((2015, "10.5812/asjsm.24057", "26446291"), (b.Year, b.Doi, b.Pmid));
        Assert.Equal("AbstractOnly", a.TextAccess); Assert.Equal("PartialText", b.TextAccess);
        Assert.Contains("DIFFERENT paper", a.Limitations!); Assert.Contains("ONE body of evidence", a.Limitations!);
        Assert.Contains("one body of evidence", b.Limitations!);
        foreach (var ex in Pulls)
        {
            var i = reg.Inferences.Single(x => x.Id == $"INF-{ex}-Biceps");
            Assert.Contains("evidence-not-independent-v10", i.Flags); Assert.Contains("quality-review-v10", i.Flags); Assert.Equal(10, i.RegistryVersion);
            Assert.Contains("are not counted as two independent trials", i.Limitations!);
        }
    }

    [Fact]
    public void NoClassNoLinkNoFoundationAndNoValueMovedBetweenRegistryVersion9And10AndTheFifteenReviewedRelationsAreNamed()
    {
        var v9 = EvidenceRegistryData.LoadVersion(9); var reg = EvidenceRegistryData.Load();
        Assert.Equal(10, reg.Manifest.RegistryVersion); Assert.Equal(v9.Sources.Count, reg.Sources.Count); Assert.Equal(v9.Evidence.Count, reg.Evidence.Count);
        var old = v9.Inferences.ToDictionary(i => i.Id);
        foreach (var i in reg.Inferences)
        {
            Assert.Equal(old[i.Id].Class, i.Class); Assert.Equal(old[i.Id].Foundation, i.Foundation); Assert.Equal(old[i.Id].EvidenceIds, i.EvidenceIds);
        }
        var reviewed = reg.Inferences.Where(i => i.Flags.Contains("quality-review-v10")).Select(i => i.Id).OrderBy(x => x, StringComparer.Ordinal).ToList();
        Assert.Equal(15, reviewed.Count);
        Assert.Equal(11, reg.Inferences.Count(i => i.Flags.Contains("scale-candidate-v10")));
        Assert.All(reg.Inferences.Where(i => i.Flags.Contains("scale-candidate-v10")), i => Assert.EndsWith("-Adductors", i.Id));
        var records = DecimalCoefficientProposal.Build(reg, ProposalSet.Derive(reg));
        Assert.Equal(0, records.Count(r => r.ProposedValue != r.LegacyValue));
        foreach (var ex in Pulls) { var r = records.Single(x => x.ExerciseId == ex && x.Group == "Biceps"); Assert.Equal(0.5m, r.LegacyValue); Assert.Equal(0.5m, r.ProposedValue); }
        var doc = Doc("decimal-contributions", "research", "RESEARCH-V8.md");
        foreach (var id in reviewed) Assert.Contains(id.Replace("INF-", "").Replace("-Biceps", "").Replace("-Adductors", ""), doc);
    }

    [Fact]
    public void TheEstimatesOfVersion2AreTheProposalsContributionsOnTheScaleAndEqualVersion1ForEveryActiveExercise()
    {
        var b = StimulusEstimatesV2.Build();
        var records = DecimalCoefficientProposal.Build(b.Registry, ProposalSet.Derive(b.Registry)).ToDictionary(r => (r.ExerciseId, r.Group));
        using var v1 = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "docs", "decimal-contributions", "proposal", "STIMULUS-ESTIMATES-V1.json")));
        var first = v1.RootElement.GetProperty("estimates").EnumerateArray().ToDictionary(e => (e.GetProperty("ExerciseId").GetString()!, e.GetProperty("Group").GetString()!), e => e.GetProperty("Percent").GetInt32());
        Assert.NotEmpty(b.Estimates);
        foreach (var e in b.Estimates)
        {
            var r = records[(e.Base.ExerciseId, e.Base.Group)];
            Assert.Equal((int)(r.ProposedValue!.Value * 100m), e.Base.Percent);
            Assert.Equal(0, e.Base.Percent % 10); Assert.InRange(e.Base.Percent, 10, 100);
            Assert.Equal(first[(e.Base.ExerciseId, e.Base.Group)], e.Base.Percent);        // nothing moved since version 1
            Assert.Contains("not a statistical interval", e.IntervalKind);
            Assert.False(string.IsNullOrEmpty(e.EvidenceType));
        }
        Assert.Equal(b.Estimates.Count, b.Estimates.Select(e => (e.Base.ExerciseId, e.Base.Group)).Distinct().Count());
        Assert.DoesNotContain(b.Estimates, e => b.Inactive.Contains(e.Base.ExerciseId));
        Assert.Equal(["dumbbell-pullover", "standing-calf-raise"], b.Inactive);
    }

    [Fact]
    public void TheRoleIsAFunctionOfThePriorityTierAloneAndThePercentageNeverEntersItAndTheTierIsTheCandidateCellOrNotGraded()
    {
        var b = StimulusEstimatesV2.Build();
        var primary = b.Catalog.ToDictionary(c => c.Id, c => (IReadOnlyList<string>)c.Primary.ToList(), StringComparer.Ordinal);
        var cells = Trazo.Application.EngineConfig.PriorityCandidateData.HypertrophyCells(primary).ToDictionary(c => (c.ExerciseId, c.Group));
        foreach (var e in b.Estimates)
        {
            Assert.Equal(cells.TryGetValue((e.Base.ExerciseId, e.Base.Group), out var cell) ? cell.Tier.ToString() : "NotGraded", e.Base.Priority);
            Assert.Equal(StimulusEstimatesV2.RoleOfTier(e.Base.Priority), e.SelectionRole);
        }
        // the same role carries more than one percentage and the same percentage carries every role: the two are independent
        foreach (var role in new[] { "Priority", "Alternative", "Lower priority", "Not evaluated" }) Assert.Contains(b.Estimates, e => e.SelectionRole == role && e.Base.Percent == 100);
        Assert.Contains(b.Estimates, e => e.SelectionRole == "Not graded" && e.Base.Percent == 50);
        Assert.Equal(["Alternative", "Lower priority", "Not evaluated", "Not graded", "Priority"], b.Estimates.Select(e => e.SelectionRole).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain("Complementary", StimulusEstimatesV2.PrioritiesMarkdown(b).Split("## What changed")[0] + StimulusEstimatesV2.PrioritiesMarkdown(b).Split("## How to read")[1]);
    }

    [Fact]
    public void TheZerosAreToldApartAndEveryZeroRelationOfAnActiveExerciseHasExactlyOneCategory()
    {
        var b = StimulusEstimatesV2.Build();
        var records = DecimalCoefficientProposal.Build(b.Registry, ProposalSet.Derive(b.Registry));
        var active = b.Catalog.Where(c => c.Active).Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var zeroRecords = records.Where(r => active.Contains(r.ExerciseId) && r.ProposedValue == 0m).ToList();
        Assert.Equal(zeroRecords.Count, b.Zeros.Count);
        Assert.Equal(zeroRecords.Select(r => (r.ExerciseId, r.Group)).OrderBy(x => x).ToList(), b.Zeros.Select(z => (z.ExerciseId, z.Group)).OrderBy(x => x).ToList());
        Assert.Equal(15, b.Zeros.Count(z => z.Category == "NoContribution"));
        Assert.Equal(132, b.Zeros.Count(z => z.Category == "NotEvaluated"));
        Assert.Equal(42, b.Zeros.Count(z => z.Category == "MarginalIndicatedNoneAssigned"));
        Assert.All(b.Zeros, z => Assert.Contains(z.Category, StimulusEstimatesV2.ZeroCategories));
        Assert.All(b.Zeros.Where(z => z.Category == "NoContribution"), z => Assert.Equal("NotInvolved", z.Class));
        Assert.All(b.Zeros.Where(z => z.Category == "NotEvaluated"), z => Assert.Equal("Unknown", z.Class));
        Assert.Equal(["seated-dumbbell-overhead-tricep-extension"], b.ExercisesNotInRegistry);
        Assert.Equal(b.Catalog.Count(c => c.Active) * StimulusEstimates.GroupOrder.Length - b.Registry.Inferences.Count(i => active.Contains(i.ExerciseId)), b.PairsNotIncluded);
    }

    [Fact]
    public void TheCatalogueUsesOnlyTwoValuesBecauseItSetsOneForEveryPrimaryMuscleAndHalfForEverySecondaryOne()
    {
        var b = StimulusEstimatesV2.Build();
        var seed = JsonDocument.Parse(File.ReadAllText(Path.Combine(EngineConfigTestSupport.SeedFolder(), "exercise-catalog.json"))).RootElement.EnumerateArray()
            .ToDictionary(e => e.GetProperty("id").GetString()!, e => (Primary: e.GetProperty("primaryMuscles").EnumerateArray().Select(x => x.GetString()!).ToHashSet(),
                Secondary: e.TryGetProperty("secondaryMuscles", out var s) ? s.EnumerateArray().Select(x => x.GetString()!).ToHashSet() : new HashSet<string>()));
        foreach (var e in b.Estimates)
        {
            var (p, s) = seed[e.Base.ExerciseId];
            Assert.Equal(p.Contains(e.Base.Group) ? 100 : s.Contains(e.Base.Group) ? 50 : -1, e.Base.Percent);
        }
        Assert.Equal(204, b.Estimates.Count(e => e.Base.Percent == 100));   // 205 in version 1, one of them belongs to an inactive exercise
        Assert.Equal(69, b.Estimates.Count(e => e.Base.Percent == 50));
        Assert.Equal(101, b.Estimates.Count(e => e.Base.Support == "Supported"));
    }

    [Fact]
    public void TheCommittedEstimatesAndThePrioritiesDocumentOfVersion2AreTheOnesTheRegistryAndTheProposalProduce()
    {
        var b = StimulusEstimatesV2.Build();
        var json = StimulusEstimatesV2.ToJson(b); var md = StimulusEstimatesV2.PrioritiesMarkdown(b);
        Assert.Equal(json, StimulusEstimatesV2.ToJson(StimulusEstimatesV2.Build()));
        var other = Environment.GetEnvironmentVariable("TRAZO_STIMULUS2_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, json + "\n----\n" + md); return; }
        var jsonPath = Path.Combine(Root, "docs", "decimal-contributions", "proposal", "STIMULUS-ESTIMATES-V2.json"); var mdPath = Path.Combine(Root, "docs", "decimal-contributions", "HYPERTROPHIC-EXERCISE-PRIORITIES-V2.md");
        if (Environment.GetEnvironmentVariable("TRAZO_STIMULUS2_WRITE") == "1") { File.WriteAllText(jsonPath, json); File.WriteAllText(mdPath, md); return; }
        Assert.Equal(json, File.ReadAllText(jsonPath).ReplaceLineEndings("\n"));
        Assert.Equal(md, File.ReadAllText(mdPath).ReplaceLineEndings("\n"));
        Assert.Contains(b.Registry.Manifest.Files["inferences.json"], json);
    }

    [Fact]
    public void TheHistoricalRegistriesAndTheEarlierEvaluationsCannotMoveAndTheLegacyHashIsTheSameInTheEighthEvaluation()
    {
        foreach (var v in new[] { 3, 4, 5, 6, 7, 8, 9 })
        {
            var h = EvidenceRegistryData.LoadVersion(v);
            Assert.Equal(v, h.Manifest.RegistryVersion);
            foreach (var (name, hash) in h.Manifest.Files) Assert.Equal(hash, EvidenceRegistryData.Sha256OfText(h.RawFiles[name]));
        }
        string Hash(string file, string tag) => System.Text.RegularExpressions.Regex.Match(Doc("decimal-contributions", "proposal", file), $@"{tag} ([0-9a-f]{{16}})").Groups[1].Value;
        Assert.Equal("1f18485ab8a3b807", Hash("EVALUATION-V8.txt", "A"));
        Assert.Equal("1f18485ab8a3b807", Hash("EVALUATION-V8.txt", "P9"));
        Assert.Equal(Hash("EVALUATION-V7.txt", "P7"), Hash("EVALUATION-V8.txt", "P7"));
    }

    [Fact]
    public void TheEvaluationDocumentQuotesTheHashOfTheReportAndTheMethodologyStatesTheRoleRule()
    {
        var report = Doc("decimal-contributions", "proposal", "EVALUATION-V8.txt");
        var hash = System.Text.RegularExpressions.Regex.Match(report, @"sha256=([0-9a-f]{64})").Groups[1].Value;
        var eval = Doc("decimal-contributions", "HYPERTROPHIC-STIMULUS-EVALUATION-V2.md");
        Assert.Contains(hash, eval); Assert.Contains("1f18485ab8a3b807", eval);
        Assert.Contains("function of the intrinsic priority tier alone", Doc("decimal-contributions", "HYPERTROPHIC-STIMULUS-METHODOLOGY.md"));
        var scale = Doc("decimal-contributions", "research", "SCALE-DIAGNOSTIC.md");
        Assert.Contains("204 relations at 100 %", scale); Assert.Contains("69 relations at 50 %", scale); Assert.Contains("101 (9 Solid, 92 Reasonable)", scale);
        Assert.Contains("15 move thirty or more", scale);
    }
}
