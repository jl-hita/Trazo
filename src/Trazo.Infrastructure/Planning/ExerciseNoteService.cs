using Microsoft.EntityFrameworkCore;
using Trazo.Domain.Planning;
using Trazo.Infrastructure.Persistence;

namespace Trazo.Infrastructure.Planning;

public sealed record ExerciseNoteView(string ExerciseId, string Text, DateTimeOffset UpdatedAt);

/// <summary>The person's own notes about exercises, one per exercise.</summary>
public sealed class ExerciseNoteService(TrazoDbContext db, TimeProvider clock)
{
    public async Task<IReadOnlyList<ExerciseNoteView>> ListAsync(Guid userId, CancellationToken ct) =>
        await db.ExerciseNotes.AsNoTracking().Where(n => n.UserId == userId).OrderBy(n => n.ExerciseId)
            .Select(n => new ExerciseNoteView(n.ExerciseId, n.Text, n.UpdatedAt)).ToListAsync(ct);

    /// <summary>Writes the note; an empty text removes it.</summary>
    /// <returns>False when the exercise is not in the catalog.</returns>
    public async Task<bool> SaveAsync(Guid userId, string exerciseId, string text, CancellationToken ct)
    {
        var note = await db.ExerciseNotes.FirstOrDefaultAsync(n => n.UserId == userId && n.ExerciseId == exerciseId, ct);
        if (text.Length == 0)
        {
            if (note is not null) db.ExerciseNotes.Remove(note);
        }
        else if (note is null)
        {
            if (!await db.ExerciseCatalog.AnyAsync(e => e.Id == exerciseId, ct)) return false;
            db.ExerciseNotes.Add(new ExerciseNote { UserId = userId, ExerciseId = exerciseId, Text = text, UpdatedAt = clock.GetUtcNow() });
        }
        else
        {
            note.Text = text;
            note.UpdatedAt = clock.GetUtcNow();
        }
        await db.SaveChangesAsync(ct);
        return true;
    }
}
