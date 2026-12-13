using Straylight.Engine.Managers.Graphics.Vulkan;

namespace Straylight.Engine.Managers.Graphics.Tests;

public sealed class VulkanReleasesTests
{
    [Fact]
    public void LetsGoOnlyOfWhatTheGpuHasPassedInTheOrderAskedFor()
    {
        VulkanReleases releases = new VulkanReleases(4);
        releases.Add(1, ReleaseKind.Buffer, 10);
        releases.Add(1, ReleaseKind.Memory, 11);
        releases.Add(3, ReleaseKind.Image, 12);

        List<ulong> taken = new List<ulong>();
        while (releases.TryTake(2, out PendingRelease release))
        {
            taken.Add(release.Handle);
        }

        taken.Should().Equal(10UL, 11UL);
        releases.Count.Should().Be(1);
    }

    [Fact]
    public void GrowsPastItsRoomAndKeepsTheOrderAcrossTheRing()
    {
        VulkanReleases releases = new VulkanReleases(4);
        releases.Add(1, ReleaseKind.Buffer, 1);
        releases.Add(1, ReleaseKind.Buffer, 2);
        releases.Add(1, ReleaseKind.Buffer, 3);
        releases.TryTake(1, out PendingRelease first);
        releases.TryTake(1, out PendingRelease second);
        for (ulong handle = 4; handle <= 9; handle++)
        {
            releases.Add(2, ReleaseKind.Sampler, handle);
        }

        List<ulong> taken = new List<ulong>();
        while (releases.TryTake(ulong.MaxValue, out PendingRelease release))
        {
            taken.Add(release.Handle);
        }

        first.Handle.Should().Be(1);
        second.Handle.Should().Be(2);
        taken.Should().Equal(3UL, 4UL, 5UL, 6UL, 7UL, 8UL, 9UL);
    }
}
