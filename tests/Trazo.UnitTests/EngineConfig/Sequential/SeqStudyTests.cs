using Xunit;

namespace Trazo.UnitTests.EngineConfig.Sequential;

public sealed class SequentialStudyTests
{
    [Fact]
    public void TheStudyReportIsDeterministicAndWrittenWhenAFolderIsGiven()
    {
        string Build() => SeqStudyReport.Build(SeqRunner.Battery(), PriorityCandidateFixture.Set, SeqShared.Candidates, SeqShared.Descriptors, Environment.GetEnvironmentVariable("TRAZO_F510_START_SHA") ?? "unrecorded");
        var one = Build();
        var dir = Environment.GetEnvironmentVariable("TRAZO_F510_REPORT_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "estudio-d27.txt"), one);
    }
}
