using Microsoft.EntityFrameworkCore;
using Trazo.Application.EngineConfig;
using Trazo.Application.Planning;
using Trazo.Domain.Engine;
using Trazo.UnitTests.EngineConfig.F9;
using Xunit;

namespace Trazo.UnitTests.EngineConfig;

/// <summary>
/// F10: history is read with the configuration it was made under. A configuration published or activated later (here a synthetic contribution set 2 that halves the chest of
/// the bench press) must not change what an earlier record says, a record with no configuration is never given today's, and a configuration that cannot be applied fails
/// loudly. Every test runs on a disposable database.
/// </summary>
public sealed class F10HistoryTests : F9Base
{
    private static readonly DateTimeOffset Before = DateTimeOffset.UtcNow.AddDays(-30);

    /// <summary>Config 2 = a coefficients change over set 2, activated one hour from the start of the test clock.</summary>
    private async Task<DateTimeOffset> LaterConfigurationAsync(int engineMinMajor = 0, bool sealSet = true, bool tamperHash = false)
    {
        await LegacyReadyAsync();
        var set1 = await WithToolsAsync(async (_, _, store, _) => (await store.GetContributionSetAsync(1))!);
        var changed = set1.Exercises.ToDictionary(e => e.Key, e => e.Value);
        changed["bench-press"] = changed["bench-press"].ToDictionary(v => v.Key, v => v.Key == "Chest" ? 0.5m : v.Value);
        var set2 = new ContributionSetContent(changed);
        var engineMin = engineMinMajor == 0 ? "0.42.0" : $"{engineMinMajor}.0.0";
        var manifest = EngineConfigManifest.Legacy("0.42.0") with { ConfigId = 2, ContributionSet = sealSet ? 2 : 7, ParentConfigId = 1, ChangeKind = "coefficients", EngineMin = engineMin };
        var activatedAt = DateTimeOffset.UtcNow.AddHours(1);
        using var db = Fixture.NewContext();
        if (sealSet)
            db.EngineContributionSets.Add(new EngineContributionSet { Version = 2, ContentJson = set2.ToCanonicalJson(), ContentHash = set2.Hash(), ParentVersion = 1, Basis = "test", PublishedAt = DateTimeOffset.UtcNow });
        db.EngineConfigs.Add(new EngineConfigRow
        {
            ConfigId = 2, SchemaVersion = manifest.SchemaVersion, ContributionSet = manifest.ContributionSet, PriorityModel = 0, SelectionRule = 0, EngineMin = engineMin,
            ParentConfigId = 1, ChangeKind = "coefficients", ConfigHash = tamperHash ? new string('0', 64) : manifest.Hash(), CreatedAt = DateTimeOffset.UtcNow, AuthorRole = "test"
        });
        db.EngineActivations.Add(new EngineActivation { ActivationId = "a2", ConfigId = 2, Scope = "global", ActivatedAt = activatedAt, ActorRole = "test", Reason = "synthetic set for F10 tests" });
        await db.SaveChangesAsync();
        return activatedAt;
    }

    private Task<IMuscleContributionProvider?> ForRecordAsync(int? stamp, DateTimeOffset? date) =>
        WithToolsAsync((_, service, _, _) => service.ContributionsForRecordAsync(stamp, date));

    private static decimal Chest(IMuscleContributionProvider provider) => provider.Contributions("bench-press", new Dictionary<string, decimal>())["Chest"];

    [Fact]
    public async Task ARecordStampedWithTheLegacyConfigurationKeepsItsCoefficientsWhateverComesLater()
    {
        var activatedAt = await LaterConfigurationAsync();
        Assert.Equal(1m, Chest((await ForRecordAsync(1, Before))!));
        Assert.Equal(1m, Chest((await ForRecordAsync(1, activatedAt.AddDays(10)))!));      // the date is ignored when there is a stamp
        Assert.Equal(0.5m, Chest((await ForRecordAsync(2, Before))!));                    // and the stamp of the later one gives the later values
    }

    [Fact]
    public async Task ARecordWithNoStampIsResolvedByItsDateAndNeverByToday()
    {
        var activatedAt = await LaterConfigurationAsync();
        Assert.Equal(1m, Chest((await ForRecordAsync(null, Before))!));
        Assert.Equal(1m, Chest((await ForRecordAsync(null, activatedAt.AddMinutes(-1)))!));
        Assert.Equal(0.5m, Chest((await ForRecordAsync(null, activatedAt))!));              // a line takes effect at its own instant
        Assert.Equal(0.5m, Chest((await ForRecordAsync(null, activatedAt.AddDays(3)))!));
    }

    [Fact]
    public async Task WhatCannotBeKnownIsNullNeverAnotherConfiguration()
    {
        await LaterConfigurationAsync();
        Assert.Null(await ForRecordAsync(99, Before));          // a stamp that names no configuration
        Assert.Null(await ForRecordAsync(null, null));          // neither a stamp nor a date
        Assert.Null(await ForRecordAsync(-1, DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task AConfigurationThatCannotBeAppliedFailsExplicitly()
    {
        await LaterConfigurationAsync(sealSet: false);
        var missing = await Assert.ThrowsAsync<EngineConfigurationUnavailableException>(() => ForRecordAsync(2, Before));
        Assert.Equal(EngineConfigFailure.Missing, missing.Failure);
    }

    [Fact]
    public async Task AConfigurationThatNeedsANewerEngineFailsAsIncompatible()
    {
        await LaterConfigurationAsync(engineMinMajor: 99);
        var failure = await Assert.ThrowsAsync<EngineConfigurationUnavailableException>(() => ForRecordAsync(2, Before));
        Assert.Equal(EngineConfigFailure.Incompatible, failure.Failure);
        Assert.Equal(1m, Chest((await ForRecordAsync(1, Before))!));       // the older one is untouched by the other's failure
    }

    [Fact]
    public async Task AManifestThatDoesNotMatchItsHashFailsAsCorrupt()
    {
        await LaterConfigurationAsync(tamperHash: true);
        var failure = await Assert.ThrowsAsync<EngineConfigurationUnavailableException>(() => ForRecordAsync(2, Before));
        Assert.Equal(EngineConfigFailure.Corrupt, failure.Failure);
    }

    [Fact]
    public async Task ResolvingIsDeterministicAndReadsOnly()
    {
        await LaterConfigurationAsync();
        var logBefore = await LogAsync();
        var tables = new[] { "engine_contribution_sets", "engine_priority_models", "engine_selection_rules", "engine_configs", "engine_activations" };
        var rowsBefore = new List<int>();
        foreach (var table in tables) rowsBefore.Add(await RowCountAsync(table));
        var hashes = new HashSet<string>();
        for (var i = 0; i < 5; i++)
            hashes.Add(string.Join(",", ((await ForRecordAsync(1, Before))!).Contributions("bench-press", new Dictionary<string, decimal>()).OrderBy(c => c.Key).Select(c => $"{c.Key}={c.Value}")));
        Assert.Single(hashes);
        Assert.Equal(logBefore, await LogAsync());
        var rowsAfter = new List<int>();
        foreach (var table in tables) rowsAfter.Add(await RowCountAsync(table));
        Assert.Equal(rowsBefore, rowsAfter);
    }

    // ---- what the statistics do with it (pure part)

    private static ProgressExerciseInfo Bench(decimal chest) => new("Bench press", ["Chest"], [], new Dictionary<string, decimal> { ["Chest"] = chest });

    [Fact]
    public void TheMuscleVolumeOfAWorkoutUsesTheContributionsOfItsOwnConfigurationAndAnUnknownOneCountsForNothing()
    {
        var today = new DateOnly(2026, 12, 23);
        var oldLog = Guid.NewGuid();
        var newLog = Guid.NewGuid();
        var unknownLog = Guid.NewGuid();
        var at = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
        var rows = new List<ProgressSetRow>();
        foreach (var log in new[] { oldLog, newLog, unknownLog })
            for (var i = 1; i <= 4; i++) rows.Add(new ProgressSetRow("bench-press", log, at, 60m, 8, i));
        var now = new Dictionary<string, ProgressExerciseInfo> { ["bench-press"] = Bench(0.5m) };       // what is in force today (the later set)
        var perWorkout = new Dictionary<Guid, IReadOnlyDictionary<string, ProgressExerciseInfo>>
        {
            [oldLog] = new Dictionary<string, ProgressExerciseInfo> { ["bench-press"] = Bench(1m) },       // made under the legacy set
            [newLog] = new Dictionary<string, ProgressExerciseInfo> { ["bench-press"] = Bench(0.5m) },
            [unknownLog] = new Dictionary<string, ProgressExerciseInfo>()
        };
        decimal ChestSets(ProgressView view) => view.Muscles.Single(m => m.Muscle == "Chest").SetsByWeek.Sum();

        var withToday = ProgressCalculator.Build(rows, now, TimeZoneInfo.Utc, today, 3);                  // the old behaviour: today's coefficients for everything
        var historical = ProgressCalculator.Build(rows, now, TimeZoneInfo.Utc, today, 3, null, id => perWorkout[id]);
        Assert.Equal(3 * 4 * 0.5m, ChestSets(withToday));
        Assert.Equal(4 * 1m + 4 * 0.5m + 0m, ChestSets(historical));
        // The same workouts with a set 3 in force later give the same historical figures: only the "today" dictionary changed.
        var laterToday = new Dictionary<string, ProgressExerciseInfo> { ["bench-press"] = Bench(0.1m) };
        Assert.Equal(ChestSets(historical), ChestSets(ProgressCalculator.Build(rows, laterToday, TimeZoneInfo.Utc, today, 3, null, id => perWorkout[id])));
        // Sessions are counted whatever the volumes know.
        Assert.Equal(3, historical.Summary.TotalSessions);
    }

    [Fact]
    public void TheExerciseListShowsWhatWasDoneWithItsCatalogNameWhateverTheConfigurationAndTheVolumesStillLeaveItOut()
    {
        // The list depends on no muscle model: an exercise that the workout's configuration does not know is still listed (by name) and its progress is still drawn,
        // while its muscle volume is left out (unknown, never zero, never today's coefficients).
        var today = new DateOnly(2026, 12, 23);
        var log = Guid.NewGuid();
        var at = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
        var rows = Enumerable.Range(1, 3).Select(i => new ProgressSetRow("bench-press", log, at, 60m, 8, i)).ToList();
        var names = new Dictionary<string, ProgressExerciseInfo> { ["bench-press"] = new("Bench press", ["Chest"], [], null) };
        var view = ProgressCalculator.Build(rows, names, TimeZoneInfo.Utc, today, 3, null, _ => new Dictionary<string, ProgressExerciseInfo>());
        var exercise = Assert.Single(view.Exercises);
        Assert.Equal("Bench press", exercise.Name);
        Assert.Equal(1, exercise.Sessions);
        Assert.DoesNotContain(view.Muscles, m => m.Muscle == "Chest" && m.SetsByWeek.Sum() > 0);
    }
}
