using System.Globalization;
using System.Text;
using System.Text.Json;
using Trazo.Application.EngineConfig;
using Trazo.UnitTests.EngineConfig.EvidenceRegistry;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.DecimalContributions;

/// <summary>
/// An EXPERIMENTAL decimal contribution set, built from the documented proposal (variant D: the 2026-12-20 reference value only where the foundation is sufficient, and the rule's own change), with the
/// provenance of every relation, the full validation of a set and a reproducible hash. It is a file under docs/: it is not published, not sealed, not a configuration, not in any database, and it is
/// marked NOT APPROVED. It is not a candidate for activation: that needs the owner's approval of every value (approvals.json) and the steps of docs/decimal-contributions/SHADOW-AND-ROLLBACK.md.
/// </summary>
internal static class ExperimentalCandidate
{
    private static readonly JsonSerializerOptions Opt = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Build()
    {
        var (records, variants) = ProposalEvaluation.Load();
        var d = variants.Single(v => v.Name.StartsWith("D ", StringComparison.Ordinal));
        var items = RealCatalog.Items().ToList();
        var parent = DecimalContributionStudy.ContributionSetOf(items);
        var candidate = ProposalEvaluation.Build(d);
        var content = DecimalContributionStudy.ContributionSetOf(candidate.Items);
        var json = content.ToCanonicalJson();
        var ids = items.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var issues = EngineConfigValidator.ContributionSet(json, content.Hash() is var h ? EngineCanonical.Sha256Hex(json) : null, ids, ids, parent);
        var entries = DecimalContributionStudy.CatalogEntries(items);
        var lists = items.ToDictionary(i => i.Id, i => ((IReadOnlyList<string>)i.PrimaryMuscles, (IReadOnlyList<string>)i.EffectiveSecondaryMuscles));
        var changed = records.Where(r => d.Values.TryGetValue((r.ExerciseId, r.Group), out var v) && r.LegacyValue is { } l && v != l)
            .OrderBy(r => r.ExerciseId, StringComparer.Ordinal).ThenBy(r => r.Group, StringComparer.Ordinal).ToList();
        return JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            kind = "experimental-decimal-contribution-set",
            status = "NOT APPROVED",
            approved = false,
            activatable = false,
            sealedInDatabase = false,
            note = "An experiment built from the documented proposal. It is not published, not sealed and not a configuration; it is not a candidate for activation. Every value needs the owner's explicit approval first.",
            parentSet = 1,
            basedOn = new { proposal = "docs/decimal-contributions/proposal/COEFFICIENTS-V1.json", variant = d.Name, rule = "F12.3-1 plus the reference value of 2026-12-20 where the foundation is Solid or Reasonable and the class is kept" },
            contentHash = content.Hash(),
            parentHash = parent.Hash(),
            exercises = content.Exercises.Count,
            relations = content.Exercises.Sum(e => e.Value.Count),
            changedRelations = changed.Count,
            inheritedRelations = records.Count(r => r.LegacyValue is not null && r.Status is nameof(RelationStatus.InheritedKeptSupported) or nameof(RelationStatus.InheritedProvisional)),
            validation = new
            {
                setIssues = issues.Select(i => $"{i.Code} {i.Message}").ToList(),
                primaryRoleErrors = PrimaryMuscleRole.Consistency(content, entries).ToList(),
                primaryRoleNotes = PrimaryMuscleRole.Observations(content, entries).Count,
                relationsOnlyTheSetStates = ContributionReadingGuard.RelationsOnlyTheSetStates(content, lists).Count,
                everyValueIsATenth = content.Exercises.All(e => e.Value.Values.All(Trazo.Training.MuscleContribution.OnScale)),
                parentRowsKept = parent.Exercises.All(e => content.Exercises.TryGetValue(e.Key, out var now) && e.Value.Keys.All(now.ContainsKey))
            },
            provenance = changed.Select(r => new
            {
                exercise = r.ExerciseId, muscle = r.Group, legacy = r.LegacyValue, value = d.Values[(r.ExerciseId, r.Group)], ruleStatus = r.Status, foundation = r.Foundation,
                @class = r.Class, evidence = r.EvidenceType, references = r.References, referencesAbstractOnly = r.ReferencesAbstractOnly, plausibleRange = r.PlausibleRange, ruleReason = r.Reason,
                reason = r.Status == nameof(RelationStatus.ProposedNew) ? r.Reason : "Moved to the 2026-12-20 reference value by this experimental variant only: the legacy value lies inside the plausible range, so the evidence does not tell the two apart and the F12.3 rule would keep the legacy value. It needs the owner's explicit approval."
            }).ToList(),
            provisional = records.Where(r => r.Status == nameof(RelationStatus.InheritedProvisional)).Select(r => $"{r.ExerciseId}/{r.Group}").Order(StringComparer.Ordinal).ToList(),
            content = json
        }, Opt).ReplaceLineEndings("\n") + "\n";
    }
}

public sealed class ExperimentalCandidateTests
{
    private static string Path_ => Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "docs", "decimal-contributions", "proposal", "candidate", "EXPERIMENTAL-SET-V1.json");

    [Fact]
    public void TheCandidateIsReproducibleAndTheCommittedCopyIsTheOneARunProduces()
    {
        var first = ExperimentalCandidate.Build();
        Assert.Equal(first, ExperimentalCandidate.Build());
        var other = Environment.GetEnvironmentVariable("TRAZO_CANDIDATE_OUT");
        if (!string.IsNullOrEmpty(other)) { File.WriteAllText(other, first); return; }
        if (Environment.GetEnvironmentVariable("TRAZO_CANDIDATE_WRITE") == "1") { Directory.CreateDirectory(Path.GetDirectoryName(Path_)!); File.WriteAllText(Path_, first); return; }
        Assert.Equal(first, File.ReadAllText(Path_).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void ItIsMarkedNotApprovedItIsValidAndItOnlyChangesWhatTheProposalSays()
    {
        using var doc = JsonDocument.Parse(ExperimentalCandidate.Build());
        var root = doc.RootElement;
        Assert.False(root.GetProperty("approved").GetBoolean());
        Assert.False(root.GetProperty("activatable").GetBoolean());
        Assert.False(root.GetProperty("sealedInDatabase").GetBoolean());
        Assert.Equal("NOT APPROVED", root.GetProperty("status").GetString());
        var validation = root.GetProperty("validation");
        Assert.Equal(0, validation.GetProperty("setIssues").GetArrayLength());
        Assert.Equal(0, validation.GetProperty("primaryRoleErrors").GetArrayLength());
        Assert.Equal(0, validation.GetProperty("relationsOnlyTheSetStates").GetInt32());
        Assert.True(validation.GetProperty("everyValueIsATenth").GetBoolean());
        Assert.True(validation.GetProperty("parentRowsKept").GetBoolean());
        Assert.NotEqual(root.GetProperty("parentHash").GetString(), root.GetProperty("contentHash").GetString());
        Assert.Equal(root.GetProperty("changedRelations").GetInt32(), root.GetProperty("provenance").GetArrayLength());
        foreach (var p in root.GetProperty("provenance").EnumerateArray())
        {
            Assert.Contains(p.GetProperty("foundation").GetString(), ProposalRules.EligibleFoundations);      // only a sufficiently founded relation moved
            Assert.True(p.GetProperty("references").GetArrayLength() > 0 || p.GetProperty("ruleStatus").GetString() != nameof(RelationStatus.ProposedNew));
        }
    }

    [Fact]
    public void NoProductionCodeKnowsTheCandidateOrReadsTheProposalFiles()
    {
        var src = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src");
        var hits = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("EXPERIMENTAL-SET", StringComparison.Ordinal) || File.ReadAllText(f).Contains("COEFFICIENTS-V1", StringComparison.Ordinal)).ToList();
        Assert.Empty(hits);
    }
}
