using System.Numerics;
using Straylight.Extensions.Presentation.Architect.Making;
using Straylight.Extensions.Presentation.Architect.Plans;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Extensions.Presentation.Architect.Tests;

public sealed class DoorMakerTests
{
    [Fact]
    public void ADoorHingedAtTheRightAndOpeningOutTurnsItsFreeEdgeOut()
    {
        PlanDoor door = new PlanDoor();
        int count;

        DoorLeaf[] leaves = DoorMakerTestsBuilder.Leaves(door, out count);

        count.Should().Be(1);
        DoorLeaf leaf = leaves[0];
        leaf.Pivot.X.Should().BeApproximately(-0.58f, 1e-4f, "seen from outside, the right is the wall's start");
        leaf.Pivot.Z.Should().BeApproximately(-0.15f, 1e-4f, "the hinge is on the outer face");
        Quaternion turn = Quaternion.CreateFromAxisAngle(leaf.Axis, leaf.Open);
        Vector3 reach = leaf.Free - leaf.Pivot;
        Vector3 open = Vector3.Transform(reach, turn);
        open.Z.Should().BeLessThan(-1, "the open leaf stands out of the outer side");
        leaf.Handle.X.Should().BeApproximately(0.48f, 1e-4f, "the handle is in from the free edge");
        leaf.Handle.Y.Should().BeApproximately(1, 1e-4f);
    }

    [Fact]
    public void ADoorHingedAtTheTopTurnsUpAboutAnAxisAlongTheWall()
    {
        PlanDoor door = new PlanDoor();
        door.Hinge = DoorHingeType.Top;
        int count;

        DoorLeaf[] leaves = DoorMakerTestsBuilder.Leaves(door, out count);

        count.Should().Be(1);
        DoorLeaf leaf = leaves[0];
        leaf.Axis.X.Should().NotBe(0);
        leaf.Pivot.Y.Should().BeApproximately(2.08f, 1e-4f);
        Quaternion turn = Quaternion.CreateFromAxisAngle(leaf.Axis, leaf.Open);
        Vector3 open = Vector3.Transform(leaf.Free - leaf.Pivot, turn);
        open.Z.Should().BeLessThan(-1, "the free edge lifts out of the outer side");
    }

    [Fact]
    public void ADoorSlidingUpRisesByItsHeight()
    {
        PlanDoor door = new PlanDoor();
        door.Motion = DoorMotionType.Slide;
        door.Slide = DoorSlideType.Up;
        door.Double = true;
        int count;

        DoorLeaf[] leaves = DoorMakerTestsBuilder.Leaves(door, out count);

        count.Should().Be(1, "a door sliding up has one leaf");
        leaves[0].Slides.Should().BeTrue();
        leaves[0].Axis.Should().Be(Vector3.UnitY);
        leaves[0].Open.Should().BeApproximately(2.11f, 1e-3f);
        leaves[0].Near.Should().BeGreaterThan(DoorMakerTestsBuilder.Wall / 2, "it lies over the outer face");
    }

    [Fact]
    public void ADoubleDoorHasTwoLeavesThatMeetInTheMiddle()
    {
        PlanDoor door = new PlanDoor();
        door.Double = true;
        int count;

        DoorLeaf[] leaves = DoorMakerTestsBuilder.Leaves(door, out count);

        count.Should().Be(2);
        leaves[0].Pivot.X.Should().BeApproximately(-leaves[1].Pivot.X, 1e-4f);
        leaves[0].High.Should().BeLessThan(0.02f);
        leaves[1].Low.Should().BeGreaterThan(-0.02f);
    }

    [Fact]
    public void ALeafWithAWindowIsMadeRoundItWithAPaneInIt()
    {
        PlanDoor door = new PlanDoor();
        door.WindowWidth = 0.5f;
        int count;
        DoorLeaf[] leaves = DoorMakerTestsBuilder.Leaves(door, out count);
        OpeningShape shape = DoorMakerTestsBuilder.Doorway();
        DoorMaker maker = new DoorMaker();

        Solid? leaf = maker.MakeLeaf(in shape, door, in leaves[0]);
        Solid? glass = maker.MakeLeafGlass(door, in leaves[0]);

        leaves[0].HasWindow.Should().BeTrue();
        leaf.Should().NotBeNull();
        leaf!.Points.Length.Should().Be(32, "four blocks round the window");
        glass.Should().NotBeNull();
    }

    [Fact]
    public void AFrameRunsRoundADoorwayButItsFoot()
    {
        OpeningShape shape = DoorMakerTestsBuilder.Doorway();
        DoorMaker maker = new DoorMaker();

        Solid? frame = maker.MakeFrame(in shape, 0.06f, DoorMakerTestsBuilder.Wall);

        frame.Should().NotBeNull();
        frame!.Points.Length.Should().Be(24, "three bands: the two sides and the top");
    }
}
