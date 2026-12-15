using System.Text.Json;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>
/// A value a shader lets materials set, declared in its <c>Name.slshader</c> or a master's file: a float is written as a number, a
/// colour as an array of three, a texture as the path of its source image (none by default); the limits are for editors.
/// </summary>
public sealed class ShaderParameter
{
    public string Name { get; set; } = "";

    public ShaderParameterType Type { get; set; }

    public JsonElement Default { get; set; }

    public float? Minimum { get; set; }

    public float? Maximum { get; set; }

    /// <summary>How many 32-bit values the parameter takes in the material's buffer.</summary>
    public int Components
    {
        get
        {
            switch (Type)
            {
                case ShaderParameterType.Color:
                    return 3;
                case ShaderParameterType.Texture:
                    return 2;
                default:
                    return 1;
            }
        }
    }
}
