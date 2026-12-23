using System;

namespace Straylight.Extensions.Props.Files;

/// <summary>How a prop breaks.</summary>
public sealed class PropBreak
{
    public PropBreakType Type;

    /// <summary>In metres a second against something that does not give; 0 takes the matter's.</summary>
    public float Speed;

    /// <summary>Into how many the heaviest part is cut; a lighter one is cut into fewer.</summary>
    public int Pieces = 4;

    /// <summary>How many rings of shards a hollow turned part breaks into, one over another.</summary>
    public int Layers = 2;
    public int Seed = 1;

    /// <summary>The parts that break by their numbers in the file; none for all of it.</summary>
    public int[] Parts = Array.Empty<int>();
}
