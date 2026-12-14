namespace FlickerVoid.EditorLegacy.Assets.Models;

/// <summary>
/// What the import popup's preview shows: the model, the take posing it (null for its rest pose), its skeleton and mesh or not,
/// and the camera's turn about it and height over it, in radians.
/// </summary>
public readonly record struct ModelPreviewView(string Model, string? Take, bool ShowsSkeleton, bool ShowsMesh, float Yaw, float Pitch);
