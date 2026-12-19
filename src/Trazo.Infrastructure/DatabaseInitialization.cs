using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Planning;
using Trazo.Infrastructure.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Trazo.Domain.Identity;

namespace Trazo.Infrastructure;

public static class DatabaseInitialization
{
    /// <summary>
    /// Applies all pending migrations and imports the versioned first-party exercise seed
    /// before the API starts accepting requests.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TrazoDbContext>();

        await db.Database.MigrateAsync();

        // Before the exercise seed: the catalog is read as the engine has been using it, and what is published here is never rewritten.
        var published = await PublishEngineConfigurationAsync(scope.ServiceProvider);

        var seeder = scope.ServiceProvider.GetRequiredService<ExerciseCatalogSeeder>();
        await seeder.SeedAsync();
        // A new installation has no catalog before the seed: the configuration is captured from what the seed has just written.
        if (published?.Deferred == true) await PublishEngineConfigurationAsync(scope.ServiceProvider);
        await LogSeedDifferencesAsync(scope.ServiceProvider);
        await LogEngineConfigurationDriftAsync(scope.ServiceProvider);
        await scope.ServiceProvider.GetRequiredService<ExerciseImageSeeder>().SeedAsync();

        // What pain was already holding back keeps holding until the person says it is gone.
        var holds = await PainHoldBackfill.RunAsync(db);
        if (holds > 0)
            scope.ServiceProvider.GetRequiredService<ILogger<ExerciseSeedReportService>>()
                .LogWarning("Opened {Holds} pain holds for what pain was already holding back.", holds);

        // After the seed, so the catalog says which exercises are presses.
        var repaired = await ShoulderPressRepair.RunAsync(db);
        if (repaired > 0)
            scope.ServiceProvider.GetRequiredService<ILogger<ExerciseSeedReportService>>()
                .LogWarning("Shoulder press protection applied to {Sessions} pending sessions stored without it.", repaired);

        // Export the effective database catalog (including administrator edits), not just seed files.
        await scope.ServiceProvider.GetRequiredService<ExerciseCatalogArtifactExporter>().GenerateAsync();

        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var bootstrapEmail = configuration["BootstrapAdmin:Email"];
        var bootstrapPassword = configuration["BootstrapAdmin:Password"];
        if (!string.IsNullOrWhiteSpace(bootstrapEmail) || !string.IsNullOrWhiteSpace(bootstrapPassword))
        {
            if (string.IsNullOrWhiteSpace(bootstrapEmail) || string.IsNullOrWhiteSpace(bootstrapPassword) ||
                bootstrapPassword.Length < 12 || !bootstrapPassword.Any(char.IsUpper) ||
                !bootstrapPassword.Any(char.IsLower) || !bootstrapPassword.Any(char.IsDigit))
                throw new InvalidOperationException("BootstrapAdmin requires a valid email and a password of at least 12 characters containing uppercase, lowercase and a number.");

            if (!await db.Users.AnyAsync())
            {
                var now = DateTimeOffset.UtcNow;
                var user = new TrazoUser
                {
                    Id = Guid.NewGuid(),
                    Email = bootstrapEmail.Trim(),
                    NormalizedEmail = bootstrapEmail.Trim().ToUpperInvariant(),
                    DisplayName = configuration["BootstrapAdmin:DisplayName"]?.Trim() is { Length: > 1 and <= 100 } name
                        ? name : "TRAZO Administrator",
                    Role = "superadmin",
                    EmailVerifiedAt = now,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                user.PasswordHash = scope.ServiceProvider
                    .GetRequiredService<PasswordHasher<TrazoUser>>()
                    .HashPassword(user, bootstrapPassword);
                db.Users.Add(user);
                await db.SaveChangesAsync();
            }
        }
    }

    /// <summary>
    /// Publishes the legacy engine configuration. It never stops the API: if it cannot, the engine keeps the behaviour it had, which is
    /// the legacy configuration, and the error is logged.
    /// </summary>
    private static async Task<EngineConfig.EnginePublishReport?> PublishEngineConfigurationAsync(IServiceProvider services)
    {
        var logger = services.GetRequiredService<ILogger<EngineConfig.EngineConfigPublisher>>();
        try { return await services.GetRequiredService<EngineConfig.EngineConfigPublisher>().PublishLegacyAsync(); }
        catch (Exception exception)
        {
            logger.LogError(exception, "The engine configuration could not be published. The engine does not fall back to the live catalog columns: plans, statistics and /health/ready fail until it is.");
            return null;
        }
    }

    /// <summary>
    /// Says on startup when the three catalog columns (a cache of the sealed configuration) no longer match it. The engine does not read them for
    /// exercises the configuration knows, so this changes nothing it does; it says that the cache the API shows is not the configuration.
    /// </summary>
    private static async Task LogEngineConfigurationDriftAsync(IServiceProvider services)
    {
        var logger = services.GetRequiredService<ILogger<EngineConfig.EngineConfigPublisher>>();
        try
        {
            var store = services.GetRequiredService<EngineConfig.EngineConfigStore>();
            var set = await store.GetContributionSetAsync(1);
            var model = await store.GetPriorityModelAsync(0);
            if (set is null || model is null) return;
            var rows = await services.GetRequiredService<TrazoDbContext>().ExerciseCatalog.AsNoTracking()
                .Select(e => new { e.Id, e.MuscleContributions, e.SelectionPriority, e.LiftSpecificity }).ToListAsync();
            var differences = Trazo.Application.EngineConfig.EngineLegacyParity.Differences(set, model, rows.Select(r =>
                new Trazo.Application.EngineConfig.CatalogEngineFields(r.Id, r.MuscleContributions, r.SelectionPriority, r.LiftSpecificity)));
            if (differences.Count > 0)
                logger.LogWarning("The catalog columns differ from the sealed engine configuration in {Count} places (the engine uses the sealed values), for example: {First}",
                    differences.Count, string.Join("; ", differences.Take(5)));
        }
        catch (Exception exception) { logger.LogError(exception, "The catalog could not be compared with the engine configuration."); }
    }

    /// <summary>Says on startup that the catalog is not what the seed holds. It is a diagnosis: it never stops the API from starting.</summary>
    private static async Task LogSeedDifferencesAsync(IServiceProvider services)
    {
        var logger = services.GetRequiredService<ILogger<ExerciseSeedReportService>>();
        try
        {
            var report = await services.GetRequiredService<ExerciseSeedReportService>().BuildAsync();
            if (report.Differences.Count + report.MissingInDatabase.Count + report.Invalid.Count > 0)
                logger.LogWarning(
                    "Exercise catalog differs from the seed: {Engine} exercises with different planning metadata, {Other} with other differences, {Missing} missing and {Invalid} invalid. See GET /api/v1/admin/exercises/seed-report.",
                    report.Differences.Count(d => d.EngineFields.Count > 0), report.Differences.Count(d => d.EngineFields.Count == 0),
                    report.MissingInDatabase.Count, report.Invalid.Count);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The exercise catalog could not be compared with the seed.");
        }
    }
}
