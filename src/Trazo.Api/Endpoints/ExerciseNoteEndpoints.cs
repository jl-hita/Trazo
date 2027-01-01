using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Planning;

namespace Trazo.Api.Endpoints;

/// <summary>The person's own notes about exercises. Free.</summary>
public static class ExerciseNoteEndpoints
{
    public sealed record NoteRequest(string? Text);

    public static IEndpointRouteBuilder MapExerciseNoteEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/exercise-notes").WithTags("Exercise notes").RequireAuthorization()
            .RequireRateLimiting(PlansEndpoints.RateLimitPolicy);
        group.MapGet("", ListAsync).WithName("GetExerciseNotes").Produces<IReadOnlyList<ExerciseNoteView>>();
        group.MapPut("/{exerciseId}", SaveAsync).WithName("SaveExerciseNote")
            .WithSummary("Writes the note of an exercise; an empty text removes it.")
            .Produces(StatusCodes.Status204NoContent).ProducesValidationProblem().ProducesProblem(StatusCodes.Status409Conflict);
        return endpoints;
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal, ExerciseNoteService notes, CancellationToken ct) =>
        SubscriptionEndpoints.UserId(principal) is { } userId ? Results.Ok(await notes.ListAsync(userId, ct)) : Results.Unauthorized();

    private static async Task<IResult> SaveAsync(string exerciseId, NoteRequest request, ClaimsPrincipal principal, ExerciseNoteService notes, CancellationToken ct)
    {
        if (SubscriptionEndpoints.UserId(principal) is not { } userId) return Results.Unauthorized();
        var text = request.Text?.Trim() ?? "";
        if (text.Length > ExerciseNote.MaxLength) return Invalid("text", $"At most {ExerciseNote.MaxLength} characters.");
        try
        {
            return await notes.SaveAsync(userId, exerciseId, text, ct) ? Results.NoContent() : Invalid("exerciseId", "Unknown exercise.");
        }
        catch (DbUpdateException)
        {
            // Two devices wrote the first note of an exercise at once: the other one won.
            return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "note_in_progress");
        }
    }

    private static IResult Invalid(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
