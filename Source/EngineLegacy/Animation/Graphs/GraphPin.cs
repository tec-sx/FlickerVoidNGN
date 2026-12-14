namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>An input pin of a pose graph node: its name, as links name it, what it takes, and the value it gives while unlinked.</summary>
public readonly record struct GraphPin(string Name, PinKind Kind, float Default = 0)
{
    public static GraphPin Pose(string name) => new(name, PinKind.Pose);

    public static GraphPin Value(string name, float initial = 0) => new(name, PinKind.Value, initial);
}
