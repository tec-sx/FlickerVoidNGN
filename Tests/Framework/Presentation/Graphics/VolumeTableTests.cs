using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Graphics.Tests;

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

        game.Graphics!.Volumes.AddFog(mist, in fog);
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

        game.Graphics!.Volumes.AddIndoor(room, in indoor);

        IndoorVolumes rows = game.Graphics.GetScene(RenderLayers.World).Indoors;
        rows.Count.Should().Be(1);
        rows.Min[0].Should().Be(new Vector3(3, 0, -3));
        rows.Max[0].Should().Be(new Vector3(7, 3, 3));
        rows.Ambient[0].Should().Be(0.3f);
        rows.OutsideMuted[0].Should().Be(0.8f);
    }

    [Fact]
    public void TheCutawayFollowsItsIndoorVolumesRow()
    {
        Game game = _builder.Build();
        Entity hall = _builder.AddEntity(new Vector3(0, 1, 0));
        Entity cellar = _builder.AddEntity(new Vector3(0, -2, 0));
        IndoorDescription indoor = new IndoorDescription(new Vector3(4, 2, 4), 0.2f, 0.5f);
        VolumeTable volumes = game.Graphics!.Volumes;
        volumes.AddIndoor(hall, in indoor);
        volumes.AddIndoor(cellar, in indoor);

        volumes.SetCutaway(cellar);
        _builder.Run(1);
        RenderScene scene = game.Graphics.GetScene(RenderLayers.World);
        scene.Cutaway.Should().Be(1);

        volumes.Remove(hall);
        _builder.Run(1);
        scene.Cutaway.Should().Be(0);

        volumes.SetCutaway(Entity.None);
        _builder.Run(1);
        scene.Cutaway.Should().Be(-1);
    }

    [Fact]
    public void AProbeVolumeFillsABoxAroundItsEntityWithAGrid()
    {
        Game game = _builder.Build();
        Entity room = _builder.AddEntity(new Vector3(0, 1, 2));
        ProbeDescription probes = new ProbeDescription(new Vector3(6, 2, 4), 3, 1, 2);

        game.Graphics!.Volumes.AddProbes(room, in probes);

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
        VolumeTable volumes = game.Graphics!.Volumes;
        volumes.AddFog(first, in fog);
        volumes.AddFog(second, in fog);
        volumes.AddFog(third, in fog);

        volumes.Remove(first).Should().BeTrue();

        FogVolumes rows = game.Graphics.GetScene(RenderLayers.World).FogVolumes;
        rows.Count.Should().Be(2);
        volumes.GetRow(third).Should().Be(0);
        rows.Position[0].X.Should().Be(3);
        volumes.Has(first).Should().BeFalse();
    }
}
