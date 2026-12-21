namespace Straylight.Engine.Managers.Graphics.Upscaling;

/// <summary>For tests: the NGX results the stand-in for DLSS answers with where DLSS would be asked; 0 lets a call succeed.</summary>
internal struct UpscalerAnswers
{
    public uint RenderSize;
    public uint Feature;
    public uint Evaluate;
}
