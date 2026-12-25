using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Tests.Gizmos;

public sealed class ModalTransformTests
{
    private readonly ModalTransformTestsBuilder _builder = new ModalTransformTestsBuilder();

    [Fact]
    public void AMoveKeepsWhatMovesUnderTheMouseInTheViewsPlane()
    {
        ModalTransform transform = _builder.Start(GizmoMode.Move);

        transform.MoveMouse(new Vector2(500, 250), false);

        Vector3 moved = ModalTransformTestsBuilder.Moved(transform, Vector3.Zero);
        Vector2 seen = _builder.Camera.Project(moved, ModalTransformTestsBuilder.Width, ModalTransformTestsBuilder.Height);
        moved.Z.Should().BeApproximately(0, 0.001f);
        seen.X.Should().BeApproximately(500, 0.5f);
        seen.Y.Should().BeApproximately(250, 0.5f);
    }

    [Fact]
    public void XLocksTheMoveToTheGlobalAxisASecondXToTheLocalOneAndAThirdFreesIt()
    {
        _builder.Local = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4);
        ModalTransform transform = _builder.Start(GizmoMode.Move);
        transform.MoveMouse(new Vector2(500, 250), false);

        transform.PressAxis(0, false);
        Vector3 global = ModalTransformTestsBuilder.Moved(transform, Vector3.Zero);
        bool globalIsLocal = transform.IsLocal;
        transform.PressAxis(0, false);
        Vector3 local = ModalTransformTestsBuilder.Moved(transform, Vector3.Zero);
        bool localIsLocal = transform.IsLocal;
        transform.PressAxis(0, false);

        global.Y.Should().BeApproximately(0, 0.001f);
        global.X.Should().BeGreaterThan(0);
        globalIsLocal.Should().BeFalse();
        localIsLocal.Should().BeTrue();
        local.X.Should().BeApproximately(local.Y, 0.001f, "the local X runs at 45 degrees");
        transform.Axes.Should().Be(0);
    }

    [Fact]
    public void ShiftZLocksTheMoveToThePlaneWithoutZ()
    {
        _builder.Camera.LookAt(Vector3.Zero, 0.6f, -0.5f, 10);
        ModalTransform transform = _builder.Start(GizmoMode.Move);

        transform.PressAxis(2, true);
        transform.MoveMouse(new Vector2(450, 240), false);

        Vector3 moved = ModalTransformTestsBuilder.Moved(transform, Vector3.Zero);
        transform.Axes.Should().Be(3);
        moved.Z.Should().BeApproximately(0, 0.001f);
        moved.Length().Should().BeGreaterThan(0.1f);
    }

    [Fact]
    public void TypedNumbersSetTheMoveAndTheMouseIsLeftOut()
    {
        ModalTransform transform = _builder.Start(GizmoMode.Move);
        transform.PressAxis(1, false);

        ModalTransformTestsBuilder.Type(transform, "2.5");
        transform.MoveMouse(new Vector2(700, 100), false);
        Vector3 typed = ModalTransformTestsBuilder.Moved(transform, Vector3.Zero);
        transform.TypeKey(ViewportKey.Backspace);
        transform.TypeKey(ViewportKey.Minus);
        Vector3 negated = ModalTransformTestsBuilder.Moved(transform, Vector3.Zero);

        typed.Should().Be(new Vector3(0, 2.5f, 0));
        negated.Y.Should().BeApproximately(-2, 0.0001f);
        transform.Describe().Should().Be("Move -2. m along global Y");
    }

    [Fact]
    public void SnappingRoundsTheMoveToItsStep()
    {
        ModalTransform transform = _builder.Start(GizmoMode.Move);
        transform.PressAxis(0, false);
        transform.SetSnap(true, 0.5f, 15, 0.25f);
        Vector2 perMetre = _builder.Camera.Project(Vector3.UnitX, ModalTransformTestsBuilder.Width, ModalTransformTestsBuilder.Height);
        float pixels = perMetre.X - ModalTransformTestsBuilder.Middle.X;

        transform.MoveMouse(new Vector2(400 + (pixels * 1.3f), 300), false);

        ModalTransformTestsBuilder.Moved(transform, Vector3.Zero).X.Should().BeApproximately(1.5f, 0.0001f);
    }

    [Fact]
    public void ShiftMovesTenTimesSlower()
    {
        ModalTransform fast = _builder.Start(GizmoMode.Move);
        ModalTransform slow = _builder.Start(GizmoMode.Move);

        fast.MoveMouse(new Vector2(500, 300), false);
        slow.MoveMouse(new Vector2(500, 300), true);

        float fastX = ModalTransformTestsBuilder.Moved(fast, Vector3.Zero).X;
        float slowX = ModalTransformTestsBuilder.Moved(slow, Vector3.Zero).X;
        slowX.Should().BeApproximately(fastX / 10, 0.001f);
    }

    [Fact]
    public void ARotationFollowsTheMouseRoundThePivot()
    {
        _builder.Mouse = new Vector2(500, 300);
        ModalTransform transform = _builder.Start(GizmoMode.Rotate);

        transform.MoveMouse(new Vector2(470, 230), false);
        transform.MoveMouse(new Vector2(400, 200), false);

        Vector3 turned = ModalTransformTestsBuilder.Moved(transform, Vector3.UnitX);
        turned.X.Should().BeApproximately(0, 0.01f);
        turned.Y.Should().BeApproximately(1, 0.01f, "a quarter turn up, as the mouse went");
        turned.Z.Should().BeApproximately(0, 0.01f);
    }

    [Fact]
    public void RZAndATypedAngleTurnAboutZ()
    {
        ModalTransform transform = _builder.Start(GizmoMode.Rotate);
        transform.PressAxis(2, false);

        ModalTransformTestsBuilder.Type(transform, "90");

        Vector3 turned = ModalTransformTestsBuilder.Moved(transform, Vector3.UnitX);
        turned.X.Should().BeApproximately(0, 0.0001f);
        turned.Y.Should().BeApproximately(1, 0.0001f);
        transform.Describe().Should().Be("Rotate 90° about global Z");
    }

    [Fact]
    public void AScaleFollowsTheMousesDistanceFromThePivotAndAnAxisLocksIt()
    {
        _builder.Mouse = new Vector2(500, 300);
        ModalTransform uniform = _builder.Start(GizmoMode.Scale);
        ModalTransform alongX = _builder.Start(GizmoMode.Scale);
        alongX.PressAxis(0, false);

        uniform.MoveMouse(new Vector2(400, 100), false);
        alongX.MoveMouse(new Vector2(400, 100), false);

        ModalTransformTestsBuilder.Moved(uniform, Vector3.One).Should().Be(new Vector3(2, 2, 2));
        Vector3 stretched = ModalTransformTestsBuilder.Moved(alongX, Vector3.One);
        stretched.X.Should().BeApproximately(2, 0.0001f);
        stretched.Y.Should().BeApproximately(1, 0.0001f);
    }

    [Fact]
    public void AnotherModesKeyStartsItOverFromWhereTheMouseIs()
    {
        ModalTransform transform = _builder.Start(GizmoMode.Move);
        transform.PressAxis(0, false);
        transform.MoveMouse(new Vector2(600, 300), false);

        transform.SetMode(GizmoMode.Rotate);

        transform.Mode.Should().Be(GizmoMode.Rotate);
        transform.Axes.Should().Be(0);
        ModalTransformTestsBuilder.Moved(transform, Vector3.UnitX).Should().Be(Vector3.UnitX);
    }

    [Fact]
    public void AnEntityMovesTurnsAndScalesAboutThePivot()
    {
        ModalTransform transform = _builder.Start(GizmoMode.Rotate);
        transform.PressAxis(1, false);
        ModalTransformTestsBuilder.Type(transform, "90");
        Transform start = Transform.Identity;
        start.Position = new Vector3(2, 0, 0);
        start.Scale = new Vector3(1, 2, 3);

        Transform turned = transform.Apply(start, transform.Basis);

        turned.Position.X.Should().BeApproximately(0, 0.0001f);
        turned.Position.Z.Should().BeApproximately(-2, 0.0001f);
        Vector3 facing = Vector3.Transform(Vector3.UnitX, turned.Rotation);
        facing.Z.Should().BeApproximately(-1, 0.0001f);
        turned.Scale.Should().Be(new Vector3(1, 2, 3));
    }
}
