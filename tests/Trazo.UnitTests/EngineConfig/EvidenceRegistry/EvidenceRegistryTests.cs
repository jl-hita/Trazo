using System.Text.Json;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.EvidenceRegistry;

public sealed class EvidenceRegistryTests
{
    private static readonly EvidenceRegistryData Data = EvidenceRegistryData.Load();

    internal static IReadOnlyDictionary<string, IReadOnlySet<string>> Catalog() =>
        RealCatalog.AllItems().ToDictionary(i => i.Id, i => (IReadOnlySet<string>)i.MuscleContributions.Keys.ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);

    [Fact]
    public void TheRegistryValidatesAgainstTheCatalogAndItsManifest() => Assert.Empty(EvidenceRegistryValidator.Validate(Data, Catalog()));

    [Fact]
    public void EveryRelationOfTheCatalogHasAnInferenceExceptTheOnesTheProposalDidNotCover()
    {
        var covered = Data.Inferences.Where(i => i.CatalogStatus == "InCatalog").Select(i => (i.ExerciseId, i.Group)).ToHashSet();
        var missing = Catalog().SelectMany(c => c.Value.Select(g => (ExerciseId: c.Key, Group: g))).Where(x => !covered.Contains(x)).ToList();
        // The registry is a research record, not a copy of the catalog: the relations it does not cover are counted in the coverage report, never filled in.
        Assert.Equal(CoverageReport.RelationsWithoutInference(Data, Catalog()).Count, missing.Count);
    }

    [Fact]
    public void ARegistryFileRebuiltFromTheSameInputsIsByteIdentical_TheManifestHashesPinTheContent()
    {
        foreach (var (name, hash) in Data.Manifest.Files) Assert.Equal(hash, EvidenceRegistryData.Sha256OfText(Data.RawFiles[name]));
        Assert.False(Data.Manifest.CoefficientsIncluded);
    }

    [Fact]
    public void NoInferenceCarriesACoefficientAndTheRegistryNamesNoValue()
    {
        Assert.All(Data.Inferences, i => Assert.True(i.CoefficientProposal is null || i.CoefficientProposal.Value.ValueKind == JsonValueKind.Null, i.Id));
        foreach (var text in Data.RawFiles.Values) { Assert.DoesNotContain("valorPropuesto", text); Assert.DoesNotContain("\"coefficient\":", text); }
    }

    [Fact]
    public void AbsentEvidenceIsAStateOfItsOwnAndNeverZero()
    {
        var absent = Data.Inferences.Where(i => i.EvidenceState == "AbsentNotLocated").ToList();
        Assert.NotEmpty(absent);
        Assert.All(absent, i => { Assert.Equal("Unknown", i.Class); Assert.Equal("Insufficient", i.Foundation); Assert.Empty(i.EvidenceIds); });
        Assert.DoesNotContain(Data.Inferences, i => i.Class == "NotInvolved" && i.Foundation == "Insufficient");
    }

    [Fact]
    public void AnInsufficientFoundationNeverProducesAClassOrACoefficient()
    {
        Assert.All(Data.Inferences.Where(i => i.Foundation == "Insufficient"), i => { Assert.Equal("Unknown", i.Class); Assert.Null(i.CoefficientProposal is { ValueKind: not JsonValueKind.Null } ? i.Id : null); });
    }

    [Fact]
    public void AnEvidenceFromAnAbstractIsNeverDescribedAsFullText()
    {
        var bySource = Data.Sources.ToDictionary(s => s.Id);
        Assert.All(Data.Evidence.Where(e => bySource[e.SourceId].TextAccess == "AbstractOnly"), e => Assert.Equal("AbstractOnly", e.DocumentConsulted));
        Assert.Contains(Data.Evidence, e => e.DocumentConsulted == "AbstractOnly");
        Assert.Contains(Data.Evidence, e => e.DocumentConsulted == "FullText");
    }

    // ---- the validator must actually catch what it says it catches
    private static EvidenceRegistryData With(Action<List<RegistrySource>, List<RegistryEvidence>, List<RegistryInference>> change)
    {
        var s = Data.Sources.ToList(); var e = Data.Evidence.ToList(); var i = Data.Inferences.ToList();
        change(s, e, i);
        return new EvidenceRegistryData { Manifest = Data.Manifest, Sources = s, Evidence = e, Inferences = i, RawFiles = Data.RawFiles };
    }

    private static List<string> Problems(EvidenceRegistryData d) => EvidenceRegistryValidator.Validate(d, Catalog(), checkManifest: false);

    [Fact]
    public void TheValidatorCatchesDuplicateIdsAndUnknownReferences()
    {
        Assert.Contains(Problems(With((s, e, i) => s.Add(s[0]))), x => x.StartsWith("duplicate source id"));
        Assert.Contains(Problems(With((s, e, i) => i.Add(i[0]))), x => x.StartsWith("duplicate inference id"));
        Assert.Contains(Problems(With((s, e, i) => e[0] = e[0] with { SourceId = "REF-9999" })), x => x.Contains("unknown source"));
        Assert.Contains(Problems(With((s, e, i) => e[0] = e[0] with { Supports = "INF-nothing-Nothing" })), x => x.Contains("unknown inference"));
    }

    [Fact]
    public void TheValidatorCatchesBadReferencesAndAnAbstractPassedOffAsFullText()
    {
        Assert.Contains(Problems(With((s, e, i) => s[0] = s[0] with { Doi = "not-a-doi" })), x => x.Contains("DOI format"));
        Assert.Contains(Problems(With((s, e, i) => s[0] = s[0] with { Pmid = "abc" })), x => x.Contains("PMID format"));
        var abstractOnly = Data.Evidence.First(x => x.DocumentConsulted == "AbstractOnly");
        Assert.Contains(Problems(With((s, e, i) => { var k = e.FindIndex(x => x.Id == abstractOnly.Id); e[k] = e[k] with { DocumentConsulted = "FullText" }; })), x => x.Contains("differs from the source's"));
        Assert.Contains(Problems(With((s, e, i) => { var k = s.FindIndex(x => x.TextAccess == "AbstractOnly"); s[k] = s[k] with { TextAccessNote = "Texto completo (PMC)" }; })), x => x.Contains("note says full text"));
        var unverified = Data.Sources.First(x => x.Identification == "Unverified");
        Assert.Contains(Problems(With((s, e, i) => { var k = e.FindIndex(x => x.SourceId != unverified.Id); e[k] = e[k] with { SourceId = unverified.Id, DocumentConsulted = unverified.TextAccess }; })), x => x.Contains("cannot be identified"));
    }

    [Fact]
    public void TheValidatorCatchesAbsenceReadAsZeroAndEmgAloneAsPrincipalAndAnAutomaticCoefficient()
    {
        var absent = Data.Inferences.First(x => x.EvidenceState == "AbsentNotLocated");
        Assert.Contains(Problems(With((s, e, i) => i[i.FindIndex(x => x.Id == absent.Id)] = absent with { Class = "NotInvolved" })), x => x.Contains("absence of evidence read as no participation"));
        Assert.Contains(Problems(With((s, e, i) => i[i.FindIndex(x => x.Id == absent.Id)] = absent with { Class = "Principal" })), x => x.Contains("insufficient foundation must keep the uncertainty"));
        Assert.Contains(Problems(With((s, e, i) => i[i.FindIndex(x => x.Id == absent.Id)] = absent with { CoefficientProposal = JsonDocument.Parse("{\"value\":1.0}").RootElement.Clone() })), x => x.Contains("carries a coefficient proposal"));
        var emgOnly = Data.Inferences.First(x => x.EvidenceIds.Count > 0 && x.EvidenceIds.All(id => Data.Evidence.First(v => v.Id == id).Dimension == "Emg"));
        Assert.Contains(Problems(With((s, e, i) => i[i.FindIndex(x => x.Id == emgOnly.Id)] = emgOnly with { Class = "Principal", Foundation = "Weak" })), x => x.Contains("EMG alone"));
        var solid = Data.Inferences.First(x => x.Foundation == "Solid");
        var drop = solid.EvidenceIds.Where(id => Data.Evidence.First(v => v.Id == id).Dimension == "LongitudinalHypertrophy").ToHashSet();
        Assert.Contains(Problems(With((s, e, i) => i[i.FindIndex(x => x.Id == solid.Id)] = solid with { EvidenceIds = solid.EvidenceIds.Where(id => !drop.Contains(id)).ToList() })), x => x.Contains("solid foundation"));
    }

    [Fact]
    public void TheValidatorCatchesARelationThatIsNotInTheCatalogUnlessItIsAnExplicitException()
    {
        var inCat = Data.Inferences.First(x => x.CatalogStatus == "InCatalog");
        Assert.Contains(Problems(With((s, e, i) => i[i.FindIndex(x => x.Id == inCat.Id)] = inCat with { Id = "INF-no-such-exercise-Chest", ExerciseId = "no-such-exercise", Group = "Chest", EvidenceIds = [] })), x => x.Contains("not in the catalog"));
        Assert.Contains(Data.Inferences, x => x.CatalogStatus == "ProposedNewRelation");
        Assert.Contains(Data.Inferences, x => x.CatalogStatus == "OutsideModel");
    }

    [Fact]
    public void TheRegistryDoesNotTouchTheSelectionEngineThePriorityModelOrTheSeed()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        // The registry is documentation-side data: nothing under src references it.
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
            Assert.DoesNotContain("muscle-evidence-registry", File.ReadAllText(file));
        Assert.Equal("f5.7-candidate-1", Trazo.Application.EngineConfig.PriorityCandidateRules.RuleVersion);
        Assert.Equal("98e588ae6e09fdaf21efeeaea4cfe4d3085273a760d32681ac562332ecd40bca", PriorityCandidateFixture.Set.Hash());   // D-43; F12.2 changes no cell
    }
}

public sealed class EvidenceRegistryReportTests
{
    [Fact]
    public void TheCommittedCoverageReportsAreTheOnesTheRegistryProduces()
    {
        var data = EvidenceRegistryData.Load();
        var catalog = EvidenceRegistryTests.Catalog();
        var files = new Dictionary<string, string> { ["COVERAGE.md"] = CoverageReport.Markdown(data, catalog), ["legacy-without-evidence.txt"] = CoverageReport.LegacyWithoutEvidence(data) };
        Assert.Equal(files["COVERAGE.md"], CoverageReport.Markdown(EvidenceRegistryData.Load(), catalog));   // rebuilt from the files again: the same bytes
        foreach (var (name, text) in files)
        {
            var path = Path.Combine(EvidenceRegistryData.Folder(), name);
            if (Environment.GetEnvironmentVariable("TRAZO_F122_WRITE_REPORT") == "1") { File.WriteAllText(path, text); continue; }
            Assert.True(File.Exists(path), $"{name} is missing: run once with TRAZO_F122_WRITE_REPORT=1");
            Assert.Equal(text, File.ReadAllText(path).ReplaceLineEndings("\n"));
        }
    }
}
