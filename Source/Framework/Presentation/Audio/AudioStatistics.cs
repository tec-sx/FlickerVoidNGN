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

    /// <summary>The sounds started since the game began, emitters' too; voices others start on the Sound Manager, as the music's loops, not.</summary>
    public long Started;
    public int Emitters;
}
