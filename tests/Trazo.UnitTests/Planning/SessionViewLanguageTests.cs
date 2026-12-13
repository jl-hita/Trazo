using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>INC-095: one session read on its own says the same names and load modes as the week it belongs to.</summary>
public sealed class SessionViewLanguageTests() : PlansApiBase(enforced: false)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ASessionReadOnItsOwnSaysWhatTheWeekSays(bool logged)
    {
        var client = ClientFor(await AddUserAsync($"session-language-{logged}@example.com"));
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/upper-lower-5", new { });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
        var session = week.GetProperty("sessions")[0];
        var id = session.GetProperty("id").GetString();
        if (logged)
        {
            var response = await client.PostAsJsonAsync($"/api/v1/plans/current/sessions/{id}/log",
                new { outcome = "Completed", recovery = "Good", sets = CompleteSets(session, 40m, 8) });
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
            session = week.GetProperty("sessions").EnumerateArray().First(s => s.GetProperty("id").GetString() == id);
        }

        // Every session of the week, so that exercises with and without an external load are among them.
        foreach (var listed in week.GetProperty("sessions").EnumerateArray())
        {
            var alone = await JsonAsync(await client.GetAsync($"/api/v1/plans/sessions/{listed.GetProperty("id").GetString()}"));
            Assert.Equal(Said(listed), Said(alone));
        }
    }

    private static List<string> Said(JsonElement session) => session.GetProperty("exercises").EnumerateArray()
        .Select(e => $"{e.GetProperty("name").GetString()} [{e.GetProperty("loadMode").GetString()}]")
        .Prepend(session.GetProperty("title").GetString()!).ToList();
}
