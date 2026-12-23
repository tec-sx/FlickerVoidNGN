using System;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>What of a tile waits to be made again, and whether it differs from its file.</summary>
[Flags]
internal enum TileFlags : byte
{
    None = 0,
    Ground = 1,
    Mesh = 2,
    Picture = 4,
    Body = 8,

    /// <summary>Everything a tile shows and collides with, made from its final ground.</summary>
    Made = Mesh | Picture | Body,
    Waiting = Ground | Made,
    Unsaved = 16,
}
