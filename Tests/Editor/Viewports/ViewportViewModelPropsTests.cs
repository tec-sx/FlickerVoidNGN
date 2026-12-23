using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Props;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>Props in Greybox: the Add menu's pictures, one made of shapes, loose ones let fall, and the inspector's card.</summary>
[Collection(GameCollection.Name)]
public sealed class ViewportViewModelPropsTests : IDisposable
{
    private const string Floor = "{ \"id\": \"0000000000000002\", \"name\": \"Floor\", \"transform\": { \"position\": [0, -1, 0] }, \"solid\": { \"box\": [20, 1, 20] } }";
    private const string Top = "{ \"id\": \"0000000000000003\", \"name\": \"Stand\", \"transform\": { \"position\": [4, 0.7, 2] }, \"solid\": { \"box\": [1, 0.1, 1], \"material\": \"Extensions/Props/Materials/Oak.slmat\" } }";
    private const string Leg = "{ \"id\": \"0000000000000004\", \"name\": \"Leg\", \"transform\": { \"position\": [4, 0, 2] }, \"solid\": { \"box\": [0.2, 0.7, 0.2] } }";
    private const string Lantern = "{ \"id\": \"0000000000000005\", \"name\": \"Lamp Prop\", \"transform\": {}, \"prop\": { \"file\": \"Extensions/Props/Lantern.slprop\" } }";
    private const string Crate = "{ \"id\": \"0000000000000006\", \"name\": \"Crate\", \"transform\": { \"position\": [0, 0.8, 0] }, \"prop\": { \"file\": \"Extensions/Props/Crate.slprop\", \"body\": \"loose\" } }";
    private const string Other = "{ \"id\": \"0000000000000007\", \"name\": \"Other\", \"transform\": { \"position\": [3, 2, 0] }, \"prop\": { \"file\": \"Extensions/Props/Crate.slprop\", \"body\": \"loose\" } }";

    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();

    [Fact]
    public void GreyboxsAddMenuOffersTheGamesPropsWithTheirPictures()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.IsGreybox = true;

        List<MenuChoice> choices = viewport.GetGreyboxChoices(new Vector3(1, 0, 2));
        List<MenuChoice> props = choices.Where(each => each.Group == PropTools.Heading).ToList();
        MenuChoice chair = props.Single(each => each.Name == "Chair");
        uint[]? picture = chair.Picture!();
        chair.Run();

        props.Count.Should().BeGreaterThan(20);
        picture!.Count(pixel => pixel != 0).Should().BeGreaterThan(500, "a chair is seen in it");
        picture!.Distinct().Count().Should().BeGreaterThan(5, "its faces are shaded");
        chair.Picture!().Should().BeSameAs(picture, "it is drawn once");
        Entity added = viewport.Selection.Selected!;
        added.Name.Should().Be("Chair");
        added.Entry["prop"]!["file"]!.GetValue<string>().Should().Be("Extensions/Props/Chair.slprop");
        Find(viewport, added).IsNone.Should().BeFalse();
    }

    [Fact]
    public void ShapesBecomeOnePropWithAFileOfItsOwnInOneUndoStep()
    {
        ViewportViewModel viewport = _builder.Build(Floor + "," + Top + "," + Leg);
        viewport.IsGreybox = true;
        EditorScene scene = viewport.Scene;
        viewport.Selection.SelectAll(new List<Entity> { scene.Find("Stand")!, scene.Find("Leg")! }, scene.Find("Stand"));

        viewport.KeyPressed(ViewportKey.P, ViewportButtons.None, ChordModifiers.Shift).Should().BeTrue();
        scene.ShowChanges();

        Entity made = viewport.Selection.Selected!;
        made.Name.Should().Be("Stand");
        made.Entry["prop"]!["file"]!.GetValue<string>().Should().Be("Props/Stand.slprop");
        File.Exists(Path.Combine(_builder.ContentFolder, "Props", "Stand.slprop")).Should().BeTrue();
        scene.Entities.Select(each => each.Name).Should().Equal("Floor", "Stand");
        PropTable props = scene.Game.Modules.Get<PropsExtension>().Props;
        PropFile file = props.GetFile(Find(viewport, made));
        file.Parts.Select(part => part.Name).Should().Equal("Stand", "Leg");
        file.Parts[0].Place.Translation.Should().Be(new Vector3(0, 0.7f, 0));
        file.Looks[0].File.Should().Be("Extensions/Props/Materials/Oak.slmat");
        scene.GetWorldTransform(made).Position.Should().Be(new Vector3(4, 0, 2));

        scene.History.Undo();
        scene.Entities.Select(each => each.Name).Should().BeEquivalentTo("Floor", "Stand", "Leg");
    }

    [Fact]
    public void NothingIsMadeOfWhatIsNoShape()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.Selection.Select(viewport.Scene.Find("Lamp"));

        viewport.MakeProp();

        viewport.Scene.Entities.Count.Should().Be(1);
        Directory.Exists(Path.Combine(_builder.ContentFolder, "Props")).Should().BeFalse();
    }

    [Fact]
    public void SettleLetsTheChosenPropLieAndLeavesTheOthersInOneUndoStep()
    {
        ViewportViewModel viewport = _builder.Build(Floor + "," + Crate + "," + Other);
        EditorScene scene = viewport.Scene;
        Entity crate = scene.Find("Crate")!;
        Entity other = scene.Find("Other")!;
        viewport.Selection.Select(crate);

        viewport.SettleProps();

        scene.GetWorldTransform(crate).Position.Y.Should().BeInRange(-0.02f, 0.02f);
        scene.GetWorldTransform(other).Position.Y.Should().Be(2);
        scene.Game.Transforms.GetWorldPosition(Find(viewport, other)).Y.Should().BeApproximately(2, 0.001f);
        viewport.Status.Should().Be("Settled 1 prop.");
        scene.History.Undo();
        scene.GetWorldTransform(crate).Position.Y.Should().BeApproximately(0.8f, 0.0001f);
        scene.History.CanUndo.Should().BeFalse();
    }

    [Fact]
    public void ThePropsCardOffersItsVariantsItsLightAndItsState()
    {
        ViewportViewModel viewport = _builder.Build(Lantern + "," + Crate);
        EditorScene scene = viewport.Scene;
        Entity crate = scene.Find("Crate")!;
        PropViewModel lamp = Show(scene, scene.Find("Lamp Prop")!);
        PropViewModel card = Show(scene, crate);

        string first = card.Variants[1];
        card.Variant = first;
        card.IsBroken = true;
        card.Body = "Still";

        lamp.HasLight.Should().BeTrue();
        card.HasLight.Should().BeFalse();
        card.CanBreak.Should().BeTrue();
        card.Rows.Select(row => row.Label).Should().Equal("File", "Wear");
        JsonNode row = crate.Entry["prop"]!;
        row["variant"]!.GetValue<string>().Should().Be(first);
        row["broken"]!.GetValue<bool>().Should().BeTrue();
        row["body"]!.GetValue<string>().Should().Be("still");
        card.Summary.Should().Be("Crate, " + first + ", broken");
        card.Body = card.Bodies[0];
        card.Variant = card.Variants[0];
        crate.Entry["prop"]!.AsObject().Select(each => each.Key).Should().BeEquivalentTo("file", "broken");
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private static PropViewModel Show(EditorScene scene, Entity entity)
    {
        ComponentViewModel component = new ComponentViewModel(scene, entity, PropTools.RowKind, FindNone);
        return (PropViewModel)component.Body;
    }

    private static IReadOnlyList<string> FindNone(IReadOnlyList<string> extensions, string? dataType, string? kind)
    {
        return Array.Empty<string>();
    }

    private static Straylight.Framework.Entities.Entity Find(ViewportViewModel viewport, Entity entity)
    {
        viewport.Scene.ShowChanges();
        return viewport.Scene.Game.Names.Find(EntityId.Parse(entity.Id));
    }
}
