using System.Text.Json;

using FlickerVoid.EngineLegacy.Rendering.Materials;
using FlickerVoid.EngineLegacy.Rendering.Serialization;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Materials;

/// <summary>Builds the parameters a shader declares and the material values to pack with them.</summary>
internal sealed class MaterialLayoutTestsBuilder
{
    private const string Declared = """
        {
          "parameters": [
            { "name": "wrap", "type": "float", "default": 0.25 },
            { "name": "emissive", "type": "color", "default": [0, 0, 0] },
            { "name": "texture", "type": "texture" }
          ]
        }
        """;

    public IReadOnlyList<ShaderParameter> Parameters { get; } = JsonSerializer.Deserialize(Declared, RenderingJsonContext.Default.ShaderParameters)!.Parameters;

    public static MasterFile Master(string json)
    {
        return JsonSerializer.Deserialize(json, RenderingJsonContext.Default.MasterFile)!;
    }

    public static MaterialFile Material(string json)
    {
        return JsonSerializer.Deserialize(json, RenderingJsonContext.Default.MaterialFile)!;
    }
}
