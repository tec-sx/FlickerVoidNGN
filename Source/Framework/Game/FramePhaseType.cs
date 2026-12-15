namespace Straylight.Framework;

/// <summary>The places in a frame where kits' systems run, in the frame's order.</summary>
public enum FramePhaseType : byte
{
    /// <summary>After input, before the flows and the state trees: what decides.</summary>
    Logic,

    /// <summary>After the world was simulated and the movers walked.</summary>
    Simulated,

    /// <summary>After the animation and the world matrices.</summary>
    Animated,

    /// <summary>Before direction, sound and drawing.</summary>
    Presentation,

    /// <summary>Before the UI.</summary>
    Interface,
}
