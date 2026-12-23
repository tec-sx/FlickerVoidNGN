namespace Straylight.Extensions.Architect.Plans;

/// <summary>A room: its name and a point inside the walls that close it, how much light it has with none of its own, how much of the outside is not heard in it and how much it echoes.</summary>
public sealed class PlanRoom
{
    public const float DefaultAmbient = 0.2f;
    public const float DefaultOutsideMuted = 0.8f;
    public const float DefaultReverb = 0.3f;

    public string Name;
    public float X;
    public float Z;
    public float Ambient = DefaultAmbient;
    public float OutsideMuted = DefaultOutsideMuted;

    /// <summary>How much of a sound comes back from its walls, 0 to 1; 0 for a room that is none to the ear.</summary>
    public float Reverb = DefaultReverb;

    public PlanRoom(string name, float x, float z)
    {
        Name = name;
        X = x;
        Z = z;
    }
}
