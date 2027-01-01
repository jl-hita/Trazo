using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Trazo.Infrastructure.Planning;

namespace Trazo.Api.Endpoints;

/// <summary>Import of the workout history of another app (docs/history-import.md). Free: it is the person's own history.</summary>
public static class HistoryImportEndpoints
{
    /// <summary>Largest file accepted once unpacked: about 100.000 sets.</summary>
    private const int MaxFileBytes = 12 * 1024 * 1024;

    /// <param name="Content">The CSV file, gzip-compressed and in base64: several years of history do not fit the request limit otherwise.</param>
    /// <param name="Pounds">Unit of a Strong file that does not say it.</param>
    public sealed record ImportRequest(string? Content, bool Pounds = false, IReadOnlyList<ImportChoice>? Exercises = null);

    public static IEndpointRouteBuilder MapHistoryImportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/history-import").WithTags("History import").RequireAuthorization()
            .RequireRateLimiting(PlansEndpoints.RateLimitPolicy);
        group.MapGet("", SummaryAsync).WithName("GetImportedHistory").Produces<ImportedSummary>();
        group.MapPost("/preview", PreviewAsync).WithName("PreviewHistoryImport")
            .WithSummary("What a Strong or Hevy export holds and how its exercises match the catalog. Nothing is saved.")
            .Produces<ImportPreview>().ProducesValidationProblem();
        group.MapPost("", ImportAsync).WithName("ImportHistory")
            .WithSummary("Saves the history. Workouts already imported are skipped.").Produces<ImportResult>().ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
        group.MapDelete("", DeleteAsync).WithName("DeleteImportedHistory").WithSummary("Removes everything imported.")
            .Produces(StatusCodes.Status204NoContent);
        return endpoints;
    }

    private static Guid? User(ClaimsPrincipal principal) => SubscriptionEndpoints.UserId(principal);

    private static async Task<IResult> SummaryAsync(ClaimsPrincipal principal, HistoryImportService imports, CancellationToken ct) =>
        User(principal) is { } userId ? Results.Ok(await imports.SummaryAsync(userId, ct)) : Results.Unauthorized();

    private static async Task<IResult> PreviewAsync(ImportRequest request, ClaimsPrincipal principal, HistoryImportService imports, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        if (await UnpackAsync(request.Content, ct) is not { } text || await imports.PreviewAsync(userId, text, request.Pounds, ct) is not { } preview)
            return Unreadable();
        return Results.Ok(preview);
    }

    private static async Task<IResult> ImportAsync(ImportRequest request, ClaimsPrincipal principal, HistoryImportService imports, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        if (await UnpackAsync(request.Content, ct) is not { } text) return Unreadable();
        try
        {
            var result = await imports.ImportAsync(userId, text, request.Pounds, request.Exercises ?? [], ct);
            return result is null ? Unreadable() : Results.Ok(result);
        }
        catch (ArgumentException)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["exercises"] = ["Unknown exercise."] });
        }
        catch (DbUpdateException)
        {
            // The same file being imported twice at once: the other request won.
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "import_in_progress");
        }
    }

    private static async Task<IResult> DeleteAsync(ClaimsPrincipal principal, HistoryImportService imports, CancellationToken ct)
    {
        if (User(principal) is not { } userId) return Results.Unauthorized();
        await imports.DeleteAsync(userId, ct);
        return Results.NoContent();
    }

    private static IResult Unreadable() =>
        Results.ValidationProblem(new Dictionary<string, string[]> { ["content"] = ["Not a Strong or Hevy workout export."] });

    private static async Task<string?> UnpackAsync(string? content, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(content)) return null;
        try
        {
            using var zip = new GZipStream(new MemoryStream(Convert.FromBase64String(content)), CompressionMode.Decompress);
            using var plain = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await zip.ReadAsync(buffer, ct)) > 0)
            {
                if (plain.Length + read > MaxFileBytes) return null;
                plain.Write(buffer, 0, read);
            }
            return Encoding.UTF8.GetString(plain.GetBuffer(), 0, (int)plain.Length);
        }
        catch (Exception e) when (e is FormatException or InvalidDataException)
        {
            return null;
        }
    }
}
