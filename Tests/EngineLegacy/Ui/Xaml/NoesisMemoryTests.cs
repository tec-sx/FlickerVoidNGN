using FlickerVoid.EngineLegacy.Ui.Xaml;

using Silk.NET.Vulkan;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

public sealed class NoesisMemoryTests : IDisposable
{
    private readonly NoesisMemoryTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ShowsTheSharedWindowAsSystemMemoryAndLeavesTheOtherTypesAlone()
    {
        PhysicalDeviceMemoryProperties properties = NoesisMemoryTestsBuilder.Rtx5060Ti();

        NoesisMemory.HideSharedWindow(ref properties);

        properties.MemoryTypes[0].PropertyFlags.Should().Be(MemoryPropertyFlags.None);
        properties.MemoryTypes[1].PropertyFlags.Should().Be(MemoryPropertyFlags.DeviceLocalBit);
        properties.MemoryTypes[2].PropertyFlags.Should().Be(MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit);
        properties.MemoryTypes[4].PropertyFlags.Should().Be(MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit,
            "the shared window is no longer on offer as memory on the GPU");
        properties.MemoryTypes[4].HeapIndex.Should().Be(2u);
    }

    [Fact]
    public void LeavesTheWindowAloneWhenItIsTheGpusWholeMemory()
    {
        PhysicalDeviceMemoryProperties properties = NoesisMemoryTestsBuilder.Rtx5060TiWithResizableBar();

        NoesisMemory.HideSharedWindow(ref properties);

        properties.MemoryTypes[4].PropertyFlags.Should().HaveFlag(MemoryPropertyFlags.DeviceLocalBit);
    }

    [Fact]
    public void LeavesMemoryAloneOnAGpuSharingTheSystemsMemory()
    {
        PhysicalDeviceMemoryProperties properties = NoesisMemoryTestsBuilder.SharedMemory();

        NoesisMemory.HideSharedWindow(ref properties);

        properties.MemoryTypes[0].PropertyFlags.Should().HaveFlag(MemoryPropertyFlags.DeviceLocalBit);
    }

    [Fact]
    public void TheEntryPointNoesisGetsReportsMemoryAsHidden()
    {
        PhysicalDeviceMemoryProperties expected = _builder.ReadMemoryTypes(throughNoesis: false);
        NoesisMemory.HideSharedWindow(ref expected);

        PhysicalDeviceMemoryProperties properties = _builder.ReadMemoryTypes(throughNoesis: true);

        for (int index = 0; index < properties.MemoryTypeCount; index++)
        {
            properties.MemoryTypes[index].PropertyFlags.Should().Be(expected.MemoryTypes[index].PropertyFlags);
        }
    }

    [Fact]
    public void TheEntryPointNoesisGetsHandsOtherFunctionsOver()
    {
        nint real = _builder.ReadFunction("vkGetDeviceProcAddr", throughNoesis: false);

        nint handed = _builder.ReadFunction("vkGetDeviceProcAddr", throughNoesis: true);

        handed.Should().Be(real);
    }
}
