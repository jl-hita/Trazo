using System.Security.Cryptography;

namespace Trazo.Infrastructure.Seeding;

/// <summary>Validation shared by every way an exercise image can enter the catalog (seed, upload, transfer).</summary>
public static class ExerciseImageRules
{
    public const int MaximumBytes = 1024 * 1024;
    public const int MaximumSlot = 3;

    /// <summary>Detects the format from the file signature; the declared content type is never trusted.</summary>
    /// <summary>
    /// Only the accepted formats are shown to users. A row in any other one is a leftover of the generated schematic figures,
    /// which were withdrawn for being anatomically wrong (docs/exercise-images.md); it stays stored and is not served.
    /// </summary>
    public const string ServedCondition = "content_type IN ('image/webp', 'image/png', 'image/jpeg')";

    /// <summary>Images RepDB publishes in its free tier.</summary>
    public const string RepDbSource = "repdb-free";

    /// <summary>Everkinetic drawings, taken from Wikimedia Commons under CC BY-SA 3.0.</summary>
    public const string EverkineticSource = "everkinetic-cc-by-sa";

    /// <summary>The credit that the licence of an image asks to be shown with it, or null when it asks for none.</summary>
    public static string? Attribution(string source) => source switch
    {
        RepDbSource => "Exercise data by RepDB (repdb.co)",
        EverkineticSource => "Illustration by Everkinetic (db.everkinetic.com), adapted, CC BY-SA 3.0 (creativecommons.org/licenses/by-sa/3.0)",
        _ => null
    };

    public static bool TryDetectContentType(ReadOnlySpan<byte> data, out string contentType)
    {
        contentType = "";
        if (data.Length < 12) return false;
        if (data[..4].SequenceEqual("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8)) contentType = "image/webp";
        else if (data[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) contentType = "image/png";
        else if (data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF) contentType = "image/jpeg";
        return contentType.Length > 0;
    }

    public static string Sha256(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    public static string Extension(string contentType) => contentType switch
    {
        "image/webp" => "webp",
        "image/png" => "png",
        "image/jpeg" => "jpg",
        _ => throw new InvalidDataException($"Unsupported image type '{contentType}'.")
    };
}
