using System;
using System.Globalization;

namespace Straylight.Samples.Courtyard;

/// <summary>How much the stress yard holds: <c>--lights</c>, <c>--shadowed</c>, <c>--props</c>, <c>--crowd</c>, <c>--fog</c> and <c>--hour</c>.</summary>
public sealed class StressCounts
{
    public int Lights = 200;
    public int ShadowedLights = 8;
    public int Props = 600;
    public int Crowd = 100;
    public int FogVolumes = 6;
    public float Hour = 22;
    public int Seed = 7;

    public static StressCounts FromArguments(string[] args)
    {
        StressCounts counts = new StressCounts();
        counts.Lights = ReadInt(args, "--lights", counts.Lights);
        counts.ShadowedLights = ReadInt(args, "--shadowed", counts.ShadowedLights);
        counts.Props = ReadInt(args, "--props", counts.Props);
        counts.Crowd = ReadInt(args, "--crowd", counts.Crowd);
        counts.FogVolumes = ReadInt(args, "--fog", counts.FogVolumes);
        counts.Hour = ReadInt(args, "--hour", (int)counts.Hour);
        return counts;
    }

    public override string ToString()
    {
        return Lights + " lights (" + ShadowedLights + " shadowed), " + Props + " props, " + Crowd + " walkers, " + FogVolumes + " fog volumes, hour " + Hour.ToString("0", CultureInfo.InvariantCulture);
    }

    private static int ReadInt(string[] args, string name, int fallback)
    {
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == name)
            {
                int value;
                if (int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= 0)
                {
                    return value;
                }
            }
        }

        return fallback;
    }
}
