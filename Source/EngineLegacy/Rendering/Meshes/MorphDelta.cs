using System.Numerics;
using System.Runtime.InteropServices;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>How far one of the model's morphs moves a vertex at full weight: the morph, then the change of its position and normal. 28 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct MorphDelta(int Morph, Vector3 Position, Vector3 Normal);
