namespace Straylight.Engine.Graphics.Rendering;

/// <summary>How a view's staircases are smoothed; a DLSS choice on a GPU without DLSS draws as <see cref="Cmaa2"/>.</summary>
public enum AntiAliasing : byte
{
    /// <summary>One sample a pixel, as drawn.</summary>
    Off,

    /// <summary>Intel's CMAA2 on the graded picture: any GPU, edges only, paint untouched.</summary>
    Cmaa2,

    /// <summary>
    /// The solid scene's depth drawn once more at four samples a pixel and the lit picture's edges mixed by it, then CMAA2: thin
    /// things and leaves hold still, light is still worked out once a pixel; any GPU, drawn as <see cref="Cmaa2"/> on one without
    /// depth targets of four samples.
    /// </summary>
    Msaa4x,

    /// <summary>Drawn at the output's size, jittered, and smoothed by DLSS.</summary>
    Dlaa,

    /// <summary>Drawn at about two thirds of the output's width and height, jittered, and upscaled by DLSS.</summary>
    DlssQuality,
}
