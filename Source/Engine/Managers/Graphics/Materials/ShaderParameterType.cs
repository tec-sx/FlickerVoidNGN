namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>What a material parameter holds, which decides its size in the material's buffer.</summary>
public enum ShaderParameterType
{
    /// <summary>One float.</summary>
    Float,

    /// <summary>A linear RGB colour, three floats.</summary>
    Color,

    /// <summary>A texture named by its source file, packed as the bindless indices of its image and its relief.</summary>
    Texture,
}
