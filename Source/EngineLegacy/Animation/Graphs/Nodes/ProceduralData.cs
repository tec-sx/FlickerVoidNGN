namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>What a procedural node compiled: the weights of its mask, null for every joint, and what its own kind compiled.</summary>
internal sealed record ProceduralData(float[]? Mask, object? Inner);
