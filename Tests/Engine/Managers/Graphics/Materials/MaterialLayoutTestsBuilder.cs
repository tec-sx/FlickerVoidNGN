using System.Collections.Generic;
using System.IO;
using System.Text;

using Straylight.Engine.Managers.Graphics.Materials;

namespace Straylight.Engine.Managers.Graphics.Tests.Materials;

/// <summary>Builds the parameters a shader declares and the material values to pack with them, read as the table reads files.</summary>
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

    public MaterialLayoutTestsBuilder()
    {
        ShaderParametersLoader loader = new ShaderParametersLoader();
        Parameters = loader.Load(Open(Declared), "Test.fvparams").Parameters;
    }

    public List<ShaderParameter> Parameters { get; }

    public static MasterFile Master(string json)
    {
        MasterFileLoader loader = new MasterFileLoader();
        return loader.Load(Open(json), "Test.fvmaster");
    }

    public static MaterialFile Material(string json)
    {
        MaterialFileLoader loader = new MaterialFileLoader();
        return loader.Load(Open(json), "Test.fvmat");
    }

    private static MemoryStream Open(string json)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        return new MemoryStream(bytes);
    }
}
