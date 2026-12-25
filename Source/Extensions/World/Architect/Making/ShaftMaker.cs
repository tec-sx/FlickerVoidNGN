using System;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// Makes the solids of a lift, each about the middle of its shaft at a floor with the door toward +Z: a storey's stretch of the shaft,
/// the frame round a landing's door with its call plate, a leaf of a door, the cab, its handrail and its lamp, and an open platform.
/// </summary>
public sealed class ShaftMaker
{
    /// <summary>The thickness of the shaft's walls.</summary>
    public const float Wall = 0.1f;

    /// <summary>The height of its doors, less in a low storey.</summary>
    public const float DoorHeight = 2.1f;

    public const float LeafThickness = 0.03f;

    /// <summary>The height inside the cab.</summary>
    public const float CabHeight = 2.25f;

    /// <summary>The cab's floor stands this much over a storey's, so that neither shows through the other.</summary>
    public const float Sill = 0.006f;

    private const float Play = 0.02f;
    private const float Panel = 0.04f;
    private const float FrameWidth = 0.07f;
    private const float FrameOut = 0.025f;
    private const float PlateAside = 0.24f;
    private const float PlateHeight = 1.1f;
    private const float RailHeight = 0.95f;
    private const float Post = 0.04f;
    private const float LampThickness = 0.03f;

    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly Vector3[] _loop = new Vector3[4];

    /// <summary>How wide the door is: its leaves slide into the walls beside it.</summary>
    public static float GetOpening(PlanElevator elevator)
    {
        return MathF.Min(1.2f, (elevator.Width / 2) + Wall - 0.02f);
    }

    /// <summary>The shaft's outline in the plan, or a platform's with the play round it.</summary>
    public static Vector2[] GetHole(PlanElevator elevator)
    {
        float more = Wall;
        if (elevator.Platform)
        {
            more = Play;
        }

        float x = (elevator.Width / 2) + more;
        float z = (elevator.Depth / 2) + more;
        return new Vector2[] { ToPlan(elevator, -x, -z), ToPlan(elevator, x, -z), ToPlan(elevator, x, z), ToPlan(elevator, -x, z) };
    }

    /// <summary>A point of the shaft's own space seen from above, in the plan.</summary>
    public static Vector2 ToPlan(PlanElevator elevator, float x, float z)
    {
        float angle = elevator.Heading * MathF.PI / 180;
        float sine = MathF.Sin(angle);
        float cosine = MathF.Cos(angle);
        return new Vector2(elevator.X + (x * cosine) + (z * sine), elevator.Z - (x * sine) + (z * cosine));
    }

    /// <summary>The shaft from a storey's floor up to the height, open where the lift stops, closed at the top of the highest.</summary>
    public Solid? MakeShaft(PlanElevator elevator, float height, bool stops, bool highest)
    {
        _shells.Clear();
        float x = elevator.Width / 2;
        float z = elevator.Depth / 2;
        AddBox(-x - Wall, x + Wall, 0, height, -z - Wall, -z);
        AddBox(-x - Wall, -x, 0, height, -z, z);
        AddBox(x, x + Wall, 0, height, -z, z);
        if (highest)
        {
            AddBox(-x, x, height - Wall, height, -z, z);
        }

        if (!stops)
        {
            AddBox(-x - Wall, x + Wall, 0, height, z, z + Wall);
            return _shells.Build();
        }

        float half = GetOpening(elevator) / 2;
        float top = MathF.Min(DoorHeight, height - Wall);
        AddBox(-x - Wall, -half, 0, height, z, z + Wall);
        AddBox(half, x + Wall, 0, height, z, z + Wall);
        AddBox(-half, half, top, height, z, z + Wall);
        return _shells.Build();
    }

    /// <summary>The metal round a landing's door, with the plate one calls it at.</summary>
    public Solid? MakeFrame(PlanElevator elevator, float height)
    {
        _shells.Clear();
        float z = (elevator.Depth / 2) + Wall;
        float half = GetOpening(elevator) / 2;
        float top = MathF.Min(DoorHeight, height - Wall);
        AddBox(-half - FrameWidth, -half, 0, top + FrameWidth, z, z + FrameOut);
        AddBox(half, half + FrameWidth, 0, top + FrameWidth, z, z + FrameOut);
        AddBox(-half, half, top, top + FrameWidth, z, z + FrameOut);
        float plate = half + PlateAside;
        AddBox(plate - 0.05f, plate + 0.05f, PlateHeight - 0.1f, PlateHeight + 0.1f, z, z + 0.012f);
        AddBox(plate - 0.018f, plate + 0.018f, PlateHeight + 0.012f, PlateHeight + 0.048f, z + 0.012f, z + 0.022f);
        AddBox(plate - 0.018f, plate + 0.018f, PlateHeight - 0.048f, PlateHeight - 0.012f, z + 0.012f, z + 0.022f);
        return _shells.Build();
    }

    /// <summary>Where a landing's call button is, in the shaft's own space.</summary>
    public static Vector3 GetButton(PlanElevator elevator)
    {
        float half = GetOpening(elevator) / 2;
        return new Vector3(half + PlateAside, PlateHeight, (elevator.Depth / 2) + Wall + 0.012f);
    }

    /// <summary>One leaf of a door, from the middle of the doorway to its side at +X, standing on its origin.</summary>
    public Solid? MakeLeaf(PlanElevator elevator, float height)
    {
        _shells.Clear();
        float half = GetOpening(elevator) / 2;
        float top = MathF.Min(DoorHeight, height - Wall);
        AddBox(0.002f, half, 0, top, -LeafThickness / 2, LeafThickness / 2);
        return _shells.Build();
    }

    /// <summary>The cab: its floor, its walls open where the door is, and its roof.</summary>
    public Solid? MakeCab(PlanElevator elevator)
    {
        _shells.Clear();
        float x = (elevator.Width / 2) - Play;
        float z = (elevator.Depth / 2) - Play;
        AddBox(-x, x, -Wall + Sill, Sill, -z, z);
        if (elevator.Platform)
        {
            return _shells.Build();
        }

        float half = GetOpening(elevator) / 2;
        AddBox(-x, x, Sill, CabHeight, -z, -z + Panel);
        AddBox(-x, -x + Panel, Sill, CabHeight, -z + Panel, z);
        AddBox(x - Panel, x, Sill, CabHeight, -z + Panel, z);
        AddBox(-x, x, CabHeight, CabHeight + Panel, -z, z);
        AddBox(-x + Panel, -half, Sill, CabHeight, z - Panel, z);
        AddBox(half, x - Panel, Sill, CabHeight, z - Panel, z);
        AddBox(-half, half, DoorHeight, CabHeight, z - Panel, z);
        return _shells.Build();
    }

    /// <summary>The bar one holds along the cab's three walls, or the railing round an open platform.</summary>
    public Solid? MakeRail(PlanElevator elevator)
    {
        _shells.Clear();
        float x = (elevator.Width / 2) - Play - Panel;
        float z = (elevator.Depth / 2) - Play - Panel;
        float off = 0.045f;
        if (elevator.Platform)
        {
            off = 0;
        }

        AddBars(x - off, z, z - off, RailHeight);
        if (!elevator.Platform)
        {
            return _shells.Build();
        }

        AddBars(x, z, z, RailHeight / 2);
        for (int side = -1; side <= 1; side += 2)
        {
            AddPost(side * x, -z);
            AddPost(side * x, 0);
            AddPost(side * x, z);
        }

        return _shells.Build();
    }

    /// <summary>The plate under the cab's roof that lights it, about its own middle and turned so that its light, along -Z, shines down.</summary>
    public Solid? MakeLamp(PlanElevator elevator, out Transform place)
    {
        place = Transform.Identity;
        place.Position = new Vector3(0, CabHeight - LampThickness, 0);
        place.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        _shells.Clear();
        float x = MathF.Min(0.35f, elevator.Width / 4);
        float z = MathF.Min(0.35f, elevator.Depth / 4);
        AddBox(-x, x, -z, z, 0, LampThickness);
        return _shells.Build();
    }

    /// <summary>The middle of a door's leaves along the shaft's depth: a landing's in the shaft's wall, the cab's in its own.</summary>
    public static float GetLeafDepth(PlanElevator elevator, bool cab)
    {
        if (cab)
        {
            return (elevator.Depth / 2) - Play - (Panel / 2);
        }

        return (elevator.Depth / 2) + (Wall / 2);
    }

    private void AddBars(float x, float front, float back, float height)
    {
        float half = Post / 2;
        AddBox(-x - half, x + half, height - half, height + half, -back - half, -back + half);
        AddBox(-x - half, -x + half, height - half, height + half, -back + half, front);
        AddBox(x - half, x + half, height - half, height + half, -back + half, front);
    }

    private void AddPost(float x, float z)
    {
        float half = Post / 2;
        AddBox(x - half, x + half, Sill, RailHeight - half, z - half, z + half);
    }

    private void AddBox(float left, float right, float bottom, float top, float back, float front)
    {
        _loop[0] = new Vector3(left, bottom, back);
        _loop[1] = new Vector3(right, bottom, back);
        _loop[2] = new Vector3(right, bottom, front);
        _loop[3] = new Vector3(left, bottom, front);
        ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop);
        _shells.AddPrism(loop, new Vector3(0, top - bottom, 0));
    }
}
