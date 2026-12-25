using System.Globalization;
using System.Text;

namespace Straylight.Engine.Graphics.Rendering;

/// <summary>
/// What a frame was given that the picture cannot take: a number that is not finite, a lens that draws nothing or a direction with
/// no length. The scene's tables, the camera and the mood take any number the level above writes, so each is counted here where it
/// is read, and the renderer tells of them once.
/// </summary>
public sealed class OddNumbers
{
    /// <summary>The camera, drawn through the last whole one instead.</summary>
    public int Cameras;

    /// <summary>The mood, lit by the last whole one instead.</summary>
    public int Moods;

    /// <summary>A focus, a transition or a depth fade, taken as not given.</summary>
    public int Settings;

    /// <summary>Rows of the tables, left out of the frame.</summary>
    public int Meshes;
    public int Lights;
    public int FogVolumes;
    public int IndoorVolumes;
    public int ProbeVolumes;
    public int Batches;
    public int Decals;
    public int Coats;
    public int Waters;
    public int Touches;

    /// <summary>Poses, whose rows are drawn as their mesh stands unposed.</summary>
    public int Poses;

    public int Total
    {
        get
        {
            return Cameras + Moods + Settings + Meshes + Lights + FogVolumes + IndoorVolumes + ProbeVolumes + Batches + Decals + Coats + Waters + Touches + Poses;
        }
    }

    public void Reset()
    {
        Cameras = 0;
        Moods = 0;
        Settings = 0;
        Meshes = 0;
        Lights = 0;
        FogVolumes = 0;
        IndoorVolumes = 0;
        ProbeVolumes = 0;
        Batches = 0;
        Decals = 0;
        Coats = 0;
        Waters = 0;
        Touches = 0;
        Poses = 0;
    }

    /// <summary>The line the renderer logs, naming each kind with its count.</summary>
    public string Describe()
    {
        StringBuilder text = new StringBuilder(320);
        text.Append("A frame was given numbers the picture cannot take (not finite, a lens that draws nothing or a direction with no length):");
        int listed = 0;
        listed = Add(text, listed, Cameras, "camera, drawn through the last whole one", "cameras, drawn through the last whole one");
        listed = Add(text, listed, Moods, "mood, lit by the last whole one", "moods, lit by the last whole one");
        listed = Add(text, listed, Settings, "focus, transition or depth fade, taken as not given", "of focus, transition and depth fade, taken as not given");
        listed = Add(text, listed, Meshes, "mesh row", "mesh rows");
        listed = Add(text, listed, Lights, "light", "lights");
        listed = Add(text, listed, FogVolumes, "fog volume", "fog volumes");
        listed = Add(text, listed, IndoorVolumes, "indoor volume", "indoor volumes");
        listed = Add(text, listed, ProbeVolumes, "probe volume", "probe volumes");
        listed = Add(text, listed, Batches, "instance batch", "instance batches");
        listed = Add(text, listed, Decals, "decal", "decals");
        listed = Add(text, listed, Coats, "coat", "coats");
        listed = Add(text, listed, Waters, "water surface", "water surfaces");
        listed = Add(text, listed, Touches, "touch", "touches");
        listed = Add(text, listed, Poses, "pose, drawn unposed", "poses, drawn unposed");
        text.Append(". Rows are left out of the frame. This is told once until a frame comes without any.");
        return text.ToString();
    }

    private static int Add(StringBuilder text, int listed, int count, string one, string many)
    {
        if (count == 0)
        {
            return listed;
        }

        if (listed > 0)
        {
            text.Append(';');
        }

        text.Append(' ');
        text.Append(count.ToString(CultureInfo.InvariantCulture));
        text.Append(' ');
        if (count == 1)
        {
            text.Append(one);
        }
        else
        {
            text.Append(many);
        }

        return listed + 1;
    }
}
