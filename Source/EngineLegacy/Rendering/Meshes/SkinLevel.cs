namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>How a mesh is skinned this frame: the level of detail drawn, the most weights a vertex blends, and the method forced on it, if any.</summary>
internal readonly record struct SkinLevel(int Level, int MaxWeights, SkinMethod? Method);
