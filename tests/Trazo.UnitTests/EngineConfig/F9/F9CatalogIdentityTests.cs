using Microsoft.EntityFrameworkCore;
using Trazo.Application.EngineConfig;
using Trazo.Infrastructure.EngineConfig;
using Xunit;

namespace Trazo.UnitTests.EngineConfig.F9;

/// <summary>
/// What identifies a catalog. The "catalogVersion" a plan stamps on an exercise is "seed version - minute of the last update": the first part is content, the second is when
/// this database happened to be seeded. The compatibility of a candidate is decided by the identity of the CONTENT (never the minute), so a re-seed at another minute does not
/// invalidate a candidate and a real change of the catalog always does.
/// </summary>
public sealed class F9CatalogIdentityTests : F9Base
{
    private static IReadOnlyDictionary<string, CatalogEntry> With(Func<string, CatalogEntry, CatalogEntry> change) =>
        F9ContentTests.CatalogOf.ToDictionary(p => p.Key, p => change(p.Key, p.Value), StringComparer.Ordinal);

    [Fact]
    public void AnyChangeOfTheContentOfARowChangesTheIdentity()
    {
        var baseline = ObjectiveCatalogIdentity.Of(F9ContentTests.CatalogOf);
        Assert.Equal(baseline, ObjectiveCatalogIdentity.Of(F9ContentTests.CatalogOf.Reverse().ToDictionary(p => p.Key, p => p.Value)));   // order of the rows is irrelevant
        foreach (var changed in new[]
        {
            With((id, e) => id == "bench-press" ? e with { SeedVersion = e.SeedVersion + 1 } : e),
            With((id, e) => id == "bench-press" ? e with { Pattern = "Hinge" } : e),
            With((id, e) => id == "bench-press" ? e with { Active = !e.Active } : e),
            With((id, e) => id == "bench-press" ? e with { SeedVersion = 0 } : e with { SeedVersion = e.SeedVersion })
                .Where(p => p.Key != "squat").ToDictionary(p => p.Key, p => p.Value),               // a row removed
            F9ContentTests.CatalogOf.Concat([new KeyValuePair<string, CatalogEntry>("new-one", new("Squat", true, 1))]).ToDictionary(p => p.Key, p => p.Value)
        })
            Assert.NotEqual(baseline, ObjectiveCatalogIdentity.Of(changed));
    }

    [Fact]
    public void ARealChangeOfTheSeedVersionInvalidatesThePublishedCandidate()
    {
        var build = F9ContentTests.Build();
        var revised = With((id, e) => id == "bench-press" ? e with { SeedVersion = e.SeedVersion + 1 } : e);
        Assert.Contains(EngineConfigValidator.ObjectivePriorities(build.Model, F9ContentTests.Contributions, revised, build.Rule), i => i.Code == "V-O05");
        Assert.Empty(EngineConfigValidator.ObjectivePriorities(build.Model, F9ContentTests.Contributions, F9ContentTests.CatalogOf, build.Rule));
    }

    [Fact]
    public async Task ASeedingAtAnotherMinuteIsProvenanceAndDoesNotInvalidateTheCandidate()
    {
        await LegacyReadyAsync();
        var published = await PublishAsync();
        Assert.True(published.Accepted);
        var before = await WithToolsAsync(async (_, _, store, _) => ObjectiveCatalogIdentity.Of(await store.CatalogEntriesAsync()));
        var stampBefore = await FirstCatalogVersionAsync();

        await ExecuteSqlAsync($"UPDATE exercise_catalog SET \"UpdatedAt\" = {DateTimeOffset.UtcNow.AddDays(40):O}");   // the whole catalog "seeded again" much later
        var after = await WithToolsAsync(async (_, _, store, _) => ObjectiveCatalogIdentity.Of(await store.CatalogEntriesAsync()));
        Assert.Equal(before, after);
        Assert.NotEqual(stampBefore, await FirstCatalogVersionAsync());                    // the provenance moved...
        Assert.StartsWith(stampBefore.Split('-')[0] + "-", await FirstCatalogVersionAsync(), StringComparison.Ordinal);   // ...the content version did not
        await WithToolsAsync(async (_, service, _, _) => { await service.VerifyConfigurationAsync(2); return 0; });       // the candidate still resolves
        Assert.True((await WithToolsAsync((o, _, _, _) => o.ValidateAsync())).Findings.All(f => !f.StartsWith("V-O05", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ARealChangeOfTheCatalogAfterPublishingMakesTheCandidateUnresolvableAndUnactivatable()
    {
        await LegacyReadyAsync();
        var hash = (await PublishAsync()).ManifestHash!;
        await ExecuteSqlAsync($"UPDATE exercise_catalog SET \"SeedVersion\" = \"SeedVersion\" + 1 WHERE exercise_id = {"bench-press"}");
        var failure = await Assert.ThrowsAsync<EngineConfigurationUnavailableException>(() => WithToolsAsync(async (_, service, _, _) => { await service.VerifyConfigurationAsync(2); return 0; }));
        Assert.Contains("catalog", failure.Message, StringComparison.OrdinalIgnoreCase);
        var report = await ActivateAsync(Request(2, hash, 1, id: "catalog-moved"));
        Assert.False(report.Accepted);
        Assert.Contains(report.Findings, f => f.StartsWith("V-X14", StringComparison.Ordinal));
        Assert.Single(await LogAsync());
    }

    [Fact]
    public async Task TwoDigestsOfTheSameCatalogSeededAtDifferentMinutesAreEqualButACatalogWithAnotherSeedVersionIsNot()
    {
        await LegacyReadyAsync();
        var raw = await GenerateRawAsync();
        await ExecuteSqlAsync($"UPDATE exercise_catalog SET \"UpdatedAt\" = {DateTimeOffset.UtcNow.AddDays(3):O}");
        var later = await GenerateRawAsync();
        Assert.NotEqual(raw, later);                                                       // the stamp does contain the minute...
        Assert.Equal(F9Json.WithoutSeedingMinute(raw), F9Json.WithoutSeedingMinute(later));   // ...which is the only thing the report forgets
        await ExecuteSqlAsync($"UPDATE exercise_catalog SET \"SeedVersion\" = \"SeedVersion\" + 1");
        Assert.NotEqual(F9Json.WithoutSeedingMinute(raw), F9Json.WithoutSeedingMinute(await GenerateRawAsync()));   // a different content version is never normalized away
    }

    private async Task<string> FirstCatalogVersionAsync() => await WithToolsAsync(async (_, _, _, db) =>
    {
        var item = await db.ExerciseCatalog.AsNoTracking().OrderBy(e => e.Id).FirstAsync();
        return $"{item.SeedVersion}-{item.UpdatedAt.UtcDateTime:yyyyMMddHHmm}";
    });

    private async Task<string> GenerateRawAsync()
    {
        var snapshot = await SnapshotAsync();
        var scenario = Sequential.SeqRunner.Battery().First();
        return await GenerateAsync(snapshot, scenario.Profile, scenario.Seed, raw: true);
    }
}
