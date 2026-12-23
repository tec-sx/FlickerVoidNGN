using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Touches;

namespace Straylight.Framework.Graphics.Tests.Touches;

public sealed class TouchTableTests : IDisposable
{
    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();
    private readonly TouchPoints _points = new TouchPoints();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ATouchIsWhereItsEntityStandsAndAsFastAsItCame()
    {
        Game game = _builder.Build();
        TouchTable touches = game.Graphics!.Touches;
        Entity walker = _builder.AddEntity(new Vector3(1, 0, 0));
        touches.Add(walker, 0.4f);
        touches.Write(_points, 0.5f);
        _points.Velocity[0].Should().Be(Vector3.Zero);

        game.Transforms.SetWorld(walker, new Vector3(2, 0, 0), Quaternion.Identity);
        _points.Clear();
        touches.Write(_points, 0.5f);

        _points.Count.Should().Be(1);
        _points.Position[0].Should().Be(new Vector3(2, 0, 0));
        _points.Radius[0].Should().Be(0.4f);
        _points.Velocity[0].X.Should().BeApproximately(2, 1e-4f);
    }

    [Fact]
    public void OnlyWhoIsActiveTouches()
    {
        Game game = _builder.Build();
        TouchTable touches = game.Graphics!.Touches;
        Entity walker = _builder.AddEntity(Vector3.Zero);
        touches.Add(walker, 0.4f);

        game.Entities.SetActive(walker, false);
        touches.Write(_points, 0.1f);

        _points.Count.Should().Be(0);
    }

    [Fact]
    public void AnotherAddOnlyChangesTheRadius()
    {
        Game game = _builder.Build();
        TouchTable touches = game.Graphics!.Touches;
        Entity walker = _builder.AddEntity(Vector3.Zero);
        touches.Add(walker, 0.4f);

        touches.Add(walker, 0.7f);

        touches.Count.Should().Be(1);
        touches.GetRadius(walker).Should().Be(0.7f);
        touches.Remove(walker).Should().BeTrue();
        touches.Has(walker).Should().BeFalse();
        touches.Remove(walker).Should().BeFalse();
    }
}
