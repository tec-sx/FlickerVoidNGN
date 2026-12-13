namespace Straylight.Engine.Services.Memory;

/// <summary>How much memory is taken once, at the start, and how much managed memory may pile up while the collector is held off.</summary>
public sealed class MemoryOptions
{
    /// <summary>The frame arena's first size; it grows between frames when a frame needed more.</summary>
    public int FrameArenaBytes;

    /// <summary>Managed memory that may pile up while the collector is held off.</summary>
    public long PlayBudgetBytes;

    public MemoryOptions()
    {
        FrameArenaBytes = 16 * 1024 * 1024;
        PlayBudgetBytes = 256L * 1024 * 1024;
    }
}
