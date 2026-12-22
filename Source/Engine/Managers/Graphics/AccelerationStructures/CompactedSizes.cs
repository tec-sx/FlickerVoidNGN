using System;
using Silk.NET.Vulkan;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Vulkan;

namespace Straylight.Engine.Managers.Graphics.AccelerationStructures;

/// <summary>
/// The bytes the structures built in one command list need at least, which the GPU knows only once it has built them: asked for in that
/// list and read when it has run.
/// </summary>
internal sealed unsafe class CompactedSizes : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly int _capacity;
    private QueryPool _queries;
    private int _count;

    public CompactedSizes(GraphicsDevice device, int capacity)
    {
        _device = device;
        _capacity = capacity;
    }

    /// <summary>Forgets what was asked, so the next list may ask.</summary>
    public void Clear()
    {
        _count = 0;
    }

    /// <summary>Asks how small the structure can be after its build in the list; the answers are numbered as they are asked for. False when it holds no more.</summary>
    public bool Ask(CommandList commands, GpuAccelerationStructure structure)
    {
        if (_count == _capacity)
        {
            return false;
        }

        if (_queries.Handle == 0)
        {
            QueryPoolCreateInfo info = new QueryPoolCreateInfo();
            info.SType = StructureType.QueryPoolCreateInfo;
            info.QueryType = QueryType.AccelerationStructureCompactedSizeKhr;
            info.QueryCount = (uint)_capacity;
            QueryPool queries;
            VulkanResult.Check(_device.Vk.CreateQueryPool(_device.Handle, &info, null, out queries));
            _queries = queries;
        }

        if (_count == 0)
        {
            _device.Vk.CmdResetQueryPool(commands.Handle, _queries, 0, (uint)_capacity);
        }

        AccelerationStructureKHR handle = structure.Handle;
        _device.RequireAccelerationStructures().CmdWriteAccelerationStructuresProperties(commands.Handle, 1, &handle, QueryType.AccelerationStructureCompactedSizeKhr, _queries, (uint)_count);
        _count++;
        return true;
    }

    /// <summary>The bytes of the answer of that number; 0 while its list has not run.</summary>
    public long Read(int number)
    {
        ulong size = 0;
        Result result = _device.Vk.GetQueryPoolResults(_device.Handle, _queries, (uint)number, 1, sizeof(ulong), &size, sizeof(ulong), QueryResultFlags.Result64Bit);
        if (result != Result.Success)
        {
            return 0;
        }

        return (long)size;
    }

    public void Dispose()
    {
        if (_queries.Handle != 0)
        {
            _device.ReleaseLater(ReleaseKind.QueryPool, _queries.Handle);
            _queries = default;
        }
    }
}
