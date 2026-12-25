using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

using SceneEntity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Paint;

public sealed class SurfacePickerTests : IDisposable
{
    private const string Yard = "Scenes/Yard.slscene";

    // Six metres wide, four high and half a metre thick, its front at z 0.25.
    private const string Wall = "{ \"id\": \"0000000000000001\", \"name\": \"Wall\", \"transform\": { \"position\": [0, 0, 0] }, \"solid\": { \"box\": [6, 4, 0.5] } }";

    private readonly EditorSceneTestsBuilder _builder = new EditorSceneTestsBuilder();

    [Fact]
    public void MeetsASolidWhereItsSideIsAndTheWayItFaces()
    {
        SurfacePicker picker = Open(Wall);

        SurfaceHit front = Pick(picker, new Vector3(1, 2, 5), new Vector3(0, -0.2f, -1));
        SurfaceHit side = Pick(picker, new Vector3(9, 1, 0), -Vector3.UnitX);

        front.Entity.Should().Be(Find("Wall"));
        front.Point.Z.Should().BeApproximately(0.25f, 1e-4f);
        front.Point.Y.Should().BeApproximately(2 - (0.2f * 4.75f), 1e-3f);
        IsNear(front.Normal, Vector3.UnitZ).Should().BeTrue();
        front.Distance.Should().BeApproximately(Vector3.Distance(new Vector3(1, 2, 5), front.Point), 1e-3f);
        front.IsGround.Should().BeFalse();
        IsNear(side.Point, new Vector3(3, 1, 0)).Should().BeTrue();
        IsNear(side.Normal, Vector3.UnitX).Should().BeTrue();
    }

    [Fact]
    public void MeetsAModelsOwnTrianglesHoweverItStands()
    {
        // Two metres a side, turned an eighth about up and stretched to four along its own z.
        const string Crate = "{ \"id\": \"0000000000000002\", \"name\": \"Crate\", \"transform\": { \"position\": [0, 1, 0], \"rotation\": [0, 0.382683, 0, 0.92388], \"scale\": [1, 1, 2] }, \"meshLook\": { \"mesh\": \"Models/Box.glb\" } }";
        SurfacePicker picker = Open(Crate);
        float half = MathF.Sqrt(0.5f);

        SurfaceHit across = Pick(picker, new Vector3(10 * half, 1, -10 * half), new Vector3(-half, 0, half));
        SurfaceHit beside;
        Ray past = new Ray(new Vector3(1.9f, 5, -1.9f), -Vector3.UnitY);

        across.Entity.Should().Be(Find("Crate"));
        across.Distance.Should().BeApproximately(9, 1e-3f, "its short side is a metre from its middle");
        IsNear(across.Normal, new Vector3(half, 0, -half)).Should().BeTrue();
        picker.TryPick(in past, out beside).Should().BeFalse("the ray goes through the box round it, not through the crate");
    }

    [Theory]
    [InlineData("\"visible\": false")]
    [InlineData("\"flags\": [ \"shadowOnly\" ]")]
    [InlineData("\"flags\": [ \"outlineOnly\" ]")]
    public void PassesThroughWhatIsNotDrawnInTheWorld(string hidden)
    {
        string crate = "{ \"id\": \"0000000000000002\", \"name\": \"Crate\", \"transform\": { \"position\": [0, 1, 4] }, \"meshLook\": { \"mesh\": \"Models/Box.glb\", " + hidden + " } }";
        SurfacePicker picker = Open(Wall + ", " + crate);

        SurfaceHit hit = Pick(picker, new Vector3(0, 1, 9), -Vector3.UnitZ);

        hit.Entity.Should().Be(Find("Wall"));
    }

    [Fact]
    public void PassesThroughWhatTheViewCutsAwayButNotWhatStaysUncut()
    {
        const string Front = "{ \"id\": \"0000000000000002\", \"name\": \"Front\", \"transform\": { \"position\": [0, 0, 4] }, \"solid\": { \"box\": [6, 4, 0.5] } }";
        const string Sign = "{ \"id\": \"0000000000000003\", \"name\": \"Sign\", \"transform\": { \"position\": [0, 3, 6], \"scale\": [0.5, 0.5, 0.5] }, \"meshLook\": { \"mesh\": \"Models/Box.glb\", \"flags\": [ \"uncut\" ] } }";
        SurfacePicker picker = Open(Wall + ", " + Front + ", " + Sign);
        Cutaway room = new Cutaway();
        room.OpensRoom = true;
        room.RoomMin = new Vector3(-3, 0, 0.25f);
        room.RoomMax = new Vector3(3, 4, 3.75f);
        Cutaway storey = new Cutaway();
        storey.OpensHouse = true;
        storey.HouseMin = new Vector3(-3, 0, -0.25f);
        storey.HouseMax = new Vector3(3, 4, 4.25f);
        storey.Top = 2;

        SurfaceHit closed = Pick(picker, new Vector3(1, 1, 9), -Vector3.UnitZ);
        _builder.Scene.Game.Lighting.Indoors.Cutaway = room;
        SurfaceHit intoRoom = Pick(picker, new Vector3(1, 1, 9), -Vector3.UnitZ);
        SurfaceHit sign = Pick(picker, new Vector3(0, 3, 9), -Vector3.UnitZ);
        _builder.Scene.Game.Lighting.Indoors.Cutaway = storey;
        SurfaceHit under = Pick(picker, new Vector3(1, 1, 9), -Vector3.UnitZ);
        Ray over = new Ray(new Vector3(1, 3, 9), -Vector3.UnitZ);
        SurfaceHit none;

        closed.Entity.Should().Be(Find("Front"));
        intoRoom.Entity.Should().Be(Find("Wall"), "the wall before the room is cut away");
        sign.Entity.Should().Be(Find("Sign"));
        under.Entity.Should().Be(Find("Front"));
        picker.TryPick(in over, out none).Should().BeFalse("the storey over the one one looks into is cut away");
    }

    [Fact]
    public void ReadsASolidAgainOnceItsShapeChanged()
    {
        SurfacePicker picker = Open(Wall);
        EditorScene scene = _builder.Scene;
        Pick(picker, new Vector3(0, 1, 9), -Vector3.UnitZ);

        SceneEntity wall = scene.Find("Wall")!;
        scene.SetComponent(wall, "solid", JsonNode.Parse("{ \"box\": [6, 4, 2] }"));
        RunFrame();
        SurfaceHit hit = Pick(picker, new Vector3(0, 1, 9), -Vector3.UnitZ);

        hit.Point.Z.Should().BeApproximately(1, 1e-4f);
    }

    [Fact]
    public void CollectsTheLooksThatMayTouchABall()
    {
        const string Far = "{ \"id\": \"0000000000000002\", \"name\": \"Far\", \"transform\": { \"position\": [20, 0, 0] }, \"solid\": { \"box\": [1, 1, 1] } }";
        SurfacePicker picker = Open(Wall + ", " + Far);
        List<Entity> near = new List<Entity>();
        List<Entity> all = new List<Entity>();

        picker.CollectNear(new Vector3(2, 1, 0.25f), 1, near);
        picker.CollectAll(all);

        near.Should().Equal(Find("Wall"));
        all.Should().BeEquivalentTo(new Entity[] { Find("Wall"), Find("Far") });
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private static bool IsNear(Vector3 value, Vector3 wanted)
    {
        return Vector3.Distance(value, wanted) < 1e-3f;
    }

    private static SurfaceHit Pick(SurfacePicker picker, Vector3 from, Vector3 way)
    {
        Ray ray = new Ray(from, Vector3.Normalize(way));
        SurfaceHit hit;
        picker.TryPick(in ray, out hit).Should().BeTrue();
        return hit;
    }

    private SurfacePicker Open(string entities)
    {
        EditorScene scene = _builder.Open(Yard, entities);
        scene.ShowChanges();
        RunFrame();
        return new SurfacePicker(scene);
    }

    // Its files are read as a frame begins.
    private void RunFrame()
    {
        EditorScene scene = _builder.Scene;
        scene.ShowChanges();
        scene.Game.RunFrame();
    }

    private Entity Find(string name)
    {
        SceneEntity entity = _builder.Scene.Find(name)!;
        EntityId id;
        EntityId.TryParse(entity.Id, out id).Should().BeTrue();
        return _builder.Scene.Game.Names.Find(id);
    }
}
