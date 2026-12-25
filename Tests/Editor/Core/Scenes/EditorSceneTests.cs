using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Scenes;

public sealed class EditorSceneTests : IDisposable
{
    private const string Yard = "Scenes/Yard.slscene";

    private const string Bell = "{ \"id\": \"0000000000000001\", \"name\": \"Bell\", \"transform\": { \"position\": [0, 2, 0] } }";

    private const string Rope = "{ \"id\": \"0000000000000002\", \"name\": \"Rope\", \"parent\": \"0000000000000001\", \"transform\": { \"position\": [1, 0, 0] } }";

    private const string Cart = "{ \"id\": \"000000000000000a\", \"name\": \"Cart\" }";

    private readonly EditorSceneTestsBuilder _builder = new EditorSceneTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void OpensASceneFileAndListsItsEntitiesInFileOrder()
    {
        EditorScene scene = _builder.Open(Yard, Bell + ", " + Rope + ", " + Cart);

        scene.ScenePath.Should().Be(Yard);
        scene.Entities.Count.Should().Be(3);
        scene.Entities[2].Name.Should().Be("Cart");
        scene.IsUnsaved.Should().BeFalse();
    }

    [Fact]
    public void OpensAndSavesAFileOfACopiedKitInTheKitsOwnContent()
    {
        const string Hand = "Kits/Handling/Hand.slentity";
        EditorScene scene = _builder.Open(Hand, Cart);

        scene.RenameEntity(scene.Find("Cart")!, "Wagon");
        bool saved = scene.Save();

        saved.Should().BeTrue();
        _builder.ReadScene(Hand).Should().Contain("Wagon");
        Directory.Exists(Path.Combine(_builder.ContentFolder, "Kits")).Should().BeFalse();
    }

    [Fact]
    public void SavesAMoveIntoTheOpenSceneFile()
    {
        EditorScene scene = _builder.Open(Yard, Cart);
        Entity cart = scene.Find("Cart")!;
        Transform moved = Transform.Identity;
        moved.Position = new Vector3(2, 1, 0);

        scene.SetLocalTransform(cart, in moved);
        bool saved = scene.Save();

        saved.Should().BeTrue();
        JsonNode? file = JsonNode.Parse(_builder.ReadScene(Yard));
        JsonNode? position = file!["entities"]![0]!["transform"]!["position"];
        position!.ToJsonString().Should().Be("[2,1,0]");
        scene.IsUnsaved.Should().BeFalse();
    }

    [Fact]
    public void CannotSaveWithoutAnOpenScene()
    {
        bool saved = _builder.Scene.Save();

        saved.Should().BeFalse();
    }

    [Fact]
    public void AFailedOpenKeepsTheOpenScene()
    {
        EditorScene scene = _builder.Open(Yard, Cart);
        _builder.WithScene("Scenes/Broken.slscene", "{ \"entities\": [ { ");

        Action open = OpenBroken;

        open.Should().Throw<Exception>();
        scene.ScenePath.Should().Be(Yard);
        scene.Find("Cart").Should().NotBeNull();
    }

    [Fact]
    public void OpeningAnotherSceneClearsTheSelectionAndTheHistory()
    {
        EditorScene scene = _builder.Open(Yard, Cart);
        _builder.WithScene("Scenes/Hall.slscene", "{ \"entities\": [ " + Bell + " ] }");
        Entity cart = scene.Find("Cart")!;
        scene.Selection.Select(cart);
        scene.RenameEntity(cart, "Wagon");

        scene.Open("Scenes/Hall.slscene");

        scene.Selection.Selected.Should().BeNull();
        scene.History.CanUndo.Should().BeFalse();
        scene.Find("Bell").Should().NotBeNull();
    }

    [Fact]
    public void GivesAnAddedEntityAnIdNoOtherEntityHas()
    {
        EditorScene scene = _builder.Open(Yard, Bell + ", " + Cart);
        JsonObject entry = new JsonObject();
        entry["id"] = "0000000000000001";
        entry["name"] = "Lamp";

        Entity lamp = scene.AddEntity(entry);

        lamp.Id.Should().NotBe("0000000000000001").And.NotBe("000000000000000a");
        scene.Entities.Count.Should().Be(3);
        scene.IsUnsaved.Should().BeTrue();
    }

    [Fact]
    public void DuplicatesAnEntityWithWhatHangsUnderItUnderFreeNames()
    {
        EditorScene scene = _builder.Open(Yard, Bell + ", " + Rope + ", " + Cart);
        Entity bell = scene.Find("Bell")!;

        Entity copy = scene.DuplicateEntity(bell)!;

        copy.Name.Should().Be("Bell 2");
        IReadOnlyList<Entity> under = scene.GetChildren(copy);
        under.Should().ContainSingle().Which.Name.Should().Be("Rope 2");
        scene.Entities.Count.Should().Be(5);
        scene.Entities[2].Should().BeSameAs(copy, "the copy stands after the original and what hangs under it");
    }

    [Fact]
    public void DestroysAnEntityWithEverythingNestedUnderIt()
    {
        EditorScene scene = _builder.Open(Yard, Bell + ", " + Rope + ", " + Cart);

        scene.DestroyEntity(scene.Find("Bell")!);

        scene.Entities.Should().ContainSingle().Which.Name.Should().Be("Cart");
        scene.Capture().Should().NotContain("Rope");
    }

    [Fact]
    public void RenamesAnEntityButRefusesAnEmptyName()
    {
        EditorScene scene = _builder.Open(Yard, Cart);
        Entity cart = scene.Find("Cart")!;

        bool renamed = scene.RenameEntity(cart, "  Wagon ");
        bool emptied = scene.RenameEntity(cart, " ");

        renamed.Should().BeTrue();
        emptied.Should().BeFalse();
        cart.Name.Should().Be("Wagon");
    }

    [Fact]
    public void NestsAnEntityUnderAnotherButNeverUnderItselfOrWhatHangsUnderIt()
    {
        EditorScene scene = _builder.Open(Yard, Bell + ", " + Rope + ", " + Cart);
        Entity bell = scene.Find("Bell")!;
        Entity rope = scene.Find("Rope")!;
        Entity cart = scene.Find("Cart")!;

        bool underRope = scene.SetParent(bell, rope);
        bool underItself = scene.SetParent(bell, bell);
        bool underCart = scene.SetParent(bell, cart);

        underRope.Should().BeFalse();
        underItself.Should().BeFalse();
        underCart.Should().BeTrue();
        scene.GetParent(bell).Should().BeSameAs(cart);
    }

    [Fact]
    public void KeepsAnEntityWhereItWasInTheWorldWhenItIsNested()
    {
        EditorScene scene = _builder.Open(Yard, Bell + ", " + Cart);
        Entity bell = scene.Find("Bell")!;
        Entity cart = scene.Find("Cart")!;
        Transform away = Transform.Identity;
        away.Position = new Vector3(5, 0, 0);
        scene.SetLocalTransform(cart, in away);

        scene.SetParent(bell, cart);

        scene.GetWorldTransform(bell).Position.Should().Be(new Vector3(0, 2, 0));
        scene.GetLocalTransform(bell).Position.Should().Be(new Vector3(-5, 2, 0));
    }

    [Fact]
    public void PlacesANestedEntityUnderItsParentsPlace()
    {
        EditorScene scene = _builder.Open(Yard, Bell + ", " + Rope);

        Transform world = scene.GetWorldTransform(scene.Find("Rope")!);

        world.Position.Should().Be(new Vector3(1, 2, 0));
    }

    [Fact]
    public void UndoesAndRedoesAnAddAndARemove()
    {
        EditorScene scene = _builder.Open(Yard, Cart);
        JsonObject entry = new JsonObject();
        entry["name"] = "Lamp";
        scene.AddEntity(entry);
        scene.DestroyEntity(scene.Find("Cart")!);

        scene.History.Undo().Should().BeTrue();
        scene.Find("Cart").Should().NotBeNull();
        scene.History.Undo().Should().BeTrue();
        scene.Find("Lamp").Should().BeNull();
        scene.History.Undo().Should().BeFalse("nothing is left to undo");
        scene.History.Redo().Should().BeTrue();
        scene.Find("Lamp").Should().NotBeNull();
        scene.History.CanRedo.Should().BeTrue();
    }

    [Fact]
    public void TakesAWholeDragBackInOneUndo()
    {
        EditorScene scene = _builder.Open(Yard, Cart);
        Entity cart = scene.Find("Cart")!;
        Transform moved = Transform.Identity;

        scene.History.BeginGroup("Move Cart");
        for (int step = 1; step <= 3; step++)
        {
            moved.Position = new Vector3(step, 0, 0);
            scene.SetLocalTransform(cart, in moved);
        }

        scene.History.EndGroup();
        scene.History.Undo();

        scene.Find("Cart")!.Entry["transform"].Should().BeNull("one undo takes the whole drag back");
    }

    [Fact]
    public void HidesEntitiesFromTheGameButKeepsThemInTheFile()
    {
        EditorScene scene = _builder.Open(Yard, Bell + ", " + Cart);
        Entity cart = scene.Find("Cart")!;
        Entity[] hidden = new Entity[] { cart };

        scene.SetHidden(hidden, true);

        scene.IsHidden(cart).Should().BeTrue();
        scene.Capture().Should().Contain("Cart");
        scene.ShowAll();
        scene.IsHidden(cart).Should().BeFalse();
    }

    [Fact]
    public void AddsAndRemovesAComponentWithUndo()
    {
        EditorScene scene = _builder.Open(Yard, Cart);
        Entity cart = scene.Find("Cart")!;

        scene.AddComponent(cart, "pointLight");

        scene.HasComponent(cart, "pointLight").Should().BeTrue();
        scene.History.Undo();
        scene.HasComponent(scene.Find("Cart")!, "pointLight").Should().BeFalse();
    }

    [Fact]
    public void ANewComponentStartsWithTheFieldsTheGamesKindNamesAndAFilePickerForItsFiles()
    {
        EditorScene scene = _builder.Open(Yard, Cart);
        Entity cart = scene.Find("Cart")!;

        scene.AddComponent(cart, "animator");
        Straylight.Editor.Core.Inspector.ComponentViewModel shown = new Straylight.Editor.Core.Inspector.ComponentViewModel(scene, cart, "animator", FindNoFiles);

        System.Text.Json.Nodes.JsonObject animator = (System.Text.Json.Nodes.JsonObject)scene.GetComponent(cart, "animator")!;
        animator["actor"]!.GetValue<string>().Should().BeEmpty("an animator needs an actor, which the game refuses to go without");
        scene.GetComponent(cart, "meshLook").Should().NotBeNull("the actor's model is drawn by a mesh look beside it");
        shown.Fields.Should().Contain(static field => field is Straylight.Editor.Core.Inspector.AssetFieldViewModel && field.Label == "Actor");
    }

    private static IReadOnlyList<string> FindNoFiles(IReadOnlyList<string> extensions, string? dataType, string? kind)
    {
        return Array.Empty<string>();
    }

    [Fact]
    public void RestartingMakesANewGameAndKeepsTheEdits()
    {
        EditorScene scene = _builder.Open(Yard, Cart);
        scene.RenameEntity(scene.Find("Cart")!, "Wagon");
        object before = scene.View;

        scene.Restart();

        scene.View.Should().NotBeSameAs(before);
        scene.Find("Wagon").Should().NotBeNull();
        scene.IsUnsaved.Should().BeTrue();
    }

    [Fact]
    public void FindsTheEnvironmentTheScenesDayIsDrawnFrom()
    {
        string day = "{ \"id\": \"0000000000000003\", \"name\": \"Day\", \"sceneEnvironment\": { \"environment\": \"Environments/Yard.slenv\" } }";
        EditorScene scene = _builder.Open(Yard, Cart + ", " + day);

        string? found = scene.FindEnvironment();

        found.Should().Be("Environments/Yard.slenv");
    }

    [Fact]
    public void ShowsAnotherEnvironmentWithoutChangingTheFile()
    {
        string day = "{ \"id\": \"0000000000000003\", \"name\": \"Day\", \"sceneEnvironment\": { \"environment\": \"Environments/Yard.slenv\" } }";
        EditorScene scene = _builder.Open(Yard, day);

        scene.EnvironmentOverride = "Environments/Night.slenv";
        scene.ShowChanges();
        scene.SetHour(9);

        scene.FindEnvironment().Should().Be("Environments/Yard.slenv");
        scene.Capture().Should().NotContain("Night");
        scene.Game.Clock.Hour.Should().Be(9);
    }

    [Fact]
    public void AnEditOfASolidShowsAtOnceWithoutLoadingTheSceneAgain()
    {
        string block = "{ \"id\": \"0000000000000005\", \"name\": \"Block\", \"transform\": {}, \"solid\": { \"box\": [1, 1, 1] } }";
        EditorScene scene = _builder.Open(Yard, Bell + ", " + block);
        scene.ShowChanges();
        EntityId id = EntityId.Parse("0000000000000005");
        Straylight.Framework.Entities.Entity before = scene.Game.Names.Find(id);
        Entity entity = scene.Find("Block")!;
        JsonNode wide = JsonNode.Parse("{ \"box\": [4, 1, 1] }")!;

        scene.SetComponent(entity, "solid", wide);
        scene.ShowChanges();

        scene.Game.Names.Find(id).Should().Be(before, "the scene was not loaded again");
        scene.Game.Solids.GetDescription(before).Box.X.Should().Be(4);
        scene.IsUnsaved.Should().BeTrue();
        scene.History.Undo();
        scene.ShowChanges();
        Straylight.Framework.Entities.Entity after = scene.Game.Names.Find(id);
        scene.Game.Solids.GetDescription(after).Box.X.Should().Be(1);
    }

    [Fact]
    public void AnEntityAddedLiveJoinsTheGameWithoutLoadingTheSceneAgain()
    {
        EditorScene scene = _builder.Open(Yard, Bell + ", " + Cart);
        scene.ShowChanges();
        Straylight.Framework.Entities.Entity bell = FindShown(scene, scene.Find("Bell")!);
        JsonObject entry = JsonNode.Parse(Rope)!.AsObject();

        Entity rope = scene.AddEntity(entry, true);
        scene.ShowChanges();

        FindShown(scene, scene.Find("Bell")!).Should().Be(bell, "the scene was not loaded again");
        Straylight.Framework.Entities.Entity shown = FindShown(scene, rope);
        scene.Game.Transforms.GetParent(shown).Should().Be(bell);
        scene.Game.Transforms.GetWorldPosition(shown).Should().Be(new Vector3(1, 2, 0));
        scene.IsUnsaved.Should().BeTrue();
        scene.Capture().Should().Contain("Rope");

        scene.SetComponent(rope, "solid", JsonNode.Parse("{ \"box\": [1, 1, 1] }"));
        scene.ShowChanges();
        FindShown(scene, rope).Should().Be(shown, "its rows show at once as those of any other");
    }

    [Fact]
    public void ALiveAddIsUndoneAndDoneAgainAtOnce()
    {
        EditorScene scene = _builder.Open(Yard, Bell + ", " + Cart);
        scene.ShowChanges();
        Straylight.Framework.Entities.Entity bell = FindShown(scene, scene.Find("Bell")!);
        scene.History.BeginGroup("Hang");
        Entity rope = scene.AddEntity(JsonNode.Parse(Rope)!.AsObject(), true);
        scene.History.EndGroup();

        scene.History.Undo();
        bool isGone = FindShown(scene, rope).IsNone;
        scene.ShowChanges();
        scene.History.Redo();
        bool isBack = !FindShown(scene, rope).IsNone;
        scene.ShowChanges();

        isGone.Should().BeTrue();
        isBack.Should().BeTrue();
        FindShown(scene, scene.Find("Bell")!).Should().Be(bell, "neither loaded the scene again");
        scene.Entities.Count.Should().Be(3);
    }

    [Fact]
    public void ALiveAddWaitsForTheSceneWhereTheGameShowsAnotherOrAnOlderOne()
    {
        EditorScene scene = _builder.Open(Yard, Bell);
        scene.ShowAlone("Editor/Alone.slscene", "{ \"entities\": [ " + Cart + " ] }");
        scene.ShowChanges();

        Entity rope = scene.AddEntity(JsonNode.Parse(Rope)!.AsObject(), true);
        bool isInTheOther = !FindShown(scene, rope).IsNone;
        scene.EndAlone();
        scene.AddEntity(JsonNode.Parse(Cart)!.AsObject(), true);
        scene.ShowChanges();

        isInTheOther.Should().BeFalse();
        FindShown(scene, rope).IsNone.Should().BeFalse();
        scene.Entities.Count.Should().Be(3);
        scene.Game.Scenes.Main!.Entities.Length.Should().Be(3);
    }

    [Fact]
    public void FindsWhichOfItsEntitiesOneOfTheGameIsOrHangsUnder()
    {
        EditorScene scene = _builder.Open(Yard, Bell);
        scene.ShowChanges();
        Entity bell = scene.Find("Bell")!;
        Straylight.Framework.Entities.Entity shown = FindShown(scene, bell);
        Straylight.Framework.Entities.Entity clapper = scene.Game.Entities.Create();
        scene.Game.Transforms.Add(clapper, Transform.Identity, shown);
        Straylight.Framework.Entities.Entity knot = scene.Game.Entities.Create();
        scene.Game.Transforms.Add(knot, Transform.Identity, clapper);
        Straylight.Framework.Entities.Entity loose = scene.Game.Entities.Create();
        scene.Game.Transforms.Add(loose, Transform.Identity, Straylight.Framework.Entities.Entity.None);

        scene.FindPlaced(shown).Should().BeSameAs(bell);
        scene.FindPlaced(clapper).Should().BeNull("the game made it");
        scene.FindPlacedAbove(knot, Straylight.Framework.Entities.Entity.None).Should().BeSameAs(bell);
        scene.FindPlacedAbove(knot, shown).Should().BeSameAs(bell);
        scene.FindPlacedAbove(knot, clapper).Should().BeNull("the bell is above the last it looks at");
        scene.FindPlacedAbove(loose, Straylight.Framework.Entities.Entity.None).Should().BeNull();
    }

    [Fact]
    public void GreyboxsShapesAreEachASolidTheGameReads()
    {
        EditorScene scene = _builder.Open(Yard, Bell);
        IReadOnlyList<Straylight.Editor.Core.Tools.AddEntry> entries = scene.Tools.Entries;
        List<string> names = new List<string>();

        for (int index = 0; index < entries.Count; index++)
        {
            if (entries[index].Draws is not null)
            {
                continue;
            }

            names.Add(entries[index].Name);
            JsonObject made = entries[index].Preset.Create(scene.Entities, Vector3.Zero);
            scene.AddEntity(made);
        }

        scene.ShowChanges();

        names.Should().Equal("Box", "Cylinder", "Wedge", "Plane");
        scene.View.Problem.Should().BeEmpty();
        for (int index = 0; index < entries.Count; index++)
        {
            if (entries[index].Draws is not null)
            {
                continue;
            }

            Entity shape = scene.Find(entries[index].Name)!;
            EntityId id = EntityId.Parse(shape.Id);
            Straylight.Framework.Entities.Entity made = scene.Game.Names.Find(id);
            scene.Game.Solids.Has(made).Should().BeTrue(entries[index].Name + " is a solid");
            scene.Tools.IsShape(shape).Should().BeTrue();
        }

        scene.Tools.IsShape(scene.Find("Bell")!).Should().BeFalse();
    }

    // The entity as the game has it now; none when it doesn't.
    private static Straylight.Framework.Entities.Entity FindShown(EditorScene scene, Entity entity)
    {
        return scene.Game.Names.Find(EntityId.Parse(entity.Id));
    }

    private void OpenBroken()
    {
        _builder.Scene.Open("Scenes/Broken.slscene");
    }
}
