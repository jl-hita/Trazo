using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Trazo.Application.Localization;
using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;
using Xunit.Abstractions;

namespace Trazo.UnitTests.Planning;

/// <summary>The programs over the real catalog: every one generates with a full gym, stays in its time and does what it says.</summary>
public sealed class ProgramLibraryTests(ITestOutputHelper output)
{
    private static readonly string[] Gym = ["barbell", "bench", "squat-rack", "dumbbell", "cable", "machine", "pull-up-bar"];

    private static MesocycleGeneration Generate(ProgramRecipe recipe, string[] equipment)
    {
        var (request, problem) = ProgramLibrary.Request(recipe, new PlanProfileInput(
            null, null, null, null, null, null, equipment, null, null, null, null, null,
            MusclePriorities: recipe.MaximumChosenMuscles > 0 ? new Dictionary<string, string> { ["Chest"] = "emphasize" } : null));
        Assert.Null(problem);
        var parsed = PlanProfileParser.Parse(request, new DateOnly(2026, 11, 30), recipe.Strategy);
        Assert.True(parsed.Succeeded, string.Join(" | ", parsed.Errors.SelectMany(e => e.Value)));
        return MesocycleGenerator.Generate(parsed.Profile!, 1, new MesocycleSlot(1, 1, "accumulation", 1, 4), RealCatalog.Candidates());
    }

    [Fact]
    public void TheLineupIsTheseTenPrograms() =>
        Assert.Equal(
            ["beginner-2", "full-body-3", "strength-3", "upper-lower-4", "upper-lower-5", "push-pull-legs-6", "muscle-focus-4",
                "advanced-hybrid-5", "low-volume-2", "intermediate-density-3", "advanced-density-3"],
            ProgramLibrary.All.Select(p => p.Id));

    [Fact]
    public void EveryProgramGenerates_InItsTime_WithItsSessions()
    {
        foreach (var recipe in ProgramLibrary.All)
        {
            var generation = Generate(recipe, Gym);
            Assert.True(generation.Succeeded, $"{recipe.Id}: {string.Join(" | ", generation.Errors)}");
            // The third week: the first two are introductory and one set short.
            var week = generation.Sessions.Where(s => s.WeekNumber == 3).ToList();
            Assert.Equal(recipe.SessionsPerWeek, week.Count);
            Assert.All(generation.Sessions, s => Assert.True(s.PlanningMinutes <= recipe.SessionMinutes, $"{recipe.Id}: {s.PlanningMinutes}"));
            var sets = TrainingStimulus.Volume(week.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)));
            output.WriteLine($"{recipe.Id}: {string.Join(", ", sets.OrderByDescending(s => s.Value).Select(s => $"{s.Key} {s.Value}"))}");
            var minimumEffectiveSets = recipe.Id == "low-volume-2" ? 2m : 4m;
            foreach (var muscle in new[] { TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Hamstrings })
                Assert.True(sets.GetValueOrDefault(muscle) >= minimumEffectiveSets,
                    $"{recipe.Id}: {muscle} {sets.GetValueOrDefault(muscle)} (minimum {minimumEffectiveSets})");
        }
    }

    [Theory]
    [InlineData("full-body-3", "dumbbell,bench,pull-up-bar,resistance-band")]
    [InlineData("upper-lower-4", "chest-press-machine,lat-pulldown-machine,seated-row-machine,leg-press-machine,leg-curl-machine,leg-extension-machine,shoulder-press-machine,cable")]
    public void ProgramsGenerateWithRealisticLimitedEquipment(string id, string equipmentCsv)
    {
        var recipe = ProgramLibrary.Find(id)!;
        var equipment = equipmentCsv.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var generation = Generate(recipe, equipment);
        Assert.True(generation.Succeeded, $"{id} [{equipmentCsv}]: {string.Join(" | ", generation.Errors)}");
        Assert.Equal(recipe.SessionsPerWeek, generation.Sessions.Count(s => s.WeekNumber == 3));
        Assert.All(generation.Sessions, s => Assert.True(s.PlanningMinutes <= recipe.SessionMinutes,
            $"{id}: {s.EstimatedDurationMinutes} minutes with {equipmentCsv}"));
    }

    [Fact]
    public void TheBeginnerProgramTrainsTheWholeBodyTwiceAWeekFurtherFromFailure()
    {
        var generation = Generate(ProgramLibrary.Find("beginner-2")!, Gym);
        Assert.True(generation.Succeeded, string.Join(" | ", generation.Errors));
        var week = generation.Sessions.Where(s => s.WeekNumber == 3).ToList();
        Assert.Equal(2, week.Count);
        Assert.All(week, s => Assert.All(PrescriptionJson.Read(s.PrescriptionJson),
            e => Assert.True(e.TargetRepetitionsInReserve >= 2m, $"{e.ExerciseId} {e.TargetRepetitionsInReserve}")));
        var volume = TrainingStimulus.Volume(week.SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)));
        foreach (var muscle in new[] { TrainingMuscleGroup.Chest, TrainingMuscleGroup.Lats, TrainingMuscleGroup.Quadriceps, TrainingMuscleGroup.Deltoids })
            Assert.True(volume.GetValueOrDefault(muscle) >= 6m, $"{muscle} {volume.GetValueOrDefault(muscle)}");
    }

    [Fact]
    public void TheStrengthProgramWorksItsMainLiftsHeavyWithoutTechniques()
    {
        var recipe = ProgramLibrary.Find("strength-3")!;
        Assert.Equal(TrainingGoal.Strength, recipe.Goal);
        var (request, problem) = ProgramLibrary.Request(recipe, new PlanProfileInput(
            "Hypertrophy", null, null, null, null, null, Gym, null, null, null, null, null));
        Assert.Null(problem);
        Assert.Equal("Strength", request.Goal);
        var generation = Generate(recipe, Gym);
        Assert.True(generation.Succeeded, string.Join(" | ", generation.Errors));
        Assert.All(generation.Sessions.Where(s => s.WeekNumber == 3), s =>
        {
            var exercises = PrescriptionJson.Read(s.PrescriptionJson).OrderBy(e => e.Order).ToList();
            Assert.True(exercises[0].MaxRepetitions <= 6, $"{exercises[0].ExerciseId} {exercises[0].MaxRepetitions}");
            Assert.True(exercises[0].RestSeconds >= 180);
            Assert.All(exercises, e => Assert.Null(e.Technique));
        });
        var (_, beginner) = ProgramLibrary.Request(recipe, new PlanProfileInput(
            null, "Beginner", null, null, null, null, Gym, null, null, null, null, null));
        Assert.Equal("experience", beginner?.Field);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void TheSpecialisationTakesOneToThreeChosenMuscles(int count, bool accepted)
    {
        var chosen = new[] { "Chest", "Biceps", "Glutes", "Calves" }.Take(count).ToDictionary(m => m, _ => "emphasize");
        // Anything that is not an emphasis is not the person's to choose in a program.
        chosen["Quadriceps"] = "maintain";
        var (request, problem) = ProgramLibrary.Request(ProgramLibrary.Find("muscle-focus-4")!, new PlanProfileInput(
            null, null, null, null, null, null, Gym, null, null, null, null, null, MusclePriorities: chosen));

        Assert.Equal(accepted, problem is null);
        if (!accepted) Assert.Equal("musclePriorities", problem!.Value.Field);
        Assert.Equal(count, request.MusclePriorities!.Count);
        Assert.DoesNotContain("Quadriceps", request.MusclePriorities.Keys);
    }

    [Fact]
    public void AnOrdinaryProgramIgnoresTheMusclesSent()
    {
        var (request, problem) = ProgramLibrary.Request(ProgramLibrary.Find("upper-lower-4")!, new PlanProfileInput(
            null, null, null, null, null, null, Gym, null, null, null, null, null,
            MusclePriorities: new Dictionary<string, string> { ["Chest"] = "emphasize" }));

        Assert.Null(problem);
        Assert.Empty(request.MusclePriorities!);
    }

    [Fact]
    public void LowVolumeProgramMaintainsEveryConfigurableMuscleAndFitsTwoSessions()
    {
        var recipe = ProgramLibrary.Find("low-volume-2")!;
        Assert.Equal(2, recipe.SessionsPerWeek);
        Assert.Equal(45, recipe.SessionMinutes);
        var (request, problem) = ProgramLibrary.Request(recipe, new PlanProfileInput(
            null, null, null, null, null, null, Gym, null, null, null, null, null));
        Assert.Null(problem);
        var parsed = PlanProfileParser.Parse(request, new DateOnly(2026, 11, 30), recipe.Strategy);
        Assert.True(parsed.Succeeded, string.Join(" | ", parsed.Errors.SelectMany(e => e.Value)));
        var priorities = parsed.Profile!.MusclePriorities!;
        Assert.Equal(TrainingMusclePriorityPlanner.Configurable.Count, priorities.Count);
        Assert.All(priorities.Values, priority => Assert.Equal(TrainingMusclePriority.Maintain, priority));
        var generation = Generate(recipe, Gym);
        Assert.True(generation.Succeeded, string.Join(" | ", generation.Errors));
        Assert.Equal(2, generation.Sessions.Count(s => s.WeekNumber == 3));
        Assert.All(generation.Sessions, s => Assert.True(s.PlanningMinutes <= 45));
    }

    [Theory]
    [InlineData(TrainingMuscleGroup.Chest)]
    [InlineData(TrainingMuscleGroup.Lats)]
    [InlineData(TrainingMuscleGroup.UpperBack)]
    [InlineData(TrainingMuscleGroup.Biceps)]
    [InlineData(TrainingMuscleGroup.Triceps)]
    [InlineData(TrainingMuscleGroup.Deltoids)]
    [InlineData(TrainingMuscleGroup.Glutes)]
    public void TheSpecialisationGivesAChosenMuscleMoreThanThePlainSplit(TrainingMuscleGroup muscle)
    {
        decimal Sets(string id, Dictionary<string, string>? chosen)
        {
            var recipe = ProgramLibrary.Find(id)!;
            var (request, _) = ProgramLibrary.Request(recipe, new PlanProfileInput(
                null, null, null, null, null, 75, Gym, null, null, null, null, null, MusclePriorities: chosen));
            var profile = PlanProfileParser.Parse(request, new DateOnly(2026, 11, 30), recipe.Strategy).Profile!;
            return Enumerable.Range(1, 4).Sum(seed => TrainingStimulus.Volume(
                MesocycleGenerator.Generate(profile, seed, new MesocycleSlot(1, 1, "accumulation", 1, 4), RealCatalog.Candidates())
                    .Sessions.Where(s => s.WeekNumber == 3).SelectMany(s => PrescriptionJson.Read(s.PrescriptionJson)))
                .GetValueOrDefault(muscle));
        }

        var focused = Sets("muscle-focus-4", new() { [muscle.ToString()] = "emphasize" });
        var plain = Sets("upper-lower-4", null);

        Assert.True(focused > plain, $"{muscle}: {focused} / {plain}");
    }

    [Fact]
    public void TheNamesAndDescriptionsAreTranslated()
    {
        foreach (var recipe in ProgramLibrary.All)
        {
            Assert.NotEqual(recipe.Name, Localizer.Translate(recipe.Name, AppLanguage.En));
            Assert.NotEqual(recipe.Description, Localizer.Translate(recipe.Description, AppLanguage.En));
        }
    }

    [Fact]
    public void NoProgramFallsBackToEnglishInAnyOtherLanguage()
    {
        var texts = ProgramLibrary.All.SelectMany(recipe => new[] { recipe.Name, recipe.Description })
            .Concat(ProgramLibrary.All.Select(recipe => PlanProfileParser.SessionMinutesMessage(recipe.MinimumSessionMinutes)))
            .Distinct().ToList();
        foreach (var language in Enum.GetValues<AppLanguage>().Where(l => l is not (AppLanguage.Es or AppLanguage.En)))
            Assert.All(texts, text => Assert.True(
                Localizer.Translate(text, language) != Localizer.Translate(text, AppLanguage.En), $"{language}: {text}"));
    }
}

public sealed class ProgramApiTests() : PlansApiBase(enforced: false)
{
    [Fact]
    public async Task ARetiredProgramIsNoLongerOffered()
    {
        var client = ClientFor(await AddUserAsync("retired-program@example.com"));
        foreach (var id in new[] { "express-hypertrophy-3", "full-body-4", "push-pull-legs-3", "chest-focus", "back-focus", "arms-shoulders-focus" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/v1/plans/programs/{id}", new { })).StatusCode);
    }

    [Fact]
    public async Task TheSpecialisationIsOfferedToAppsThatCanAskForTheMuscles()
    {
        var user = await AddUserAsync("specialisation@example.com");
        var old = await JsonAsync(await ClientFor(user).GetAsync("/api/v1/plans/programs"));
        Assert.Equal(10, old.GetArrayLength());
        Assert.DoesNotContain(old.EnumerateArray(), p => p.GetProperty("id").GetString() == "muscle-focus-4");

        var client = ClientFor(user);
        client.DefaultRequestHeaders.Add(ClientCapabilities.Header, ClientCapabilities.ProgramMusclesName);
        var list = await JsonAsync(await client.GetAsync("/api/v1/plans/programs"));
        var listed = Assert.Single(list.EnumerateArray(), p => p.GetProperty("id").GetString() == "muscle-focus-4");
        Assert.Equal(3, listed.GetProperty("maximumChosenMuscles").GetInt32());
        Assert.Equal("Strength", Assert.Single(list.EnumerateArray(),
            p => p.GetProperty("id").GetString() == "strength-3").GetProperty("goal").GetString());

        // The sheet can be read before choosing; starting cannot.
        var sheet = await client.PostAsJsonAsync("/api/v1/plans/programs/muscle-focus-4/sheet", new { });
        Assert.True(sheet.IsSuccessStatusCode, await sheet.Content.ReadAsStringAsync());
        var none = await client.PostAsJsonAsync("/api/v1/plans/programs/muscle-focus-4", new { });
        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);
        var unknown = await client.PostAsJsonAsync("/api/v1/plans/programs/muscle-focus-4",
            new { musclePriorities = new Dictionary<string, string> { ["Abdominals"] = "emphasize" } });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/muscle-focus-4",
            new { musclePriorities = new Dictionary<string, string> { ["Glutes"] = "emphasize", ["Biceps"] = "emphasize" } });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var priorities = (await JsonAsync(created)).GetProperty("musclePriorities").GetRawText();
        Assert.Contains("Glutes", priorities);
        Assert.Contains("Biceps", priorities);
    }

    [Fact]
    public async Task TheSheetSaysHowLongTheSessionsAreAndWhatNothingTrains()
    {
        var client = ClientFor(await AddUserAsync("sheet-facts@example.com"));
        var response = await client.PostAsJsonAsync(
            "/api/v1/plans/programs/full-body-3/sheet", new { availableEquipment = new[] { "barbell", "bench", "squat-rack", "dumbbell" } });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var sheet = await JsonAsync(response);

        var longest = sheet.GetProperty("longestSessionMinutes").GetInt32();
        Assert.InRange(sheet.GetProperty("shortestSessionMinutes").GetInt32(), 1, longest);
        // What the sheet shows can exceed the program's minutes by the displayed excess until the allocation limits with that duration (D-P02).
        Assert.InRange(longest, 1, sheet.GetProperty("program").GetProperty("sessionMinutes").GetInt32() + DisplayedExcess.LargestMinutes);
        var untrained = sheet.GetProperty("untrainedMuscles").EnumerateArray().Select(m => m.GetString()).ToList();
        var trained = sheet.GetProperty("weeklySets").EnumerateArray().Select(m => m.GetProperty("muscle").GetString()).ToList();
        Assert.Empty(untrained.Intersect(trained));
        Assert.All(TrainingMusclePriorityPlanner.Configurable.Select(m => m.ToString()),
            muscle => Assert.True(untrained.Contains(muscle) || trained.Contains(muscle), muscle));
    }

    // INC-081: the sheet was drawn with a fixed seed and the plan with a random one, so another main lift could arrive.
    [Fact]
    public async Task ThePlanOfAProgramStartsWithTheExercisesItsSheetShowed()
    {
        var listing = ClientFor(await AddUserAsync("sheet-list@example.com"));
        var ids = (await JsonAsync(await listing.GetAsync("/api/v1/plans/programs"))).EnumerateArray()
            .Select(p => p.GetProperty("id").GetString()!).ToList();
        var different = new List<string>();
        foreach (var id in ids)
        {
            var client = ClientFor(await AddUserAsync($"sheet-{id}@example.com"));
            // The specialisation asks for its muscles; the rest ignore them.
            var body = new { musclePriorities = new Dictionary<string, string> { ["Chest"] = "emphasize" } };
            var sheet = await JsonAsync(await client.PostAsJsonAsync($"/api/v1/plans/programs/{id}/sheet", body));
            var created = await client.PostAsJsonAsync($"/api/v1/plans/programs/{id}", body);
            Assert.True(created.StatusCode == HttpStatusCode.Created, id + ": " + await created.Content.ReadAsStringAsync());

            var week = await JsonAsync(await client.GetAsync("/api/v1/plans/current/week"));
            var shown = sheet.GetProperty("sampleSession").GetProperty("exercises").EnumerateArray().Select(e => e.GetProperty("exerciseId").GetString());
            var title = sheet.GetProperty("sampleSession").GetProperty("title").GetString();
            var first = week.GetProperty("sessions").EnumerateArray().First(s => s.GetProperty("title").GetString() == title);
            var received = first.GetProperty("exercises").EnumerateArray().Select(e => e.GetProperty("exerciseId").GetString());
            if (!shown.SequenceEqual(received)) different.Add($"{id}: {string.Join(",", shown)} / {string.Join(",", received)}");
        }
        Assert.True(different.Count == 0, string.Join(Environment.NewLine, different));
    }

    [Fact]
    public async Task LowVolumeProgramCanBePreviewedAndStarted()
    {
        var client = ClientFor(await AddUserAsync("low-volume-program@example.com"));
        var sheetResponse = await client.PostAsJsonAsync("/api/v1/plans/programs/low-volume-2/sheet", new { });
        Assert.True(sheetResponse.IsSuccessStatusCode, await sheetResponse.Content.ReadAsStringAsync());
        var sheet = await JsonAsync(sheetResponse);
        Assert.Equal(45, sheet.GetProperty("program").GetProperty("sessionMinutes").GetInt32());
        Assert.Equal(35, sheet.GetProperty("program").GetProperty("minimumSessionMinutes").GetInt32());
        Assert.InRange(sheet.GetProperty("sampleSession").GetProperty("estimatedDurationMinutes").GetInt32(), 1, 45 + DisplayedExcess.LargestMinutes);

        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/low-volume-2", new { });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var plan = await JsonAsync(created);
        Assert.Equal(45, plan.GetProperty("maxSessionMinutes").GetInt32());
    }

    [Fact]
    public async Task TheListAndASheetCanBeRead_AndAProgramStartsAPlanWithItsName()
    {
        var client = ClientFor(await AddUserAsync("program@example.com"));
        var list = await JsonAsync(await client.GetAsync("/api/v1/plans/programs"));
        Assert.Equal(10, list.GetArrayLength());

        var sheetResponse = await client.PostAsJsonAsync("/api/v1/plans/programs/full-body-3/sheet", new { });
        Assert.True(sheetResponse.IsSuccessStatusCode, await sheetResponse.Content.ReadAsStringAsync());
        var sheet = await JsonAsync(sheetResponse);
        Assert.True(sheet.GetProperty("weeklySets").GetArrayLength() > 0);
        Assert.True(sheet.GetProperty("sampleSession").GetProperty("exercises").GetArrayLength() > 0);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/plans/current")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/v1/plans/programs/nope", new { })).StatusCode);
        var wrongDays = await client.PostAsJsonAsync("/api/v1/plans/programs/full-body-3", new { trainingDays = new[] { "Monday", "Friday" } });
        Assert.Equal(HttpStatusCode.BadRequest, wrongDays.StatusCode);
        var beginner = await client.PostAsJsonAsync("/api/v1/plans/programs/advanced-hybrid-5", new { experience = "Beginner" });
        Assert.Equal(HttpStatusCode.BadRequest, beginner.StatusCode);

        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/full-body-3", new { });
        Assert.True(created.StatusCode == HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var plan = await JsonAsync(created);
        Assert.Equal("FullBody", plan.GetProperty("split").GetString());
        Assert.Contains("3", plan.GetProperty("macrocycle").GetProperty("name").GetString());
    }
}

public sealed class ProgramSubscriptionTests() : PlansApiBase(enforced: true)
{
    [Fact]
    public async Task WithoutPremiumTheSheetIsReadable_ButTheProgramDoesNotStart()
    {
        var client = ClientFor(await AddUserAsync("free@example.com"));
        var list = await JsonAsync(await client.GetAsync("/api/v1/plans/programs"));
        Assert.All(list.EnumerateArray(), p => Assert.True(p.GetProperty("locked").GetBoolean()));
        Assert.True((await client.PostAsJsonAsync("/api/v1/plans/programs/full-body-3/sheet", new { })).IsSuccessStatusCode);
        var created = await client.PostAsJsonAsync("/api/v1/plans/programs/full-body-3", new { });
        Assert.Equal(HttpStatusCode.PaymentRequired, created.StatusCode);
    }
}
