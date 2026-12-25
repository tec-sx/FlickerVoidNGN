using System;
using System.Collections.Generic;

namespace Straylight.Engine.Graphics.Materials;

/// <summary>
/// A <c>Name.slmaster</c> file, a master material: how light treats its surfaces and the parameters of its own that its instances
/// set, after the scene shader's, read by the <c>SurfaceOf</c> function of the <c>Name.hlsl</c> beside it, which the content build
/// compiles into the master's geometry pass (<c>Name.GeometryMain.spv</c>), or for glass its transparent pass
/// (<c>Name.TransparentMain.spv</c>), and once more (<c>NameLaid.GeometryMain.spv</c>) for draws that have more to them than a flat
/// painting, so the rest pay nothing for it.
/// </summary>
public sealed class MasterFile
{
    public const string Extension = ".slmaster";

    public const string GeometryEntryPoint = "GeometryMain";

    public const string TransparentEntryPoint = "TransparentMain";

    public ShadingModel ShadingModel { get; set; }

    /// <summary>Whether both sides of its surfaces are drawn, the back's normal turned toward the camera, as cards of leaves need.</summary>
    public bool TwoSided { get; set; }

    /// <summary>Whether its surfaces move as their batch's <c>SwayProfile</c> says; the rest pay nothing for it.</summary>
    public bool Sways { get; set; }

    public List<ShaderParameter> Parameters { get; set; } = new List<ShaderParameter>();

    /// <summary>The pixel shader the content build compiles for the master: the transparent pass's for glass, else the geometry pass's.</summary>
    public string EntryPoint
    {
        get
        {
            if (ShadingModel == ShadingModel.Glass)
            {
                return TransparentEntryPoint;
            }

            return GeometryEntryPoint;
        }
    }

    /// <summary>The path of a master's compiled pixel shader for the entry point, beside its file: the plain one, or the laid one.</summary>
    public static string GetShaderPath(string masterPath, string entryPoint, bool laid)
    {
        int length = masterPath.Length - Extension.Length;
        ReadOnlySpan<char> stem = masterPath.AsSpan(0, length);
        string dot = laid ? "Laid." : ".";
        return string.Concat(stem, dot, entryPoint, ".spv");
    }

    public static bool IsMaster(string path)
    {
        return path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);
    }
}
