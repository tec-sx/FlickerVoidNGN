using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>A wire from a node's output to an input pin of another node of a pose graph, by node id and pin name.</summary>
public sealed class GraphLink : IAnimationData
{
    public string From = "";

    public string To = "";

    public string Input = "";

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        From = reader.ReadString(data, "from", From);
        To = reader.ReadString(data, "to", To);
        Input = reader.ReadString(data, "input", Input);
    }
}
