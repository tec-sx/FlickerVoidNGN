using System.Numerics;

namespace Straylight.Extensions.Props.Files;

/// <summary>A named place of a prop, riding one of its parts, with what is there: a light, a sound, a grip or a seat.</summary>
public struct PropHelper
{
    public string Name;
    public PropHelperType Type;

    /// <summary>The part it rides by its number in the file; -1 for the prop itself.</summary>
    public int Part;
    public Vector3 Position;
    public Quaternion Rotation;

    public Vector3 Color;
    public float Intensity;
    public float Range;

    /// <summary>Half the angle of a spot's cone in degrees; 0 for a light that shines everywhere.</summary>
    public float Cone;
    public bool Shadows;
    public bool IsOn;

    /// <summary>How much a flame's light trembles, 0 to 1.</summary>
    public float Flicker;

    /// <summary>The look that becomes another material while the light shines; -1 for none.</summary>
    public int GlowLook;
    public string GlowFile;

    public string Sound;
    public PropWhileType While;

    /// <summary>The animator's parameter that is 1 while somebody sits there, for a character whose setup has a clip for it.</summary>
    public string Parameter;
}
