using System.Text.Json;
using System.Text.Json.Nodes;
using Trazo.Training;

namespace Trazo.Application.Planning;

/// <summary>
/// The mark of a load the user accepted from a recommendation, kept beside the engine's fields of the exercise. It holds only while
/// the exercise and its target load are the ones it was written for: a swap or any other change of the load leaves it without effect.
/// </summary>
/// <param name="ExerciseId">The exercise the load was accepted for.</param>
/// <param name="Kg">The load accepted.</param>
/// <param name="At">When it was accepted.</param>
/// <param name="Key">The data the recommendation came from, so the same one is not offered again.</param>
public sealed record AcceptedLoadMark(string ExerciseId, decimal Kg, DateTimeOffset At, string Key);

public static class AcceptedLoad
{
    private const string Field = "acceptedLoad";
    /// <summary>What <c>loadBasis</c> says of an accepted load.</summary>
    public const string Basis = "Carga que aceptaste a partir de una recomendación de TRAZO.";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>The mark of the exercise when it still describes its target load; null otherwise.</summary>
    public static AcceptedLoadMark? Read(string json, string exerciseId)
    {
        if (!json.Contains(Field, StringComparison.Ordinal)) return null;
        if (Item(JsonNode.Parse(json), exerciseId) is not { } item || item[Field] is not JsonObject stored) return null;
        var mark = stored.Deserialize<AcceptedLoadMark>(Options);
        return mark is not null && string.Equals(mark.ExerciseId, exerciseId, StringComparison.OrdinalIgnoreCase)
               && item["targetLoadKg"] is JsonValue load && load.TryGetValue<decimal>(out var kg) && kg == mark.Kg
            ? mark
            : null;
    }

    /// <summary>Writes the load as the target of the exercise, with its mark. Nothing else of the session changes. Null when it cannot.</summary>
    public static string? Write(string json, AcceptedLoadMark mark)
    {
        // The adjuster writes the load; it leaves the text alone when the load is already that one.
        if (!TrainingAdaptationPrescriptionAdjuster.TrySetLoad(json, mark.ExerciseId, mark.Kg, Basis, out var updated, out _)) updated = json;
        if (JsonNode.Parse(updated) is not JsonObject root || Item(root, mark.ExerciseId) is not { } item) return null;
        item["targetLoadKg"] = mark.Kg;
        item["loadBasis"] = Basis;
        item[Field] = JsonSerializer.SerializeToNode(mark, Options);
        return root.ToJsonString(Options);
    }

    private static JsonObject? Item(JsonNode? root, string exerciseId) =>
        (root as JsonObject)?["exercises"] is JsonArray array
            ? array.OfType<JsonObject>().FirstOrDefault(i => string.Equals((string?)i["exerciseId"], exerciseId, StringComparison.OrdinalIgnoreCase))
            : null;
}
