using System;
using Straylight.Extensions.Gameplay.Architect.Making;
using Straylight.Extensions.Gameplay.Architect.Plans;

namespace Straylight.Extensions.Gameplay.Architect.Tests;

/// <summary>A doorway of 1.2 by 2.1 metres on the floor of a wall 0.3 thick, and the leaves a door makes in it.</summary>
internal static class DoorMakerTestsBuilder
{
    public const float Wall = 0.3f;

    public static OpeningShape Doorway()
    {
        OpeningShape shape = new OpeningShape();
        shape.Along = 3;
        shape.Width = 1.2f;
        shape.Bottom = 0;
        shape.Top = 2.1f;
        return shape;
    }

    public static DoorLeaf[] Leaves(PlanDoor door, out int count)
    {
        DoorLeaf[] leaves = new DoorLeaf[2];
        OpeningShape shape = Doorway();
        Span<DoorLeaf> into = new Span<DoorLeaf>(leaves);
        count = DoorMaker.GetLeaves(in shape, Wall, door, into);
        return leaves;
    }
}
