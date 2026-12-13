namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>One thing a node of a character's pose graph tells of its last frame, such as Left foot: locked 0.31 s.</summary>
public readonly record struct NodeReading(string Name, string Value);
