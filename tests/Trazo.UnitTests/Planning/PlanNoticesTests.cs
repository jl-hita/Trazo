using Trazo.Application.Localization;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>What a generation could not do as asked reaches the person as a short notice (INC-107).</summary>
public sealed class PlanNoticesTests
{
    private static readonly string[] Codes = [TrainingPlanNotices.MovementMissing, TrainingPlanNotices.MovementUnsuited, TrainingPlanNotices.LiftPriority];

    [Fact]
    public void EveryNoticeHasASentenceTranslatedIntoEveryLanguage()
    {
        foreach (var code in Codes)
        {
            var spanish = TrainingPlanNotices.Text(code);
            Assert.NotNull(spanish);
            foreach (var language in ServerTranslations.Available)
                Assert.True(ServerTranslations.For(language).ContainsKey(spanish), $"{code} in {language}");
            Assert.NotEqual(spanish, Localizer.Translate(spanish, AppLanguage.En));
        }
        Assert.Null(TrainingPlanNotices.Text("something-newer"));
    }

    // The Serbian of the API, like that of the app and of the exercise texts, is written in the Latin alphabet.
    [Fact]
    public void SerbianIsWrittenInOneAlphabet() =>
        Assert.DoesNotContain(ServerTranslations.For(AppLanguage.Sr).Values, v => v.Any(c => c is >= '\u0400' and <= '\u04FF'));
}
