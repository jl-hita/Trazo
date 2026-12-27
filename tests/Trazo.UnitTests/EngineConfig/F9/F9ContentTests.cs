using Trazo.Application.EngineConfig;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.F9;

/// <summary>F9.1: the stored form of the objective-priority candidate: complete, deterministic, tied to the contribution set and the catalog it was classified against.</summary>
public sealed class F9ContentTests
{
    internal static readonly ContributionSetContent Contributions = new(PriorityCandidateFixture.Catalog.ToDictionary(
        i => i.Id, i => (IReadOnlyDictionary<string, decimal>)i.MuscleContributions.ToDictionary(c => c.Key, c => c.Value, StringComparer.Ordinal), StringComparer.Ordinal));

    internal static readonly PriorityModelContent Parent = new(
        PriorityCandidateFixture.Catalog.ToDictionary(i => i.Id, i => i.SelectionPriority, StringComparer.Ordinal),
        PriorityCandidateFixture.Catalog.Where(i => !string.IsNullOrEmpty(i.LiftSpecificity)).ToDictionary(i => i.Id, i => i.LiftSpecificity, StringComparer.Ordinal));

    internal static readonly IReadOnlyDictionary<string, CatalogEntry> CatalogOf = PriorityCandidateFixture.PatternOf.ToDictionary(p => p.Key, p => new CatalogEntry(p.Value, true, 0, PriorityCandidateFixture.Catalog.Single(i => i.Id == p.Key).PrimaryMuscles), StringComparer.Ordinal);

    internal static ObjectiveCandidateBuild Build() => ObjectiveCandidateBuilder.Build(Parent, Contributions, CatalogOf, TrainingProgramGenerator.EngineVersion);

    [Fact]
    public void TheCandidateBuildsValidAndWithEveryCellExplicit()
    {
        var build = Build();
        Assert.True(build.Valid, string.Join("; ", build.Issues.Select(i => i.Code + " " + i.Message)));
        var section = build.Model.Objective!;
        Assert.Equal(PriorityCandidateSet.SetId, section.SetId);
        Assert.Equal(PriorityCandidateRules.RuleVersion, section.RuleVersion);
        // Pinned: the same cells as the candidate the evaluations used (D-38), 205 hypertrophy cells and 612 lift cells; unknown is an explicit NotEvaluated, never an absent line.
        Assert.Equal("98e588ae6e09fdaf21efeeaea4cfe4d3085273a760d32681ac562332ecd40bca", section.SetHash);
        Assert.Equal((205, 612), (build.Set.Hypertrophy.Count, build.Set.Lifts.Count));
        Assert.Contains(build.Set.Hypertrophy, c => c.Tier == HypertrophyTier.NotEvaluated);
    }

    [Fact]
    public void TheModelCarriesTheParentsLegacyContentUnchangedAndItsHashIsReproducible()
    {
        var a = Build();
        var b = Build();
        Assert.Equal(a.Model.Hash(), b.Model.Hash());
        Assert.Equal(a.Rule.Hash(), b.Rule.Hash());
        Assert.Empty(EngineConfigValidator.ObjectiveModelKeepsParent(Parent, a.Model));
        Assert.NotEqual(Parent.Hash(), a.Model.Hash());
        // A model with no objective section is written exactly as it always was: nothing in it names the section, so every hash published before F9 holds.
        Assert.DoesNotContain("objectivePriorities", Parent.ToCanonicalJson());
        Assert.Contains("objectivePriorities", a.Model.ToCanonicalJson());
        Assert.Equal(Parent.Hash(), PriorityModelContent.Parse(Parent.ToCanonicalJson()).Hash());
    }

    [Fact]
    public void TheStoredFormRoundTripsAndTheCellsAreTheCanonicalTextOfTheSet()
    {
        var build = Build();
        var parsed = PriorityModelContent.Parse(build.Model.ToCanonicalJson());
        Assert.Equal(build.Model.Objective, parsed.Objective);   // a record of strings: equal by value
        Assert.Equal(build.Set.ToCanonicalText(), parsed.Objective!.Cells);
        Assert.Equal(build.Set.Hash(), parsed.Objective.ParseCells().Hash());
        Assert.Equal(build.Model.Hash(), parsed.Hash());
        var rule = SelectionRuleContent.Parse(build.Rule.ToCanonicalJson());
        Assert.Equal(build.Rule.Hash(), rule.Hash());
    }

    [Fact]
    public void ACellCarriesNoNumberExceptTheTransferFlags()
    {
        var text = Build().Model.Objective!.Cells;
        foreach (var line in text.Split('\n').Skip(2))
        {
            var f = line.Split('|');
            if (f[0] == "h") Assert.Equal(7, f.Length);
            else { Assert.Equal(8, f.Length); Assert.True(int.TryParse(f[4], out var flags) && flags is >= 0 and <= 15); }
            Assert.DoesNotContain(f, field => field.Contains('.') || field.Contains('%'));
        }
    }

    [Fact]
    public void ALineThatIsNotTheDocumentedFormatIsRefused()
    {
        var text = Build().Set.ToCanonicalText();
        Assert.Throws<FormatException>(() => PriorityCandidateText.Parse(text + "\nh|bench-press|Chest|High|DirectEvidence|Low|LONG-TRI|0.9"));
        Assert.Throws<FormatException>(() => PriorityCandidateText.Parse("nonsense"));
        Assert.Throws<ArgumentException>(() => PriorityCandidateText.Parse(text.Replace("|High|", "|Great|", StringComparison.Ordinal)));
    }

    [Fact]
    public void ATamperedCellDoesNotMatchTheHashOfTheSet()
    {
        var build = Build();
        var section = build.Model.Objective!;
        var tampered = section with { Cells = section.Cells.Replace("|High|", "|Medium|", StringComparison.Ordinal) };
        var issues = EngineConfigValidator.ObjectivePriorities(build.Model with { Objective = tampered }, Contributions, CatalogOf, build.Rule);
        Assert.Contains(issues, i => i.Code == "V-O03");
    }

    [Fact]
    public void AnotherContributionSetOrAnotherCatalogIsRefused()
    {
        var build = Build();
        var other = new ContributionSetContent(Contributions.Exercises.ToDictionary(e => e.Key, e => e.Key == "bench-press"
            ? (IReadOnlyDictionary<string, decimal>)e.Value.ToDictionary(v => v.Key, v => v.Key == "Triceps" ? 1m : v.Value) : e.Value));
        Assert.Contains(EngineConfigValidator.ObjectivePriorities(build.Model, other, CatalogOf, build.Rule), i => i.Code == "V-O04");

        var plus = CatalogOf.Concat([new KeyValuePair<string, CatalogEntry>("brand-new-exercise", new("Squat", false))]).ToDictionary(p => p.Key, p => p.Value);
        Assert.Contains(EngineConfigValidator.ObjectivePriorities(build.Model, Contributions, plus, build.Rule), i => i.Code == "V-O05");
        var activated = CatalogOf.ToDictionary(p => p.Key, p => p.Key == "bench-press" ? p.Value with { Active = false } : p.Value);
        Assert.Contains(EngineConfigValidator.ObjectivePriorities(build.Model, Contributions, activated, build.Rule), i => i.Code == "V-O05");
        var moved = CatalogOf.ToDictionary(p => p.Key, p => p.Key == "bench-press" ? p.Value with { Pattern = "Hinge" } : p.Value);
        Assert.Contains(EngineConfigValidator.ObjectivePriorities(build.Model, Contributions, moved, build.Rule), i => i.Code == "V-O05");
    }

    [Fact]
    public void ARuleThePairDoesNotAgreeOnIsRefused()
    {
        var build = Build();
        Assert.Contains(EngineConfigValidator.ObjectivePriorities(build.Model, Contributions, CatalogOf, build.Rule with { Rule = "f9-unknown" }), i => i.Code == "V-O01");
        Assert.Contains(EngineConfigValidator.ObjectivePriorities(build.Model, Contributions, CatalogOf, SelectionRuleContent.Legacy("0.42.0")), i => i.Code == "V-O01");
        Assert.Contains(EngineConfigValidator.ObjectivePriorities(Parent, Contributions, CatalogOf, build.Rule), i => i.Code == "V-O01");
        Assert.Empty(EngineConfigValidator.ObjectivePriorities(Parent, Contributions, CatalogOf, SelectionRuleContent.Legacy("0.42.0")));
        var wrongHash = build.Rule with { Parameters = build.Rule.Parameters.ToDictionary(p => p.Key, p => p.Key == "setHash" ? "0" : p.Value) };
        Assert.Contains(EngineConfigValidator.ObjectivePriorities(build.Model, Contributions, CatalogOf, wrongHash), i => i.Code == "V-O07");
    }

    [Fact]
    public void ACellMissingForAPrimaryPairIsReportedNeverReadAsZero()
    {
        var build = Build();
        var kept = build.Set.Hypertrophy.Where(c => !(c.ExerciseId == "bench-press" && c.Group == "Chest")).ToArray();
        var broken = new PriorityCandidateSet(kept, build.Set.Lifts);
        var section = build.Model.Objective! with { Cells = broken.ToCanonicalText(), SetHash = broken.Hash() };
        var rule = build.Rule with { Parameters = build.Rule.Parameters.ToDictionary(p => p.Key, p => p.Key == "setHash" ? broken.Hash() : p.Value) };
        var issues = EngineConfigValidator.ObjectivePriorities(build.Model with { Objective = section }, Contributions, CatalogOf, rule);
        Assert.Contains(issues, i => i.Code == "V-O06" && i.Message.Contains("missing hypertrophy cell bench-press/Chest", StringComparison.Ordinal));
    }

    [Fact]
    public void TheLegacyModelRowsOfTheParentCannotBeChanged()
    {
        var build = Build();
        var changed = build.Model with { LegacyPriority = build.Model.LegacyPriority.ToDictionary(p => p.Key, p => p.Key == "bench-press" ? p.Value + 1 : p.Value) };
        Assert.Contains(EngineConfigValidator.ObjectiveModelKeepsParent(Parent, changed), i => i.Code == "V-O08");
    }

    [Fact]
    public void TheF9PolicyAdmitsPrioritiesAndNeverCoefficients()
    {
        Assert.Contains("priorities", EngineConfigPolicy.F9.ChangeKinds);
        Assert.DoesNotContain("coefficients", EngineConfigPolicy.F9.ChangeKinds);
        Assert.DoesNotContain("selection", EngineConfigPolicy.F9.ChangeKinds);
        Assert.Equal(["global"], EngineConfigPolicy.F9.Scopes.ToArray());
    }
}
