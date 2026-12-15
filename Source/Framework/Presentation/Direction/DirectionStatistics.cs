namespace Straylight.Framework.Presentation.Direction;

/// <summary>What Direction holds and did in the last frame, for a debug panel and the measurements.</summary>
public struct DirectionStatistics
{
    public int Cameras;
    public int Follows;
    public int Booms;
    public int Riders;

    /// <summary>The sequences playing.</summary>
    public int Sequences;

    /// <summary>The balls booms cast in the last frame.</summary>
    public int Casts;

    /// <summary>The mood's layers, fading ones too.</summary>
    public int Layers;

    /// <summary>The times the mood was built since the game began; a frame where nothing could change builds none.</summary>
    public long MoodBuilds;

    /// <summary>The views shown another camera since the game began.</summary>
    public long Cuts;
}
