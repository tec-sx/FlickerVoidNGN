namespace Straylight.Framework.Interface.Input;

/// <summary>What the Action Manager holds and did in the last frame, for the debug window and the measurements.</summary>
public struct InputStatistics
{
    public int Actions;
    public int Bindings;
    public int Contexts;
    public int ContextsHeld;

    /// <summary>Things that befell actions in the last frame.</summary>
    public int Events;

    /// <summary>Rays the pointer cast into the world since the last frame began.</summary>
    public int Casts;
}
