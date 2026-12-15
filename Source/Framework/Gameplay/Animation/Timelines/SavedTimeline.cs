using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>A timeline as a save keeps it: its name, how far it played, and each binding's entity by its save id or name.</summary>
public sealed class SavedTimeline
{
    public string Timeline = "";

    public float Time;

    public Dictionary<string, string> Bindings = new Dictionary<string, string>();
}
