using System.Text.Json.Nodes;

namespace Straylight.Editor.Core.Tests.Overlays;

/// <summary>Scene entries holding volumes and triggers, as the editor reads them.</summary>
internal sealed class VolumeOutlineTestsBuilder
{
    public JsonObject Parse(string json)
    {
        JsonNode? node = JsonNode.Parse(json);
        return node!.AsObject();
    }
}
