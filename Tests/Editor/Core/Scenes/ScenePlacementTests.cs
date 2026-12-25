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

    private const string Camera = "{ \"id\": \"0000000000000002\", \"name\": \"Camera\", \"transform\": { \"position\": [2, 1, 0] }, "
        + "\"camera\": {}, \"boom\": { \"length\": 6 } }";

    private readonly EditorSceneTestsBuilder _builder = new EditorSceneTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheCamerasOwnTurnIsWrittenIntoItsBoomAndReadBack()
    {
        EditorScene scene = _builder.Open(Yard, Camera);
        Entity camera = scene.FindById("0000000000000002")!;
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.3f);

        ScenePlacement.SetCameraRotation(scene, camera, turn);

        Quaternion read = ScenePlacement.GetCameraRotation(scene, camera);
        MathF.Abs(Quaternion.Dot(read, turn)).Should().BeApproximately(1, 1e-5f);
        JsonObject boom = (JsonObject)scene.GetComponent(camera, "boom")!;
        boom["length"]!.GetValue<double>().Should().Be(6, "the rest of the boom stays");
        scene.GetWorldTransform(camera).Position.Should().Be(new Vector3(2, 1, 0), "the entity is the arm's origin and stays where it is");
    }

    [Fact]
    public void ACameraWithNoOwnTurnHasNone()
    {
        EditorScene scene = _builder.Open(Yard, Camera);
        Entity camera = scene.FindById("0000000000000002")!;

        ScenePlacement.GetCameraRotation(scene, camera).Should().Be(Quaternion.Identity);
    }

    [Fact]
    public void TheArmEndIsWhereTheCameraLooksFromAsSoonAsAnEditIsShownBeforeAFrameRuns()
    {
        EditorScene scene = _builder.Open(Yard, Camera);
        Entity camera = scene.FindById("0000000000000002")!;
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.3f);
        ScenePlacement.SetCameraRotation(scene, camera, turn);

        scene.ShowChanges();

        Transform end;
        ScenePlacement.TryGetArmEnd(scene, camera, out end).Should().BeTrue();
        Vector3 origin = new Vector3(2, 1, 0);
        Vector3.Distance(end.Position, origin).Should().BeApproximately(6, 1e-3f, "the camera sits at the arm's end, never at its origin");
    }

    [Fact]
    public void TheArmsLengthIsWrittenIntoItsBoomAndTheWayBackPointsAtTheOrigin()
    {
        EditorScene scene = _builder.Open(Yard, Camera);
        Entity camera = scene.FindById("0000000000000002")!;

        ScenePlacement.SetArmLength(scene, camera, 9);
        scene.ShowChanges();

        ScenePlacement.GetArmLength(scene, camera).Should().Be(9);
        Transform end;
        ScenePlacement.TryGetArmEnd(scene, camera, out end).Should().BeTrue();
        Vector3 toOrigin = ScenePlacement.GetTowardOrigin(scene, camera, end);
        Vector3 origin = end.Position + (toOrigin * 9);
        Vector3.Distance(origin, new Vector3(2, 1, 0)).Should().BeLessThan(1e-3f);
    }
}
