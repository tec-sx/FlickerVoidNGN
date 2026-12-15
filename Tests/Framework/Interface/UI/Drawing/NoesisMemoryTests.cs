using AwesomeAssertions;
using Silk.NET.Vulkan;
using Straylight.Framework.Interface.UI.Drawing;

namespace Straylight.Framework.Interface.UI.Tests.Drawing;

/// <summary>Noesis is shown the small window of GPU memory the CPU writes to as system memory, so it never fills it.</summary>
public sealed class NoesisMemoryTests
{
    [Fact]
    public void TheSharedWindowShowsAsSystemMemoryAndTheOtherTypesStayAsTheyAre()
    {
        PhysicalDeviceMemoryProperties properties = NoesisMemoryTestsBuilder.Rtx5060Ti();

        NoesisMemory.HideSharedWindow(ref properties);

        properties.MemoryTypes[0].PropertyFlags.Should().Be(MemoryPropertyFlags.None);
        properties.MemoryTypes[1].PropertyFlags.Should().Be(MemoryPropertyFlags.DeviceLocalBit);
        properties.MemoryTypes[2].PropertyFlags.Should().Be(MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit);
        properties.MemoryTypes[4].PropertyFlags.Should().Be(MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit, "the shared window is no longer on offer as memory on the GPU");
        properties.MemoryTypes[4].HeapIndex.Should().Be(2u);
    }

    [Fact]
    public void TheWindowStaysWhenItIsTheGpusWholeMemory()
    {
        PhysicalDeviceMemoryProperties properties = NoesisMemoryTestsBuilder.Rtx5060TiWithResizableBar();

        NoesisMemory.HideSharedWindow(ref properties);

        properties.MemoryTypes[4].PropertyFlags.Should().HaveFlag(MemoryPropertyFlags.DeviceLocalBit);
    }

    [Fact]
    public void MemoryStaysOnAGpuSharingTheSystemsMemory()
    {
        PhysicalDeviceMemoryProperties properties = NoesisMemoryTestsBuilder.SharedMemory();

        NoesisMemory.HideSharedWindow(ref properties);

        properties.MemoryTypes[0].PropertyFlags.Should().HaveFlag(MemoryPropertyFlags.DeviceLocalBit);
    }

    [Fact]
    public void TheEntryPointNoesisGetsReportsMemoryAsHidden()
    {
        using NoesisMemoryTestsBuilder builder = new NoesisMemoryTestsBuilder();
        PhysicalDeviceMemoryProperties expected = builder.ReadMemoryTypes(false);
        NoesisMemory.HideSharedWindow(ref expected);

        PhysicalDeviceMemoryProperties properties = builder.ReadMemoryTypes(true);

        for (int index = 0; index < properties.MemoryTypeCount; index++)
        {
            properties.MemoryTypes[index].PropertyFlags.Should().Be(expected.MemoryTypes[index].PropertyFlags);
        }
    }

    [Fact]
    public void TheEntryPointNoesisGetsHandsOtherFunctionsOver()
    {
        using NoesisMemoryTestsBuilder builder = new NoesisMemoryTestsBuilder();
        nint real = builder.ReadFunction("vkGetDeviceProcAddr", false);

        nint handed = builder.ReadFunction("vkGetDeviceProcAddr", true);

        handed.Should().Be(real);
    }
}
