using System;
using System.Numerics;
using AwesomeAssertions;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>A drag moves the content with the pointer, the wheel scales it about the pointer, and both stay within their limits.</summary>
public sealed class PanZoomTests : IDisposable
{
    private readonly PanZoomTestsBuilder _builder = new PanZoomTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void DraggingMovesTheContentWithThePointer()
    {
        _builder.Map.Center = new Noesis.Point(500, 400);
        _builder.Frame();

        _builder.Drag(new Vector2(200, 150), new Vector2(250, 170));

        _builder.Map.Center.Should().Be(new Noesis.Point(450, 380));
    }

    [Fact]
    public void TheWheelScalesTheContentAboutThePointer()
    {
        _builder.Map.Center = new Noesis.Point(500, 400);
        _builder.Frame();
        Noesis.Point under = _builder.Map.ToContent(new Noesis.Point(300, 150));

        _builder.Wheel(new Vector2(300, 150), 1);

        _builder.Map.Zoom.Should().BeApproximately(1.2f, 0.001f);
        Noesis.Point after = _builder.Map.ToContent(new Noesis.Point(300, 150));
        after.X.Should().BeApproximately(under.X, 0.01f);
        after.Y.Should().BeApproximately(under.Y, 0.01f);
    }

    [Fact]
    public void KeepsTheZoomWithinItsLimits()
    {
        _builder.Map.Center = new Noesis.Point(500, 400);
        _builder.Frame();

        _builder.Wheel(new Vector2(200, 150), 20);
        float most = _builder.Map.Zoom;
        _builder.Wheel(new Vector2(200, 150), -40);

        most.Should().Be(_builder.Map.MaxZoom);
        _builder.Map.Zoom.Should().Be(_builder.Map.MinZoom);
    }

    [Fact]
    public void KeepsTheCentreOnTheContent()
    {
        _builder.Frame();

        _builder.Map.Center = new Noesis.Point(-50, 900);
        _builder.Frame();

        _builder.Map.Center.Should().Be(new Noesis.Point(0, 800));
    }

    [Fact]
    public void KeepsACentreGivenBeforeTheContentIsLaidOut()
    {
        _builder.WithCentre(500, 400);

        _builder.Frame();

        _builder.Map.Center.Should().Be(new Noesis.Point(500, 400));
        Noesis.Matrix matrix = ((Noesis.MatrixTransform)_builder.Plan.RenderTransform).Matrix;
        matrix.OffsetX.Should().Be(-300);
        matrix.OffsetY.Should().Be(-250);
    }

    [Fact]
    public void KeepsACentreGivenWithTheContentsNewSize()
    {
        _builder.Frame();

        _builder.Plan.Width = 2000;
        _builder.Map.Center = new Noesis.Point(1500, 400);
        _builder.Frame();

        _builder.Map.Center.Should().Be(new Noesis.Point(1500, 400));
    }

    [Fact]
    public void PlacesTheContentSoItsCentreIsInTheMiddle()
    {
        _builder.Frame();

        _builder.Map.Zoom = 2;
        _builder.Map.Center = new Noesis.Point(100, 100);
        _builder.Frame();

        Noesis.Matrix matrix = ((Noesis.MatrixTransform)_builder.Plan.RenderTransform).Matrix;
        matrix.M11.Should().Be(2);
        matrix.OffsetX.Should().Be(0);
        matrix.OffsetY.Should().Be(-50);
    }

    [Theory]
    [InlineData(5, 1, 1)]
    [InlineData(0, 0, 0)]
    [InlineData(0.5f, 4, float.NaN)]
    public void WhateverItsLimitsItsZoomAndCentreAreNumbers(float least, float most, float zoom)
    {
        _builder.Map.MinZoom = least;
        _builder.Map.MaxZoom = most;
        _builder.Map.Zoom = zoom;
        _builder.Map.Center = new Noesis.Point(float.NaN, 400);
        _builder.Frame();

        _builder.Wheel(new Vector2(100, 150), 1);

        _builder.Map.Zoom.Should().BeInRange(0.01f, 5);
        float.IsFinite(_builder.Map.Center.X).Should().BeTrue();
    }

    [Fact]
    public void TakesNoPressOutsideItself()
    {
        _builder.Map.Center = new Noesis.Point(500, 400);
        _builder.Frame();

        bool inside = _builder.IsOver(new Vector2(390, 290));
        bool outside = _builder.IsOver(new Vector2(420, 150));

        inside.Should().BeTrue();
        outside.Should().BeFalse();
    }
}
