using System.Text.Json.Nodes;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

/// <summary>The field the inspector makes for two numbers of a row held in memory, whose kind keeps a tiling within 0.01 to 1000.</summary>
internal sealed class PairFieldViewModelTestsBuilder
{
    private readonly RangedRoot _root = new RangedRoot("{ \"tiling\": [1, 2.35], \"altitude\": [0, 40], \"material\": \"Tar.slmat\" }").WithRange("tiling", 0.01, 1000);

    public int Writes
    {
        get { return _root.Writes; }
    }

    public PairFieldViewModel Build(string key)
    {
        JsonFieldValue value = new JsonFieldValue(_root, "decal", new string[] { key }, null);
        return (PairFieldViewModel)FieldFactory.Create(value);
    }

    /// <summary>The whole row as it is held now.</summary>
    public string Held()
    {
        return _root.Read()!.ToJsonString();
    }

    public void Hold(string key, string json)
    {
        _root.Read()![key] = JsonNode.Parse(json);
    }
}
