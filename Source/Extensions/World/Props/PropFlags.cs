using System;

namespace Straylight.Extensions.Props;

/// <summary>How a prop is now.</summary>
[Flags]
public enum PropFlags : ushort
{
    None = 0,
    Loose = 1,

    /// <summary>Its lights shine.</summary>
    On = 2,
    Broken = 4,
    Burning = 8,
    Burnt = 16,

    /// <summary>It was in the water, and catches no fire until a rule dries it.</summary>
    Wet = 32,
    Held = 64,
    Afloat = 128,

    /// <summary>It was thrown and has met nothing yet.</summary>
    Thrown = 256,

    /// <summary>The fire has blackened it: it is drawn with its burnt looks.</summary>
    Charred = 512,

    /// <summary>Somebody sits on it or comes to, so it stands firm.</summary>
    Seated = 1024,
}
