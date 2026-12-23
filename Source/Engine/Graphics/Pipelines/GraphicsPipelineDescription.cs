using Straylight.Engine.Graphics.Textures;

namespace Straylight.Engine.Graphics.Pipelines;

/// <summary>
/// Shaders and fixed-function state of a draw. There is no vertex input: vertex shaders read their vertices from
/// bindless buffers with SV_VertexID, and resources come through push constants holding bindless indices.
/// </summary>
public sealed class GraphicsPipelineDescription
{
    public ShaderBytecode VertexShader;

    /// <summary>Null for draws that write depth alone.</summary>
    public ShaderBytecode? PixelShader;

    public PixelFormat[] ColorFormats;
    public PixelFormat DepthFormat;
    public PrimitiveTopology Topology;
    public CullMode CullMode = CullMode.Back;
    public DepthState Depth = DepthState.Disabled;

    /// <summary>Applied to every color target.</summary>
    public BlendMode Blend;

    /// <summary>Shown in debuggers and validation messages.</summary>
    public string? Name;

    /// <summary>The samples a pixel of the targets it draws into: 1 or 4.</summary>
    public int Samples = 1;

    public GraphicsPipelineDescription(ShaderBytecode vertexShader, ShaderBytecode? pixelShader, PixelFormat[] colorFormats)
    {
        VertexShader = vertexShader;
        PixelShader = pixelShader;
        ColorFormats = colorFormats;
    }
}
