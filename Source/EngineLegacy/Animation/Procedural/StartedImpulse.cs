using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>An impulse the game started this frame: the character file's impulse by name, the way it pushes in skeleton space, and how hard.</summary>
public readonly record struct StartedImpulse(string Name, Vector3 Direction, float Strength);
