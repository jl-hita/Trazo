using System.Text.RegularExpressions;
using Trazo.Application.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F9 preparation: what has to hold so that activating a priority model and a selection rule can never move the muscle model. These tests describe the
/// rules and the one-way dependency; they do not activate anything and no production code is changed by them.
/// </summary>
public sealed class F9IndependenceTests
{
    private static IReadOnlyList<string> Codes(IEnumerable<ConfigIssue> issues) => issues.Select(i => i.Code).Distinct().Order(StringComparer.Ordinal).ToList();

    private static readonly IReadOnlySet<int> Sets = new HashSet<int> { 1, 2 };
    private static readonly IReadOnlySet<int> Models = new HashSet<int> { 0, 1 };
    private static readonly IReadOnlySet<int> Rules = new HashSet<int> { 0, 1 };
    private static readonly EngineConfigManifest Legacy = EngineConfigManifest.Legacy("0.42.0");

    /// <summary>What F9 would publish: same contribution set as the configuration in force, a new priority model and a new selection rule.</summary>
    private static readonly EngineConfigManifest F9 = Legacy with { ConfigId = 2, PriorityModel = 1, SelectionRule = 1, ParentConfigId = 1, ChangeKind = "priorities" };

    private static ActivationRecord Line(long id, string name, int config, string at, bool shadow = false) => new(id, name, config, "global", DateTimeOffset.Parse(at), shadow);

    [Fact]
    public void TheF9ManifestChangesPriorityAndRuleAndKeepsTheContributionSetOfItsParent()
    {
        Assert.Equal(Legacy.ContributionSet, F9.ContributionSet);
        Assert.NotEqual(Legacy.PriorityModel, F9.PriorityModel);
        Assert.NotEqual(Legacy.SelectionRule, F9.SelectionRule);
        Assert.Empty(EngineConfigValidator.Manifest(F9, F9.Hash(), Sets, Models, Rules, Legacy));
        Assert.NotEqual(Legacy.Hash(), F9.Hash());
    }

    [Fact]
    public void ChangingOnlyTheRuleOrOnlyTheModelNeverTouchesTheContributionSet()
    {
        foreach (var child in new[] { Legacy with { ConfigId = 2, SelectionRule = 1, ParentConfigId = 1, ChangeKind = "selection" }, Legacy with { ConfigId = 2, PriorityModel = 1, ParentConfigId = 1, ChangeKind = "priorities" } })
        {
            Assert.Empty(EngineConfigValidator.Manifest(child, child.Hash(), Sets, Models, Rules, Legacy));
            Assert.Equal(Legacy.ContributionSet, child.ContributionSet);
        }
    }

    [Fact]
    public void AnF9ManifestThatAlsoChangesTheContributionSetIsRefusedWhateverItsKindSays()
    {
        foreach (var kind in new[] { "priorities", "selection", "coefficients" })
        {
            var both = F9 with { ContributionSet = 2, ChangeKind = kind };
            Assert.Contains("V-E05", Codes(EngineConfigValidator.Manifest(both, both.Hash(), Sets, Models, Rules, Legacy)));
        }
    }

    [Fact]
    public void AnActivationThatMovesTheContributionSetIsOnlyAcceptedForACoefficientsConfiguration()
    {
        var sets = new Dictionary<int, int> { [1] = 1, [2] = 1, [3] = 2, [4] = 2 };
        var kinds = new Dictionary<int, string> { [1] = "legacy", [2] = "priorities", [3] = "priorities", [4] = "coefficients" };
        var known = new HashSet<int> { 1, 2, 3, 4 };
        var log = new[] { Line(1, "a1", 1, "2026-12-20T10:00:00Z"), Line(2, "a2", 2, "2026-12-21T10:00:00Z") };

        // priorities keep the set: fine
        Assert.Empty(EngineConfigValidator.ActivationLog(log, null, known, EngineConfigPolicy.Unrestricted, kinds, sets));
        // a "priorities" configuration that points at another set: refused even if somebody wrote its manifest that way
        Assert.Contains("V-E12", Codes(EngineConfigValidator.ActivationLog([log[0], log[1], Line(3, "a3", 3, "2026-12-22T10:00:00Z")], null, known, EngineConfigPolicy.Unrestricted, kinds, sets)));
        // a coefficients configuration is the only step that may move it
        Assert.Empty(EngineConfigValidator.ActivationLog([log[0], log[1], Line(3, "a3", 4, "2026-12-22T10:00:00Z")], null, known, EngineConfigPolicy.Unrestricted, kinds, sets));
    }

    [Fact]
    public void AShadowLineNeverCountsAsAStepOfTheContributionSet()
    {
        var sets = new Dictionary<int, int> { [1] = 1, [3] = 2 };
        var kinds = new Dictionary<int, string> { [1] = "legacy", [3] = "priorities" };
        var log = new[] { Line(1, "a1", 1, "2026-12-20T10:00:00Z"), Line(2, "a2", 3, "2026-12-21T10:00:00Z", shadow: true) };
        Assert.DoesNotContain("V-E12", Codes(EngineConfigValidator.ActivationLog(log, null, new HashSet<int> { 1, 3 }, EngineConfigPolicy.Unrestricted, kinds, sets)));
    }

    [Fact]
    public void ARollbackToTheParentIsALineThatKeepsTheContributionSet()
    {
        var sets = new Dictionary<int, int> { [1] = 1, [2] = 1 };
        var kinds = new Dictionary<int, string> { [1] = "legacy", [2] = "priorities" };
        var log = new[] { Line(1, "a1", 1, "2026-12-20T10:00:00Z"), Line(2, "a2", 2, "2026-12-21T10:00:00Z"), Line(3, "a3", 1, "2026-12-22T10:00:00Z") };
        Assert.Empty(EngineConfigValidator.ActivationLog(log, null, new HashSet<int> { 1, 2 }, EngineConfigPolicy.Unrestricted, kinds, sets));
        // and the log is still append-only: the rollback does not rewrite the activation it undoes
        Assert.Empty(EngineConfigValidator.ActivationLog(log, log.Take(2).ToList(), new HashSet<int> { 1, 2 }, EngineConfigPolicy.Unrestricted, kinds, sets));
        Assert.Contains("V-E10", Codes(EngineConfigValidator.ActivationLog(log.Skip(2).ToList(), log.Take(2).ToList(), new HashSet<int> { 1, 2 }, EngineConfigPolicy.Unrestricted, kinds, sets)));
    }

    [Fact]
    public void TheStageGateStillRefusesAnythingButTheLegacyConfiguration()
    {
        var kinds = new Dictionary<int, string> { [1] = "legacy", [2] = "priorities" };
        Assert.Contains("V-E11", Codes(EngineConfigValidator.ActivationLog([Line(1, "a1", 2, "2026-12-21T10:00:00Z")], null, new HashSet<int> { 1, 2 }, EngineConfigPolicy.F3, kinds)));
    }

    [Fact]
    public void TheContributionProviderDoesNotDependOnThePriorityModel()
    {
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> exercises = new Dictionary<string, IReadOnlyDictionary<string, decimal>>
        {
            ["squat"] = new Dictionary<string, decimal> { ["Quadriceps"] = 1m, ["Glutes"] = 0.5m }, ["curl"] = new Dictionary<string, decimal> { ["Biceps"] = 1m }
        };
        var set = new ContributionSetContent(exercises);
        var modelA = new PriorityModelContent(new Dictionary<string, int> { ["squat"] = 90, ["curl"] = 70 }, new Dictionary<string, string>());
        var modelB = new PriorityModelContent(new Dictionary<string, int> { ["squat"] = 44, ["curl"] = 96 }, new Dictionary<string, string>());
        var a = new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(modelA));
        var b = new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(modelB));
        foreach (var id in exercises.Keys)
        {
            Assert.Equal(a.Contributions.Contributions(id, new Dictionary<string, decimal>()), b.Contributions.Contributions(id, new Dictionary<string, decimal>()));
            Assert.NotEqual(a.Priorities.LegacyPriority(id, 0), b.Priorities.LegacyPriority(id, 0));
        }
        Assert.Equal(set.Hash(), new ContributionSetContent(exercises).Hash());
    }

    // ---- the one-way dependency: priorities are validated AGAINST the contribution set in force, and never move it

    private static ContributionSetContent InForce() =>
        new(PriorityCandidateFixture.Catalog.ToDictionary(i => i.Id, i => (IReadOnlyDictionary<string, decimal>)i.MuscleContributions.ToDictionary(c => c.Key, c => c.Value), StringComparer.Ordinal));

    private static IReadOnlyList<(string, string)> PrimaryPairs(ContributionSetContent set) =>
        set.Exercises.SelectMany(e => e.Value.Where(v => v.Value == 1m).Select(v => (e.Key, v.Key))).ToList();

    [Fact]
    public void TheCandidateSetIsCompatibleWithTheContributionSetInForceAndReadsOnlyItsPrimaryPairs()
    {
        var set = InForce();
        var catalog = PriorityCandidateFixture.Catalog;
        Assert.Empty(PriorityCandidateValidator.Validate(PriorityCandidateFixture.Set, PrimaryPairs(set), catalog.Select(i => i.Id).ToList(), PriorityCandidateFixture.PatternOf));
    }

    [Fact]
    public void ChangingACoefficientMakesTheCandidateInvalidInsteadOfSilentlyFollowingIt()
    {
        var set = InForce();
        var catalog = PriorityCandidateFixture.Catalog;
        var (exercise, group) = PrimaryPairs(set).First();
        var changed = new ContributionSetContent(set.Exercises.ToDictionary(e => e.Key, e => e.Key == exercise
            ? (IReadOnlyDictionary<string, decimal>)e.Value.ToDictionary(v => v.Key, v => v.Key == group ? 0.5m : v.Value) : e.Value, StringComparer.Ordinal));
        var problems = PriorityCandidateValidator.Validate(PriorityCandidateFixture.Set, PrimaryPairs(changed), catalog.Select(i => i.Id).ToList(), PriorityCandidateFixture.PatternOf);
        Assert.Contains(problems, p => p.Contains(exercise, StringComparison.Ordinal) && p.Contains(group, StringComparison.Ordinal));
        Assert.NotEqual(set.Hash(), changed.Hash());
    }

    [Fact]
    public void TheCandidateIdentityAndHashArePinned()
    {
        Assert.Equal("f5.7-candidate-1", PriorityCandidateRules.RuleVersion);
        Assert.Equal("priority-candidate-f5.7-1", PriorityCandidateSet.SetId);
        // The set of the whole current catalog (155 exercises). Its hash before D-38 was 8c28ff0e2c68f7dac8a2a776a9470546aef68c030166942f0f3ec45e4318a1c3; the
        // hash 2d3079ad… belongs to the set of the 152 exercises that existed before the two D-35 additions, which is what the historical D-35 report used.
        Assert.Equal("98e588ae6e09fdaf21efeeaea4cfe4d3085273a760d32681ac562332ecd40bca", PriorityCandidateFixture.Set.Hash());
        Assert.Equal((205, 612), (PriorityCandidateFixture.Set.Hypertrophy.Count, PriorityCandidateFixture.Set.Lifts.Count));
        Assert.DoesNotContain("coefficient", PriorityCandidateFixture.Set.ToCanonicalText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OnlyThePublisherWritesTheFiveTablesOfTheConfiguration()
    {
        var root = Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src");
        var sep = Path.DirectorySeparatorChar;
        var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}") && !f.Contains($"{sep}Migrations{sep}")).ToList();
        var writers = files.Where(f => Regex.IsMatch(File.ReadAllText(f),
                @"\b(EngineContributionSets|EnginePriorityModels|EngineSelectionRules|EngineConfigs|EngineActivations)\.(Add|AddRange|AddAsync|Remove|Update)\b|INSERT\s+INTO\s+engine_|UPDATE\s+engine_|DELETE\s+FROM\s+engine_"))
            .Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        // Pinned, so a new writer needs a reason written here. The publisher writes the legacy configuration (at start-up, from the catalog); since F9.3 the operations
        // (a console command run by a person: publish, activate, roll back) are the only other writer, and they are tested for what they refuse.
        // The catalog addition (partial class of the operations, same lock, same gate on who may write) writes the set, the model and the manifest it adds; it never writes the activation log.
        // The audit pseudonym migration converts legacy ids in the notes and activation lines once, in its own transaction (EngineAuditActorBackfill, tested on PostgreSQL).
        Assert.Equal(["EngineAuditActorBackfill.cs", "EngineConfigOperations.CatalogAddition.cs", "EngineConfigOperations.cs", "EngineConfigPublisher.cs"], writers);
    }
}
