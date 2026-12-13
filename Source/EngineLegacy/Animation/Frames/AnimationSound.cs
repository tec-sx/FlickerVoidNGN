using Arch.Core;

namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>A sound an animation asks to be played on an entity, such as a timeline's sound clip; the audio plays it there.</summary>
public readonly record struct AnimationSound(Entity Entity, string Sound, float Delay);
