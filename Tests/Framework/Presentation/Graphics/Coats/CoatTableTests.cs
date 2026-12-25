using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Coats;
using Straylight.Framework.Graphics.Views;
using Straylight.Tests;

namespace Straylight.Framework.Graphics.Tests.Coats;

public sealed class CoatTableTests : IDisposable
{
    private const string House = "Paint/House.slcoat";

    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ACoatStandsWhereItsEntityDoesWithTheMaterialsOfItsLayers()
    {
        Game game = _builder.Build();
        Entity house = _builder.AddEntity(new Vector3(0, 1, 0));
        CoatDescription coat = new CoatDescription(CoatFiles.MakeFloor(2), "", new Material?[] { null, LoadWood(game) });

        game.Graphics!.Coats.Add(house, in coat);
        game.Transforms.SetWorld(house, new Vector3(3, 1, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f));
        _builder.Run(1);

        CoatInstances rows = game.Graphics.GetScene(RenderLayers.World).Coats;
        rows.Count.Should().Be(1);
        rows.Coat[0].Should().BeSameAs(coat.Coat);
        rows.World[0].Should().Be(game.Transforms.GetWorld(house));
        rows.GetLayers(0)[0].Should().Be(MaterialHandle.None, "a layer without a material is not drawn");
        rows.GetLayers(0)[1].Should().Be(coat.Layers[1]!.Handle);
        rows.GetLayers(0)[2].Should().Be(MaterialHandle.None);
        game.Graphics.Coats.Get(house).Should().Be(coat);
        game.Graphics.Statistics.Coats.Should().Be(1);
    }

    [Fact]
    public void ACoatLiesOnWhatHangsUnderItAndDoesNotMoveByItself()
    {
        Game game = _builder.Build();
        Entity house = _builder.AddEntity(Vector3.Zero);
        Entity wall = AddBox("Wall", house);
        Entity shelf = AddBox("Shelf", wall);
        Entity door = AddBox("Door", house);
        Entity handle = AddBox("Handle", door);
        Entity crate = AddBox("Crate", Entity.None);
        game.Transforms.SetCarrier(door, CarrierReason.Code, true);
        AddCoat(game, house);

        _builder.Run(1);

        CoatOf(game, wall).Should().Be(0);
        CoatOf(game, shelf).Should().Be(0);
        CoatOf(game, door).Should().Be(-1, "its paint would stay behind as it opens");
        CoatOf(game, handle).Should().Be(-1);
        CoatOf(game, crate).Should().Be(-1);

        game.Transforms.SetCarrier(door, CarrierReason.Code, false);
        game.Transforms.SetParent(crate, shelf);
        _builder.Run(1);

        CoatOf(game, handle).Should().Be(0);
        CoatOf(game, crate).Should().Be(0, "it was hung there");
    }

    [Fact]
    public void TellsWhoseCoatALookWears()
    {
        Game game = _builder.Build();
        Entity house = _builder.AddEntity(Vector3.Zero);
        Entity wall = AddBox("Wall", house);
        Entity shelf = AddBox("Shelf", wall);
        Entity door = AddBox("Door", house);
        game.Transforms.SetCarrier(door, CarrierReason.Code, true);
        AddCoat(game, house);
        AddCoat(game, shelf);
        CoatTable coats = game.Graphics!.Coats;

        coats.Find(wall, RenderLayers.World).Should().Be(house);
        coats.Find(house, RenderLayers.World).Should().Be(house);
        coats.Find(shelf, RenderLayers.World).Should().Be(shelf);
        coats.Find(door, RenderLayers.World).Should().Be(Entity.None);
        coats.Find(wall, RenderLayers.World + 1).Should().Be(Entity.None, "the coat lies on another layer");
        coats.Remove(house);
        coats.Find(wall, RenderLayers.World).Should().Be(Entity.None);
    }

    [Fact]
    public void ACoatOnWhatMovesGoesAlongWithIt()
    {
        Game game = _builder.Build();
        Entity car = _builder.AddEntity(Vector3.Zero);
        Entity body = AddBox("Body", car);
        game.Transforms.SetCarrier(car, CarrierReason.Body, true);
        AddCoat(game, car);
        _builder.Run(1);

        game.Transforms.SetWorld(car, new Vector3(4, 0, 0), Quaternion.Identity);
        _builder.Run(1);

        CoatOf(game, body).Should().Be(0);
        game.Graphics!.GetScene(RenderLayers.World).Coats.World[0].Translation.X.Should().Be(4);
    }

    [Fact]
    public void ItsOwnCoatComesBeforeThatOfWhatItHangsOn()
    {
        Game game = _builder.Build();
        Entity house = _builder.AddEntity(Vector3.Zero);
        Entity wall = AddBox("Wall", house);
        Entity shelf = AddBox("Shelf", wall);
        AddCoat(game, house);
        AddCoat(game, shelf);
        _builder.Run(1);

        CoatOf(game, wall).Should().Be(0);
        CoatOf(game, shelf).Should().Be(1);

        game.Graphics!.Coats.Remove(shelf);
        _builder.Run(1);

        CoatOf(game, shelf).Should().Be(0);
    }

    [Fact]
    public void EveryLookFindsItsCoatAgainWhateverComesAndGoes()
    {
        Game game = _builder.Build();
        Entity[] things = new Entity[4];
        for (int i = 0; i < things.Length; i++)
        {
            things[i] = AddBox("Thing " + i, Entity.None);
            AddCoat(game, things[i]);
        }

        _builder.Run(1);
        ShouldEachHaveItsOwn(game, things);

        game.Graphics!.Coats.Remove(things[0]);
        game.Graphics.Meshes.Remove(things[1]);
        _builder.Run(1);
        CoatOf(game, things[0]).Should().Be(-1);
        ShouldEachHaveItsOwn(game, things.AsSpan(2));

        game.Entities.SetActive(things[2], false);
        _builder.Run(1);
        game.Graphics.Coats.GetRow(things[2]).Should().Be(-1);
        ShouldEachHaveItsOwn(game, things.AsSpan(3));

        game.Entities.SetActive(things[2], true);
        game.Entities.Destroy(things[1]);
        _builder.Run(2);
        game.Graphics.Coats.Count.Should().Be(2);
        ShouldEachHaveItsOwn(game, things.AsSpan(2));
    }

    [Fact]
    public void ACoatAndItsThingMoveToAnotherLayerTogether()
    {
        Game game = _builder.Build();
        Entity wall = AddBox("Wall", Entity.None);
        AddCoat(game, wall);
        _builder.Run(1);

        game.Graphics!.Coats.SetLayer(wall, 2);
        _builder.Run(1);
        CoatOf(game, wall).Should().Be(-1, "another layer's coat lies on nothing of this one's");

        game.Graphics.Coats.SetLayer(wall, RenderLayers.World);
        game.Graphics.SetLayer(wall, 3);
        _builder.Run(1);

        game.Graphics.GetScene(RenderLayers.World).Coats.Count.Should().Be(0);
        game.Graphics.GetScene(3).Coats.Count.Should().Be(1);
        CoatOf(game, wall).Should().Be(0);
    }

    [Fact]
    public void ACoatFollowsItsFileAndKeepsItsPaintWhenThatCannotBeRead()
    {
        Game game = _builder.Build();
        _builder.Files.Add(House, CoatFiles.Write(CoatFiles.MakeFloor(1)));
        Entity[] houses = new Entity[] { _builder.AddEntity(Vector3.Zero), _builder.AddEntity(Vector3.UnitX), _builder.AddEntity(Vector3.UnitY) };
        for (int i = 0; i < houses.Length; i++)
        {
            Coat coat = i < 2 ? game.Engine.Resources.Load<Coat>(House) : CoatFiles.MakeFloor(5);
            CoatDescription description = new CoatDescription(coat, i < 2 ? House : "", Array.Empty<Material?>());
            game.Graphics!.Coats.Add(houses[i], in description);
        }

        CoatTable coats = game.Graphics!.Coats;
        CoatInstances rows = game.Graphics.GetScene(RenderLayers.World).Coats;
        _builder.Files.Change(House, CoatFiles.Write(CoatFiles.MakeFloor(3)));
        _builder.Run(1);

        coats.Get(houses[0]).Coat!.Count.Should().Be(3);
        coats.Get(houses[1]).Coat.Should().BeSameAs(coats.Get(houses[0]).Coat, "both show the one file");
        coats.Get(houses[2]).Coat!.Count.Should().Be(5, "it is of no file");
        rows.Coat[coats.GetRow(houses[1])].Should().BeSameAs(coats.Get(houses[1]).Coat);
        _builder.CountWarnings().Should().Be(0);

        _builder.Files.Change(House, "no paint");
        _builder.Run(1);

        coats.Get(houses[0]).Coat!.Count.Should().Be(3);
        _builder.CountWarnings().Should().Be(1);
    }

    [Fact]
    public void TheLastThingWithAFilesPaintLetsGoOfIt()
    {
        Game game = _builder.Build();
        _builder.Files.Add(House, CoatFiles.Write(CoatFiles.MakeFloor(1)));
        Entity first = _builder.AddEntity(Vector3.Zero);
        Entity second = _builder.AddEntity(Vector3.Zero);
        Coat coat = game.Engine.Resources.Load<Coat>(House);
        CoatDescription description = new CoatDescription(coat, House, Array.Empty<Material?>());
        game.Graphics!.Coats.Add(first, in description);
        game.Graphics.Coats.Add(second, in description);

        game.Graphics.Coats.Remove(first).Should().BeTrue();
        game.Engine.Resources.Load<Coat>(House).Should().BeSameAs(coat, "the second still shows it");
        game.Graphics.Coats.Remove(second);

        game.Engine.Resources.Load<Coat>(House).Should().NotBeSameAs(coat);
        game.Graphics.Coats.Remove(second).Should().BeFalse();
    }

    [Fact]
    public void AFrameThatMovesPaintedThingsAllocatesNothing()
    {
        Game game = _builder.Build();
        Entity cart = _builder.AddEntity(Vector3.Zero);
        AddCoat(game, cart);
        for (int i = 0; i < 20; i++)
        {
            AddBox("Plank " + i, cart);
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

    private static Material LoadWood(Game game)
    {
        return game.Engine.Resources.Load<Material>("Engine/Rendering/Materials/Wood.slmat");
    }

    private Entity AddBox(string name, Entity parent)
    {
        Entity entity = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox(name, Vector3.One, 1);
        _builder.Graphics.Meshes.Add(entity, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        _builder.Game.Transforms.SetParent(entity, parent);
        return entity;
    }

    private static void AddCoat(Game game, Entity entity)
    {
        CoatDescription coat = new CoatDescription(CoatFiles.MakeFloor(1), "", new Material?[] { LoadWood(game) });
        game.Graphics!.Coats.Add(entity, in coat);
    }

    // The row its look names among its layer's coats.
    private static int CoatOf(Game game, Entity entity)
    {
        MeshInstances rows = game.Graphics!.GetScene(game.Graphics.Meshes.GetLayer(entity)).Meshes;
        return rows.Coat[game.Graphics.Meshes.GetRow(entity)];
    }

    private static void ShouldEachHaveItsOwn(Game game, ReadOnlySpan<Entity> things)
    {
        CoatInstances rows = game.Graphics!.GetScene(RenderLayers.World).Coats;
        for (int i = 0; i < things.Length; i++)
        {
            int row = CoatOf(game, things[i]);
            row.Should().Be(game.Graphics.Coats.GetRow(things[i]));
            rows.Coat[row].Should().BeSameAs(game.Graphics.Coats.Get(things[i]).Coat);
        }
    }
}
