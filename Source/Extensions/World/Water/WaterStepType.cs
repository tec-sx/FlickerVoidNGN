using Straylight.Framework;

namespace Straylight.Extensions.Water;

/// <summary>The places in a frame where the bodies of water are kept in step with their entities, their ground and the weather.</summary>
internal enum WaterStepType : byte
{
    /// <summary>Before the Terrain: bodies that came or moved cut their beds.</summary>
    Follow,

    /// <summary>After the Terrain: what changed is baked, and what was baked is taken.</summary>
    Bake,

    /// <summary>The same once a scene was loaded: what it brought is baked before it is drawn.</summary>
    BakeLoaded,

    /// <summary>Before the physics: what floats is given its water.</summary>
    Float,

    /// <summary>After the movers moved: who wades is slowed and lifted.</summary>
    Wade,

    /// <summary>The wind and the time.</summary>
    Present,
}
