using System.Text.RegularExpressions;
using Trazo.Application.EngineConfig;
using Trazo.Training;
using Trazo.UnitTests.EngineConfig;
using Trazo.UnitTests.Planning;
using Xunit;

namespace Trazo.UnitTests.Training;

/// <summary>
/// Delivery 1 of the decimal-contribution work: the thresholds that used to be written as bare comparisons are named in <see cref="MuscleContribution"/>. The legacy values 0, 0.5 and 1 must
/// behave exactly as before; the eleven tenths are given their bands (0 none, 0.1-0.4 small, 0.5-0.6 relevant, 0.7-1.0 principal); the primary-muscle role of the catalog is a different thing.
/// </summary>
public sealed class MuscleContributionTests
{
    private static readonly decimal[] Tenths = Enumerable.Range(0, 11).Select(t => t / 10m).ToArray();

    public static IEnumerable<object[]> EveryTenth() => Tenths.Select(v => new object[] { v });

    [Theory, MemberData(nameof(EveryTenth))]
    public void EachOfTheElevenValuesHasItsBand(decimal value)
    {
        var any = value > 0m; var relevant = value >= 0.5m; var principal = value >= 0.7m;
        Assert.True(MuscleContribution.OnScale(value));
        Assert.Equal(any, MuscleContribution.HasAny(value));
        Assert.Equal(relevant, MuscleContribution.IsRelevant(value));
        Assert.Equal(principal, MuscleContribution.IsPrincipal(value));
        Assert.Equal(principal ? ContributionBand.Principal : relevant ? ContributionBand.Relevant : any ? ContributionBand.Small : ContributionBand.None, MuscleContribution.BandOf(value));
    }

    [Fact]
    public void TheBandTableIsTheOneOfDecisionD3()
    {
        string Row(decimal v) => $"{MuscleContribution.HasAny(v)}/{MuscleContribution.IsRelevant(v)}/{MuscleContribution.IsPrincipal(v)}";
        Assert.Equal("False/False/False", Row(0.0m));
        foreach (var v in new[] { 0.1m, 0.2m, 0.3m, 0.4m }) Assert.Equal("True/False/False", Row(v));
        foreach (var v in new[] { 0.5m, 0.6m }) Assert.Equal("True/True/False", Row(v));
        foreach (var v in new[] { 0.7m, 0.8m, 0.9m, 1.0m }) Assert.Equal("True/True/True", Row(v));
        Assert.Equal(0.5m, MuscleContribution.RelevantMinimum);
        Assert.Equal(0.7m, MuscleContribution.PrincipalMinimum);
        Assert.Equal(MuscleContribution.PrincipalMinimum, PrimaryMuscleRole.PrincipalMinimum);   // one definition, not two copies
    }

    [Theory]
    [InlineData("0.05")] [InlineData("0.15")] [InlineData("0.25")] [InlineData("0.33")] [InlineData("0.75")] [InlineData("1.1")] [InlineData("-0.1")] [InlineData("0.30000000000000004")]
    public void AValueThatIsNotATenthIsNotOnTheScale(string text)
    {
        var value = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        Assert.False(MuscleContribution.OnScale(value));
        Assert.False(EngineConfigValidator.OnContributionScale(value));   // the sealed-set validator delegates to the same definition
    }

    [Fact]
    public void WrittenFormsOfOneNumberAreOneValue()
    {
        foreach (var form in new[] { "0.5", "0.50", ".5", "5E-1" })
            Assert.True(MuscleContribution.OnScale(decimal.Parse(form, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.True(MuscleContribution.OnScale(1m) && MuscleContribution.OnScale(1.0m) && MuscleContribution.OnScale(1.00m));
    }

    [Fact]
    public void ThePredicatesAreTotalAndMonotone()
    {
        var previous = (false, false, false);
        for (var hundredths = -20; hundredths <= 150; hundredths++)
        {
            var v = hundredths / 100m;
            var now = (MuscleContribution.HasAny(v), MuscleContribution.IsRelevant(v), MuscleContribution.IsPrincipal(v));
            Assert.True(now.Item1 || !now.Item2);          // relevant implies any
            Assert.True(now.Item2 || !now.Item3);          // principal implies relevant
            Assert.True(!previous.Item1 || now.Item1); Assert.True(!previous.Item2 || now.Item2); Assert.True(!previous.Item3 || now.Item3);
            previous = now;
        }
        Assert.True(MuscleContribution.IsPrincipal(1.5m)); Assert.False(MuscleContribution.HasAny(-0.1m));
    }

    [Theory]
    [InlineData(0.0, false, false, false)] [InlineData(0.5, true, true, false)] [InlineData(1.0, true, true, true)]
    public void TheLegacyValuesKeepTheAnswersOfTheComparisonsTheyReplaced(double legacy, bool any, bool relevant, bool principal)
    {
        var v = (decimal)legacy;
        Assert.Equal(any, MuscleContribution.HasAny(v));
        Assert.Equal(v > 0m, MuscleContribution.HasAny(v));                       // was "> 0m"
        Assert.Equal(relevant, MuscleContribution.IsRelevant(v));
        Assert.Equal(v >= TrainingStimulus.Indirect, MuscleContribution.IsRelevant(v));   // was ">= Indirect"
        Assert.Equal(principal, MuscleContribution.IsPrincipal(v));
        Assert.Equal(v >= 1m, MuscleContribution.IsPrincipal(v));                 // was ">= 1m"
    }

    // ---- the three replaced comparisons, on the real catalog, against the formula they replaced

    private static readonly IReadOnlyCollection<TrainingExerciseCandidate> Real = RealCatalog.Candidates();

    [Fact]
    public void OverTheWholeCatalogTheThreeConsumersGiveTheirPreviousAnswerForTheLegacyValues()
    {
        // 1. hinge that gives the hamstring set back: was Contributions[Hamstrings] >= 1m
        var before = Real.Where(c => c.MovementPattern == TrainingMovementPattern.Hinge && c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings) >= 1m)
            .Select(c => c.ExerciseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.True(before.Count > 0);
        Assert.True(before.SetEquals(TrainingProgramGenerator.FullHamstringHinges(Real)));
        // 2. glute-only filter: was >= TrainingStimulus.Indirect
        foreach (var c in Real)
            Assert.Equal(c.Contributions().GetValueOrDefault(TrainingMuscleGroup.Hamstrings) >= TrainingStimulus.Indirect, TrainingProgramGenerator.HingeTrainsHamstrings(c));
        // 3. superset overlap: was both >= Indirect. Every pair of the catalog.
        var list = Real.OrderBy(c => c.ExerciseId, StringComparer.Ordinal).ToArray();
        int pairs = 0;
        foreach (var (a, i) in list.Select((c, i) => (c, i)))
            for (var j = i + 1; j < list.Length; j++)
            {
                var b = list[j];
                var other = b.Contributions();
                var overlapBefore = a.Contributions().Any(p => p.Value >= TrainingStimulus.Indirect && other.GetValueOrDefault(p.Key) >= TrainingStimulus.Indirect);
                if (!TrainingSupersetPairing.IsEligible(a) || !TrainingSupersetPairing.IsEligible(b)) { Assert.Null(TrainingSupersetPairing.Rank(a, b)); continue; }
                pairs++;
                if (overlapBefore) Assert.Null(TrainingSupersetPairing.Rank(a, b));
                else Assert.NotNull(TrainingSupersetPairing.Rank(a, b));
            }
        Assert.True(pairs > 100);
    }

    private static TrainingExerciseCandidate Accessory(string id, decimal chest) =>
        Real.Single(c => c.ExerciseId == "cable-fly") with { ExerciseId = id, Name = id, MuscleContributions = new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Chest] = chest } };

    [Theory]
    [InlineData(0.4, 0.9, false)] [InlineData(0.5, 0.5, true)] [InlineData(0.5, 0.4, false)] [InlineData(0.6, 0.6, true)] [InlineData(0.7, 0.7, true)] [InlineData(0.1, 0.1, false)]
    public void TwoExercisesOverlapInASupersetOnlyWhenBothContributionsAreRelevant(double first, double second, bool overlap)
    {
        var a = Accessory("fly-a", (decimal)first); var b = Accessory("fly-b", (decimal)second);
        Assert.True(TrainingSupersetPairing.IsEligible(a) && TrainingSupersetPairing.IsEligible(b));
        Assert.Equal(overlap, TrainingSupersetPairing.Rank(a, b) is null);
    }

    private static TrainingExerciseCandidate Hinge(decimal hamstrings)
    {
        var template = Real.First(c => c.MovementPattern == TrainingMovementPattern.Hinge && c.PrimaryMuscleGroups.Contains(TrainingMuscleGroup.Hamstrings));
        return template with { ExerciseId = "hinge-test", MuscleContributions = new Dictionary<TrainingMuscleGroup, decimal> { [TrainingMuscleGroup.Hamstrings] = hamstrings } };
    }

    [Theory, MemberData(nameof(EveryTenth))]
    public void AHingeKeepsTheHamstringRolesAtTheBandEdges(decimal hamstrings)
    {
        var hinge = Hinge(hamstrings);
        Assert.Equal(hamstrings >= 0.5m, TrainingProgramGenerator.HingeTrainsHamstrings(hinge));                 // 0.4/0.5 edge: glute-only filter
        Assert.Equal(hamstrings >= 0.7m, TrainingProgramGenerator.FullHamstringHinges([hinge]).Contains("hinge-test"));   // 0.6/0.7 edge: hamstring floor
    }

    // ---- role is not contribution

    [Fact]
    public void ASynergistAtPointSevenIsNotPromotedAndAPrimaryBelowOneIsNotDemoted()
    {
        IReadOnlyDictionary<string, decimal> values = new Dictionary<string, decimal> { ["Chest"] = 0.5m, ["Triceps"] = 0.7m };
        var role = PrimaryMuscleRole.Groups(values, ["Chest"]);
        Assert.Equal(["Chest"], role);                                         // the catalog's primary list decides; Triceps at 0.7 is principal in size only
        Assert.True(MuscleContribution.IsPrincipal(values["Triceps"]) && !MuscleContribution.IsPrincipal(values["Chest"]));
        // the validator accepts both (delivery 2); the observation notes both and repairs neither
        var set = new ContributionSetContent(new Dictionary<string, IReadOnlyDictionary<string, decimal>> { ["x"] = values });
        var catalog = new Dictionary<string, CatalogEntry> { ["x"] = new("Push", true, 0, ["Chest"]) };
        Assert.Empty(PrimaryMuscleRole.Consistency(set, catalog));
        Assert.Equal(2, PrimaryMuscleRole.Observations(set, catalog).Count);
    }

    // ---- D-2: the breadth count of the strength selection counts every muscle that takes part, whatever its size

    [Fact]
    public void TheBreadthBonusCountsAnyParticipationAndNotASize()
    {
        var squat = Real.First(c => c.MovementPattern == TrainingMovementPattern.Squat);
        var extra = Enum.GetValues<TrainingMuscleGroup>().First(m => !squat.PrimaryMuscleGroups.Contains(m) && !squat.EffectiveSecondaryMuscleGroups.Contains(m) && !squat.SecondaryMuscleGroups.Contains(m));
        TrainingExerciseCandidate With(decimal size) => squat with
        {
            SecondaryMuscleGroups = [.. squat.SecondaryMuscleGroups, extra], EffectiveSecondaryMuscleGroups = [.. squat.EffectiveSecondaryMuscleGroups, extra],
            MuscleContributions = new Dictionary<TrainingMuscleGroup, decimal>(squat.Contributions()) { [extra] = size }
        };
        int Score(TrainingExerciseCandidate c) => TrainingExerciseSelection.Score(c, TrainingGoal.Strength, TrainingExperience.Intermediate);
        Assert.Equal(Score(With(0.1m)), Score(With(0.9m)));                      // a small and a principal relation add the same
        Assert.True(Score(With(0.1m)) >= Score(squat));                          // never less than without it
        Assert.Equal(Score(squat with { MuscleContributions = new Dictionary<TrainingMuscleGroup, decimal>(squat.Contributions()) { [extra] = 0m } }), Score(squat));   // zero adds nothing
        // legacy: for every real candidate the count is exactly the number of contribution entries
        foreach (var c in Real) Assert.Equal(c.Contributions().Count, c.Contributions().Count(p => MuscleContribution.HasAny(p.Value)));
    }

    // ---- compatibility

    [Fact]
    public void TheLegacySealedSetAndTheDefaultsOfStoredPrescriptionsAreUnchanged()
    {
        var set = new ContributionSetContent(RealCatalog.Items().ToDictionary(i => i.Id, i => (IReadOnlyDictionary<string, decimal>)new Dictionary<string, decimal>(i.MuscleContributions), StringComparer.Ordinal));
        Assert.StartsWith("1f18485ab8a3b807", set.Hash());
        Assert.Equal(set.Hash(), ContributionSetContent.Parse(set.ToCanonicalJson(), out _).Hash());
        // a prescription stored before the coefficients carries none: primaries count a whole set, effective secondaries half
        var old = TrainingStimulus.Of([TrainingMuscleGroup.Chest], [TrainingMuscleGroup.Triceps], null);
        Assert.Equal(1m, old[TrainingMuscleGroup.Chest]); Assert.Equal(0.5m, old[TrainingMuscleGroup.Triceps]);
    }

    [Fact]
    public void NoEngineOrApplicationCodeCompareAContributionWithABareThreshold()
    {
        var allowed = new[] { "MuscleContribution.cs", "TrainingPrescription.cs", "ExerciseMetadataValidator.cs", "AdminExercisesEndpoints.cs", "ExerciseContributionKeeper.cs" };
        var pattern = new Regex(@"(Contribution|contributions|Contributions\(\)|share|Coefficient)[^;]*(>=|<=| > | < |==|!=) ?(TrainingStimulus\.(Indirect|Direct)|[01](\.\d+)?m)\b", RegexOptions.Compiled);
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(EngineConfigTestSupport.RepositoryRoot(), "src"), "*.cs", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains("Migrations")))
        {
            if (allowed.Contains(Path.GetFileName(file))) continue;
            foreach (var (line, n) in File.ReadLines(file).Select((l, n) => (l, n + 1)))
                if (!line.TrimStart().StartsWith("//") && !line.TrimStart().StartsWith("///") && pattern.IsMatch(line)) offenders.Add($"{Path.GetFileName(file)}:{n}: {line.Trim()}");
        }
        Assert.Empty(offenders);
    }
}
