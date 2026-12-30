using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Trazo.Training;

// Kept in its own file because it reads the catalog's coefficients and priorities as RAW INPUT DATA to say whether two runs were given the same inputs; it
// calculates nothing with them. The configuration-provider isolation tests list this file for that reason (and only this one of the trace files).

/// <summary>
/// The fingerprint of what a run was given: the request and the catalog as received, hashed with SHA-256 over a canonical, order-insensitive form (the equipment,
/// the exclusions and the previous block's ids are sorted; the candidates are visited in ordinal id order). Equal inputs give equal fingerprints whatever order the
/// catalog came in; it says THAT the inputs match, it does not let anyone rebuild them.
/// Fields are written one by one, with no serialiser, because it runs once per observed run over the whole catalog and must not cost more than the run itself.
/// <c>TheFingerprintCoversEveryFieldOfTheRequestAndTheCandidate</c> fails when a field is added to either record without being added here.
/// </summary>
internal static class SelectionInputFingerprint
{
    public static string EquipmentKey(IEnumerable<string> equipment) =>
        string.Join('+', equipment.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim().ToLowerInvariant()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

    public static string Of(TrainingProgramGenerationRequest request, IReadOnlyCollection<TrainingExerciseCandidate> catalog)
    {
        using var hasher = new Hasher();
        hasher.Tag("request");
        hasher.Enum(request.Goal); hasher.Enum(request.Experience); hasher.Text(request.StartDate.ToString("O", CultureInfo.InvariantCulture));
        hasher.Int(request.DurationWeeks); hasher.Enums(request.TrainingDays); hasher.Int(request.MaximumSessionDurationMinutes);
        hasher.Sorted(request.AvailableEquipment); hasher.Sorted(request.ExcludedExerciseIds);
        hasher.Json(request.MuscleVolumeTargets); hasher.Bool(request.IsDeload); hasher.Enum(request.Split); hasher.Nullable(request.RotationIndex);
        hasher.Json(request.LoadReferences);
        hasher.Sorted(request.PreviousBlockExerciseIds); hasher.Bool(request.ContinuesPreviousBlock); hasher.Bool(request.ReturnsFromLighterBlock);
        hasher.Int(request.SelectionSeed); hasher.Bool(request.RulesBeforeRoles); hasher.Bool(request.RulesBeforeWeeklyVolume);
        hasher.Bool(request.KeepsWeekWithoutPulling); hasher.Bool(request.CallerWritesRest);
        hasher.Enums(request.PriorityLifts);
        // Only when set, so that the fingerprints already recorded stay what they were.
        if (request.RulesBeforeSpecificity) hasher.Tag("rules-before-specificity");
        hasher.Json(request.Sequence); hasher.Int(request.MinimumSessionDurationMinutes); hasher.Json(request.Density);

        hasher.Tag("catalog");
        var candidates = catalog.ToArray();
        Array.Sort(candidates, static (x, y) => string.CompareOrdinal(x.ExerciseId, y.ExerciseId));
        foreach (var c in candidates)
        {
            hasher.Text(c.ExerciseId); hasher.Text(c.CatalogVersion); hasher.Text(c.Name); hasher.Enum(c.MovementPattern);
            hasher.Texts(c.RequiredEquipment); hasher.Enums(c.SuitableGoals); hasher.Enum(c.MinimumExperience);
            hasher.Int(c.SelectionPriority); hasher.Bool(c.IsReviewed);
            hasher.Enums(c.PrimaryMuscleGroups); hasher.Enums(c.SecondaryMuscleGroups); hasher.Bool(c.IsOwnedByCurrentProfessional);
            hasher.Enums(c.EffectiveSecondaryMuscleGroups); hasher.Enums(c.Emphasis);
            hasher.Texts(c.LimitationAreas); hasher.Enums(c.AllowedTechniques);
            hasher.Contributions(c.MuscleContributions);
            hasher.Range(c.HypertrophyPreferredRepRange); hasher.Range(c.HypertrophyAllowedRepRange);
            hasher.Bool(c.IsUnilateral); hasher.Nullable(c.StrengthAptitude); hasher.Nullable(c.LiftSpecificity);
            hasher.Functions(c.Functions);
            // Written only when the state exists, so the fingerprint of every catalog without it is the one it always had.
            if (c.ParticipatingWithoutMagnitude is { Count: > 0 }) { hasher.Tag("pwm"); hasher.Enums(c.ParticipatingWithoutMagnitude); }
            if (c.ParticipationUnknown is { Count: > 0 }) { hasher.Tag("unk"); hasher.Enums(c.ParticipationUnknown); }
        }
        return hasher.Finish();
    }

    /// <summary>Appends typed values to a SHA-256, each prefixed by its length or a marker so that no two different inputs write the same bytes.</summary>
    private sealed class Hasher : IDisposable
    {
        private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new() { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
        private readonly IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        private readonly byte[] buffer = new byte[512];

        public void Dispose() => hash.Dispose();
        public string Finish() => Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();

        public void Tag(string tag) => Text(tag);
        public void Int(int value) { BitConverter.TryWriteBytes(buffer, value); hash.AppendData(buffer, 0, 4); }
        public void Bool(bool value) { buffer[0] = value ? (byte)1 : (byte)0; hash.AppendData(buffer, 0, 1); }
        public void Enum<T>(T value) where T : struct, System.Enum =>
            Int(System.Runtime.CompilerServices.Unsafe.SizeOf<T>() == sizeof(int) ? System.Runtime.CompilerServices.Unsafe.As<T, int>(ref value) : Convert.ToInt32(value, CultureInfo.InvariantCulture));

        public void Decimal(decimal value)
        {
            Span<int> bits = stackalloc int[4];
            decimal.GetBits(value, bits);
            for (var i = 0; i < 4; i++) Int(bits[i]);
        }
        public void Nullable<T>(T? value) where T : struct, System.Enum
        {
            Bool(value.HasValue);
            if (value.HasValue) Enum(value.Value);
        }

        public void Nullable(int? value)
        {
            Bool(value.HasValue);
            if (value.HasValue) Int(value.Value);
        }

        public void Range(TrainingRepetitionRange? value)
        {
            Bool(value is not null);
            if (value is not null) { Int(value.Min); Int(value.Max); }
        }

        public void Text(string? value)
        {
            if (value is null) { Int(-1); return; }
            var count = Encoding.UTF8.GetByteCount(value);
            Int(count);
            if (count <= buffer.Length) { var written = Encoding.UTF8.GetBytes(value, 0, value.Length, buffer, 0); hash.AppendData(buffer, 0, written); }
            else hash.AppendData(Encoding.UTF8.GetBytes(value));
        }

        public void Texts(IReadOnlyList<string>? values)
        {
            if (values is null) { Int(-1); return; }
            Int(values.Count);
            for (var i = 0; i < values.Count; i++) Text(values[i]);
        }

        public void Enums<T>(IReadOnlyList<T>? values) where T : struct, System.Enum
        {
            if (values is null) { Int(-1); return; }
            Int(values.Count);
            for (var i = 0; i < values.Count; i++) Enum(values[i]);
        }

        public void Sorted(IReadOnlyList<string>? values)
        {
            if (values is null) { Int(-1); return; }
            var copy = values.ToArray();
            Array.Sort(copy, StringComparer.Ordinal);
            Texts(copy);
        }

        /// <summary>A map keyed by an enum, visited in key order (the dictionary's own order is not part of the input).</summary>
        public void Contributions(IReadOnlyDictionary<TrainingMuscleGroup, decimal>? values)
        {
            if (values is null) { Int(-1); return; }
            Int(values.Count);
            foreach (var key in values.Keys.Order()) { Enum(key); Decimal(values[key]); }
        }

        public void Functions(IReadOnlyDictionary<TrainingMuscleFunction, TrainingFunctionRole>? values)
        {
            if (values is null) { Int(-1); return; }
            Int(values.Count);
            foreach (var key in values.Keys.Order()) { Enum(key); Enum(values[key]); }
        }

        /// <summary>For the few nested records that are rare or small: their serialised form, which is stable for a record of public properties.</summary>
        public void Json(object? value) => Text(value is null ? null : System.Text.Json.JsonSerializer.Serialize(value, value.GetType(), JsonOptions));
    }
}
