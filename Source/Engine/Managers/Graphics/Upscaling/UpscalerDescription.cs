using System;

namespace Straylight.Engine.Managers.Graphics.Upscaling;

/// <summary>What an upscaler is made for: its mode and the size of the output it fills; the device picks the size frames are drawn at.</summary>
public struct UpscalerDescription : IEquatable<UpscalerDescription>
{
    public UpscaleMode Mode;
    public int OutputWidth;
    public int OutputHeight;

    /// <summary>
    /// Whether it also denoises the frames' traced light, as DLSS Ray Reconstruction does, in place of the renderer's own filters:
    /// only on devices with <see cref="Devices.GraphicsFeatures.RayReconstruction"/>, and every frame then gives it guides.
    /// </summary>
    public bool Denoises;

    public UpscalerDescription(UpscaleMode mode, int outputWidth, int outputHeight)
    {
        Mode = mode;
        OutputWidth = outputWidth;
        OutputHeight = outputHeight;
        Denoises = false;
    }

    public readonly bool Equals(UpscalerDescription other)
    {
        return Mode == other.Mode && OutputWidth == other.OutputWidth && OutputHeight == other.OutputHeight && Denoises == other.Denoises;
    }

    public override readonly bool Equals(object? obj)
    {
        if (obj is UpscalerDescription)
        {
            UpscalerDescription other = (UpscalerDescription)obj;
            return Equals(other);
        }

        return false;
    }

    public override readonly int GetHashCode()
    {
        return HashCode.Combine(Mode, OutputWidth, OutputHeight, Denoises);
    }
}
