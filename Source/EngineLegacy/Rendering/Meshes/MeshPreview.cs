namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// The level of detail and skinning a mesh is shown with in the editor, in place of the ones its size on screen and its model choose
/// (a level below 0 and no method keep those); never saved.
/// </summary>
public readonly record struct MeshPreview(int Level, SkinMethod? Method);
