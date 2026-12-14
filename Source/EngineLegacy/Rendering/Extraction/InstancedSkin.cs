namespace FlickerVoid.EngineLegacy.Rendering.Extraction;

/// <summary>
/// Draws an entity's posed mesh as one of a crowd: skinned in the vertex shader of every pass that draws it, from the frame's
/// joints, with no posed vertex buffers, skinning work or traced structure of its own, in one instanced draw with every other
/// such mesh of the same part. It casts shadows, but rays don't see it.
/// </summary>
public struct InstancedSkin;
