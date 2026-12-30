using Trazo.Api.Support;
using Xunit;

namespace Trazo.UnitTests;

public sealed class BackupStatusDirectoryTests
{
    [Fact]
    public void RootOwnedDirectory_IsUsedOnceTheServerHasIt() =>
        Assert.Equal(BackupStatusReader.RootOwnedDirectory, BackupStatusReader.ResolveDefault(_ => true));

    [Fact]
    public void PreviousDirectory_IsKeptUntilTheScriptsAreReinstalled() =>
        Assert.Equal(BackupStatusReader.LegacyDirectory, BackupStatusReader.ResolveDefault(_ => false));
}
