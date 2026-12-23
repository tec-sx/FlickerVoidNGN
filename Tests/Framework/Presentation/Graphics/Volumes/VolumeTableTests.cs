using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Graphics.Volumes;

namespace Straylight.Framework.Graphics.Tests.Volumes;

public sealed class VolumeTableTests : IDisposable
{
    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AFogVolumeStandsAndTurnsWithItsEntity()
    {
        Game game = _builder.Build();
        Entity mist = _builder.AddEntity(new Vector3(0, 1, 0));
        FogVolume fog = FogVolume.Default();
        fog.Density = 0.5f;

        game.Graphics!.Fog.Add(mist, in fog);
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f);
        Transform place = game.Transforms.GetLocal(mist);
        place.Rotation = turned;
        game.Transforms.SetLocal(mist, in place);
        _builder.Run(1);

        FogVolumes rows = game.Graphics.GetScene(RenderLayers.World).FogVolumes;
        rows.Count.Should().Be(1);
        rows.Position[0].Should().Be(new Vector3(0, 1, 0));
        rows.Rotation[0].Should().Be(turned);
        rows.Volume[0].Density.Should().Be(0.5f);
    }

    [Fact]
    public void AnIndoorVolumeIsABoxAroundItsEntity()
    {
        Game game = _builder.Build();
        Entity room = _builder.AddEntity(new Vector3(5, 1.5f, 0));
        IndoorDescription indoor = new IndoorDescription(new Vector3(4, 3, 6), 0.3f, 0.8f);

        game.Graphics!.Indoors.Add(room, in indoor);

        IndoorVolumes rows = game.Graphics.GetScene(RenderLayers.World).Indoors;
        rows.Count.Should().Be(1);
        rows.Min[0].Should().Be(new Vector3(3, 0, -3));
        rows.Max[0].Should().Be(new Vector3(7, 3, 3));
        rows.Ambient[0].Should().Be(0.3f);
        rows.OutsideMuted[0].Should().Be(0.8f);
    }

    [Fact]
    public void AnIndoorVolumeTurnsWithItsEntity()
    {
        Game game = _builder.Build();
        Entity room = _builder.AddEntity(new Vector3(5, 1.5f, 2));
        IndoorDescription indoor = new IndoorDescription(new Vector3(4, 3, 6), 0.3f, 0.8f);
        game.Graphics!.Indoors.Add(room, in indoor);
        IndoorVolumes rows = game.Graphics.GetScene(RenderLayers.World).Indoors;

        for (int degrees = 0; degrees < 360; degrees += 15)
        {
            Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180);
            game.Transforms.SetWorld(room, new Vector3(5, 1.5f, 2), turn);
            _builder.Run(1);

            Vector3 middle = new Vector3(5, 1.5f, 2);
            Vector3 inside = middle + Vector3.Transform(new Vector3(1.9f, 1.4f, 2.9f), turn);
            Vector3 beside = middle + Vector3.Transform(new Vector3(2.1f, 0, 0), turn);
            Vector3 behind = middle + Vector3.Transform(new Vector3(0, 0, 3.1f), turn);
            Contains(rows, inside).Should().BeTrue("turned by {0} degrees", degrees);
            Contains(rows, beside).Should().BeFalse("turned by {0} degrees", degrees);
            Contains(rows, behind).Should().BeFalse("turned by {0} degrees", degrees);
        }
    }

    [Fact]
    public void OnlyTheWorldsLayerIsCutAway()
    {
        Game game = _builder.Build();
        Cutaway cutaway = new Cutaway();
        cutaway.OpensHouse = true;
        cutaway.Top = 2.5f;

        game.Graphics!.Indoors.Cutaway = cutaway;
        _builder.Run(1);

        game.Graphics.GetScene(RenderLayers.World).Cutaway.Should().Be(cutaway);
    }

    private static bool Contains(IndoorVolumes rows, Vector3 point)
    {
        Vector3 within = rows.ToBox(0, point);
        return Vector3.Max(within, rows.Min[0]) == within && Vector3.Min(within, rows.Max[0]) == within;
    }

    [Fact]
    public void AProbeVolumeFillsABoxAroundItsEntityWithAGrid()
    {
        Game game = _builder.Build();
        Entity room = _builder.AddEntity(new Vector3(0, 1, 2));
        ProbeDescription probes = new ProbeDescription(new Vector3(6, 2, 4), 3, 1, 2);

        game.Graphics!.Probes.Add(room, in probes);

        ProbeVolumes rows = game.Graphics.GetScene(RenderLayers.World).ProbeVolumes;
        rows.Count.Should().Be(1);
        rows.Id[0].Should().Be((int)room.Value);
        rows.Center[0].Should().Be(new Vector3(0, 1, 2));
        rows.Size[0].Should().Be(new Vector3(6, 2, 4));
        rows.CountX[0].Should().Be(3);
        rows.CountZ[0].Should().Be(2);
        rows.Baked[0].Should().BeNull();
    }

    [Fact]
    public void RemovingAVolumeMovesTheLastOfItsKindIntoItsPlace()
    {
        Game game = _builder.Build();
        Entity first = _builder.AddEntity(new Vector3(1, 0, 0));
        Entity second = _builder.AddEntity(new Vector3(2, 0, 0));
        Entity third = _builder.AddEntity(new Vector3(3, 0, 0));
        FogVolume fog = FogVolume.Default();
        FogTable volumes = game.Graphics!.Fog;
        volumes.Add(first, in fog);
        volumes.Add(second, in fog);
        volumes.Add(third, in fog);

        volumes.Remove(first).Should().BeTrue();

        FogVolumes rows = game.Graphics.GetScene(RenderLayers.World).FogVolumes;
        rows.Count.Should().Be(2);
        volumes.GetRow(third).Should().Be(0);
        rows.Position[0].X.Should().Be(3);
        volumes.Has(first).Should().BeFalse();
    }

    [Fact]
    public void OneEntityIsFogIndoorsAndProbesAtOnce()
    {
        Game game = _builder.Build();
        RenderManager graphics = game.Graphics!;
        Entity hall = _builder.AddEntity(new Vector3(0, 1, 0));
        Vector3 size = new Vector3(6, 2, 4);
        FogVolume fog = FogVolume.Default();
        IndoorDescription indoor = new IndoorDescription(size, 0.3f, 0.8f);
        ProbeDescription probes = new ProbeDescription(size, 3, 1, 2);
        graphics.Fog.Add(hall, in fog);
        graphics.Indoors.Add(hall, in indoor);
        graphics.Probes.Add(hall, in probes);

        graphics.SetLayer(hall, 2);
        Transform place = game.Transforms.GetLocal(hall);
        place.Position.X = 5;
        game.Transforms.SetLocal(hall, in place);
        _builder.Run(1);

        RenderScene scene = graphics.GetScene(2);
        scene.FogVolumes.Position[0].X.Should().Be(5);
        scene.Indoors.Max[0].X.Should().Be(8);
        scene.ProbeVolumes.Center[0].X.Should().Be(5);
        graphics.Fog.Remove(hall).Should().BeTrue();
        graphics.Indoors.Has(hall).Should().BeTrue();
        graphics.Probes.Has(hall).Should().BeTrue();
        game.Entities.Destroy(hall);
        _builder.Run(1);
        scene.Indoors.Count.Should().Be(0);
        scene.ProbeVolumes.Count.Should().Be(0);
    }
}
