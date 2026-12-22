using System;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction.Cameras;

namespace Straylight.Framework.Presentation.Direction.Tests.Cameras;

public sealed class FollowTableTests : IDisposable
{
    private const string Yard = """
        {
          "entities": [
            { "id": "00000000000000a1", "name": "Keeper", "transform": { "position": [2, 0, 0] } },
            { "id": "00000000000000c1", "name": "Camera", "transform": { "position": [0, 9, 9] },
              "follow": { "target": "00000000000000a1", "offset": [0, 5, 10], "settle": 0.5, "look": "target", "lookOffset": [0, 1, 0] } },
            { "id": "00000000000000c2", "name": "Lost", "transform": { "position": [0, 0, 0] }, "follow": { "target": "00000000000000ff" } }
          ]
        }
        """;

    private readonly DirectionManagerTestsBuilder _builder = new DirectionManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ScenesGiveFollowersAndWriteThemBack()
    {
        _builder.WithScene(Yard).Build();
        Entity camera = _builder.Find("00000000000000c1");

        _builder.Direction.Follows.Has(camera).Should().BeTrue();
        _builder.Direction.Follows.GetTarget(camera).Should().Be(_builder.Find("00000000000000a1"));
        _builder.Write(camera, "follow").Should().Be("{\"target\":\"00000000000000a1\",\"offset\":[0,5,10],\"settle\":0.5,\"look\":\"target\",\"lookOffset\":[0,1,0]}");
        _builder.LogText().Should().Contain("Lost").And.Contain("00000000000000ff");
    }

    [Fact]
    public void AFollowerStartsOnItsPlaceAndThenLagsBehindItsTarget()
    {
        _builder.WithScene(Yard).Build();
        Entity keeper = _builder.Find("00000000000000a1");
        Entity camera = _builder.Find("00000000000000c1");

        _builder.Run();
        Vector3 start = _builder.Game.Transforms.GetWorldPosition(camera);
        _builder.Move(keeper, new Vector3(12, 0, 0));
        _builder.Run();
        Vector3 lagging = _builder.Game.Transforms.GetWorldPosition(camera);
        _builder.Run(2);
        Vector3 settled = _builder.Game.Transforms.GetWorldPosition(camera);

        start.Should().Be(new Vector3(2, 5, 10), "it is put on its place at once, not eased there from where it was");
        lagging.X.Should().BeGreaterThan(2).And.BeLessThan(4);
        Vector3.Distance(settled, new Vector3(12, 5, 10)).Should().BeLessThan(1e-3f);
    }

    [Fact]
    public void AFollowerLooksAtItsTargetsPointAndNeverFallsFurtherBehindThanItsLag()
    {
        _builder.Build();
        Entity keeper = _builder.AddEntity(Vector3.Zero);
        Entity camera = _builder.AddEntity(Vector3.Zero);
        FollowDescription description = FollowDescription.Of(keeper);
        description.Offset = new Vector3(0, 5, 10);
        description.Settle = 1;
        description.MaxLag = 1;
        description.Look = FollowLookType.AtTarget;
        description.LookOffset = new Vector3(0, 1, 0);
        _builder.Direction.Follows.Add(camera, in description);

        _builder.Run();
        _builder.Move(keeper, new Vector3(20, 0, 0));
        _builder.Run();

        Vector3 place = _builder.Game.Transforms.GetWorldPosition(camera);
        Vector3.Distance(place, new Vector3(20, 5, 10)).Should().BeApproximately(1, 1e-4f);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, _builder.Game.Transforms.GetWorldRotation(camera));
        Vector3 toward = Vector3.Normalize(new Vector3(20, 1, 0) - place);
        Vector3.Distance(forward, toward).Should().BeLessThan(1e-4f);
    }

    [Fact]
    public void AnOffsetInTheTargetsSpaceTurnsWithItAndTheFollowerCanTakeItsTurnToo()
    {
        _builder.Build();
        Quaternion quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        Entity keeper = _builder.AddEntity(Vector3.Zero, quarter);
        Entity camera = _builder.AddEntity(Vector3.Zero);
        FollowDescription description = FollowDescription.Of(keeper);
        description.Offset = new Vector3(0, 0, -3);
        description.InTargetSpace = true;
        description.Look = FollowLookType.WithTarget;
        _builder.Direction.Follows.Add(camera, in description);

        _builder.Run();

        Vector3.Distance(_builder.Game.Transforms.GetWorldPosition(camera), new Vector3(-3, 0, 0)).Should().BeLessThan(1e-5f);
        Quaternion turn = _builder.Game.Transforms.GetWorldRotation(camera);
        MathF.Abs(Quaternion.Dot(turn, quarter)).Should().BeApproximately(1, 1e-5f);
    }

    [Fact]
    public void NothingFollowsWhileTheGameIsEdited()
    {
        _builder.WithScene(Yard).Editing().Build();
        Entity camera = _builder.Find("00000000000000c1");

        _builder.Run(1);

        _builder.Game.Transforms.GetWorldPosition(camera).Should().Be(new Vector3(0, 9, 9), "the scene's place is what is edited");
    }

    [Fact]
    public void AnOffsetThatIsNoNumberChangesNothing()
    {
        _builder.WithScene(Yard).Build();
        Entity camera = _builder.Find("00000000000000c1");

        _builder.Direction.Follows.SetOffset(camera, new Vector3(0, float.NaN, 0));

        _builder.Write(camera, "follow").Should().Contain("\"offset\":[0,5,10]");
    }
}
