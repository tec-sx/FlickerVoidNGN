using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Graphics.Tests.Scene;

public sealed class DecalInstancesTests
{
    private static readonly MaterialHandle Poster = new MaterialHandle(new Handle(5, 1));
    private static readonly MaterialHandle Moss = new MaterialHandle(new Handle(6, 2));

    [Fact]
    public void ANewRowShowsAllOfItsPictureOnceOnTheWorld()
    {
        DecalInstances decals = new DecalInstances();
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1);

        int row = decals.Add(new Vector3(1, 2, 3), turn, new Vector3(2, 3, 6), Poster);

        decals.Count.Should().Be(1);
        decals.X[row].Should().Be(1);
        decals.Y[row].Should().Be(2);
        decals.Z[row].Should().Be(3);
        decals.Reach[row].Should().BeApproximately(3.5f, 1e-6f, "the box's corners are half its diagonal away");
        decals.Rotation[row].Should().Be(turn);
        decals.Size[row].Should().Be(new Vector3(2, 3, 6));
        decals.Material[row].Should().Be(Poster);
        decals.Opacity[row].Should().Be(1);
        decals.Order[row].Should().Be(0);
        decals.Tiling[row].Should().Be(Vector2.One);
        decals.Carrier[row].Should().Be(0);
        decals.IsWhole(row).Should().BeTrue();
    }

    [Fact]
    public void ARowMovedIntoAGapKeepsWhatItIsAndWhenItWasAdded()
    {
        DecalInstances decals = new DecalInstances();
        decals.Add(Vector3.Zero, Quaternion.Identity, Vector3.One, Poster);
        int second = decals.Add(Vector3.One, Quaternion.Identity, Vector3.One, Poster);
        int last = decals.Add(new Vector3(4, 5, 6), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 1), new Vector3(2, 3, 6), Moss);
        decals.Opacity[last] = 0.5f;
        decals.Order[last] = 7;
        decals.Tiling[last] = new Vector2(3, 4);
        decals.Carrier[last] = 9;
        int added = decals.Added[last];
        Quaternion turn = decals.Rotation[last];

        decals.Remove(0);

        decals.Count.Should().Be(2);
        new Vector3(decals.X[0], decals.Y[0], decals.Z[0]).Should().Be(new Vector3(4, 5, 6));
        decals.Reach[0].Should().BeApproximately(3.5f, 1e-6f);
        decals.Rotation[0].Should().Be(turn);
        decals.Size[0].Should().Be(new Vector3(2, 3, 6));
        decals.Material[0].Should().Be(Moss);
        decals.Opacity[0].Should().Be(0.5f);
        decals.Order[0].Should().Be(7);
        decals.Tiling[0].Should().Be(new Vector2(3, 4));
        decals.Carrier[0].Should().Be(9);
        decals.Added[0].Should().Be(added);
        added.Should().BeGreaterThan(decals.Added[second], "it still lies over what was added before it");
    }

    [Fact]
    public void ARowIsNotWholeWithANumberThatMakesNoBox()
    {
        DecalInstances decals = new DecalInstances();
        int row = decals.Add(Vector3.Zero, Quaternion.Identity, Vector3.One, Poster);

        decals.Place(row, Vector3.Zero, default, Vector3.One);
        bool turnedNowhere = decals.IsWhole(row);
        decals.Place(row, Vector3.Zero, Quaternion.Identity, new Vector3(1, 0, 1));
        bool flat = decals.IsWhole(row);
        decals.Place(row, new Vector3(0, float.NaN, 0), Quaternion.Identity, Vector3.One);
        bool nowhere = decals.IsWhole(row);
        decals.Place(row, Vector3.Zero, Quaternion.Identity, Vector3.One);
        bool whole = decals.IsWhole(row);
        decals.Opacity[row] = float.PositiveInfinity;

        turnedNowhere.Should().BeFalse();
        flat.Should().BeFalse("a box with no width has no inside");
        nowhere.Should().BeFalse();
        whole.Should().BeTrue();
        decals.IsWhole(row).Should().BeFalse();
    }

    [Fact]
    public void ASceneCopiesAndClearsThem()
    {
        RenderScene other = new RenderScene();
        int row = other.Decals.Add(Vector3.One, Quaternion.Identity, Vector3.One, Moss);
        other.Decals.Order[row] = 3;
        other.Decals.Carrier[row] = 4;
        RenderScene scene = new RenderScene();

        scene.CopyFrom(other);
        other.Clear();

        other.Decals.Count.Should().Be(0);
        scene.Decals.Count.Should().Be(1);
        scene.Decals.Material[0].Should().Be(Moss);
        scene.Decals.Order[0].Should().Be(3);
        scene.Decals.Carrier[0].Should().Be(4);
        scene.Decals.X[0].Should().Be(1);
        scene.Decals.Reach[0].Should().BeGreaterThan(0.8f);
    }

    [Fact]
    public void AddsWithoutAllocatingOnceItHasRoom()
    {
        DecalInstances decals = new DecalInstances();
        decals.EnsureCapacity(1000);
        long allocated = Allocations.Least(() =>
        {
            decals.Clear();
            for (int index = 0; index < 1000; index++)
            {
                decals.Add(Vector3.One, Quaternion.Identity, Vector3.One, Moss);
            }
        });

        allocated.Should().Be(0);
        decals.Count.Should().Be(1000);
    }
}
