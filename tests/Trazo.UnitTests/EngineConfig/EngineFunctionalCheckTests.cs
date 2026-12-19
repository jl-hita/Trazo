using Xunit;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.EngineConfig;
using Trazo.Infrastructure.Seeding;
using Trazo.UnitTests.Planning;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>The minimal functional check of the engine after a deployment: it passes with the real catalog and a sound configuration, fails loudly with a broken one, and is pure.</summary>
public sealed class EngineFunctionalCheckTests
{
    private static async Task<EngineContext> SealedContextAsync()
    {
        var seed = await ExerciseSeed.LoadAsync(EngineConfigTestSupport.SeedFolder());
        var (set, model, _) = EngineConfigPublisher.LegacyContent(seed.Entries);
        return new EngineContext(new SealedContributionProvider(set), new SealedPriorityProvider(model));
    }

    [Fact]
    public async Task ItPassesWithTheRealCatalogAndTheSealedLegacyConfiguration()
    {
        var report = EngineFunctionalCheck.Run(RealCatalog.Items(), await SealedContextAsync());
        Assert.True(report.Passed, string.Join(Environment.NewLine, report.Results.Where(r => !r.Passed).Select(r => $"{r.Name}: {r.Detail}")));
        Assert.True(report.Results.Count == 19);
        Assert.Contains(report.Results, r => r.Name.EndsWith(":dose"));
        Assert.Contains(report.Results, r => r.Name == "contribution-provider-covers-catalog");
        Assert.Contains(report.Results, r => r.Name == "priority-provider-covers-catalog");
    }

    [Fact]
    public void ItPassesWithTheNamedCatalogFactsModeToo()
    {
        // The same engine of 0.42.0 reached through the other provider: the check does not depend on which of the two answers.
        var report = EngineFunctionalCheck.Run(RealCatalog.Items(), EngineContext.CatalogFacts);
        Assert.True(report.Passed, string.Join("; ", report.Results.Where(r => !r.Passed).Select(r => $"{r.Name}: {r.Detail}")));
    }

    [Fact]
    public async Task ItIsDeterministic()
    {
        var context = await SealedContextAsync();
        var a = EngineFunctionalCheck.Run(RealCatalog.Items(), context);
        var b = EngineFunctionalCheck.Run(RealCatalog.Items(), context);
        Assert.Equal(a.Results.Select(r => (r.Name, r.Passed, r.Detail)), b.Results.Select(r => (r.Name, r.Passed, r.Detail)));
    }

    [Fact]
    public async Task ItFailsWhenTheConfigurationCoversOnlyPartOfTheCatalog()
    {
        var items = RealCatalog.Items();
        var inner = await SealedContextAsync();
        var half = items.Take(items.Count / 2).Select(i => i.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var partial = new EngineContext(new PartialContributions(inner.Contributions, half), inner.Priorities);
        var report = EngineFunctionalCheck.Run(items, partial);
        Assert.False(report.Passed);
        Assert.Contains(report.Results, r => r.Name == "contribution-provider-covers-catalog" && !r.Passed);
    }

    [Fact]
    public async Task ItFailsWhenAProviderThrows()
    {
        var items = RealCatalog.Items();
        var inner = await SealedContextAsync();
        var report = EngineFunctionalCheck.Run(items, new EngineContext(inner.Contributions, new ThrowingPriorities()));
        Assert.False(report.Passed);
    }

    [Fact]
    public void AnEmptyCatalogFailsInsteadOfPassingVacuously()
    {
        var report = EngineFunctionalCheck.Run([], EngineContext.CatalogFacts);
        Assert.False(report.Passed);
        Assert.Contains(report.Results, r => r.Name == "catalog-readable" && !r.Passed);
    }

    [Fact]
    public void ItIsPureAndWritesNothing()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var core = File.ReadAllText(Path.Combine(root, "src", "Trazo.Application", "EngineConfig", "EngineFunctionalCheck.cs"));
        foreach (var forbidden in new[] { "DbContext", "DateTime.UtcNow", "DateTimeOffset.UtcNow", "TimeProvider", "new Random", "Random.Shared", "File.", "HttpClient", "Console.", "ILogger", "SaveChanges", "Guid.NewGuid" })
            Assert.DoesNotContain(forbidden, core);
        var service = File.ReadAllText(Path.Combine(root, "src", "Trazo.Infrastructure", "EngineConfig", "EngineFunctionalSmokeService.cs"));
        foreach (var forbidden in new[] { "SaveChanges", ".Add(", ".Update(", ".Remove(", "ExecuteSql", "ExecuteUpdate", "ExecuteDelete", "Migrate", "Publish", "Activate" })
            Assert.DoesNotContain(forbidden, service);
        Assert.Contains("AsNoTracking()", service);
    }

    [Fact]
    public void ItIsReachedOnlyByTheCommandAndNeverByARoute()
    {
        var root = EngineConfigTestSupport.RepositoryRoot();
        var users = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("EngineFunctionalSmokeService")).Select(Path.GetFileName).Order().ToList();
        Assert.Equal(["DependencyInjection.cs", "EngineFunctionalSmokeService.cs", "Program.cs"], users);
        var program = File.ReadAllText(Path.Combine(root, "src", "Trazo.Api", "Program.cs"));
        Assert.DoesNotContain("MapGet(\"/engine", program);
        Assert.Contains("--engine-functional-smoke", program);
    }

    private sealed class PartialContributions(IMuscleContributionProvider inner, HashSet<string> known) : IMuscleContributionProvider
    {
        public bool Covers(string exerciseId) => known.Contains(exerciseId);
        public IReadOnlyDictionary<string, decimal> Contributions(string exerciseId, IReadOnlyDictionary<string, decimal> catalogValue) => inner.Contributions(exerciseId, catalogValue);
    }

    private sealed class ThrowingPriorities : IExercisePriorityProvider
    {
        public bool Covers(string exerciseId) => true;
        public int LegacyPriority(string exerciseId, int catalogValue) => throw new InvalidOperationException("boom");
        public string LiftSpecificity(string exerciseId, string catalogValue) => throw new InvalidOperationException("boom");
    }
}
