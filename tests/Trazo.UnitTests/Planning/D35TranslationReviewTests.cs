using System.Text.Json;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>
/// D-38 review of the translations added by D-35 for two exercises. The tests check structure and a few concrete mistakes found
/// in the review; they do not and cannot certify that the text is natural for a native speaker.
/// </summary>
public sealed class D35TranslationReviewTests
{
    private const string Pullover = "dumbbell-pullover";
    private const string Seated = "seated-dumbbell-overhead-tricep-extension";

    private static readonly string SeedsDirectory = FindSeedsDirectory();

    private static string FindSeedsDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !Directory.Exists(Path.Combine(directory.FullName, "src", "Trazo.Infrastructure", "Seeds")))
            directory = directory.Parent;
        return Path.Combine(directory!.FullName, "src", "Trazo.Infrastructure", "Seeds");
    }

    private sealed record Text(string Name, string Description, string[] Instructions, string[] Tips)
    {
        public IEnumerable<string> All() => new[] { Name, Description }.Concat(Instructions).Concat(Tips);
    }

    private static Text Read(JsonElement e) => new(
        e.GetProperty("name").GetString()!,
        e.GetProperty("description").GetString()!,
        e.GetProperty("instructions").EnumerateArray().Select(x => x.GetString()!).ToArray(),
        e.GetProperty("tips").EnumerateArray().Select(x => x.GetString()!).ToArray());

    private static Dictionary<string, Dictionary<string, Text>> Translations()
    {
        var result = new Dictionary<string, Dictionary<string, Text>>();
        foreach (var file in Directory.GetFiles(Path.Combine(SeedsDirectory, "translations"), "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            result[Path.GetFileNameWithoutExtension(file)] = doc.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => Read(p.Value), StringComparer.Ordinal);
        }
        return result;
    }

    private static (int Instructions, int Tips) SpanishShape(string id)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(SeedsDirectory, "exercise-catalog.json")));
        var entry = doc.RootElement.EnumerateArray().Single(x => x.GetProperty("id").GetString() == id);
        return (entry.GetProperty("instructionsEs").GetArrayLength(), entry.GetProperty("tipsEs").GetArrayLength());
    }

    [Fact]
    public void BothExercisesAreTranslatedIntoEveryLanguageWithTheShapeOfTheSpanishSource()
    {
        var all = Translations();
        Assert.Equal(28, all.Count);
        foreach (var id in new[] { Pullover, Seated })
        {
            var (instructions, tips) = SpanishShape(id);
            Assert.Equal((4, 2), (instructions, tips));
            foreach (var (language, entries) in all)
            {
                Assert.True(entries.ContainsKey(id), $"{language} lacks {id}");
                var t = entries[id];
                Assert.All(t.All(), s => Assert.False(string.IsNullOrWhiteSpace(s), $"{language}/{id} has an empty text"));
                Assert.Equal(instructions, t.Instructions.Length);
                Assert.Equal(tips, t.Tips.Length);
            }
        }
    }

    [Fact]
    public void NoTextRepeatsInsideAnExerciseOrCrossesToTheOther()
    {
        foreach (var (language, entries) in Translations())
        {
            var pullover = entries[Pullover];
            var seated = entries[Seated];
            foreach (var t in new[] { pullover, seated })
                Assert.Equal(t.All().Count(), t.All().Distinct(StringComparer.Ordinal).Count());
            // "Repeat." is the one step that is allowed to be identical in both exercises; nothing else is.
            var shared = pullover.All().Intersect(seated.All(), StringComparer.Ordinal).ToList();
            Assert.True(shared.Count <= 1 && shared.All(s => s == pullover.Instructions[3]), $"{language} shares {string.Join(" | ", shared)}");
            Assert.NotEqual(pullover.Name, seated.Name);
            Assert.NotEqual(pullover.Instructions[0], seated.Instructions[0]);
            Assert.NotEqual(pullover.Description, seated.Description);
        }
    }

    [Fact]
    public void NeitherNameIsUsedByAnyOtherExerciseOfTheSameLanguage()
    {
        foreach (var (language, entries) in Translations())
            foreach (var id in new[] { Pullover, Seated })
                Assert.DoesNotContain(entries, e => e.Key != id && string.Equals(e.Value.Name, entries[id].Name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Mistakes found in the D-38 review, kept so that they cannot come back. Each fragment is wrong in the stated language.</summary>
    [Theory]
    [InlineData("pt", "Deita-te")]
    [InlineData("pt", "Senta-te")]
    [InlineData("pt", "Pára ")]
    [InlineData("nb", "huskevekt")]
    [InlineData("gl", "mancuerna")]
    [InlineData("eu", "pisu bati")]
    [InlineData("eu", "Esertzen")]
    [InlineData("ru", "С слегка")]
    [InlineData("ru", "Пуловер")]
    [InlineData("ru", "Ляг на")]
    [InlineData("el", "πλατύς")]
    [InlineData("el", "Πουλόβερ")]
    [InlineData("cs", "natažená")]
    [InlineData("sr", "Pulover")]
    [InlineData("sl", "Pulover")]
    [InlineData("tr", "Dumbbell Pullover")]
    [InlineData("mk", "потпирач")]
    public void TheMistakesFoundInTheReviewDoNotComeBack(string language, string fragment)
    {
        var entries = Translations()[language];
        foreach (var id in new[] { Pullover, Seated })
            Assert.DoesNotContain(fragment, string.Join("\n", entries[id].All()), StringComparison.Ordinal);
    }

    /// <summary>The two exercises must use the word the rest of each language uses for the dumbbell.</summary>
    [Theory]
    [InlineData("gl", "mancorna")]
    [InlineData("nb", "manual")]
    [InlineData("eu", "mankuerna")]
    [InlineData("pt", "halter")]
    [InlineData("tr", "dambıl")]
    public void TheDumbbellIsCalledWhatTheRestOfTheLanguageCallsIt(string language, string word)
    {
        var entries = Translations()[language];
        foreach (var id in new[] { Pullover, Seated })
            Assert.Contains(word, string.Join("\n", entries[id].All()), StringComparison.OrdinalIgnoreCase);
    }
}
