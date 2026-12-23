using System.Numerics;
using System.Runtime.Intrinsics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Tests.Scene;

public sealed class WaterSurfacesTests
{
    private static readonly MeshHandle Pond = new MeshHandle(new Handle(3, 1));
    private static readonly Bounds Box = new Bounds(-Vector3.One, Vector3.One);

    private readonly WaterSurfaces _waters = new WaterSurfaces();

    [Fact]
    public void ANewRowIsStillWaterWhateverStoodThereBefore()
    {
        int row = _waters.Add(WaterSurfaceType.Following, Pond, Box);
        _waters.Level[row] = 4;
        _waters.Waves[row].Amplitude = Vector256<float>.One;
        _waters.Remove(row).Should().Be(-1);

        row = _waters.Add(WaterSurfaceType.Sheet, Pond, Box);

        _waters.Level[row].Should().Be(0);
        _waters.Waves[row].Amplitude.Should().Be(Vector256<float>.Zero);
        _waters.Map[row].IsNone.Should().BeTrue();
        _waters.IsWhole(row).Should().BeTrue();
    }

    [Fact]
    public void TakingARowOutMovesTheLastIntoItsPlace()
    {
        _waters.Add(WaterSurfaceType.Sheet, Pond, Box);
        _waters.Add(WaterSurfaceType.Sheet, Pond, Box);
        int last = _waters.Add(WaterSurfaceType.Ribbon, Pond, Box);
        _waters.Level[last] = 7;
        _waters.Drift[last] = Vector2.One;

        _waters.Remove(0).Should().Be(last);

        _waters.Count.Should().Be(2);
        _waters.Type[0].Should().Be(WaterSurfaceType.Ribbon);
        _waters.Level[0].Should().Be(7);
        _waters.Drift[0].Should().Be(Vector2.One);
    }

    [Fact]
    public void TheSixtyFifthSurfaceIsLeftOut()
    {
        for (int i = 0; i < WaterSurfaces.Capacity; i++)
        {
            _waters.Add(WaterSurfaceType.Sheet, Pond, Box).Should().Be(i);
        }

        _waters.Add(WaterSurfaceType.Sheet, Pond, Box).Should().Be(-1);
        _waters.Count.Should().Be(WaterSurfaces.Capacity);
    }

    [Fact]
    public void ARowWithANumberThatIsNoneIsNotWhole()
    {
        int row = _waters.Add(WaterSurfaceType.Sheet, Pond, Box);
        _waters.Waves[row].Phase = Vector256.Create(0, 0, 0, 0, 0, 0, 0, float.NaN);
        _waters.IsWhole(row).Should().BeFalse();
        _waters.Waves[row] = new WaterWaves();
        _waters.Look[row].Ripple = float.PositiveInfinity;
        _waters.IsWhole(row).Should().BeFalse();
    }

    [Fact]
    public void ASceneHoldsAnothersWaterOnceCopied()
    {
        RenderScene scene = new RenderScene();
        int row = scene.Waters.Add(WaterSurfaceType.Sheet, Pond, Box);
        scene.Waters.Level[row] = 3;
        RenderScene copy = new RenderScene();

        copy.CopyFrom(scene);
        scene.Clear();

        scene.Waters.Count.Should().Be(0);
        copy.Waters.Count.Should().Be(1);
        copy.Waters.Level[0].Should().Be(3);
        copy.Waters.Mesh[0].Should().Be(Pond);
    }
}
