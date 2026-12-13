namespace Straylight.Engine.Managers.Graphics.Buffers;

/// <summary>Size, use and memory of a buffer.</summary>
public struct BufferDescription
{
    public long Size;
    public BufferUsage Usage;
    public MemoryLocation Memory;

    /// <summary>Shown in debuggers and validation messages.</summary>
    public string? Name;

    public BufferDescription(long size, BufferUsage usage, MemoryLocation memory = MemoryLocation.Gpu)
    {
        Size = size;
        Usage = usage;
        Memory = memory;
    }
}
