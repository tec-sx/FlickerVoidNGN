using System.Numerics;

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

    /// <summary>The sounds refused since the game began for want of a voice.</summary>
    public long Refused;

    public int Emitters;

    /// <summary>The emitters that play and hold no voice: out of hearing, or none was free.</summary>
    public int Quiet;

    /// <summary>All the voices playing of the Engine's 64, the music's too.</summary>
    public int Voices;

    /// <summary>The voices kept on a grid, the music's, that came after their start frame and lost their beginning.</summary>
    public long LateStarts;

    /// <summary>The most frames one of them missed.</summary>
    public long LatestStart;

    /// <summary>Where the ears are.</summary>
    public Vector3 Ears;
}
