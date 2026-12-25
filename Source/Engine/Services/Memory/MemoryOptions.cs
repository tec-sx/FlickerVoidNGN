namespace Straylight.Engine.Services.Memory;

/// <summary>How much managed memory may pile up while the collector is held off.</summary>
public sealed class MemoryOptions
{
    /// <summary>Managed memory that may pile up while the collector is held off.</summary>
    public long PlayBudgetBytes;

    public MemoryOptions()
    {
        PlayBudgetBytes = 256L * 1024 * 1024;
    }
}
