namespace Straylight.Extensions.Presentation.Architect.Plans;

/// <summary>A room: its name and a point inside the walls that close it, and how much light it has with none of its own.</summary>
public sealed class PlanRoom
{
    public const float DefaultAmbient = 0.2f;
    public const float DefaultOutsideMuted = 0.8f;

    public string Name;
    public float X;
    public float Z;
    public float Ambient = DefaultAmbient;
    public float OutsideMuted = DefaultOutsideMuted;

    public PlanRoom(string name, float x, float z)
    {
        Name = name;
        X = x;
        Z = z;
    }
}
