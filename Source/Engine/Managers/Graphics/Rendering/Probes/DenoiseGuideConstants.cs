using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Probes;

/// <summary>The push constants of DenoiseGuides.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DenoiseGuideConstants
{
    public uint Frame;
    public uint DiffuseAlbedo;
    public uint SpecularAlbedo;
    public uint NormalRoughness;
}
