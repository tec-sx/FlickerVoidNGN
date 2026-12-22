namespace Straylight.Engine.Managers.Graphics.Buffers;

/// <summary>A piece of a <see cref="BufferPool"/>: the buffer it lies in, from which byte on, and how many it was asked to hold.</summary>
internal struct BufferRange
{
    public GpuBuffer? Buffer;
    public long Start;
    public long Size;
}
