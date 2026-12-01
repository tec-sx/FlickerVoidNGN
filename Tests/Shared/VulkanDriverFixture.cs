using System.Runtime.CompilerServices;
using Silk.NET.Vulkan;

[assembly: AssemblyFixture(typeof(FlickerVoid.Tests.Shared.VulkanDriverFixture))]

namespace FlickerVoid.Tests.Shared;

/// <summary>
/// Holds one Vulkan instance for the life of a test program, so the loader and the driver stay loaded while each test
/// makes and destroys its own device: Windows unloads a driver with its last instance, and lavapipe (LLVM inside) is
/// slow to load and has been seen to hang CI's test programs when loaded again for every test.
/// </summary>
public sealed class VulkanDriverFixture : IDisposable
{
    private readonly Vk? _vk;
    private readonly Instance _instance;

    public VulkanDriverFixture()
    {
        try
        {
            _vk = Vk.GetApi();
        }
        catch (Exception exception) when (exception is DllNotFoundException or FileNotFoundException or EntryPointNotFoundException)
        {
            return;
        }

        InstanceCreateInfo info = new()
        {
            SType = StructureType.InstanceCreateInfo,
        };
        Result result = _vk.CreateInstance(in info, in Unsafe.NullRef<AllocationCallbacks>(), out _instance);
        if (result != Result.Success)
        {
            _instance = default;
        }
    }

    public void Dispose()
    {
        if (_vk is null)
        {
            return;
        }

        if (_instance.Handle != 0)
        {
            _vk.DestroyInstance(_instance, in Unsafe.NullRef<AllocationCallbacks>());
        }

        _vk.Dispose();
    }
}
