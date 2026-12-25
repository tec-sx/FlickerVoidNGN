using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public class TransformManagerTests
{
    private const float Precision = 1e-5f;

    [Fact]
    public void TheIdentityIsFortyBytesOfNoChange()
    {
        Transform identity = Transform.Identity;

        identity.Position.Should().Be(Vector3.Zero);
        identity.Rotation.Should().Be(Quaternion.Identity);
        identity.Scale.Should().Be(Vector3.One);
        System.Runtime.CompilerServices.Unsafe.SizeOf<Transform>().Should().Be(40);
    }

    [Fact]
    public void ARootIsWhereItsLocalPlaceSays()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();

        Entity entity = builder.Place(transforms, new Vector3(1, 2, 3), Entity.None);

        transforms.Has(entity).Should().BeTrue();
        transforms.GetWorldPosition(entity).Should().Be(new Vector3(1, 2, 3));
        transforms.GetLocal(entity).Position.Should().Be(new Vector3(1, 2, 3));
        transforms.GetParent(entity).Should().Be(Entity.None);
    }

    [Fact]
    public void AChildIsPlacedInItsParentsSpace()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = Turned(builder, transforms, new Vector3(10, 0, 0), MathF.PI / 2, Entity.None);

        Entity child = builder.Place(transforms, new Vector3(1, 0, 0), parent);

        // a quarter turn about up takes +x to -z
        Near(transforms.GetWorldPosition(child), new Vector3(10, 0, -1));
        transforms.GetParent(child).Should().Be(parent);
        transforms.GetFirstChild(parent).Should().Be(child);
    }

    [Fact]
    public void WorldRotationsAddUpDownTheTree()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = Turned(builder, transforms, Vector3.Zero, MathF.PI / 2, Entity.None);
        Entity child = Turned(builder, transforms, Vector3.Zero, MathF.PI / 2, parent);

        Vector3 forward = Vector3.Transform(Vector3.UnitX, transforms.GetWorldRotation(child));

        Near(forward, new Vector3(-1, 0, 0));
    }

    [Fact]
    public void ScaleCarriesToChildren()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = builder.Place(transforms, Vector3.Zero, Entity.None);
        Transform scaled = transforms.GetLocal(parent);
        scaled.Scale = new Vector3(2, 2, 2);
        transforms.SetLocal(parent, in scaled);
        Entity child = builder.Place(transforms, new Vector3(1, 0, 0), parent);

        Near(transforms.GetWorldPosition(child), new Vector3(2, 0, 0));
    }

    [Fact]
    public void AMovedParentTakesItsChildrenAlongAtOnce()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity child = builder.Place(transforms, new Vector3(0, 1, 0), parent);
        Entity grandchild = builder.Place(transforms, new Vector3(0, 1, 0), child);
        transforms.UpdateWorld();

        Transform moved = transforms.GetLocal(parent);
        moved.Position = new Vector3(5, 0, 0);
        transforms.SetLocal(parent, in moved);

        transforms.GetWorldPosition(parent).Should().Be(new Vector3(5, 0, 0));
        transforms.GetWorldPosition(child).Should().Be(new Vector3(5, 1, 0));
        transforms.GetWorldPosition(grandchild).Should().Be(new Vector3(5, 2, 0));
    }

    [Fact]
    public void ListsWhatMovedInTheLastUpdate()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity child = builder.Place(transforms, new Vector3(0, 1, 0), parent);
        Entity still = builder.Place(transforms, Vector3.Zero, Entity.None);
        transforms.UpdateWorld();
        transforms.Moved.ToArray().Should().BeEquivalentTo(new Entity[] { parent, child, still });

        transforms.UpdateWorld();
        transforms.Moved.Length.Should().Be(0);

        Transform moved = transforms.GetLocal(parent);
        moved.Position = new Vector3(1, 0, 0);
        transforms.SetLocal(parent, in moved);
        transforms.UpdateWorld();

        transforms.Moved.ToArray().Should().BeEquivalentTo(new Entity[] { parent, child });
    }

    [Fact]
    public void ListsWhatMovedOnceHoweverOftenItMoved()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity entity = builder.Place(transforms, Vector3.Zero, Entity.None);
        transforms.UpdateWorld();

        transforms.SetWorld(entity, new Vector3(1, 0, 0), Quaternion.Identity);
        transforms.SetWorld(entity, new Vector3(2, 0, 0), Quaternion.Identity);
        transforms.UpdateWorld();

        transforms.Moved.ToArray().Should().Equal(entity);
    }

    [Fact]
    public void ARemovedEntityLeavesNoMarkOnTheRowItLeft()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity gone = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity kept = builder.Place(transforms, Vector3.Zero, Entity.None);
        transforms.UpdateWorld();
        transforms.SetWorld(gone, Vector3.One, Quaternion.Identity);

        transforms.Remove(gone);
        transforms.UpdateWorld();
        transforms.UpdateWorld();
        transforms.SetWorld(kept, Vector3.One, Quaternion.Identity);
        transforms.UpdateWorld();

        transforms.Moved.ToArray().Should().Equal(kept);
    }

    [Fact]
    public void ChildrenKeepTheOrderTheyWereAddedIn()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity first = builder.Place(transforms, Vector3.Zero, parent);
        Entity second = builder.Place(transforms, Vector3.Zero, parent);
        Entity third = builder.Place(transforms, Vector3.Zero, parent);

        transforms.GetFirstChild(parent).Should().Be(first);
        transforms.GetNextSibling(first).Should().Be(second);
        transforms.GetNextSibling(second).Should().Be(third);
        transforms.GetNextSibling(third).Should().Be(Entity.None);
    }

    [Fact]
    public void AParentAddedAfterItsChildStillMovesIt()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity child = builder.Place(transforms, new Vector3(0, 1, 0), Entity.None);
        Entity parent = builder.Place(transforms, new Vector3(3, 0, 0), Entity.None);

        transforms.SetParent(child, parent);
        transforms.UpdateWorld();

        transforms.GetWorldPosition(child).Should().Be(new Vector3(3, 1, 0));

        Transform moved = transforms.GetLocal(parent);
        moved.Position = new Vector3(4, 0, 0);
        transforms.SetLocal(parent, in moved);
        transforms.UpdateWorld();

        transforms.GetWorldPosition(child).Should().Be(new Vector3(4, 1, 0));
    }

    [Fact]
    public void ReparentingMovesTheChildFromOneListToTheOther()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity left = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity right = builder.Place(transforms, new Vector3(9, 0, 0), Entity.None);
        Entity child = builder.Place(transforms, Vector3.Zero, left);
        Entity sibling = builder.Place(transforms, Vector3.Zero, left);

        transforms.SetParent(child, right);

        transforms.GetFirstChild(left).Should().Be(sibling);
        transforms.GetFirstChild(right).Should().Be(child);
        transforms.GetNextSibling(child).Should().Be(Entity.None);
        transforms.UpdateWorld();
        transforms.GetWorldPosition(child).Should().Be(new Vector3(9, 0, 0));
    }

    [Fact]
    public void AnEntityCannotHangUnderItsOwnChild()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity child = builder.Place(transforms, Vector3.Zero, parent);

        Action loop = () => transforms.SetParent(parent, child);
        Action self = () => transforms.SetParent(parent, parent);

        loop.Should().Throw<ArgumentException>();
        self.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SetWorldPlacesAChildWhereItIsAsked()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = Turned(builder, transforms, new Vector3(10, 0, 0), MathF.PI / 2, Entity.None);
        Entity child = builder.Place(transforms, Vector3.Zero, parent);
        Quaternion half = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);

        transforms.SetWorld(child, new Vector3(1, 2, 3), half);

        Near(transforms.GetWorldPosition(child), new Vector3(1, 2, 3));
        Near(Vector3.Transform(Vector3.UnitX, transforms.GetWorldRotation(child)), new Vector3(-1, 0, 0));
        transforms.UpdateWorld();
        Near(transforms.GetWorldPosition(child), new Vector3(1, 2, 3));
    }

    [Fact]
    public void SetsTheWorldPlacesOfABatch()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity a = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity b = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity hanging = builder.Place(transforms, new Vector3(0, 1, 0), b);
        transforms.UpdateWorld();

        Entity[] entities = new Entity[] { a, b };
        Vector3[] positions = new Vector3[] { new Vector3(1, 0, 0), new Vector3(2, 0, 0) };
        Quaternion[] rotations = new Quaternion[] { Quaternion.Identity, Quaternion.Identity };
        transforms.SetWorld(entities, positions, rotations);
        transforms.UpdateWorld();

        transforms.GetWorldPosition(a).Should().Be(new Vector3(1, 0, 0));
        transforms.GetWorldPosition(b).Should().Be(new Vector3(2, 0, 0));
        transforms.GetWorldPosition(hanging).Should().Be(new Vector3(2, 1, 0));
        transforms.Moved.ToArray().Should().BeEquivalentTo(new Entity[] { a, b, hanging });
    }

    [Fact]
    public void RemovingAParentLeavesItsChildrenWhereTheyAre()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = Turned(builder, transforms, new Vector3(10, 0, 0), MathF.PI / 2, Entity.None);
        Entity child = builder.Place(transforms, new Vector3(1, 0, 0), parent);

        transforms.Remove(parent);

        transforms.Has(parent).Should().BeFalse();
        transforms.GetParent(child).Should().Be(Entity.None);
        Near(transforms.GetLocal(child).Position, new Vector3(10, 0, -1));
        transforms.UpdateWorld();
        Near(transforms.GetWorldPosition(child), new Vector3(10, 0, -1));
    }

    [Fact]
    public void RemovingARowKeepsTheTreeWhole()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity gone = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity root = builder.Place(transforms, new Vector3(0, 0, 5), Entity.None);
        Entity first = builder.Place(transforms, new Vector3(1, 0, 0), root);
        Entity last = builder.Place(transforms, new Vector3(2, 0, 0), root);

        transforms.Remove(gone);
        Transform moved = transforms.GetLocal(root);
        moved.Position = new Vector3(0, 0, 6);
        transforms.SetLocal(root, in moved);
        transforms.UpdateWorld();

        transforms.GetFirstChild(root).Should().Be(first);
        transforms.GetNextSibling(first).Should().Be(last);
        transforms.GetParent(last).Should().Be(root);
        transforms.GetWorldPosition(first).Should().Be(new Vector3(1, 0, 6));
        transforms.GetWorldPosition(last).Should().Be(new Vector3(2, 0, 6));
    }

    [Fact]
    public void RemovesTheDestroyedInOnePass()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity child = builder.Place(transforms, Vector3.Zero, parent);
        Entity kept = builder.Place(transforms, Vector3.Zero, Entity.None);

        transforms.RemoveDestroyed(new Entity[] { parent, child, new Entity(77, 1) });

        transforms.Count.Should().Be(1);
        transforms.Has(kept).Should().BeTrue();
    }

    [Fact]
    public void ASurvivingChildOfADestroyedParentStaysWhereItWas()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = builder.Place(transforms, new Vector3(10, 0, 0), Entity.None);
        Entity dying = builder.Place(transforms, new Vector3(1, 0, 0), parent);
        Entity surviving = builder.Place(transforms, new Vector3(0, 2, 0), parent);

        transforms.RemoveDestroyed(new Entity[] { parent, dying });

        transforms.Has(dying).Should().BeFalse();
        transforms.GetParent(surviving).IsNone.Should().BeTrue();
        transforms.GetLocal(surviving).Position.Should().Be(new Vector3(10, 2, 0));
        transforms.WasChanged(surviving).Should().BeTrue();
    }

    [Fact]
    public void AnEntityWithoutATransformHasRowMinusOne()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();

        transforms.GetRow(new Entity(3, 1)).Should().Be(-1);
        transforms.Has(new Entity(3, 1)).Should().BeFalse();
    }

    [Fact]
    public void WorldsAreKeptByRow()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity entity = builder.Place(transforms, new Vector3(4, 5, 6), Entity.None);

        int row = transforms.GetRow(entity);

        transforms.Worlds[row].Translation.Should().Be(new Vector3(4, 5, 6));
        transforms.GetWorld(entity).Translation.Should().Be(new Vector3(4, 5, 6));
    }

    [Fact]
    public void AManyLevelTreeShuffledByRemovalsStaysRight()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder().WithCapacity(2);
        TransformManager transforms = builder.Build();
        List<Entity> placed = new List<Entity>();
        Entity root = builder.Place(transforms, new Vector3(1, 0, 0), Entity.None);
        placed.Add(root);
        for (int i = 1; i < 60; i++)
        {
            Entity parent = placed[(i * 7) % placed.Count];
            placed.Add(builder.Place(transforms, new Vector3(1, 0, 0), parent));
        }

        for (int i = 0; i < 60; i += 9)
        {
            Entity unhooked = placed[i];
            if (transforms.GetParent(unhooked) != Entity.None)
            {
                transforms.SetParent(unhooked, placed[59]);
            }
        }

        for (int i = 3; i < 60; i += 11)
        {
            transforms.Remove(placed[i]);
        }

        Transform moved = transforms.GetLocal(root);
        moved.Position = new Vector3(2, 0, 0);
        transforms.SetLocal(root, in moved);
        transforms.UpdateWorld();

        for (int i = 0; i < placed.Count; i++)
        {
            Entity entity = placed[i];
            if (!transforms.Has(entity))
            {
                continue;
            }

            Entity parent = transforms.GetParent(entity);
            Vector3 expected = transforms.GetLocal(entity).Position;
            if (parent != Entity.None)
            {
                expected = transforms.GetWorldPosition(parent) + expected;
            }

            Near(transforms.GetWorldPosition(entity), expected);
        }
    }

    private static Entity Turned(TransformManagerTestsBuilder builder, TransformManager transforms, Vector3 position, float angle, Entity parent)
    {
        Entity entity = builder.Place(transforms, position, parent);
        Transform local = transforms.GetLocal(entity);
        local.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
        transforms.SetLocal(entity, in local);
        return entity;
    }

    private static void Near(Vector3 actual, Vector3 expected)
    {
        actual.X.Should().BeApproximately(expected.X, Precision);
        actual.Y.Should().BeApproximately(expected.Y, Precision);
        actual.Z.Should().BeApproximately(expected.Z, Precision);
    }

    [Fact]
    public void AChildMovedUnderAFlatParentIsPlacedByTheParentsPlaceAndTurnAlone()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity parent = builder.Place(transforms, new Vector3(10, 0, 0), Entity.None);
        Entity child = builder.Place(transforms, new Vector3(1, 0, 0), parent);
        Transform flat = transforms.GetLocal(parent);
        flat.Scale = new Vector3(1, 0, 1);
        transforms.SetLocal(parent, in flat);

        transforms.SetWorld(child, new Vector3(12, 3, 4), Quaternion.Identity);
        flat.Scale = Vector3.One;
        transforms.SetLocal(parent, in flat);

        Near(transforms.GetLocal(child).Position, new Vector3(2, 3, 4));
        Near(transforms.GetWorldPosition(child), new Vector3(12, 3, 4));
    }

    [Fact]
    public void AChildLetGoBySkewingParentsKeepsItsTurn()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity top = Turned(builder, transforms, Vector3.Zero, MathF.PI / 2, Entity.None);
        Transform stretched = transforms.GetLocal(top);
        stretched.Scale = new Vector3(1, 1, 4);
        transforms.SetLocal(top, in stretched);
        Entity child = Turned(builder, transforms, new Vector3(1, 0, 0), MathF.PI / 4, top);
        Quaternion before = transforms.GetWorldRotation(child);
        Vector3 position = transforms.GetWorldPosition(child);

        transforms.Remove(top);

        Near(transforms.GetWorldPosition(child), position);
        MathF.Abs(Quaternion.Dot(transforms.GetWorldRotation(child), before)).Should().BeApproximately(1, Precision);
        MathF.Abs(Quaternion.Dot(transforms.GetLocal(child).Rotation, before)).Should().BeApproximately(1, Precision);
    }

    [Fact]
    public void WhatMovesByItselfCarriesItselfAndAllUnderIt()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity wall = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity car = builder.Place(transforms, Vector3.One, Entity.None);
        Entity hood = builder.Place(transforms, Vector3.UnitZ, car);
        Entity sticker = builder.Place(transforms, Vector3.UnitY, hood);

        transforms.SetCarrier(car, CarrierReason.Body, true);

        transforms.GetCarrier(wall).Should().Be(Entity.None);
        transforms.GetCarrier(car).Should().Be(car);
        transforms.GetCarrier(hood).Should().Be(car);
        transforms.GetCarrier(sticker).Should().Be(car);
    }

    [Fact]
    public void TheNearestCarrierTakesAThingAlong()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity house = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity lift = builder.Place(transforms, Vector3.One, house);
        Entity crate = builder.Place(transforms, Vector3.UnitY, lift);
        Entity label = builder.Place(transforms, Vector3.UnitZ, crate);

        transforms.SetCarrier(lift, CarrierReason.Body, true);
        transforms.SetCarrier(crate, CarrierReason.Body, true);

        transforms.GetCarrier(house).Should().Be(Entity.None);
        transforms.GetCarrier(label).Should().Be(crate);
        transforms.SetParent(label, lift);
        transforms.GetCarrier(label).Should().Be(lift);
        transforms.SetParent(label, house);
        transforms.GetCarrier(label).Should().Be(Entity.None);
    }

    [Fact]
    public void AnEntityCarriesWhileAReasonIsLeft()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity person = builder.Place(transforms, Vector3.Zero, Entity.None);
        transforms.SetCarrier(person, CarrierReason.Body, true);
        transforms.SetCarrier(person, CarrierReason.Animator, true);

        transforms.SetCarrier(person, CarrierReason.Body, false);
        Entity withOne = transforms.GetCarrier(person);
        transforms.SetCarrier(person, CarrierReason.Animator, false);

        withOne.Should().Be(person);
        transforms.GetCarrier(person).Should().Be(Entity.None);
    }

    [Fact]
    public void WhatTurnsACarrierIsListedAsMovedWithAllUnderIt()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity car = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity hood = builder.Place(transforms, Vector3.UnitZ, car);
        builder.Place(transforms, Vector3.UnitX, Entity.None);
        transforms.UpdateWorld();
        transforms.UpdateWorld();

        transforms.SetCarrier(car, CarrierReason.Body, true);
        transforms.UpdateWorld();
        transforms.Moved.ToArray().Should().Equal(car, hood);

        transforms.SetCarrier(car, CarrierReason.Mover, true);
        transforms.SetCarrier(car, CarrierReason.Mover, true);
        transforms.UpdateWorld();
        transforms.Moved.ToArray().Should().BeEmpty("it carried already");

        transforms.SetCarrier(car, CarrierReason.Mover, false);
        transforms.SetCarrier(car, CarrierReason.Body, false);
        transforms.UpdateWorld();
        transforms.Moved.ToArray().Should().Equal(car, hood);
        transforms.WasChanged(car).Should().BeFalse("a save keeps places, and none was set");
    }

    [Fact]
    public void ARemovedCarrierLeavesWhatItCarriedToTheWorldAndListsIt()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity car = builder.Place(transforms, new Vector3(5, 0, 0), Entity.None);
        Entity hood = builder.Place(transforms, Vector3.UnitZ, car);
        Entity sticker = builder.Place(transforms, Vector3.UnitY, hood);
        transforms.SetCarrier(car, CarrierReason.Body, true);
        transforms.UpdateWorld();

        transforms.Remove(car);
        transforms.UpdateWorld();

        transforms.GetCarrier(sticker).Should().Be(Entity.None);
        transforms.Moved.ToArray().Should().Equal(hood, sticker);
        Near(transforms.GetWorldPosition(sticker), new Vector3(5, 1, 1));
    }

    [Fact]
    public void WhetherAnEntityCarriesStaysWithItAsRowsMove()
    {
        TransformManagerTestsBuilder builder = new TransformManagerTestsBuilder();
        TransformManager transforms = builder.Build();
        Entity first = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity second = builder.Place(transforms, Vector3.Zero, Entity.None);
        Entity last = builder.Place(transforms, Vector3.Zero, Entity.None);
        transforms.SetCarrier(last, CarrierReason.Code, true);

        transforms.Remove(first);
        transforms.Remove(last);
        Entity made = builder.Place(transforms, Vector3.Zero, Entity.None);

        transforms.GetCarrier(second).Should().Be(Entity.None);
        transforms.GetCarrier(made).Should().Be(Entity.None);
        transforms.SetCarrier(last, CarrierReason.Code, false);
        for (int i = 0; i < 20; i++)
        {
            builder.Place(transforms, Vector3.Zero, made);
        }

        transforms.SetCarrier(made, CarrierReason.Code, true);
        transforms.Remove(second);
        transforms.GetCarrier(made).Should().Be(made);
        transforms.GetCarrier(transforms.GetFirstChild(made)).Should().Be(made);
    }
}
