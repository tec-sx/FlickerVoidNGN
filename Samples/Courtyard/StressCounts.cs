using Straylight.Framework;

namespace Straylight.Samples.Courtyard;

/// <summary>How much the stress yard holds: <c>--lights</c>, <c>--shadowed</c>, <c>--props</c>, <c>--crowd</c> and <c>--fog</c>.</summary>
public sealed class StressCounts
{
    public int Lights = 200;
    public int ShadowedLights = 8;
    public int Props = 600;
    public int Crowd = 100;
    public int FogVolumes = 6;
    public float Hour = 22;
    public int Seed = 7;

    public static StressCounts Read(CommandLine line)
    {
        StressCounts counts = new StressCounts();
        counts.Lights = line.ReadInteger("--lights", counts.Lights);
        counts.ShadowedLights = line.ReadInteger("--shadowed", counts.ShadowedLights);
        counts.Props = line.ReadInteger("--props", counts.Props);
        counts.Crowd = line.ReadInteger("--crowd", counts.Crowd);
        counts.FogVolumes = line.ReadInteger("--fog", counts.FogVolumes);
        return counts;
    }

    public override string ToString()
    {
        return Lights + " lights (" + ShadowedLights + " shadowed), " + Props + " props, " + Crowd + " walkers, " + FogVolumes + " fog volumes";
    }
}
