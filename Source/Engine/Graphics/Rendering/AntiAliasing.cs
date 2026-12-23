namespace Straylight.Engine.Graphics.Rendering;

/// <summary>How a view's staircases are smoothed; a DLSS choice on a GPU without DLSS draws as <see cref="Cmaa2"/>.</summary>
public enum AntiAliasing : byte
{
    /// <summary>One sample a pixel, as drawn.</summary>
    Off,

    /// <summary>Intel's CMAA2 on the graded picture: any GPU, edges only, paint untouched.</summary>
    Cmaa2,

    /// <summary>Drawn at the output's size, jittered, and smoothed by DLSS.</summary>
    Dlaa,

    /// <summary>Drawn at about two thirds of the output's width and height, jittered, and upscaled by DLSS.</summary>
    DlssQuality,
}
