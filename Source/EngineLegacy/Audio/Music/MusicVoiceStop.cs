namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>A sound a <see cref="MusicSequencer"/> started that ends from a mixer frame, fading over some frames; one starting no sooner never sounds.</summary>
public readonly record struct MusicVoiceStop(int Id, long Frame, long Fade);
