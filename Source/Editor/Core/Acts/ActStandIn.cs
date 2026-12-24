using System.Text.Json.Nodes;

namespace Straylight.Editor.Core.Acts;

/// <summary>Somebody or something of the open level, or a character of the content, that stands in for a role on an act's stage.</summary>
public sealed class ActStandIn
{
    /// <summary>One by its name, with the kinds of its entity that are shown.</summary>
    public ActStandIn(string name, JsonObject kinds)
    {
        Name = name;
        Kinds = kinds;
    }

    public string Name { get; }

    public JsonObject Kinds { get; }
}
