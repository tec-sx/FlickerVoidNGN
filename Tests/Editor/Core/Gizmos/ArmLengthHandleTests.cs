using System.Numerics;

using Straylight.Editor.Core.Gizmos;

namespace Straylight.Editor.Core.Tests.Gizmos;

public sealed class ArmLengthHandleTests
{
    private const int Width = ArmLengthHandleTestsBuilder.Width;
    private const int Height = ArmLengthHandleTestsBuilder.Height;

    private readonly ArmLengthHandleTestsBuilder _builder = new ArmLengthHandleTestsBuilder();

    [Fact]
    public void TheArrowIsLongerThanTheGizmo()
    {
        ArmLengthHandle handle = _builder.Build();
        TransformGizmo gizmo = new TransformGizmo();

        float arrow = handle.GetArrowLength(_builder.Camera, _builder.End, Height);
        float handles = gizmo.GetHandleLength(_builder.Camera, _builder.End, Height);

        arrow.Should().BeGreaterThan(handles);
    }

    [Fact]
    public void DraggingTowardTheOriginShortensTheArm()
    {
        ArmLengthHandle handle = _builder.Build();
        Vector2 start = _builder.PixelAt(handle, 0.6f);
        float length = handle.GetArrowLength(_builder.Camera, _builder.End, Height);
        Vector3 grabbed = _builder.ToOrigin * (length * 0.6f);
        Vector2 end = _builder.PixelOf(grabbed + (_builder.ToOrigin * 2));

        bool dragging = handle.BeginDrag(_builder.Camera, _builder.End, _builder.ToOrigin, 10, start, Width, Height);
        float dragged = handle.Drag(_builder.Camera, end, Width, Height);

        dragging.Should().BeTrue();
        dragged.Should().BeApproximately(8, 1e-2f);
    }

    [Fact]
    public void DraggingAwayLengthensTheArmAndItNeverGoesBelowZero()
    {
        ArmLengthHandle handle = _builder.Build();
        Vector2 start = _builder.PixelAt(handle, 0.6f);
        float length = handle.GetArrowLength(_builder.Camera, _builder.End, Height);
        Vector3 grabbed = _builder.ToOrigin * (length * 0.6f);
        Vector2 away = _builder.PixelOf(grabbed - (_builder.ToOrigin * 3));
        Vector2 past = _builder.PixelOf(grabbed + (_builder.ToOrigin * 5));
        handle.BeginDrag(_builder.Camera, _builder.End, _builder.ToOrigin, 2, start, Width, Height);

        float longer = handle.Drag(_builder.Camera, away, Width, Height);
        float shortest = handle.Drag(_builder.Camera, past, Width, Height);

        longer.Should().BeApproximately(5, 1e-2f);
        shortest.Should().Be(0);
    }

    [Fact]
    public void AClickOffTheArrowOrOnItsFootDoesNotGrabIt()
    {
        ArmLengthHandle handle = _builder.Build();
        Vector2 foot = _builder.PixelAt(handle, 0.05f);
        Vector2 aside = _builder.PixelAt(handle, 0.6f) + new Vector2(0, 40);

        handle.BeginDrag(_builder.Camera, _builder.End, _builder.ToOrigin, 10, foot, Width, Height).Should().BeFalse("the camera gizmo's rings meet it there");
        handle.BeginDrag(_builder.Camera, _builder.End, _builder.ToOrigin, 10, aside, Width, Height).Should().BeFalse();
    }
}
