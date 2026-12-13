namespace Straylight.Engine.Services.Resources;

/// <summary>Counts for the debug page; the caller keeps one and has it filled.</summary>
public struct ResourceStatistics
{
    /// <summary>Objects kept by path.</summary>
    public int Loaded;

    /// <summary>Bytes read from files since the start.</summary>
    public long Bytes;
    public int Sources;

    /// <summary>Changes waiting for the next frame.</summary>
    public int PendingChanges;
}
