using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.Lighting;

namespace FlickerVoid.EngineLegacy.Rendering.Extraction;

/// <summary>A spot light, where it stands and where it points.</summary>
public readonly record struct RenderSpotLight(SpotLight Light, Vector3 Position, Quaternion Rotation);
