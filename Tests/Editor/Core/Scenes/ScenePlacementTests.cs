using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Scenes;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class ScenePlacementTests : IDisposable
{
    private const string Yard = "Scenes/Yard.slscene";

    private const string Keeper = "{ \"id\": \"0000000000000001\", \"name\": \"Keeper\", \"transform\": { \"position\": [2, 0, 0] } }";

    private const string Camera = "{ \"id\": \"0000000000000002\", \"name\": \"Camera\", \"transform\": { \"position\": [30, 30, 30] }, "
        + "\"camera\": {}, \"boom\": { \"target\": \"0000000000000001\", \"offset\": [0, 1, 0], \"yaw\": 0, \"pitch\": 30 } }";

    private readonly EditorSceneTestsBuilder _builder = new EditorSceneTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ABoomedCamerasGizmoStandsOnTheBoomsPivotTurnedAsItsArm()
    {
        EditorScene scene = _builder.Open(Yard, Keeper + ", " + Camera);
        Entity camera = scene.FindById("0000000000000002")!;

        Transform handle = ScenePlacement.GetHandle(scene, camera);

        Vector3.Distance(handle.Position, new Vector3(2, 1, 0)).Should().BeLessThan(1e-4f);
        Vector3 arm = Vector3.Transform(Vector3.UnitZ, handle.Rotation);
        arm.Y.Should().BeApproximately(MathF.Sin(MathF.PI / 6), 1e-4f, "the arm rises behind the pivot by its pitch");
    }

    [Fact]
    public void MovingAndTurningTheHandleWritesTheBoomsOffsetYawAndPitch()
    {
        EditorScene scene = _builder.Open(Yard, Keeper + ", " + Camera);
        Entity camera = scene.FindById("0000000000000002")!;
        Transform handle = ScenePlacement.GetHandle(scene, camera);
        handle.Position = handle.Position + new Vector3(0, 2, 0);
        handle.Rotation = Straylight.Framework.Presentation.Direction.Aim.FromYawPitch(90, 45);

        ScenePlacement.SetHandle(scene, camera, in handle);

        JsonObject boom = (JsonObject)scene.GetComponent(camera, "boom")!;
        boom["offset"]![1]!.GetValue<double>().Should().BeApproximately(3, 1e-4);
        boom["yaw"]!.GetValue<double>().Should().BeApproximately(90, 1e-3);
        boom["pitch"]!.GetValue<double>().Should().BeApproximately(45, 1e-3);
        scene.GetWorldTransform(camera).Position.Should().Be(new Vector3(30, 30, 30), "the boom places the camera, not its own place");
    }
}
