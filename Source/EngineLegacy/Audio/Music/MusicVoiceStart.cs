using FlickerVoid.EngineLegacy.Audio.Mixing;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>
/// A sound a <see cref="MusicSequencer"/> starts on a mixer frame: a layer's clip on its pattern, a layer's fill or a shot played
/// once (no pattern), fading in over some frames. <see cref="Layer"/> and <see cref="Shot"/> are indices into the arrangement, -1 for none.
/// </summary>
public readonly record struct MusicVoiceStart(int Id, int Layer, int Shot, string Sound, long Frame, ClipPattern? Pattern, long FadeIn = 0);
