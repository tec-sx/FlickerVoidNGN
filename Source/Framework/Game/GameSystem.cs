namespace Straylight.Framework;

/// <summary>
/// A module's piece of per-frame behaviour over tables. It holds the managers and tables it uses in fields, taken when its module loads,
/// and is the one thing the frame calls through a virtual method: once a frame, never once an entity. Pattern: Strategy.
/// </summary>
public abstract class GameSystem
{
    /// <summary>The system's row in the frame's profile.</summary>
    public readonly string Name;

    /// <summary>Runs while the game is not playing, as in the editor; most systems only run while playing.</summary>
    public bool RunsWhileEditing;

    /// <summary>Runs while something holds the game paused, as a menu does.</summary>
    public bool RunsWhilePaused;

    /// <summary>Whether it threw, and so is left out of the frames until a scene is loaded.</summary>
    public bool IsStopped { get; internal set; }

    protected GameSystem(string name)
    {
        Name = name;
    }

    public abstract void Update(in FrameTime time);
}
