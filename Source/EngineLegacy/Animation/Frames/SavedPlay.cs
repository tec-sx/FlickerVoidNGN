namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>
/// What a scope played when the game was saved: the clip, take or blend space, the time and phase of its play, and whether a
/// timeline held the scope.
/// </summary>
public sealed record SavedPlay(string Plays, float Time, float Phase, bool Held = false);
