using System;
using System.Numerics;

using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

public sealed class TransformGizmoTests
{
    private const int Size = 600;

    // Seen from the front, square, 15 m high on 600 pixels: 40 pixels a metre, so a handle of 90 pixels is 2.25 m long.
    private static TransformGizmo PlaceInFront(GizmoModeType mode)
    {
        TransformGizmoTestsBuilder builder = new TransformGizmoTestsBuilder();
        return builder.WithMode(mode).Build(Size);
    }

    [Fact]
    public void ReachesItsHandlesTheSameNumberOfPixelsWhateverTheZoom()
    {
        TransformGizmo gizmo = PlaceInFront(GizmoModeType.Move);

        gizmo.Origin.Should().Be(new Vector2(300, 300));
        gizmo.GetEnd(GizmoAxisType.X).X.Should().BeApproximately(300 + TransformGizmo.HandlePixels, 0.01f);
        gizmo.GetEnd(GizmoAxisType.Y).Y.Should().BeApproximately(300 - TransformGizmo.HandlePixels, 0.01f);
        gizmo.Length.Should().BeApproximately(2.25f, 1e-4f);
    }

    [Fact]
    public void FindsTheHandleNearAPixelAndHidesOneThatPointsAtTheCamera()
    {
        TransformGizmo gizmo = PlaceInFront(GizmoModeType.Move);

        gizmo.HitTest(new Vector2(350, 304)).Should().Be(GizmoAxisType.X);
        gizmo.HitTest(new Vector2(297, 250)).Should().Be(GizmoAxisType.Y);
        gizmo.HitTest(new Vector2(450, 450)).Should().Be(GizmoAxisType.None);
        gizmo.IsShown(GizmoAxisType.Z).Should().BeFalse("the Z axis points straight at the camera");
    }

    [Fact]
    public void MovesAlongTheAxisByTheDragSeenOnIt()
    {
        TransformGizmo gizmo = PlaceInFront(GizmoModeType.Move);
        gizmo.Begin(GizmoAxisType.X, new Vector2(350, 300));

        Vector3 moved = gizmo.GetMoved(new Vector2(390, 330), false);
        Vector3 snapped = gizmo.GetMoved(new Vector2(397, 330), true);

        moved.X.Should().BeApproximately(1, 1e-4f, "40 pixels are a metre and the drag down is off the axis");
        moved.Y.Should().Be(0);
        snapped.X.Should().BeApproximately(1.25f, 1e-4f, "snapping keeps to quarter metres");
    }

    [Fact]
    public void TurnsAboutTheRingsAxisByTheDragAlongIt()
    {
        TransformGizmo gizmo = PlaceInFront(GizmoModeType.Rotate);
        Vector2 onRing = new Vector2(300 + TransformGizmo.HandlePixels, 300);
        gizmo.HitTest(onRing).Should().Be(GizmoAxisType.Z);
        gizmo.Begin(GizmoAxisType.Z, onRing);

        float quarter = TransformGizmo.HandlePixels * MathF.PI / 2;
        Quaternion turned = gizmo.GetTurned(onRing - new Vector2(0, quarter), false);
        Quaternion snapped = gizmo.GetTurned(onRing - new Vector2(0, quarter * 0.3f), true);

        Vector3 x = Vector3.Transform(Vector3.UnitX, turned);
        x.X.Should().BeApproximately(0, 1e-3f);
        x.Y.Should().BeApproximately(1, 1e-3f, "dragging up the ring's right side turns X towards Y");
        Vector3 snappedX = Vector3.Transform(Vector3.UnitX, snapped);
        float degrees = MathF.Atan2(snappedX.Y, snappedX.X) * 180 / MathF.PI;
        degrees.Should().BeApproximately(30, 1e-2f, "27 degrees snap to 30");
    }

    [Fact]
    public void ScalesOneAxisOrAllFromTheMiddle()
    {
        TransformGizmo gizmo = PlaceInFront(GizmoModeType.Scale);
        Vector3 start = new Vector3(1, 2, 3);
        gizmo.Begin(GizmoAxisType.X, new Vector2(390, 300));

        Vector3 wider = gizmo.GetScaled(new Vector2(480, 300), start, false);

        wider.Should().Be(new Vector3(2, 2, 3));
        gizmo.HitTest(new Vector2(302, 298)).Should().Be(GizmoAxisType.All);
        gizmo.Begin(GizmoAxisType.All, new Vector2(300, 300));
        Vector3 all = gizmo.GetScaled(new Vector2(345, 300), start, false);
        all.X.Should().BeApproximately(1.5f, 1e-4f);
        all.Z.Should().BeApproximately(4.5f, 1e-4f);
    }
}
