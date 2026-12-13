using FlickerVoid.EngineLegacy.Rendering.Instancing;

namespace FlickerVoid.EngineLegacy.Rendering.Extraction;

/// <summary>A chunk entity's batch of copies, which the renderer reads but never changes.</summary>
public readonly record struct RenderInstanceBatch(int Id, InstanceBatch Batch);
