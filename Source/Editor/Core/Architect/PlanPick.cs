using System.Numerics;

namespace Straylight.Editor.Core.Architect;

/// <summary>What a ray picked of a building: the part and its id, where the ray met it in the building's own space and, on a wall, how far along it and how high.</summary>
public struct PlanPick
{
    public PlanPartType Type;
    public int Id;
    public Vector3 Point;
    public float Along;
    public float Height;
    public float Distance;

    public static PlanPick None
    {
        get
        {
            PlanPick pick = new PlanPick();
            pick.Type = PlanPartType.None;
            pick.Id = -1;
            return pick;
        }
    }

    public bool IsNone
    {
        get { return Type == PlanPartType.None; }
    }
}
