using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Water.Wading.Tests;

public sealed class WadeTableTests : IDisposable
{
    private const float FloatDepth = 1.25f;

    private readonly Water.Tests.WaterTableTestsBuilder _builder = new Water.Tests.WaterTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ASwimmerWadesInAndSwimsWhereItCanNoLongerStand()
    {
        Entity walker = AddWalker(new Vector3(14, 0.8f, 0), true);
        WadeTable wades = _builder.Extension.Wades;
        Tag wading = _builder.Game.Tags.Get("Water.Wading");
        Tag swimming = _builder.Game.Tags.Get("Water.Swimming");
        wades.GetState(walker).Should().Be(WadeStateType.Dry);
        _builder.Game.Navigation.Movers.MoveTo(walker, new Vector3(0, -2, 0), false);

        bool waded = false;
        for (int i = 0; i < 1200 && wades.GetState(walker) != WadeStateType.Swimming; i++)
        {
            _builder.Run(1);
            waded = waded || _builder.Game.EntityTags.Has(walker, wading);
        }

        waded.Should().BeTrue("it wades before it swims");
        wades.GetState(walker).Should().Be(WadeStateType.Swimming);
        _builder.Run(600);
        _builder.Game.EntityTags.Has(walker, swimming).Should().BeTrue();
        _builder.Game.EntityTags.Has(walker, wading).Should().BeFalse();
        wades.GetDepth(walker).Should().BeApproximately(2, 0.35f);
        _builder.Game.Navigation.Movers.GetLift(walker).Should().BeApproximately(2 - FloatDepth, 0.35f);
    }

    [Fact]
    public void WaterSlowsWhoWadesThroughIt()
    {
        Entity walker = AddWalker(new Vector3(14, 0.8f, 0), true);
        MoverTable movers = _builder.Game.Navigation.Movers;
        movers.MoveTo(walker, new Vector3(6, -0.8f, 0), false);
        _builder.Run(40);
        float ashore = movers.GetSpeed(walker);

        for (int i = 0; i < 1200 && _builder.Extension.Wades.GetDepth(walker) < 0.6f; i++)
        {
            _builder.Run(1);
        }

        movers.GetSpeed(walker).Should().BeLessThan(ashore * 0.85f);
    }

    [Fact]
    public void WhoDoesNotSwimGoesRoundTheDeepWater()
    {
        Entity walker = AddWalker(new Vector3(14, 0.8f, 0), false);
        _builder.Game.Navigation.Movers.MoveTo(walker, new Vector3(-14, 0.8f, 0), false);

        float deepest = 0;
        for (int i = 0; i < 3600 && _builder.Game.Transforms.GetWorldPosition(walker).X > -13; i++)
        {
            _builder.Run(1);
            deepest = MathF.Max(deepest, _builder.Extension.Wades.GetDepth(walker));
        }

        _builder.Game.Transforms.GetWorldPosition(walker).X.Should().BeLessThan(-12.5f, "there is a way round");
        deepest.Should().BeLessThan(1.4f);
    }

    private Entity AddWalker(Vector3 feet, bool swims)
    {
        _builder.WithGround(Bowl).Build();
        _builder.AddLake(Vector3.Zero, 16);
        Entity walker = _builder.AddEntity(feet + new Vector3(0, 0.9f, 0));
        ShapeHandle shape = _builder.Game.Physics.Shapes.AddCapsule(0.3f, 1.8f);
        BodyDescription body = BodyDescription.Of(BodyKindType.Kinematic, shape);
        _builder.Game.Physics.AddBody(walker, in body);
        MoverDescription description = MoverDescription.Of(2);
        description.GroundOffset = 0.9f;
        _builder.Game.Navigation.Movers.Add(walker, in description);
        _builder.Extension.Wades.Add(walker, FloatDepth, swims);
        _builder.Run(90);
        return walker;
    }

    private static float Bowl(float x, float z)
    {
        float away = MathF.Sqrt((x * x) + (z * z));
        return MathF.Min((away * 0.2f) - 2, 1.2f);
    }
}
