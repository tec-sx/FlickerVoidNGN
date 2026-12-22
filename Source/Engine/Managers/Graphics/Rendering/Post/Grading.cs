using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>The mood's grade as shaders read it (Grading in Grade.hlsl): exposure, contrast, saturation, tint, the tonemapper and the power after it.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Grading
{
    public Vector3 Tint;
    public float Exposure;
    public float Contrast;
    public float Saturation;
    public uint Tonemapper;
    public float WhitePoint;
    public float Power;

    public static Grading From(LightingMood mood)
    {
        Grading grading = new Grading();
        grading.Tint = mood.Tint;
        grading.Exposure = mood.Exposure;
        grading.Contrast = mood.Contrast;
        grading.Saturation = mood.Saturation;
        grading.Tonemapper = (uint)mood.Tonemapper;
        grading.WhitePoint = mood.WhitePoint;
        grading.Power = mood.Power;
        return grading;
    }
}
