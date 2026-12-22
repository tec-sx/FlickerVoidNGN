using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>A sound a layer plays once when a cue it sounds in starts (over the bars before it) or ends (from the line it leaves on).</summary>
public sealed class MusicFill
{
    /// <summary>The cue's name.</summary>
    public Tag Cue;
    public MusicFillKindType Kind;
    public string Sound;

    public MusicFill(Tag cue, MusicFillKindType kind, string sound)
    {
        Cue = cue;
        Kind = kind;
        Sound = sound;
    }
}
