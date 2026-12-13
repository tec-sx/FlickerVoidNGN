using System.Runtime.InteropServices;

namespace FlickerVoid.EngineLegacy.Rendering.Lighting;

/// <summary>Where a cluster's lights sit in <see cref="LightClusters.Indices"/>, as the lighting shader reads it: 8 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct ClusterRange(uint Offset, uint Count);

