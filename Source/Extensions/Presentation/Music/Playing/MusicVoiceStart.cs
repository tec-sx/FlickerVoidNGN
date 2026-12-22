using Straylight.Framework.Presentation.Audio.Tempo;

namespace Straylight.Extensions.Presentation.Music.Playing;

/// <summary>
/// A voice the sequencer starts on a mixer frame: a clip of a layer on its pattern (it loops), or a fill of a layer or a shot,
/// played once. <see cref="Clip"/>, <see cref="Fill"/> and <see cref="Shot"/> are indexes, -1 for none.
/// </summary>
public readonly struct MusicVoiceStart
{
    public readonly int Id;
    public readonly int Layer;
    public readonly int Clip;
    public readonly int Fill;
    public readonly int Shot;
    public readonly long Frame;
    public readonly bool HasPattern;
    public readonly ClipPattern Pattern;
    public readonly long FadeIn;

    public MusicVoiceStart(int id, int layer, int clip, int fill, int shot, long frame, bool hasPattern, ClipPattern pattern, long fadeIn)
    {
        Id = id;
        Layer = layer;
        Clip = clip;
        Fill = fill;
        Shot = shot;
        Frame = frame;
        HasPattern = hasPattern;
        Pattern = pattern;
        FadeIn = fadeIn;
    }
}
