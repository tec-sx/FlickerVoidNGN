namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>An input pin of a pose graph node: its name, as links name it, what it takes, and the value it gives while unlinked.</summary>
public readonly struct GraphPin
{
    public readonly string Name;

    public readonly PinKind Kind;

    public readonly float Default;

    public GraphPin(string name, PinKind kind, float initial = 0)
    {
        Name = name;
        Kind = kind;
        Default = initial;
    }

    public static GraphPin Pose(string name)
    {
        return new GraphPin(name, PinKind.Pose);
    }

    public static GraphPin Value(string name, float initial = 0)
    {
        return new GraphPin(name, PinKind.Value, initial);
    }
}
