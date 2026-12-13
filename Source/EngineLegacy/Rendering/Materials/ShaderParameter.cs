using System.Text.Json;

namespace FlickerVoid.EngineLegacy.Rendering.Materials;

/// <summary>
/// A value a shader lets materials set, declared in its <c>Name.fvshader</c>: a float is written as a number, a colour as
/// an array of three, a texture as its content path (none by default); the optional limits are for editors.
/// </summary>
public sealed record ShaderParameter(string Name, ShaderParameterType Type, JsonElement Default)
{
    public float? Minimum { get; init; }

    public float? Maximum { get; init; }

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
