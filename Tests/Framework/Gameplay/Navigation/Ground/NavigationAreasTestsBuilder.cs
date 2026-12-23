using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Ground;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Navigation.Tests.Ground;

/// <summary>A pit a metre and a half deep with a ramp all along its near side, a cover level with its rim, and ways over and round it.</summary>
public sealed class NavigationAreasTestsBuilder : IDisposable
{
    public NavigationManagerTestsBuilder World { get; } = new NavigationManagerTestsBuilder();

    public NavigationAreas Areas
    {
        get
        {
            return World.Navigation.Areas;
        }
    }

    public byte Shallow { get; private set; }

    public byte Deep { get; private set; }

    /// <summary>Ground 40 m across at height 0 with a trough from x -2 to 2 between two ramps, as long as asked along z, and its cover.</summary>
    public NavigationManager Build(float halfTrough)
    {
        NavigationManager navigation = World.Build();
        Shallow = navigation.Areas.Register(World.Tags.Declare("Ground.Shallow"), 3);
        Deep = navigation.Areas.Register(World.Tags.Declare("Ground.Deep"), 8);
        World.Box(new Vector3(-13, -0.25f, 0), new Vector3(7, 0.25f, 20));
        World.Box(new Vector3(13, -0.25f, 0), new Vector3(7, 0.25f, 20));
        World.Box(new Vector3(0, -0.25f, halfTrough + ((20 - halfTrough) / 2)), new Vector3(6, 0.25f, (20 - halfTrough) / 2));
        World.Box(new Vector3(0, -0.25f, -halfTrough - ((20 - halfTrough) / 2)), new Vector3(6, 0.25f, (20 - halfTrough) / 2));
        World.Box(new Vector3(0, -1.75f, 0), new Vector3(2.1f, 0.25f, halfTrough));
        Ramp(new Vector3(-6, 0, 0), new Vector3(-2, -1.5f, 0), halfTrough);
        Ramp(new Vector3(2, -1.5f, 0), new Vector3(6, 0, 0), halfTrough);
        return navigation;
    }

    public Entity Cover(float halfTrough)
    {
        Entity owner = World.Place(Vector3.Zero);
        NavigationCover cover = new NavigationCover();
        cover.X = -6;
        cover.Z = -halfTrough;
        cover.Cell = 1;
        cover.Width = 12;
        cover.Depth = (int)(halfTrough * 2);
        cover.ShallowDepth = 0.3f;
        cover.ShallowKind = Shallow;
        cover.DeepDepth = 1.1f;
        cover.DeepKind = Deep;
        float[] heights = new float[cover.Width * cover.Depth];
        Areas.Set(owner, in cover, heights);
        return owner;
    }

    public byte KindAt(float x, float y, float z)
    {
        World.Navigation.Paths.TryGetKind(new Vector3(x, y, z), out byte kind).Should().BeTrue();
        return kind;
    }

    public Vector3[] FindPath(Vector3 from, Vector3 to, uint refused)
    {
        Vector3[] points = new Vector3[512];
        int count = World.Navigation.Paths.FindPath(from, to, refused, points);
        return points.AsSpan(0, count).ToArray();
    }

    private void Ramp(Vector3 low, Vector3 high, float halfWidth)
    {
        Vector3 along = high - low;
        float angle = MathF.Atan2(along.Y, along.X);
        Quaternion tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
        Vector3 up = Vector3.Transform(Vector3.UnitY, tilt);
        World.Box(((low + high) * 0.5f) - (up * 0.1f), new Vector3(along.Length() * 0.5f, 0.1f, halfWidth), tilt);
    }

    public void Dispose()
    {
        World.Dispose();
    }
}
