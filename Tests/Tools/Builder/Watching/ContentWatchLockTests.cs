using AwesomeAssertions;

using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.Tools.Builder.Watching;

using Xunit;

namespace FlickerVoid.Tools.Builder.Tests.Watching;

public sealed class ContentWatchLockTests
{
    [Fact]
    public void OnlyOneWatcherHoldsAManifest()
    {
        using ContentWatchLockTestsBuilder builder = new();

        using ContentWatchLock? first = builder.Build();
        using ContentWatchLock? second = builder.Build();

        first.Should().NotBeNull();
        second.Should().BeNull();
    }

    [Fact]
    public void TheManifestIsFreeAgainOnceTheWatcherLetsGo()
    {
        using ContentWatchLockTestsBuilder builder = new();
        ContentWatchLock? first = builder.Build();
        first!.Dispose();

        using ContentWatchLock? second = builder.Build();

        second.Should().NotBeNull();
    }

    [Fact]
    public void KeepsItsLockBesideTheManifestUnderTheNameTheContentWatcherSkips()
    {
        using ContentWatchLockTestsBuilder builder = new();

        using ContentWatchLock? taken = builder.Build();

        string expected = Path.Combine(builder.Folder, ContentBuildManifest.LockFileName);
        File.Exists(expected).Should().BeTrue();
    }
}
