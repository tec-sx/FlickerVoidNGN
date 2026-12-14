using System.Numerics;

using Arch.Core;

namespace FlickerVoid.EngineLegacy.Animation.Animators;

/// <summary>
/// Asks the animation system to send one of a character's impulses (a flinch, a bump) through its joints: the character, the
/// impulse's name in its file, the way it pushes in the world, and how hard, one being the file's full turn.
/// </summary>
public readonly record struct AnimationImpulse(Entity Entity, string Impulse, Vector3 Direction, float Strength = 1);
