using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Looks;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Graphics.Volumes;
using Straylight.Tests;

namespace Straylight.Framework.Graphics.Tests.Volumes;

public sealed class DecalTableTests : IDisposable
{
    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ADecalFillsABoxThatStandsAndTurnsWithItsEntity()
    {
        Game game = _builder.Build();
        Entity stain = _builder.AddEntity(new Vector3(0, 1, 0));
        DecalDescription decal = new DecalDescription(MakeMaterial(game), new Vector3(2, 1, 0.5f));
        decal.Opacity = 0.5f;
        decal.Order = -3;
        decal.Tiling = new Vector2(4, 2);

        game.Graphics!.Decals.Add(stain, in decal);
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f);
        game.Transforms.SetWorld(stain, new Vector3(3, 1, 0), turned);
        _builder.Run(1);

        DecalInstances rows = game.Graphics.GetScene(RenderLayers.World).Decals;
        rows.Count.Should().Be(1);
        new Vector3(rows.X[0], rows.Y[0], rows.Z[0]).Should().Be(new Vector3(3, 1, 0));
        rows.Rotation[0].Should().Be(turned);
        Vector3.Distance(rows.Size[0], decal.Size).Should().BeLessThan(1e-6f);
        rows.Material[0].Should().Be(decal.Material!.Handle);
        rows.Opacity[0].Should().Be(0.5f);
        rows.Order[0].Should().Be(-3);
        rows.Tiling[0].Should().Be(new Vector2(4, 2));
        rows.Carrier[0].Should().Be(0, "it stands in the world");
        game.Graphics.Decals.Get(stain).Should().Be(decal);
        game.Graphics.Statistics.Decals.Should().Be(1);
    }

    [Fact]
    public void ADecalIsAsLargeAsItsEntityAndWhatItHangsOnMakeIt()
    {
        Game game = _builder.Build();
        Entity sign = _builder.AddEntity(Vector3.Zero);
        Entity stain = _builder.AddEntity(Vector3.Zero);
        game.Transforms.SetParent(stain, sign);
        DecalDescription decal = new DecalDescription(null, new Vector3(2, 1, 0.5f));
        game.Graphics!.Decals.Add(stain, in decal);
        Transform large = Transform.Identity;
        large.Scale = new Vector3(2, 2, 2);
        Transform wide = Transform.Identity;
        wide.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1);
        wide.Scale = new Vector3(3, 1, 0.5f);

        game.Transforms.SetLocal(sign, in large);
        game.Transforms.SetLocal(stain, in wide);
        _builder.Run(1);

        DecalInstances rows = game.Graphics.GetScene(RenderLayers.World).Decals;
        Vector3.Distance(rows.Size[0], new Vector3(12, 2, 0.5f)).Should().BeLessThan(1e-5f);
        game.Graphics.Decals.Get(stain).Size.Should().Be(new Vector3(2, 1, 0.5f), "its own size is as it was given");
    }

    [Fact]
    public void ADecalAnotherTableKeepsIsNoneOfItsEntitysOwn()
    {
        Game game = _builder.Build();
        Entity stain = _builder.AddEntity(Vector3.Zero);
        Entity screen = _builder.AddEntity(Vector3.Zero);
        DecalDescription decal = new DecalDescription(null, Vector3.One);
        decal.IsPremultiplied = true;
        DecalTable decals = game.Graphics!.Decals;
        ComponentKind kind = game.Components.Find("decal")!;
        decals.Add(stain, in decal);

        decals.AddOwned(screen, in decal);

        decals.Has(screen).Should().BeTrue();
        kind.Has(screen).Should().BeFalse("a scene's file and the inspector say nothing of it");
        kind.Has(stain).Should().BeTrue();
        game.Graphics.GetScene(RenderLayers.World).Decals.Premultiplied[1].Should().BeTrue();

        decals.Remove(stain);
        decals.IsOwned(screen).Should().BeTrue("it took the row of the one that went");
        decals.Add(screen, in decal);
        kind.Has(screen).Should().BeTrue();
    }

    [Fact]
    public void ADecalLiesOnWhatTakesItAlong()
    {
        Game game = _builder.Build();
        Entity floor = AddBox("Floor", Vector3.Zero, Entity.None);
        Entity crate = AddBox("Crate", new Vector3(0, 1, 0), Entity.None);
        Entity lid = AddBox("Lid", new Vector3(0, 0.5f, 0), crate);
        Entity label = AddDecal(game, new Vector3(0, 0, 0.5f), lid);
        Entity puddle = AddDecal(game, new Vector3(0, 1, 0), floor);
        game.Transforms.SetCarrier(crate, CarrierReason.Body, true);

        _builder.Run(1);

        CarrierOf(game, floor).Should().Be(0);
        CarrierOf(game, crate).Should().Be((int)crate.Value);
        CarrierOf(game, lid).Should().Be((int)crate.Value, "the crate takes its lid along");
        DecalCarrierOf(game, label).Should().Be((int)crate.Value);
        DecalCarrierOf(game, puddle).Should().Be(0);

        game.Transforms.SetCarrier(crate, CarrierReason.Body, false);
        _builder.Run(1);

        CarrierOf(game, lid).Should().Be(0, "a crate that no longer moves by itself is part of the world");
        DecalCarrierOf(game, label).Should().Be(0);

        game.Transforms.SetCarrier(lid, CarrierReason.Code, true);
        game.Transforms.SetParent(puddle, lid);
        _builder.Run(1);

        CarrierOf(game, crate).Should().Be(0);
        DecalCarrierOf(game, label).Should().Be((int)lid.Value);
        DecalCarrierOf(game, puddle).Should().Be((int)lid.Value, "it was hung there");
    }

    [Fact]
    public void ADecalThatMovesByItselfLiesOnWhatItHangsOn()
    {
        Game game = _builder.Build();
        Entity wall = AddBox("Wall", Vector3.Zero, Entity.None);
        Entity shadow = AddDecal(game, Vector3.Zero, wall);
        Entity loose = AddDecal(game, Vector3.Zero, Entity.None);
        Entity crate = AddBox("Crate", Vector3.Zero, Entity.None);
        AddDecalTo(game, crate);
        Entity prop = _builder.AddEntity(Vector3.Zero);
        AddBox("Prop's part", Vector3.Zero, prop);
        AddDecalTo(game, prop);
        ReadOnlySpan<Entity> moving = new Entity[] { shadow, loose, crate, prop };
        for (int i = 0; i < moving.Length; i++)
        {
            game.Transforms.SetCarrier(moving[i], CarrierReason.Code, true);
        }

        _builder.Run(1);

        DecalCarrierOf(game, shadow).Should().Be(0, "a painted shadow a sequence moves over a wall lies on the wall");
        DecalCarrierOf(game, loose).Should().Be(0);
        DecalCarrierOf(game, crate).Should().Be((int)crate.Value, "one on a thing's own entity lies on the thing");
        DecalCarrierOf(game, prop).Should().Be((int)prop.Value, "a thing may be seen by its parts alone");
    }

    [Fact]
    public void ALookThatMovesToAnotherPlaceKeepsItsCarrier()
    {
        Game game = _builder.Build();
        Entity first = AddBox("First", Vector3.Zero, Entity.None);
        Entity second = AddBox("Second", Vector3.Zero, Entity.None);
        game.Transforms.SetCarrier(second, CarrierReason.Code, true);
        _builder.Run(1);

        game.Graphics!.Meshes.Remove(first);
        CarrierOf(game, second).Should().Be((int)second.Value, "its row took the removed one's place");
        game.Graphics.Meshes.SetLayer(second, 2);

        CarrierOf(game, second).Should().Be((int)second.Value, "its row is another layer's now");
    }

    [Fact]
    public void OfTwoAlikeTheOneAddedLaterLiesOnTopWhateverHappensToThemSince()
    {
        Game game = _builder.Build();
        Entity below = AddDecal(game, Vector3.Zero, Entity.None);
        Entity above = AddDecal(game, Vector3.Zero, Entity.None);
        IsOver(game, above, below).Should().BeTrue();

        AddDecalTo(game, below);
        IsOver(game, above, below).Should().BeTrue("one written again keeps its place");

        game.Entities.SetActive(below, false);
        _builder.Run(1);
        game.Graphics!.GetScene(RenderLayers.World).Decals.Count.Should().Be(1);
        game.Graphics.Decals.GetRow(below).Should().Be(-1);
        game.Entities.SetActive(below, true);
        _builder.Run(1);
        IsOver(game, above, below).Should().BeTrue("one that went and came back keeps its place");

        game.Graphics.Decals.SetLayer(above, 3);
        game.Graphics.Decals.SetLayer(below, 3);
        IsOver(game, above, below).Should().BeTrue("they keep it on another layer");
    }

    [Fact]
    public void ADecalFadesAndGoes()
    {
        Game game = _builder.Build();
        Entity first = AddDecal(game, new Vector3(1, 0, 0), Entity.None);
        Entity second = AddDecal(game, new Vector3(2, 0, 0), Entity.None);
        DecalTable decals = game.Graphics!.Decals;
        DecalInstances rows = game.Graphics.GetScene(RenderLayers.World).Decals;

        decals.SetOpacity(second, 0.25f);
        rows.Opacity[1].Should().Be(0.25f);
        decals.Get(second).Opacity.Should().Be(0.25f);
        decals.Remove(first).Should().BeTrue();

        rows.Count.Should().Be(1);
        decals.GetRow(second).Should().Be(0);
        rows.X[0].Should().Be(2);
        rows.Opacity[0].Should().Be(0.25f);
        decals.SetOpacity(second, 0.5f);
        rows.Opacity[0].Should().Be(0.5f, "it knows where its row went");

        game.Entities.Destroy(second);
        _builder.Run(1);
        rows.Count.Should().Be(0);
        decals.Count.Should().Be(0);
    }

    [Fact]
    public void AFrameThatMovesItsDecalsAllocatesNothing()
    {
        Game game = _builder.Build();
        Entity cart = AddBox("Cart", Vector3.Zero, Entity.None);
        game.Transforms.SetCarrier(cart, CarrierReason.Code, true);
        for (int i = 0; i < 20; i++)
        {
            Entity decal = AddDecal(game, new Vector3(0, 0, i * 0.1f), cart);
            game.Transforms.SetCarrier(decal, CarrierReason.Code, i % 2 == 0);
        }

        _builder.Run(3);
        float step = 0;
        Action move = () =>
        {
            step += 0.01f;
            game.Transforms.SetWorld(cart, new Vector3(step, 0, 0), Quaternion.Identity);
            game.Graphics!.Update();
        };

        Allocations.Least(move).Should().Be(0);
    }

    private static Material MakeMaterial(Game game)
    {
        return game.Engine.Resources.Load<Material>("Engine/Rendering/Materials/Wood.slmat");
    }

    private Entity AddBox(string name, Vector3 position, Entity parent)
    {
        Entity entity = _builder.AddEntity(position);
        Mesh box = _builder.MakeBox(name, Vector3.One, 1);
        _builder.Graphics.Meshes.Add(entity, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        _builder.Game.Transforms.SetParent(entity, parent);
        return entity;
    }

    private Entity AddDecal(Game game, Vector3 position, Entity parent)
    {
        Entity entity = _builder.AddEntity(position);
        game.Transforms.SetParent(entity, parent);
        AddDecalTo(game, entity);
        return entity;
    }

    private static void AddDecalTo(Game game, Entity entity)
    {
        DecalDescription decal = new DecalDescription(MakeMaterial(game), Vector3.One);
        game.Graphics!.Decals.Add(entity, in decal);
    }

    private static int CarrierOf(Game game, Entity entity)
    {
        MeshLookTable looks = game.Graphics!.Meshes;
        return game.Graphics.GetScene(looks.GetLayer(entity)).Meshes.Carrier[looks.GetRow(entity)];
    }

    private static int DecalCarrierOf(Game game, Entity entity)
    {
        DecalTable decals = game.Graphics!.Decals;
        return game.Graphics.GetScene(RenderLayers.World).Decals.Carrier[decals.GetRow(entity)];
    }

    private static bool IsOver(Game game, Entity above, Entity below)
    {
        DecalTable decals = game.Graphics!.Decals;
        DecalInstances rows = game.Graphics.GetScene(decals.GetLayer(above)).Decals;
        return rows.Added[decals.GetRow(above)] > rows.Added[decals.GetRow(below)];
    }
}
