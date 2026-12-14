namespace FlickerVoid.EngineLegacy.Animation.Clips;

/// <summary>
/// A window of a clip from and to a time in seconds in which a joint, or the character's root where it names none, is bent to
/// reach the game's target of a name, such as the right hand to a door's handle; what it warps.
/// </summary>
public readonly record struct ClipWarp(string Joint, string Target, float From, float To, WarpChannels Channels);
