using System.Numerics;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Batches;
using Straylight.Framework.Graphics.Views;

namespace Straylight.Framework.Graphics.Tests.Batches;

public sealed class InstanceBatchTableTests : IDisposable
{
    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ABatchIsOneRowOfItsCopies()
    {
        Game game = _builder.Build();
        Mesh tuft = _builder.MakeBox("Tuft", new Vector3(0.2f), 1);
        Instance[] copies = new Instance[] { new Instance(new Vector3(1, 0, 0), 0, 0, 0, 0), new Instance(new Vector3(2, 0, 0), 0, 1, 0, 0) };

        BatchHandle batch = game.Graphics!.Batches.Add(tuft, ReadOnlySpan<Material>.Empty, copies, 0.5f, 1.5f, RenderLayers.World);

        InstanceBatches rows = game.Graphics.GetScene(RenderLayers.World).InstanceBatches;
        rows.Count.Should().Be(1);
        int row = game.Graphics.Batches.GetRow(batch);
        rows.Mesh[row].Should().Be(tuft.Handle);
        rows.CopyCount[row].Should().Be(2);
        rows.GetCopies(row)[1].Position.Should().Be(new Vector3(2, 0, 0));
        rows.MinScale[row].Should().Be(0.5f);
        rows.MaxScale[row].Should().Be(1.5f);
    }

    [Fact]
    public void UpdatingABatchMovesItsVersionOn()
    {
        Game game = _builder.Build();
        Mesh tuft = _builder.MakeBox("Tuft", new Vector3(0.2f), 1);
        Instance[] one = new Instance[] { new Instance(Vector3.Zero, 0, 0, 0, 0) };
        Instance[] three = new Instance[] { new Instance(Vector3.UnitX, 0, 0, 0, 0), new Instance(Vector3.UnitY, 0, 0, 0, 0), new Instance(Vector3.UnitZ, 0, 0, 0, 0) };
        InstanceBatchTable batches = game.Graphics!.Batches;
        BatchHandle batch = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
        InstanceBatches rows = game.Graphics.GetScene(RenderLayers.World).InstanceBatches;
        uint version = rows.Version[0];

        batches.Update(batch, three);

        rows.Version[0].Should().NotBe(version);
        rows.CopyCount[0].Should().Be(3);
        rows.GetCopies(0)[2].Position.Should().Be(Vector3.UnitZ);
    }

    [Fact]
    public void ABatchsSwayShadowAndDetailStayWithItWhileRowsComeAndGo()
    {
        Game game = _builder.Build();
        Mesh tuft = _builder.MakeBox("Tuft", new Vector3(0.2f), 1);
        Mesh solid = _builder.MakeBox("Solid", new Vector3(0.1f), 1);
        Instance[] one = new Instance[] { new Instance(Vector3.Zero, 0, 0, 0, 0) };
        InstanceBatchTable batches = game.Graphics!.Batches;
        BatchHandle first = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
        BatchHandle second = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
        SwayProfile sway = SwayProfile.Still;
        sway.Height = 3;
        batches.SetSway(second, in sway);
        batches.SetShadow(second, true, solid);
        batches.SetDetail(second, 6, true);

        batches.Remove(first);
        batches.SetVisible(second, false);
        batches.SetVisible(second, true);

        InstanceBatches rows = game.Graphics.GetScene(RenderLayers.World).InstanceBatches;
        int row = batches.GetRow(second);
        rows.Sway[row].Height.Should().Be(3);
        rows.CastsShadows[row].Should().BeTrue();
        rows.ShadowMesh[row].Should().Be(solid.Handle);
        rows.DetailScale[row].Should().Be(6);
        rows.Thins[row].Should().BeTrue();
        BatchHandle third = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
        rows.Sway[batches.GetRow(third)].Height.Should().Be(0);
        rows.ShadowMesh[batches.GetRow(third)].Should().Be(MeshHandle.None);
    }

    [Fact]
    public void ARemovedBatchsHandleNamesNothing()
    {
        Game game = _builder.Build();
        Mesh tuft = _builder.MakeBox("Tuft", new Vector3(0.2f), 1);
        Instance[] one = new Instance[] { new Instance(Vector3.Zero, 0, 0, 0, 0) };
        InstanceBatchTable batches = game.Graphics!.Batches;
        BatchHandle first = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
        BatchHandle second = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);

        batches.Remove(first).Should().BeTrue();

        batches.Remove(first).Should().BeFalse();
        batches.IsValid(first).Should().BeFalse();
        batches.GetRow(second).Should().Be(0);
        game.Graphics.GetScene(RenderLayers.World).InstanceBatches.Count.Should().Be(1);
        BatchHandle third = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
        third.Should().NotBe(first);
    }

    [Fact]
    public void AnEntitysBatchPlacesItsCopiesWhereTheEntityStands()
    {
        Game game = _builder.Build();
        Mesh tuft = _builder.MakeBox("Tuft", new Vector3(0.2f), 1);
        Entity patch = _builder.AddEntity(new Vector3(10, 0, 0));
        Instance[] copies = new Instance[] { new Instance(new Vector3(1, 0, 0), 0, 0, 0, 0) };
        InstanceBatchTable batches = game.Graphics!.Batches;

        batches.AddTo(patch, tuft, ReadOnlySpan<Material>.Empty, copies, 1, 1);
        InstanceBatches rows = game.Graphics.GetScene(RenderLayers.World).InstanceBatches;
        rows.GetCopies(0)[0].Position.Should().Be(new Vector3(11, 0, 0));

        Transform place = game.Transforms.GetLocal(patch);
        place.Position = new Vector3(0, 0, 5);
        place.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        game.Transforms.SetLocal(patch, in place);
        _builder.Run(1);

        Instance moved = rows.GetCopies(0)[0];
        moved.Position.X.Should().BeApproximately(0, 0.001f);
        moved.Position.Z.Should().BeApproximately(4, 0.001f);
        moved.Turn.Should().BeApproximately(MathF.PI / 2, 0.03f);
        game.Entities.Destroy(patch);
        _builder.Run(1);
        batches.Has(patch).Should().BeFalse();
        rows.Count.Should().Be(0);
    }

    [Fact]
    public void AnEntitysBatchTakesNewCopiesInPlaceWithoutAllocating()
    {
        Game game = _builder.Build();
        Mesh tuft = _builder.MakeBox("Tuft", new Vector3(0.2f), 1);
        Entity patch = _builder.AddEntity(new Vector3(10, 0, 0));
        Instance[] three = new Instance[] { new Instance(Vector3.Zero, 0, 1, 0, 0), new Instance(Vector3.UnitX, 0, 1, 0, 0), new Instance(Vector3.UnitZ, 0, 1, 0, 0) };
        Instance[] two = new Instance[] { new Instance(new Vector3(2, 0, 0), 0, 1, 0, 0), new Instance(new Vector3(3, 0, 0), 0, 1, 0, 0) };
        InstanceBatchTable batches = game.Graphics!.Batches;
        BatchHandle batch = batches.AddTo(patch, tuft, ReadOnlySpan<Material>.Empty, three, 1, 1);
        batches.Update(batch, two);

        long allocated = Allocations.Least(() => batches.Update(batch, two));

        allocated.Should().Be(0);
        batches.GetCopies(batch).Length.Should().Be(2);
        batches.GetCopies(batch)[1].Position.Should().Be(new Vector3(3, 0, 0), "an entity's batch keeps its copies as given");
        InstanceBatches rows = game.Graphics.GetScene(RenderLayers.World).InstanceBatches;
        rows.CopyCount[0].Should().Be(2);
        rows.GetCopies(0)[1].Position.Should().Be(new Vector3(13, 0, 0));
    }

    [Fact]
    public void ABatchMovesToALayerAndIsHiddenAndShown()
    {
        Game game = _builder.Build();
        Mesh tuft = _builder.MakeBox("Tuft", new Vector3(0.2f), 1);
        Instance[] one = new Instance[] { new Instance(Vector3.Zero, 0, 0, 0, 0) };
        InstanceBatchTable batches = game.Graphics!.Batches;
        BatchHandle moved = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
        BatchHandle other = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
        InstanceBatches world = game.Graphics.GetScene(RenderLayers.World).InstanceBatches;

        batches.SetLayer(moved, 3);
        int inWorld = world.Count;
        int onLayer = game.Graphics.GetScene(3).InstanceBatches.Count;
        batches.SetVisible(moved, false);
        int hidden = game.Graphics.GetScene(3).InstanceBatches.Count;
        batches.SetVisible(moved, true);

        inWorld.Should().Be(1);
        batches.GetRow(other).Should().Be(0);
        onLayer.Should().Be(1);
        batches.GetLayer(moved).Should().Be(3);
        hidden.Should().Be(0);
        batches.IsVisible(moved).Should().BeTrue();
        batches.GetRow(moved).Should().Be(0);
    }

    [Fact]
    public void AHandleKeptPastItsBatchNamesNothingHoweverOftenBatchesAreMade()
    {
        Game game = _builder.Build();
        Mesh tuft = _builder.MakeBox("Tuft", new Vector3(0.2f), 1);
        Instance[] one = new Instance[] { new Instance(Vector3.Zero, 0, 0, 0, 0) };
        InstanceBatchTable batches = game.Graphics!.Batches;
        BatchHandle old = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
        batches.Remove(old);

        for (int i = 0; i < 1000; i++)
        {
            BatchHandle made = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
            batches.IsValid(old).Should().BeFalse();
            batches.Remove(made);
        }

        batches.Count.Should().Be(0);
    }

    [Fact]
    public void FreeSlotsAreUsedAgainInTheOrderTheyWereGivenBack()
    {
        Game game = _builder.Build();
        Mesh tuft = _builder.MakeBox("Tuft", new Vector3(0.2f), 1);
        Instance[] one = new Instance[] { new Instance(Vector3.Zero, 0, 0, 0, 0) };
        InstanceBatchTable batches = game.Graphics!.Batches;
        BatchHandle[] made = new BatchHandle[40];
        for (int i = 0; i < made.Length; i++)
        {
            made[i] = batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World);
        }

        batches.Remove(made[7]);
        batches.Remove(made[3]);
        batches.Remove(made[30]);

        batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World).Slot.Should().Be(made[7].Slot);
        batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World).Slot.Should().Be(made[3].Slot);
        batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World).Slot.Should().Be(made[30].Slot);
        batches.Add(tuft, ReadOnlySpan<Material>.Empty, one, 1, 1, RenderLayers.World).Slot.Should().Be(41);
    }
}
