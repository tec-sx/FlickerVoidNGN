using Arch.Core;

namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>
/// A clip's event a character passed in the frame, sent on the game's events once the frame's animation is done: the character,
/// the event's name, the clip's, and how far into the frame it was reached, in seconds of game time.
/// </summary>
public readonly record struct AnimationEvent(Entity Character, string Name, string Clip, float Delay);
