using System.Numerics;
using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Graphics.Looks;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Framework.Presentation.Graphics.Tests.Looks;

public sealed class MeshLookTableTests : IDisposable
{
    private const string Wood = "Engine/Rendering/Materials/Wood.slmat";
    private const string Plaster = "Engine/Rendering/Materials/Plaster.slmat";

    private readonly RenderManagerTestsBuilder _builder = new RenderManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AddsALookAsARowOfItsLayersSceneWhereItsEntityStands()
    {
        Game game = _builder.Build();
        Entity crate = _builder.AddEntity(new Vector3(2, 0, 1));
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 1);

        game.Graphics!.Meshes.Add(crate, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);

        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;
        int row = game.Graphics.Meshes.GetRow(crate);
        rows.Count.Should().Be(1);
        row.Should().Be(0);
        rows.Id[row].Should().Be((int)crate.Value);
        rows.Mesh[row].Should().Be(box.Handle);
        rows.World[row].Translation.Should().Be(new Vector3(2, 0, 1));
        rows.BoundsX[row].Should().BeApproximately(2, 0.001f);
        rows.BoundsY[row].Should().BeApproximately(0.5f, 0.001f);
        rows.Pose[row].Should().Be(-1);
    }

    [Fact]
    public void WritesTheWorldOfALookWhoseEntityMovedInTheFrame()
    {
        Game game = _builder.Build();
        Entity crate = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 1);
        game.Graphics!.Meshes.Add(crate, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        _builder.Run(1);

        Transform place = game.Transforms.GetLocal(crate);
        place.Position = new Vector3(-1, 0, 3);
        game.Transforms.SetLocal(crate, in place);
        _builder.Run(1);

        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;
        rows.World[0].Translation.Should().Be(new Vector3(-1, 0, 3));
        rows.BoundsZ[0].Should().BeApproximately(3, 0.001f);
        game.Graphics.Statistics.MovedRows.Should().Be(1);
    }

    [Fact]
    public void WritesAMoveMadeAfterTheWorldWasPublished()
    {
        Game game = _builder.Build();
        Entity crate = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 1);
        game.Graphics!.Meshes.Add(crate, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        _builder.Run(1);

        Transform place = game.Transforms.GetLocal(crate);
        place.Position = new Vector3(0, 2, 0);
        game.Transforms.SetLocal(crate, in place);
        game.Graphics.Update();

        game.Graphics.GetScene(RenderLayers.World).Meshes.World[0].Translation.Should().Be(new Vector3(0, 2, 0));
    }

    [Fact]
    public void RemovingALookMovesTheLastRowIntoItsPlace()
    {
        Game game = _builder.Build();
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 1);
        Entity first = _builder.AddEntity(new Vector3(1, 0, 0));
        Entity second = _builder.AddEntity(new Vector3(2, 0, 0));
        Entity third = _builder.AddEntity(new Vector3(3, 0, 0));
        MeshLookTable looks = game.Graphics!.Meshes;
        looks.Add(first, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        looks.Add(second, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        looks.Add(third, box, ReadOnlySpan<Material>.Empty, MeshFlags.Uncut);

        looks.Remove(first).Should().BeTrue();

        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;
        rows.Count.Should().Be(2);
        looks.GetRow(third).Should().Be(0);
        rows.Id[0].Should().Be((int)third.Value);
        rows.World[0].Translation.X.Should().Be(3);
        rows.Flags[0].Should().Be(MeshFlags.Uncut);
        Transform place = game.Transforms.GetLocal(third);
        place.Position = new Vector3(5, 0, 0);
        game.Transforms.SetLocal(third, in place);
        game.Graphics.Update();
        rows.World[0].Translation.X.Should().Be(5);
        rows.World[1].Translation.X.Should().Be(2);
        looks.Has(first).Should().BeFalse();
    }

    [Fact]
    public void AHiddenLookKeepsItsRowAndNamesNoMesh()
    {
        Game game = _builder.Build();
        Entity crate = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 1);
        MeshLookTable looks = game.Graphics!.Meshes;
        looks.Add(crate, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;

        looks.SetVisible(crate, false);
        rows.Count.Should().Be(1);
        rows.Mesh[0].Should().Be(MeshHandle.None);
        looks.IsVisible(crate).Should().BeFalse();

        looks.SetVisible(crate, true);
        rows.Mesh[0].Should().Be(box.Handle);
    }

    [Fact]
    public void AnInactiveEntityIsNotDrawn()
    {
        Game game = _builder.Build();
        Entity crate = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 1);
        game.Graphics!.Meshes.Add(crate, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;

        game.Entities.SetActive(crate, false);
        _builder.Run(1);
        rows.Mesh[0].Should().Be(MeshHandle.None);

        game.Entities.SetActive(crate, true);
        _builder.Run(1);
        rows.Mesh[0].Should().Be(box.Handle);
    }

    [Fact]
    public void GivesEachPartTheMaterialNamedAndTheDefaultBeyondThem()
    {
        Game game = _builder.Build();
        Entity crate = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 3);
        Material wood = game.Engine.Resources.Load<Material>(Wood);

        game.Graphics!.Meshes.Add(crate, box, new Material[] { wood }, MeshFlags.None);

        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;
        rows.MaterialCount[0].Should().Be(3);
        rows.GetMaterial(0, 0).Should().Be(wood.Handle);
        rows.GetMaterial(0, 1).Should().Be(game.Engine.Graphics!.Materials.Default);
        rows.GetMaterial(0, 2).Should().Be(game.Engine.Graphics.Materials.Default);
    }

    [Fact]
    public void SettingAPartsMaterialWritesItInItsPlace()
    {
        Game game = _builder.Build();
        Entity crate = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 2);
        Material wood = game.Engine.Resources.Load<Material>(Wood);
        Material plaster = game.Engine.Resources.Load<Material>(Plaster);
        MeshLookTable looks = game.Graphics!.Meshes;
        looks.Add(crate, box, new Material[] { wood, wood }, MeshFlags.None);
        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;
        int total = rows.MaterialTotal;

        looks.SetMaterial(crate, 1, plaster);

        rows.GetMaterial(0, 0).Should().Be(wood.Handle);
        rows.GetMaterial(0, 1).Should().Be(plaster.Handle);
        rows.MaterialTotal.Should().Be(total);
        looks.GetMaterial(crate, 1).Should().BeSameAs(plaster);
    }

    [Fact]
    public void KeepsTheMaterialsTogetherAsLooksComeAndGo()
    {
        Game game = _builder.Build();
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 2);
        Material wood = game.Engine.Resources.Load<Material>(Wood);
        Material[] materials = new Material[] { wood, wood };
        MeshLookTable looks = game.Graphics!.Meshes;
        Entity kept = _builder.AddEntity(Vector3.Zero);
        looks.Add(kept, box, materials, MeshFlags.None);

        for (int round = 0; round < 2000; round++)
        {
            Entity passing = _builder.AddEntity(Vector3.Zero);
            looks.Add(passing, box, materials, MeshFlags.None);
            looks.Remove(passing);
            game.Graphics.Update();
        }

        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;
        rows.MaterialTotal.Should().BeLessThan(600);
        rows.GetMaterial(looks.GetRow(kept), 1).Should().Be(wood.Handle);
    }

    [Fact]
    public void ALookOnAnotherLayerIsARowOfThatLayersScene()
    {
        Game game = _builder.Build();
        Entity crate = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 1);
        MeshLookTable looks = game.Graphics!.Meshes;
        looks.Add(crate, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);

        looks.SetLayer(crate, 3);

        game.Graphics.GetScene(RenderLayers.World).Meshes.Count.Should().Be(0);
        MeshInstances stage = game.Graphics.GetScene(3).Meshes;
        stage.Count.Should().Be(1);
        stage.Mesh[0].Should().Be(box.Handle);
        looks.GetLayer(crate).Should().Be(3);
    }

    [Fact]
    public void ADestroyedEntityLosesItsLookAtTheFramesEnd()
    {
        Game game = _builder.Build();
        Entity crate = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 1);
        game.Graphics!.Meshes.Add(crate, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);

        game.Entities.Destroy(crate);
        _builder.Run(1);

        game.Graphics.Meshes.Has(crate).Should().BeFalse();
        game.Graphics.GetScene(RenderLayers.World).Meshes.Count.Should().Be(0);
    }

    [Fact]
    public void LendsItsAnimatorsPoseToItsLayersSkins()
    {
        Game game = _builder.Build();
        Entity arm = _builder.AddEntity(Vector3.Zero);
        game.Animation.Animators.Add(arm, ArmFiles.Playing(ArmFiles.Swing));
        game.Graphics!.Meshes.Add(arm, _builder.LoadArm(), ReadOnlySpan<Material>.Empty, MeshFlags.None);

        _builder.Run(10);

        RenderScene scene = game.Graphics.GetScene(RenderLayers.World);
        int pose = scene.Meshes.Pose[0];
        pose.Should().Be(0);
        scene.Skins.Count.Should().Be(1);
        scene.Skins.IsLent(pose).Should().BeTrue("the skins read the animator's own joints, never a copy");
        ReadOnlySpan<Vector4> joints = scene.Skins.ReadJoints(pose);
        ReadOnlySpan<Vector4> posed = game.Animation.Animators.GetPose(arm);
        joints.Length.Should().Be(4);
        joints.SequenceEqual(posed).Should().BeTrue();
        scene.Skins.Changed[pose].Should().BeTrue();
        game.Graphics.Statistics.PosesChanged.Should().Be(1);
    }

    [Fact]
    public void TellsTheSkinsAPoseChangedOnlyWhenItDid()
    {
        Game game = _builder.Build();
        Entity arm = _builder.AddEntity(Vector3.Zero);
        game.Animation.Animators.Add(arm, ArmFiles.Playing(ArmFiles.Swing));
        game.Graphics!.Meshes.Add(arm, _builder.LoadArm(), ReadOnlySpan<Material>.Empty, MeshFlags.None);
        _builder.Run(5);

        game.Pauses.Set(game.Tags.Get("Pause.Test"), true);
        _builder.Run(1);

        RenderScene scene = game.Graphics.GetScene(RenderLayers.World);
        game.Graphics.Statistics.Poses.Should().Be(1);
        game.Graphics.Statistics.PosesChanged.Should().Be(0);
        scene.Skins.Changed[0].Should().BeFalse();
        scene.Skins.ReadJoints(0).SequenceEqual(game.Animation.Animators.GetPose(arm)).Should().BeTrue();
    }

    [Fact]
    public void APosedLookIsBoundedByItsPose()
    {
        Game game = _builder.Build();
        Entity arm = _builder.AddEntity(new Vector3(4, 0, 0));
        game.Animation.Animators.Add(arm, ArmFiles.Playing(ArmFiles.Swing));
        game.Graphics!.Meshes.Add(arm, _builder.LoadArm(), ReadOnlySpan<Material>.Empty, MeshFlags.None);

        _builder.Run(15);

        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;
        Vector3 center = new Vector3(rows.BoundsX[0], rows.BoundsY[0], rows.BoundsZ[0]);
        Bounds box = game.Animation.Animators.GetBounds(arm);
        box.IsEmpty.Should().BeFalse();
        Vector3 boxCenter = box.Center + new Vector3(4, 0, 0);
        center.X.Should().BeApproximately(boxCenter.X, 0.001f);
        center.Y.Should().BeApproximately(boxCenter.Y, 0.001f);
    }

    [Fact]
    public void ALookOfNoMeshTakesItsAnimatorsModelOnceItIsMade()
    {
        Game game = _builder.Build();
        Entity arm = _builder.AddEntity(Vector3.Zero);
        game.Animation.Animators.Add(arm, ArmFiles.Playing(ArmFiles.Swing));
        MeshLookTable looks = game.Graphics!.Meshes;
        looks.AddForAnimator(arm, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        looks.GetMesh(arm).Should().BeNull();

        _builder.Run(2);

        Mesh? mesh = looks.GetMesh(arm);
        mesh.Should().NotBeNull();
        mesh!.Name.Should().Be(MeshTable.GetBuiltPath(RenderManagerTestsBuilder.ArmModel));
        game.Graphics.GetScene(RenderLayers.World).Meshes.Mesh[0].Should().Be(mesh.Handle);
    }

    [Fact]
    public void TellsTheAnimatorWhetherAViewSawItsLook()
    {
        Game game = _builder.Build();
        Entity near = _builder.AddEntity(Vector3.Zero);
        Entity far = _builder.AddEntity(new Vector3(40, 0, 0));
        Mesh arm = _builder.LoadArm();
        game.Animation.Animators.Add(near, ArmFiles.Playing(ArmFiles.Swing));
        game.Animation.Animators.Add(far, ArmFiles.Playing(ArmFiles.Swing));
        game.Graphics!.Meshes.Add(near, arm, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        game.Graphics.Meshes.Add(far, arm, ReadOnlySpan<Material>.Empty, MeshFlags.None);

        _builder.Run(3);

        game.Animation.Animators.IsOnScreen(near).Should().BeTrue();
        game.Animation.Animators.IsOnScreen(far).Should().BeFalse();
        game.Animation.Animators.IsDrawn(near).Should().BeTrue();
        game.Animation.Animators.IsDrawn(far).Should().BeFalse("no shadow of it falls in the view either");
    }

    [Fact]
    public void AMaterialForAPartTheMeshLacksIsKeptForOneThatHasIt()
    {
        Game game = _builder.Build();
        Entity crate = _builder.AddEntity(Vector3.Zero);
        Mesh box = _builder.MakeBox("Crate", Vector3.One, 2);
        Mesh chest = _builder.MakeBox("Chest", Vector3.One, 6);
        Material wood = game.Engine.Resources.Load<Material>(Wood);
        MeshLookTable looks = game.Graphics!.Meshes;
        looks.Add(crate, box, ReadOnlySpan<Material>.Empty, MeshFlags.None);
        MeshInstances rows = game.Graphics.GetScene(RenderLayers.World).Meshes;
        int total = rows.MaterialTotal;

        for (int i = 0; i < 1000; i++)
        {
            looks.SetMaterial(crate, 4, wood);
        }

        rows.MaterialTotal.Should().Be(total);
        looks.SetMesh(crate, chest);
        rows.GetMaterial(0, 4).Should().Be(wood.Handle);
    }
}
