using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Graphics.Lights;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Framework.Presentation.Graphics.Tests.Lights;

public sealed class LightTableTests : IDisposable
{
    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void APointLightShinesFromWhereItsEntityStandsAndFollowsIt()
    {
        Game game = _builder.Build();
        Entity lamp = _builder.AddEntity(new Vector3(1, 2, 3));
        PointLight light = PointLight.Default();
        light.Intensity = 4;
        light.Range = 7;

        game.Graphics!.Lights.AddPoint(lamp, in light);

        PointLights rows = game.Graphics.GetScene(RenderLayers.World).PointLights;
        rows.Count.Should().Be(1);
        rows.X[0].Should().Be(1);
        rows.Y[0].Should().Be(2);
        rows.Z[0].Should().Be(3);
        rows.Intensity[0].Should().Be(4);
        rows.Range[0].Should().Be(7);
        Transform place = game.Transforms.GetLocal(lamp);
        place.Position = new Vector3(-2, 1, 0);
        game.Transforms.SetLocal(lamp, in place);
        _builder.Run(1);
        rows.X[0].Should().Be(-2);
        rows.Y[0].Should().Be(1);
    }

    [Fact]
    public void ASpotLightShinesAlongItsEntitysTurn()
    {
        Game game = _builder.Build();
        Entity lamp = _builder.AddEntity(Vector3.Zero);
        Quaternion down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        Transform place = game.Transforms.GetLocal(lamp);
        place.Rotation = down;
        game.Transforms.SetLocal(lamp, in place);
        SpotLight light = SpotLight.Default();

        game.Graphics!.Lights.AddSpot(lamp, in light);

        SpotLights rows = game.Graphics.GetScene(RenderLayers.World).SpotLights;
        rows.Count.Should().Be(1);
        rows.Rotation[0].Should().Be(down);
        rows.OuterConeAngle[0].Should().Be(30);
        game.Graphics.Lights.IsSpot(lamp).Should().BeTrue();
    }

    [Fact]
    public void ALightTurnedOffLeavesItsSceneAndComesBackAsItWas()
    {
        Game game = _builder.Build();
        Entity first = _builder.AddEntity(new Vector3(1, 0, 0));
        Entity second = _builder.AddEntity(new Vector3(2, 0, 0));
        PointLight light = PointLight.Default();
        LightTable lights = game.Graphics!.Lights;
        lights.AddPoint(first, in light);
        lights.AddPoint(second, in light);
        PointLights rows = game.Graphics.GetScene(RenderLayers.World).PointLights;

        lights.SetOn(first, false);
        rows.Count.Should().Be(1);
        rows.X[0].Should().Be(2);
        lights.GetRow(first).Should().Be(-1);
        lights.IsOn(first).Should().BeFalse();

        lights.SetColor(first, new Vector3(1, 0, 0), 9);
        lights.SetOn(first, true);
        rows.Count.Should().Be(2);
        int row = lights.GetRow(first);
        rows.X[row].Should().Be(1);
        rows.Color[row].Should().Be(new Vector3(1, 0, 0));
        rows.Intensity[row].Should().Be(9);
    }

    [Fact]
    public void RemovingALightMovesTheLastIntoItsPlace()
    {
        Game game = _builder.Build();
        Entity first = _builder.AddEntity(new Vector3(1, 0, 0));
        Entity second = _builder.AddEntity(new Vector3(2, 0, 0));
        Entity third = _builder.AddEntity(new Vector3(3, 0, 0));
        PointLight light = PointLight.Default();
        LightTable lights = game.Graphics!.Lights;
        lights.AddPoint(first, in light);
        lights.AddPoint(second, in light);
        lights.AddPoint(third, in light);

        lights.Remove(first).Should().BeTrue();

        PointLights rows = game.Graphics.GetScene(RenderLayers.World).PointLights;
        rows.Count.Should().Be(2);
        lights.GetRow(third).Should().Be(0);
        rows.X[0].Should().Be(3);
        Transform place = game.Transforms.GetLocal(third);
        place.Position = new Vector3(6, 0, 0);
        game.Transforms.SetLocal(third, in place);
        game.Graphics.Update();
        rows.X[0].Should().Be(6);
        rows.X[1].Should().Be(2);
    }

    [Fact]
    public void AnInactiveEntitysLightIsOut()
    {
        Game game = _builder.Build();
        Entity lamp = _builder.AddEntity(Vector3.Zero);
        PointLight light = PointLight.Default();
        game.Graphics!.Lights.AddPoint(lamp, in light);
        PointLights rows = game.Graphics.GetScene(RenderLayers.World).PointLights;

        game.Entities.SetActive(lamp, false);
        _builder.Run(1);
        rows.Count.Should().Be(0);
        game.Graphics.Lights.IsOn(lamp).Should().BeTrue();

        game.Entities.SetActive(lamp, true);
        _builder.Run(1);
        rows.Count.Should().Be(1);
    }

    [Fact]
    public void ALightOnAnotherLayerLightsThatLayersScene()
    {
        Game game = _builder.Build();
        Entity lamp = _builder.AddEntity(Vector3.Zero);
        PointLight light = PointLight.Default();
        game.Graphics!.Lights.AddPoint(lamp, in light);

        game.Graphics.Lights.SetLayer(lamp, 2);

        game.Graphics.GetScene(RenderLayers.World).PointLights.Count.Should().Be(0);
        game.Graphics.GetScene(2).PointLights.Count.Should().Be(1);
    }
}
