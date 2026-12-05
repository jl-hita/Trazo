using System.Text.Json.Nodes;
using Trazo.Application.Planning;
using Trazo.Training;
using Xunit;

namespace Trazo.UnitTests.Planning;

/// <summary>A technique the person puts on a press does not take it closer to failure than the shoulder protection allows.</summary>
public sealed class ShoulderTechniqueReserveTests
{
    [Theory]
    [InlineData(TrainingTechniqueType.MyoReps)]
    [InlineData(TrainingTechniqueType.DropSet)]
    [InlineData(TrainingTechniqueType.RestPause)]
    public void ATechniqueAddedByTheUserKeepsTheProtectedReserve(TrainingTechniqueType type)
    {
        var catalog = RealCatalog.Candidates();
        var press = catalog.Single(c => c.ExerciseId == "chest-press-machine");
        var json = PrescriptionJson.Serialize([new TrainingExercisePrescription(
            press.ExerciseId, press.CatalogVersion, press.Name, 1, 3, 8, 12, 3m, 120, TrainingProgressionRule.DoubleProgression, "x",
            press.PrimaryMuscleGroups, press.SecondaryMuscleGroups)]);
        var edited = UserAdjustments.Apply(json,
            new SessionAdjustment([], [new ExercisePin(press.ExerciseId, Technique: TechniqueRules.Default(type))]), catalog, new HashSet<string>());

        var safe = LimitationRules.ProtectStored(edited.Json, ["Shoulder"], LimitationRules.PressIds(catalog));

        var technique = PrescriptionJson.Read(safe).Single().Technique;
        Assert.NotNull(technique);
        Assert.Equal(type, technique.Type);
        Assert.True(technique.TargetRir >= 2m, $"reserve {technique.TargetRir}");
        Assert.Equal(safe, LimitationRules.ProtectStored(safe, ["Shoulder"], LimitationRules.PressIds(catalog)));
    }
}
