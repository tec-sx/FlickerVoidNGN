using System;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Graphics.Views;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Presentation.Graphics.Tests;

public sealed class GraphicsScenesTests : IDisposable
{
    private const string Yard = """
        {
          "entities": [
            { "id": "0000000000000001", "name": "Cart", "transform": { "position": [1, 0, 0] },
              "meshLook": { "mesh": "Models/Arm.glb", "materials": [ "Engine/Rendering/Materials/Wood.slmat" ], "flags": [ "uncut" ] } },
            { "id": "0000000000000002", "name": "Arm", "transform": { "position": [0, 0, 2] },
              "animator": { "model": "Models/Arm.glb", "skeleton": "Models/Arm.slskeleton", "plays": { "FullBody": "Arm/Swing.slclip" } },
              "meshLook": { } },
            { "id": "0000000000000003", "name": "Lamp", "transform": { "position": [0, 3, 0] },
              "pointLight": { "color": [1, 0.8, 0.6], "intensity": 6, "range": 9, "castsShadows": true } },
            { "id": "0000000000000004", "name": "Torch", "transform": { "position": [2, 2, 0] },
              "spotLight": { "intensity": 3, "innerAngle": 10, "outerAngle": 25, "on": false } },
            { "id": "0000000000000005", "name": "Mist", "transform": { "position": [0, 0.5, 0] },
              "volume": { "shape": "ball", "size": [3, 1, 3] }, "fog": { "density": 0.4, "heightFalloff": 2 } },
            { "id": "0000000000000006", "name": "Hall", "transform": { "position": [0, 1.5, 0] },
              "volume": { "size": [6, 3, 6] }, "indoor": { "ambient": 0.25, "outsideMuted": 0.7 } },
            { "id": "0000000000000007", "name": "Light", "transform": { "position": [0, 1.5, 0] },
              "volume": { "size": [6, 3, 6] }, "probes": { "counts": [3, 2, 3] } },
            { "id": "0000000000000008", "name": "Grass", "transform": { "position": [5, 0, 0] },
              "instanceBatch": { "mesh": "Models/Arm.glb", "minScale": 0.8, "maxScale": 1.2, "copies": [ [0, 0, 1, 0, 0.5], [1, 0, 0, 90, 1] ] } }
          ]
        }
        """;

    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ReadsLooksLightsVolumesAndBatchesFromASceneFile()
    {
        _builder.WithScene("Scenes/Yard.slscene", Yard);
        Game game = _builder.Build();
        _builder.Run(2);

        RenderManager graphics = game.Graphics!;
        RenderScene scene = graphics.GetScene(RenderLayers.World);
        Entity cart = Find(game, 1);
        Entity arm = Find(game, 2);
        scene.Meshes.Count.Should().Be(2);
        graphics.Meshes.GetFlags(cart).Should().Be(MeshFlags.Uncut);
        graphics.Meshes.GetMaterial(cart, 0)!.Name.Should().Be("Engine/Rendering/Materials/Wood.slmat");
        graphics.Meshes.GetMesh(arm)!.Name.Should().Be(MeshTable.GetBuiltPath("Models/Arm.glb"));
        scene.PointLights.Count.Should().Be(1);
        scene.PointLights.Intensity[0].Should().Be(6);
        scene.PointLights.CastsShadows[0].Should().BeTrue();
        scene.SpotLights.Count.Should().Be(0, "the torch is read off");
        graphics.Lights.GetSpot(Find(game, 4)).OuterConeAngle.Should().Be(25);
        scene.FogVolumes.Count.Should().Be(1);
        scene.FogVolumes.Volume[0].Shape.Should().Be(FogShape.Ball);
        scene.FogVolumes.Volume[0].HeightFalloff.Should().Be(2);
        scene.FogVolumes.Volume[0].Size.Should().Be(new Vector3(3, 1, 3), "the fog fills its volume");
        scene.Indoors.Count.Should().Be(1);
        scene.Indoors.Max[0].Should().Be(new Vector3(3, 3, 3));
        scene.ProbeVolumes.Count.Should().Be(1);
        scene.ProbeVolumes.CountY[0].Should().Be(2);
        scene.InstanceBatches.Count.Should().Be(1);
        ReadOnlySpan<Instance> copies = scene.InstanceBatches.GetCopies(0);
        copies[0].Position.Should().Be(new Vector3(5, 0, 1));
        copies[1].Turn.Should().BeApproximately(MathF.PI / 2, 0.03f);
        scene.InstanceBatches.MinScale[0].Should().Be(0.8f);
    }

    [Fact]
    public void AFogVolumeKeepsItsNumbersWithinTheirRangesAndHasItsOwnNoise()
    {
        string scene = """
            {
              "entities": [
                { "id": "0000000000000005", "name": "Mist", "transform": {}, "volume": { "shape": "box", "size": [2, 2, 2] },
                  "fog": { "density": -3, "edgeSoftness": 4, "heightFalloff": -1, "noise": -2, "noiseScale": 9, "windSpeed": -1 } }
              ]
            }
            """;
        _builder.WithScene("Scenes/Yard.slscene", scene);
        Game game = _builder.Build();
        _builder.Run(2);

        FogVolume fog = game.Graphics!.Fog.Get(Find(game, 5));
        fog.Density.Should().Be(0);
        fog.EdgeSoftness.Should().Be(1);
        fog.HeightFalloff.Should().Be(0);
        fog.Noise.Should().Be(0);
        fog.NoiseScale.Should().Be(9);
        fog.WindSpeed.Should().Be(0);
        ComponentKind kind = game.Components.Find("fog")!;
        double minimum;
        double maximum;
        kind.TryGetRange("density", out minimum, out maximum).Should().BeTrue();
        minimum.Should().Be(0);
        maximum.Should().Be(2);
        kind.TryGetRange("windSpeed", out minimum, out maximum).Should().BeTrue();
        maximum.Should().Be(1000);
        kind.TryGetRange("edgeSoftness", out minimum, out maximum).Should().BeTrue();
        maximum.Should().Be(1);
    }

    [Fact]
    public void AnAnimatedLookWithAnEmptyMeshNameTakesItsAnimatorsModel()
    {
        string scene = """
            {
              "entities": [
                { "id": "0000000000000002", "name": "Arm", "transform": { "position": [0, 0, 2] },
                  "animator": { "model": "Models/Arm.glb", "skeleton": "Models/Arm.slskeleton", "plays": { "FullBody": "Arm/Swing.slclip" } },
                  "meshLook": { "mesh": "" } }
              ]
            }
            """;
        _builder.WithScene("Scenes/Yard.slscene", scene);
        Game game = _builder.Build();
        _builder.Run(2);

        Entity arm = Find(game, 2);
        game.Graphics!.Meshes.GetMesh(arm)!.Name.Should().Be(MeshTable.GetBuiltPath("Models/Arm.glb"));
    }

    [Fact]
    public void WritesEachRowBackAsItWasRead()
    {
        _builder.WithScene("Scenes/Yard.slscene", Yard);
        Game game = _builder.Build();

        Written(game, "meshLook", 1).Should().Be("""{"mesh":"Models/Arm.glb","materials":["Engine/Rendering/Materials/Wood.slmat"],"flags":["uncut"]}""");
        Written(game, "meshLook", 2).Should().Be("{}");
        Written(game, "pointLight", 3).Should().Be("""{"color":[1,0.8,0.6],"intensity":6,"range":9,"sourceRadius":0.05,"castsShadows":true}""");
        Written(game, "spotLight", 4).Should().Be("""{"color":[1,1,1],"intensity":3,"range":5,"innerAngle":10,"outerAngle":25,"sourceRadius":0.05,"on":false}""");
        Written(game, "indoor", 6).Should().Be("""{"ambient":0.25,"outsideMuted":0.7}""");
        Written(game, "probes", 7).Should().Be("""{"counts":[3,2,3]}""");
        Written(game, "volume", 5).Should().Be("""{"shape":"ball","size":[3,1,3]}""");
    }

    [Fact]
    public void ASaveKeepsWhatWasHiddenAndWhichLightsWereOnOrRecoloured()
    {
        _builder.WithScene("Scenes/Yard.slscene", Yard);
        Game game = _builder.Build();
        RenderManager graphics = game.Graphics!;
        Entity cart = Find(game, 1);
        Entity lamp = Find(game, 3);
        Entity torch = Find(game, 4);
        graphics.Meshes.SetVisible(cart, false);
        graphics.Lights.SetOn(lamp, false);
        graphics.Lights.SetOn(torch, true);
        graphics.Lights.SetColor(torch, new Vector3(0, 0, 1), 2);
        game.Saves.Write("Test", SaveKindType.Manual);
        _builder.Run(1);

        game.Saves.Load("Test", out string? problem).Should().BeTrue(problem);
        _builder.Run(1);

        cart = Find(game, 1);
        lamp = Find(game, 3);
        torch = Find(game, 4);
        graphics.Meshes.IsVisible(cart).Should().BeFalse();
        graphics.Lights.IsOn(lamp).Should().BeFalse();
        graphics.Lights.IsOn(torch).Should().BeTrue();
        graphics.Lights.GetSpot(torch).Color.Should().Be(new Vector3(0, 0, 1));
        graphics.Lights.GetSpot(torch).Intensity.Should().Be(2);
        graphics.GetScene(RenderLayers.World).SpotLights.Count.Should().Be(1);
    }

    private static Entity Find(Game game, ulong id)
    {
        return game.Names.Find(new EntityId(id));
    }

    private static string Written(Game game, string kind, ulong id)
    {
        ComponentKind found = game.Components.Find(kind)!;
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            found.Write(Find(game, id), writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [Fact]
    public void OneVolumeTakesEveryReaderAndWritesEachBack()
    {
        string scene = """
            { "entities": [ { "id": "0000000000000006", "name": "Hall", "transform": { },
              "volume": { "size": [6, 3, 6] }, "fog": { "density": 0.4 }, "indoor": { "ambient": 0.25 }, "probes": { "counts": [3, 2, 3] } } ] }
            """;
        _builder.WithScene("Scenes/Yard.slscene", scene);
        Game game = _builder.Build();
        _builder.Run(1);
        Entity hall = Find(game, 6);

        game.Components.Find("fog")!.Has(hall).Should().BeTrue();
        game.Components.Find("indoor")!.Has(hall).Should().BeTrue();
        game.Components.Find("probes")!.Has(hall).Should().BeTrue();
        _builder.CountWarnings().Should().Be(0);
    }

    [Theory]
    [InlineData("\"spotLight\": { }, \"pointLight\": { }", "spotLight can't share an entity with its pointLight")]
    [InlineData("\"meshLook\": { \"mesh\": \"Models/Arm.glb\" }, \"solid\": { \"box\": [1, 1, 1] }", "meshLook can't share an entity with its solid")]
    [InlineData("\"rigidBody\": { \"shape\": { \"box\": [1, 1, 1] } }, \"solid\": { \"box\": [1, 1, 1] }", "rigidBody can't share an entity with its solid")]
    public void ARowThatCannotShareItsEntityIsToldAndLeftOut(string rows, string problem)
    {
        _builder.WithScene("Scenes/Yard.slscene", "{ \"entities\": [ { \"id\": \"0000000000000006\", \"name\": \"Two\", \"transform\": { }, " + rows + " } ] }");
        _builder.Build();
        _builder.Run(1);

        _builder.CountWarnings().Should().Be(1);
        new string(_builder.Output.GetText(_builder.Output.Count - 1)).Should().Contain(problem);
    }
}
