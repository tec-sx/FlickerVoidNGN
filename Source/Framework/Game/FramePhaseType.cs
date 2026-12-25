namespace Straylight.Framework;

/// <summary>The places in a frame where modules' systems run, in the frame's order.</summary>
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

    /// <summary>
    /// After the frame's end, once its loads, travel and destroyed rows settled, and before sound and drawing: what presents the frame
    /// as it now stands, such as the live camera and the music. Structure asked for here changes at the next frame's end; what is
    /// destroyed here leaves every table before the frame is heard and drawn.
    /// </summary>
    Settled,
}
