namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>
/// What a node of a character's pose graph did on its last frame, for the setup editor and debug panels: whether it ran, the
/// pins it read, the value it gave, the joints it wrote, its cost when measured, a short line of what it does now and its readings.
/// </summary>
public sealed class NodeReport
{
    public bool Ran { get; internal set; }

    /// <summary>The value a value node gave; 0 for a pose node.</summary>
    public float Value { get; internal set; }

    /// <summary>The joints its pose was worked out at, or for a node that changes a pose, the joints it changed.</summary>
    public int Writes { get; internal set; }

    /// <summary>The seconds it took to work out its pose, averaged over the last frames while the instance measures costs; the output's is the whole graph's.</summary>
    public double Seconds { get; internal set; }

    /// <summary>Whether it ran but left its pose as it came, such as a node that changes a pose at a weight of 0 or skipped off screen.</summary>
    public bool Idle { get; set; }

    /// <summary>A few words of what it does now, such as "left locked"; empty when it has nothing to say.</summary>
    public string Summary { get; set; } = "";

    /// <summary>The names of the input pins it read.</summary>
    public List<string> Reads { get; } = [];

    public List<NodeReading> Readings { get; } = [];

    public void Add(string name, string value) => Readings.Add(new NodeReading(name, value));

    internal void Clear()
    {
        Ran = false;
        Idle = false;
        Value = 0;
        Writes = 0;
        Seconds = 0;
        Summary = "";
        Reads.Clear();
        Readings.Clear();
    }
}
