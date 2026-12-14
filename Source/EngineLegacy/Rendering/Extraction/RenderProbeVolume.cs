using System.Numerics;

using FlickerVoid.EngineLegacy.Rendering.GlobalIllumination;

namespace FlickerVoid.EngineLegacy.Rendering.Extraction;

/// <summary>An irradiance volume and its center.</summary>
public readonly record struct RenderProbeVolume(IrradianceVolume Volume, Vector3 Center);
