using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Framework.Graphics.Tests.Solids;

/// <summary>Solids in a game that draws, on whatever GPU there is.</summary>
public sealed class SolidLooksTests : IDisposable
{
    private const string Couch = """{ "id": "0000000000000001", "transform": { "position": [0, 0, 0] }, "solid": { "box": [2, 0.8, 1], "material": "Engine/Rendering/Materials/Wood.slmat" } }""";

    private const int Middle = (SolidTableTestsBuilder.Size / 2 * SolidTableTestsBuilder.Size) + (SolidTableTestsBuilder.Size / 2);

    private readonly SolidTableTestsBuilder _builder = new SolidTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ASolidIsDrawnWithAMeshMadeInCodeThroughAnOwnedLook()
    {
        Game game = _builder.WithGraphics().WithScene(Couch).Build();
        Entity couch = _builder.Find(1);

        _builder.Run(1);

        Mesh mesh = game.Solids.GetMesh(couch)!;
        mesh.Should().NotBeNull();
        mesh.Box.Max.Y.Should().BeApproximately(0.8f, 0.001f);
        game.Graphics!.Meshes.GetMesh(couch).Should().BeSameAs(mesh);
        game.Graphics.Meshes.IsOwned(couch).Should().BeTrue();
        game.Graphics.Meshes.GetMaterial(couch, 0)!.Name.Should().Be("Engine/Rendering/Materials/Wood.slmat");
        game.Components.Find("meshLook")!.Has(couch).Should().BeFalse();
        uint[] pixels = _builder.ReadPixels();
        pixels[Middle].Should().NotBe(pixels[0], "the couch covers the middle and not the corner");
    }

    [Theory]
    [InlineData(true, MeshFlags.MetricUv)]
    [InlineData(false, MeshFlags.None)]
    public void PaintLiesByTheTextureOfASolidThatSharesItWithThoseBesideIt(bool shares, MeshFlags expected)
    {
        Game game = _builder.WithGraphics().Build();
        Entity wall = game.Entities.Create();
        Transform place = Transform.Identity;
        game.Transforms.Add(wall, in place, Entity.None);
        SolidDescription description = new SolidDescription();
        description.Shape = Solid.Box(new Vector3(4, 3, 0.2f));
        description.File = string.Empty;
        description.Material = string.Empty;
        description.SharesTexture = shares;

        game.Solids.Add(wall, in description);

        game.Graphics!.Meshes.GetFlags(wall).Should().Be(expected);
    }

    [Fact]
    public void SetWritesTheMeshAnewBehindTheSameHandle()
    {
        Game game = _builder.WithGraphics().WithScene(Couch).Build();
        Entity couch = _builder.Find(1);
        Mesh before = game.Solids.GetMesh(couch)!;
        MeshHandle handle = before.Handle;
        Solid cylinder = Solid.Cylinder(0.5f, 2, 16);

        game.Solids.Set(couch, cylinder);
        _builder.Run(1);

        Mesh after = game.Solids.GetMesh(couch)!;
        after.Should().BeSameAs(before);
        after.Handle.Should().Be(handle);
        after.Box.Max.Y.Should().BeApproximately(2, 0.001f);
    }

    [Fact]
    public void RemovingTakesTheLookAwayAndGivesTheMeshBack()
    {
        Game game = _builder.WithGraphics().WithScene(Couch).Build();
        Entity couch = _builder.Find(1);
        Mesh mesh = game.Solids.GetMesh(couch)!;

        game.Solids.Remove(couch);
        _builder.Run(1);

        game.Graphics!.Meshes.Has(couch).Should().BeFalse();
        mesh.IsDisposed.Should().BeTrue();
        uint[] pixels = _builder.ReadPixels();
        pixels[Middle].Should().Be(pixels[0], "nothing is left to draw");
    }

    [Fact]
    public void ASolidOnAnEntityWithALookIsRefused()
    {
        Game game = _builder.WithGraphics().Build();
        Entity entity = _builder.AddEntity(Vector3.Zero);
        SolidDescription box = SolidDescription.OfBox(Vector3.One);
        game.Solids.Add(entity, in box);
        Mesh mesh = game.Solids.GetMesh(entity)!;
        Entity other = _builder.AddEntity(Vector3.Zero);
        game.Graphics!.Meshes.Add(other, mesh, ReadOnlySpan<Straylight.Engine.Graphics.Materials.Material>.Empty, Straylight.Engine.Graphics.Scene.MeshFlags.None);

        Action add = () => game.Solids.Add(other, in box);

        add.Should().Throw<InvalidOperationException>().WithMessage("*look already*");
    }
}
