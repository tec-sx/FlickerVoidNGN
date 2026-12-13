namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>A timeline as a save keeps it: its name, how far it played, and each binding's entity by its save id or name.</summary>
public sealed class SavedTimeline
{
    public string Timeline { get; set; } = "";

    public float Time { get; set; }

    public Dictionary<string, string> Bindings { get; set; } = [];
}
