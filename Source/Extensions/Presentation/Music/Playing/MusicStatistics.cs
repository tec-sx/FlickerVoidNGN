namespace Straylight.Extensions.Presentation.Music.Playing;

/// <summary>What the music holds now.</summary>
public struct MusicStatistics
{
    /// <summary>The voices the music plays, of the Engine's 64: its loops, fills and shots.</summary>
    public int Voices;

    /// <summary>The arrangements on every bus's stack, held ones too.</summary>
    public int Arrangements;

    /// <summary>The clips stretched to another tempo and kept.</summary>
    public int StretchedClips;

    /// <summary>The frames ahead of the mixer changes are sent now.</summary>
    public int Lookahead;
}
