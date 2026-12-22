namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>The order a scatter layer plays its sounds in.</summary>
public enum MusicScatterOrderType : byte
{
    /// <summary>At random, never the same sound twice in a row, by the layer's seed.</summary>
    Random,

    /// <summary>First to last, then from the first again.</summary>
    Forward,

    /// <summary>Last to first, then from the last again.</summary>
    Backward,

    /// <summary>First to last and back, not repeating the ends.</summary>
    PingPong,
}
