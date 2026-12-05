namespace FlickerVoid.Engine.Animation.Frames;

/// <summary>What a scope played when the game was saved: the clip, take or blend space, and the time and phase of its play.</summary>
public sealed record SavedPlay(string Plays, float Time, float Phase);
