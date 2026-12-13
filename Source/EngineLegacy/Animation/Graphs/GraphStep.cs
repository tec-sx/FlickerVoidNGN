namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>One run of a pose node in its graph's order: the node, and for a node run once per input the input, else -1.</summary>
internal readonly record struct GraphStep(int Node, int Part);
