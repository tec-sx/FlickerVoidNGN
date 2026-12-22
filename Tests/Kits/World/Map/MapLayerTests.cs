using System.Numerics;

namespace Straylight.Kits.Map.Tests;

/// <summary>A layer lays the ground its bounds cover over its picture, and holds the heights it is limited to.</summary>
public sealed class MapLayerTests
{
    private static MapLayer MakeLayer()
    {
        MapLayer layer = new MapLayer();
        layer.Bounds = new float[] { -20, -50, 60, 10 };
        return layer;
    }

    [Theory]
    [InlineData(-20, -50, 0, 0)]
    [InlineData(60, 10, 1, 1)]
    [InlineData(0, -20, 0.25f, 0.5f)]
    public void APointOfTheGroundLiesOnThePictureAndBack(float x, float z, float across, float down)
    {
        MapLayer layer = MakeLayer();

        Vector2 picture = layer.ToPicture(new Vector3(x, 3, z));
        Vector3 back = layer.ToWorld(picture, 3);

        picture.X.Should().BeApproximately(across, 0.0001f);
        picture.Y.Should().BeApproximately(down, 0.0001f);
        Vector3.Distance(back, new Vector3(x, 3, z)).Should().BeLessThan(0.0001f);
    }

    [Theory]
    [InlineData(0, 0, 0, true)]
    [InlineData(0, 5, 0, false)]
    [InlineData(0, -5, 0, false)]
    [InlineData(61, 0, 0, false)]
    public void ALayerLimitedInHeightHoldsOnlyThePointsInside(float x, float y, float z, bool inside)
    {
        MapLayer layer = MakeLayer();
        layer.LimitHeight = true;
        layer.MinHeight = -1;
        layer.MaxHeight = 3;

        layer.Contains(new Vector3(x, y, z)).Should().Be(inside);
    }

    [Theory]
    [InlineData(0, -1, 0)]
    [InlineData(1, 0, 90)]
    [InlineData(0, 1, 180)]
    [InlineData(-1, 0, -90)]
    public void ABearingTurnsClockwiseFromNorth(float x, float z, float degrees)
    {
        float bearing = Maps.GetBearing(new Vector3(x, 0, z));

        float.RadiansToDegrees(bearing).Should().BeApproximately(degrees, 0.001f);
    }
}
