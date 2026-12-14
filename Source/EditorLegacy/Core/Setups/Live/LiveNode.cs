using FlickerVoid.EngineLegacy.Animation.Graphs;

namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>
/// What a node of a live character's pose graph did in one frame: whether it ran, whether it left its pose as it came, its value, the joints it wrote, its cost in
/// seconds, where it runs in the graph's order (from 1, 0 for none), a few words of what it does, the pins it read and its readings.
/// </summary>
public sealed record LiveNode(
    bool Ran,
    bool Idle,
    float Value,
    int Writes,
    double Seconds,
    int Order,
    string Summary,
    IReadOnlyList<string> Reads,
    IReadOnlyList<NodeReading> Readings);
