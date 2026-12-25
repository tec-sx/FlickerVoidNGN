namespace Straylight.Extensions.Props;

/// <summary>The numbers a game sets once for its props.</summary>
public sealed class PropOptions
{
    /// <summary>The game's own matters, laid over the extension's row by name; empty for none.</summary>
    public string MatterFile = string.Empty;

    /// <summary>Pieces of broken props that lie about at most; past it the oldest go, a prop's at a time.</summary>
    public int MaxPieces = 1024;

    /// <summary>Knocks heard in one frame at most, the loudest of them.</summary>
    public int MaxKnocks = 4;

    /// <summary>Every breaking speed times this.</summary>
    public float BreakScale = 1;
}
