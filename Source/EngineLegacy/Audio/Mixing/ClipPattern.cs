namespace FlickerVoid.EngineLegacy.Audio.Mixing;

/// <summary>
/// Where a clip sounds on a stretch of music, in mixer frames: a region of <paramref name="Length"/> frames that starts over when
/// it ends (0 never does), the frames of it the clip sounds on (<paramref name="From"/> to <paramref name="To"/>), the period its
/// file starts over on within them, how far into its file it is at <paramref name="From"/>, and the frame of the region a voice
/// playing it begins at.
/// </summary>
public readonly record struct ClipPattern(double Length, double From, double To, double Period, double Offset = 0, double Start = 0);
