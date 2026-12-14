using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.Lighting;

namespace FlickerVoid.EngineLegacy.Rendering.Extraction;

/// <summary>A point light and where it stands.</summary>
public readonly record struct RenderPointLight(PointLight Light, Vector3 Position);
