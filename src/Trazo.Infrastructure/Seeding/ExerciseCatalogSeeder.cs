using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Trazo.Application.Catalog;
using Trazo.Application.EngineConfig;
using Trazo.Domain.Training;
using Trazo.Infrastructure.Persistence;
using Trazo.Training;

namespace Trazo.Infrastructure.Seeding;

/// <summary>
/// Writes the exercise seed into the database. The seed is the baseline of the catalog and wins: every exercise it holds gets
/// its metadata, visibility and texts from it, whatever was edited before, so those exercises are changed by changing the seed.
/// Exercises and translation languages the seed does not have are left alone. Only rows that differ are written, so it is safe
/// on every startup, and it is serialized across concurrent API instances.
/// One exception: the coefficients, the priority and the lift specificity of an exercise that belongs to the engine configuration in force
/// are never rewritten, whatever the seed says. They are a cache of sealed content, and changing them would change what the engine
/// shows without changing the configuration; a seed that differs there is reported and waits for a new configuration.
/// </summary>
public sealed class ExerciseCatalogSeeder(
    TrazoDbContext db,
    ILogger<ExerciseCatalogSeeder> logger,
    IEngineFieldGuard? engineFields = null)
{
    private int translationsAdded;
    private int translationsUpdated;

    public async Task SeedAsync(CancellationToken cancellationToken = default, string? folder = null)
    {
        var seed = await ExerciseSeed.LoadAsync(folder ?? ExerciseSeed.DefaultFolder, cancellationToken);
        var problems = seed.Problems();
        if (problems.Count > 0)
            throw new InvalidDataException("Exercise catalog seed failed validation. " + string.Join(" ", problems));

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(731904221)", cancellationToken);

        var ids = seed.Entries.Select(e => e.Id).ToList();
        var rows = await db.ExerciseCatalog.Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, StringComparer.Ordinal, cancellationToken);
        var translations = (await db.ExerciseCatalogTranslations.Where(x => ids.Contains(x.ExerciseId)).ToListAsync(cancellationToken))
            .ToDictionary(x => (x.ExerciseId, x.LanguageCode));
        translationsAdded = translationsUpdated = 0;

        // Null means it cannot be known which rows are sealed: then every existing row is treated as sealed.
        var sealedIds = engineFields is null ? new HashSet<string>() : await engineFields.ProtectedExerciseIdsAsync(cancellationToken);
        bool Sealed(string id) => engineFields is not null && (sealedIds is null || sealedIds.Contains(id));

        var now = DateTimeOffset.UtcNow;
        var inserted = 0;
        var updated = 0;
        var heldBack = 0;
        foreach (var entry in seed.Entries)
        {
            var metadata = ExerciseMetadataValidator.Validate(entry.Metadata()).Metadata;
            if (!rows.TryGetValue(entry.Id, out var row))
            {
                row = new ExerciseCatalogItem
                {
                    Id = entry.Id, Source = entry.Source, NameEn = metadata.NameEn, NameEs = metadata.NameEs,
                    DescriptionEs = metadata.DescriptionEs, ForceType = metadata.ForceType, Mechanic = metadata.Mechanic,
                    Difficulty = metadata.Difficulty, BodyPart = metadata.BodyPart, MovementPattern = metadata.MovementPattern,
                    MinimumExperience = metadata.MinimumExperience, CreatedAt = now, UpdatedAt = now
                };
                Apply(row, entry, metadata);
                db.ExerciseCatalog.Add(row);
                inserted++;
            }
            else if (Sealed(entry.Id))
            {
                if (!EngineFieldsMatch(row, metadata)) heldBack++;
                if (!Matches(row, entry, metadata, ignoreEngineFields: true))
                {
                    var (contributions, priority, specificity) = (row.MuscleContributions, row.SelectionPriority, row.LiftSpecificity);
                    Apply(row, entry, metadata);
                    (row.MuscleContributions, row.SelectionPriority, row.LiftSpecificity) = (contributions, priority, specificity);
                    row.UpdatedAt = now;
                    updated++;
                }
            }
            else if (!Matches(row, entry, metadata, ignoreEngineFields: false))
            {
                Apply(row, entry, metadata);
                row.UpdatedAt = now;
                updated++;
            }

            Write(translations, entry.Id, "es", new(metadata.NameEs, metadata.DescriptionEs, metadata.InstructionsEs, metadata.TipsEs), now);
            foreach (var (language, texts) in seed.Translations)
                if (texts.TryGetValue(entry.Id, out var text)) Write(translations, entry.Id, language, text, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Exercise catalog seed applied: {SeedEntries} exercises, {Inserted} inserted, {Updated} brought back to the seed; {TranslationsAdded} translations added, {TranslationsUpdated} updated.",
            seed.Entries.Count, inserted, updated, translationsAdded, translationsUpdated);
        if (heldBack > 0)
            logger.LogWarning(
                "{Count} exercises of the seed differ from the engine configuration in force in their coefficients, priority or lift specificity. They were not changed: that needs a new configuration.",
                heldBack);
    }

    /// <summary>Whether the three columns the engine configuration governs are what the seed says.</summary>
    private static bool EngineFieldsMatch(ExerciseCatalogItem row, ExerciseMetadata m) =>
        row.LiftSpecificity == (m.LiftSpecificity ?? "") && row.SelectionPriority == m.SelectionPriority && SameContributions(row.MuscleContributions, m.MuscleContributions);

    private static bool Matches(ExerciseCatalogItem row, ExerciseSeedEntry entry, ExerciseMetadata m, bool ignoreEngineFields) =>
        row.Source == entry.Source && row.SeedVersion == entry.Version && row.IsActive == entry.IsActive &&
        row.NameEn == m.NameEn && row.NameEs == m.NameEs && row.DescriptionEs == m.DescriptionEs &&
        row.InstructionsEs.SequenceEqual(m.InstructionsEs) && row.TipsEs.SequenceEqual(m.TipsEs) &&
        row.ForceType == m.ForceType && row.Mechanic == m.Mechanic && row.Difficulty == m.Difficulty &&
        row.Equipment == m.Equipment && row.BodyPart == m.BodyPart && row.Met.Equals(m.Met) &&
        row.IsUnilateral == m.IsUnilateral && row.IsBodyweight == m.IsBodyweight && row.LoadMode == (m.LoadMode ?? TrainingLoadModes.Default(m.IsBodyweight).ToString()) &&
        row.MovementPattern == m.MovementPattern && (ignoreEngineFields || row.LiftSpecificity == (m.LiftSpecificity ?? "")) &&
        row.PrimaryMuscles.SequenceEqual(m.PrimaryMuscles) && row.SecondaryMuscles.SequenceEqual(m.SecondaryMuscles) &&
        row.MinimumExperience == m.MinimumExperience && row.SuitableGoals.SequenceEqual(m.SuitableGoals) &&
        row.RequiredEquipment.SequenceEqual(m.RequiredEquipment) && (ignoreEngineFields || row.SelectionPriority == m.SelectionPriority) &&
        row.EffectiveSecondaryMuscles.SequenceEqual(m.EffectiveSecondaryMuscles ?? []) && row.Emphasis.SequenceEqual(m.Emphasis ?? []) &&
        row.LimitationAreas.SequenceEqual(m.LimitationAreas ?? []) && row.MetadataReviewed == m.MetadataReviewed &&
        row.AllowedTechniques.SequenceEqual(m.AllowedTechniques ?? []) && (ignoreEngineFields || SameContributions(row.MuscleContributions, m.MuscleContributions)) &&
        SameFunctions(row.MuscleFunctions, m.MuscleFunctions) &&
        row.PreferredMinRepetitions == m.HypertrophyPreferredRepRange?.Min && row.PreferredMaxRepetitions == m.HypertrophyPreferredRepRange?.Max &&
        row.AllowedMinRepetitions == m.HypertrophyAllowedRepRange?.Min && row.AllowedMaxRepetitions == m.HypertrophyAllowedRepRange?.Max;

    public static bool SameContributions(IReadOnlyDictionary<string, decimal> stored, IReadOnlyDictionary<string, decimal>? expected) =>
        stored.Count == (expected?.Count ?? 0) &&
        (expected ?? new Dictionary<string, decimal>()).All(pair => stored.TryGetValue(pair.Key, out var value) && value == pair.Value);

    public static bool SameFunctions(IReadOnlyDictionary<string, string> stored, IReadOnlyDictionary<string, string>? expected) =>
        stored.Count == (expected?.Count ?? 0) &&
        (expected ?? new Dictionary<string, string>()).All(pair => stored.TryGetValue(pair.Key, out var value) && value == pair.Value);

    private static void Apply(ExerciseCatalogItem row, ExerciseSeedEntry entry, ExerciseMetadata m)
    {
        row.Source = entry.Source; row.SeedVersion = entry.Version; row.IsActive = entry.IsActive;
        row.NameEn = m.NameEn; row.NameEs = m.NameEs; row.DescriptionEs = m.DescriptionEs;
        row.InstructionsEs = m.InstructionsEs; row.TipsEs = m.TipsEs; row.ForceType = m.ForceType; row.Mechanic = m.Mechanic;
        row.Difficulty = m.Difficulty; row.Equipment = m.Equipment; row.BodyPart = m.BodyPart; row.Met = m.Met;
        row.IsUnilateral = m.IsUnilateral; row.IsBodyweight = m.IsBodyweight; row.MovementPattern = m.MovementPattern;
        row.LoadMode = m.LoadMode ?? TrainingLoadModes.Default(m.IsBodyweight).ToString();
        row.LiftSpecificity = m.LiftSpecificity ?? "";
        row.PrimaryMuscles = m.PrimaryMuscles; row.SecondaryMuscles = m.SecondaryMuscles;
        row.MinimumExperience = m.MinimumExperience; row.SuitableGoals = m.SuitableGoals;
        row.RequiredEquipment = m.RequiredEquipment; row.SelectionPriority = m.SelectionPriority;
        row.EffectiveSecondaryMuscles = m.EffectiveSecondaryMuscles ?? []; row.Emphasis = m.Emphasis ?? [];
        row.LimitationAreas = m.LimitationAreas ?? []; row.MetadataReviewed = m.MetadataReviewed;
        row.AllowedTechniques = m.AllowedTechniques ?? [];
        row.MuscleContributions = new Dictionary<string, decimal>(m.MuscleContributions ?? new Dictionary<string, decimal>());
        row.MuscleFunctions = new Dictionary<string, string>(m.MuscleFunctions ?? new Dictionary<string, string>());
        row.PreferredMinRepetitions = m.HypertrophyPreferredRepRange?.Min; row.PreferredMaxRepetitions = m.HypertrophyPreferredRepRange?.Max;
        row.AllowedMinRepetitions = m.HypertrophyAllowedRepRange?.Min; row.AllowedMaxRepetitions = m.HypertrophyAllowedRepRange?.Max;
    }

    private void Write(Dictionary<(string, string), ExerciseCatalogTranslation> stored, string id, string language, ExerciseText text, DateTimeOffset now)
    {
        if (!stored.TryGetValue((id, language), out var row))
        {
            db.ExerciseCatalogTranslations.Add(new ExerciseCatalogTranslation
            {
                ExerciseId = id, LanguageCode = language, Name = text.Name, Description = text.Description,
                Instructions = text.Instructions, Tips = text.Tips, Status = "published", UpdatedAt = now
            });
            translationsAdded++;
            return;
        }
        if (row.Name == text.Name && row.Description == text.Description && row.Status == "published" &&
            (row.Instructions ?? []).SequenceEqual(text.Instructions) && (row.Tips ?? []).SequenceEqual(text.Tips)) return;
        row.Name = text.Name; row.Description = text.Description; row.Instructions = text.Instructions; row.Tips = text.Tips;
        row.Status = "published"; row.UpdatedAt = now;
        translationsUpdated++;
    }
}
