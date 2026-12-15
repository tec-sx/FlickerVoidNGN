namespace Straylight.Framework.Presentation.Audio;

/// <summary>What Audio holds now and did in the last update.</summary>
public struct AudioStatistics
{
    /// <summary>The voices of sounds playing, of the Engine's 64.</summary>
    public int Sounds;

    /// <summary>Of those, the ones heard from a place.</summary>
    public int Placed;

    /// <summary>Of those, the ones walls dull.</summary>
    public int Occluded;

    /// <summary>The rays cast in the last update to find what stands between sounds and the ears.</summary>
    public int Rays;

    /// <summary>The sounds started since the game began, emitters' and scattered ones too; the music's loops, fills and shots not.</summary>
    public long Started;

    /// <summary>The voices the music plays: its loops, fills and shots.</summary>
    public int MusicVoices;
    public int Emitters;

    /// <summary>The arrangements on every bus's stack, held ones too.</summary>
    public int Arrangements;
    public int StretchedClips;
}
