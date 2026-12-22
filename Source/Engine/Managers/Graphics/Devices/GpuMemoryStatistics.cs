namespace Straylight.Engine.Managers.Graphics.Devices;

/// <summary>What the GPU's memory holds, as <see cref="GraphicsDevice.GetMemory"/> fills it, for budgets and debugging.</summary>
public struct GpuMemoryStatistics
{
    /// <summary>The memory held by the buffers and textures created and not yet released.</summary>
    public long UsedBytes;

    /// <summary>The buffers and textures that hold it.</summary>
    public int Objects;

    /// <summary>The memory taken from the driver for them, in blocks they share.</summary>
    public long BlockBytes;
    public int Blocks;

    /// <summary>The GPU's own memory the whole program holds, the driver's share included; 0 where the driver tells no budget.</summary>
    public long ProgramBytes;

    /// <summary>What the program may hold before the driver moves things out to slower memory; 0 where the driver tells no budget.</summary>
    public long BudgetBytes;
}
