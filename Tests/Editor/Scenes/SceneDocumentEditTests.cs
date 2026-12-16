using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Scenes;

namespace Straylight.Editor.Tests.Scenes;

public sealed class SceneDocumentEditTests
{
    private const string Yard = """
        {
          "entities": [
            { "id": "0000000000000001", "name": "Bell", "transform": { "position": [0, 1, 0] } },
            { "id": "0000000000000002", "name": "Rope", "parent": "0000000000000001", "transform": { "position": [0, -0.5, 0] } },
            { "id": "000000000000000a", "name": "Cart" }
          ]
        }
        """;

    private static SceneDocument Open()
    {
        return SceneDocument.Parse("Scenes/Yard.slscene", Yard);
    }

    [Fact]
    public void AddsAnEntityWithTheNextIdAndAPlace()
    {
        SceneDocument document = Open();

        SceneEntity added = document.Add("Lamp", "0000000000000001", Vector3.Zero);

        added.Id.Should().Be("000000000000000b");
        added.ParentId.Should().Be("0000000000000001");
        added.GetComponents().Should().Equal("transform");
        document.Entities.Count.Should().Be(4);
        document.HasChanges.Should().BeTrue();
    }

    [Fact]
    public void RemovesAnEntityWithEverythingUnderIt()
    {
        SceneDocument document = Open();

        document.Remove(document.Find("0000000000000001")!);

        document.Entities.Count.Should().Be(1);
        document.Entities[0].Name.Should().Be("Cart");
        document.ToText().Should().NotContain("Rope");
    }

    [Fact]
    public void DuplicatesAnEntityAndItsChildrenUnderNewIds()
    {
        SceneDocument document = Open();

        SceneEntity copy = document.Duplicate(document.Find("0000000000000001")!);

        copy.Id.Should().Be("000000000000000b");
        copy.Name.Should().Be("Bell");
        List<SceneEntity> under = document.GetChildren(copy.Id);
        under.Count.Should().Be(1);
        under[0].Id.Should().Be("000000000000000c");
        under[0].Name.Should().Be("Rope");
        document.Entities.Count.Should().Be(5);
        document.Entities[2].Id.Should().Be(copy.Id, "the copy stands after the original and what hangs under it");
    }

    [Fact]
    public void HangsAnEntityUnderAnotherButNeverUnderItself()
    {
        SceneDocument document = Open();
        SceneEntity bell = document.Find("0000000000000001")!;
        SceneEntity cart = document.Find("000000000000000a")!;

        bool underRope = document.SetParent(bell, "0000000000000002");
        bool underCart = document.SetParent(bell, cart.Id);
        bool toRoot = document.SetParent(cart, string.Empty);

        underRope.Should().BeFalse("the rope hangs under the bell");
        underCart.Should().BeTrue();
        bell.ParentId.Should().Be(cart.Id);
        toRoot.Should().BeTrue();
        cart.ParentId.Should().BeEmpty();
    }

    [Fact]
    public void WritesAPlaceIntoTheTransform()
    {
        SceneDocument document = Open();
        SceneEntity cart = document.Find("000000000000000a")!;

        document.SetPosition(cart, new Vector3(1, 2, 3), null);
        document.SetRotation(cart, Quaternion.Identity, null);
        document.SetScale(cart, new Vector3(2, 2, 2), null);

        SceneEntity.ReadPosition(cart.Entry).Should().Be(new Vector3(1, 2, 3));
        SceneEntity.ReadRotation(cart.Entry).Should().Be(Quaternion.Identity);
        SceneEntity.ReadScale(cart.Entry).Should().Be(new Vector3(2, 2, 2));
    }

    [Fact]
    public void UndoesAndRedoesEachStep()
    {
        SceneDocument document = Open();
        document.Add("Lamp", string.Empty, Vector3.Zero);
        document.Remove(document.Find("000000000000000a")!);

        document.Undo().Should().BeTrue();
        document.Find("000000000000000a").Should().NotBeNull();
        document.Find("000000000000000b").Should().NotBeNull();
        document.Undo().Should().BeTrue();
        document.Entities.Count.Should().Be(3);
        document.Undo().Should().BeFalse("nothing is left to undo");
        document.Redo().Should().BeTrue();
        document.Entities.Count.Should().Be(4);
        document.CanRedo.Should().BeTrue();
    }

    [Fact]
    public void KeepsTheEditsOfOneSourceAsOneStep()
    {
        SceneDocument document = Open();
        SceneEntity cart = document.Find("000000000000000a")!;
        object drag = new object();

        document.SetPosition(cart, new Vector3(1, 0, 0), drag);
        document.SetPosition(cart, new Vector3(2, 0, 0), drag);
        document.SetPosition(cart, new Vector3(3, 0, 0), drag);
        document.Undo();

        document.Find("000000000000000a")!.Entry["transform"].Should().BeNull("one undo takes the whole drag back");
    }

    [Fact]
    public void ForgetsWhatWasUndoneOnceSomethingNewIsDone()
    {
        SceneDocument document = Open();
        document.Add("Lamp", string.Empty, Vector3.Zero);
        document.Undo();

        document.Add("Post", string.Empty, Vector3.Zero);

        document.CanRedo.Should().BeFalse();
        document.Find("000000000000000b")!.Name.Should().Be("Post");
    }
}
