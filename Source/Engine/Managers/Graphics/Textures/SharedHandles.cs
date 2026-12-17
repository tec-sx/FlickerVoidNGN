namespace Straylight.Engine.Managers.Graphics.Textures;

/// <summary>The system's handles of a shared texture's memory and its two semaphores; whoever imports them owns them.</summary>
public readonly struct SharedHandles
{
    public readonly nint Memory;
    public readonly long MemorySize;
    public readonly nint Ready;
    public readonly nint Released;

    public SharedHandles(nint memory, long memorySize, nint ready, nint released)
    {
        Memory = memory;
        MemorySize = memorySize;
        Ready = ready;
        Released = released;
    }
}
