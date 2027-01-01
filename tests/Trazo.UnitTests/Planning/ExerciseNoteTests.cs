using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace Trazo.UnitTests.Planning;

public sealed class ExerciseNoteApiTests() : PlansApiBase(enforced: false)
{
    [Fact]
    public async Task ANoteIsKeptPerExercise_ExportedAndRemovedWhenEmptied()
    {
        var client = ClientFor(await AddUserAsync("notes@example.com"));
        var other = ClientFor(await AddUserAsync("notes-other@example.com"));

        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/v1/exercise-notes/bench-press", new { text = " Bench at 3 " })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/v1/exercise-notes/bench-press", new { text = "Wider grip" })).StatusCode);

        var notes = await JsonAsync(await client.GetAsync("/api/v1/exercise-notes"));
        Assert.Equal(1, notes.GetArrayLength());
        Assert.Equal("Wider grip", notes[0].GetProperty("text").GetString());
        // Nobody else sees it.
        Assert.Equal(0, (await JsonAsync(await other.GetAsync("/api/v1/exercise-notes"))).GetArrayLength());
        Assert.Contains("Wider grip", await (await client.GetAsync("/api/v1/account/export")).Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/api/v1/exercise-notes/bench-press", new { text = "  " })).StatusCode);
        Assert.Equal(0, (await JsonAsync(await client.GetAsync("/api/v1/exercise-notes"))).GetArrayLength());
    }

    [Fact]
    public async Task UnknownExercisesAndLongTextsAreRefused()
    {
        var client = ClientFor(await AddUserAsync("notes-wrong@example.com"));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/exercise-notes/no-such-exercise", new { text = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/exercise-notes/bench-press", new { text = new string('a', 201) })).StatusCode);
    }
}
