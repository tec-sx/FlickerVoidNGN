using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Rendering.Extraction;

/// <summary>A camera and where it stands.</summary>
public readonly record struct RenderCamera(Camera Camera, Transform Transform);
