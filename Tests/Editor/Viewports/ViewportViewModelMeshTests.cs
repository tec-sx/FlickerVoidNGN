using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Core.Tools;
using Straylight.Editor.Viewports;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ViewportViewModelMeshTests : IDisposable
{
    private const int Size = 64;

    private const string Block = "{ \"id\": \"0000000000000003\", \"name\": \"Block\", \"transform\": { \"position\": [0, -0.5, 0] }, \"solid\": { \"box\": [1, 1, 1] } }";

    private const string Crate = "{ \"id\": \"0000000000000004\", \"name\": \"Crate\", \"transform\": {}, \"meshLook\": { \"mesh\": \"" + TestGameSetup.BoxModel + "\" } }";

    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ADoubleClickOnAShapeEntersItsMeshAndEscapeLeaves()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        viewport.Camera.LookAt(Vector3.Zero, 0.4f, -0.3f, 20);
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);

        viewport.DoubleClicked(middle, Size, Size, false);
        bool entered = viewport.IsMeshEntered;
        string name = viewport.MeshEntityName;
        bool options = viewport.MeshTools.HasToolOptions;
        IReadOnlyList<ToolGroup> rail = viewport.ToolRail.Groups;
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);

        entered.Should().BeTrue();
        name.Should().Be("Block");
        options.Should().BeTrue();
        rail.Count.Should().Be(3);
        rail[1].Items[0].Name.Should().Be("Extrude");
        rail[2].Items[0].Name.Should().Be("Mirror");
        viewport.IsMeshEntered.Should().BeFalse();
        viewport.Mode.Should().Be(viewport.SceneMode);
        viewport.MeshTools.HasToolOptions.Should().BeFalse();
        viewport.ToolRail.Groups.Count.Should().Be(1);
    }

    [Fact]
    public void AModelThatIsNoShapeIsOnlySelected()
    {
        ViewportViewModel viewport = _builder.Build(Crate);
        viewport.Camera.LookAt(Vector3.Zero, 0.4f, -0.3f, 20);
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);

        viewport.DoubleClicked(middle, Size, Size, false);

        viewport.IsMeshEntered.Should().BeFalse();
        viewport.Selection.Selected!.Name.Should().Be("Crate");
    }

    [Fact]
    public void AnExtrudeTypedAndAppliedIsWrittenToTheSolidRow()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        Entity block = viewport.Scene.Find("Block")!;
        viewport.EnterMesh(block).Should().BeTrue();
        MeshMode mesh = viewport.Mesh!;

        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);
        int[] top = new int[] { 0 };
        mesh.MeshSelection.SelectFaces(top);
        viewport.KeyPressed(ViewportKey.X, ViewportButtons.None);
        bool dragging = viewport.MeshTools.IsConfirming;
        viewport.MeshTools.Amount = 0.5;
        string summary = viewport.MeshTools.DragSummary;
        viewport.KeyPressed(ViewportKey.Enter, ViewportButtons.None);

        mesh.MeshSelection.Element.Should().Be(MeshElement.Face);
        dragging.Should().BeTrue();
        summary.Should().Be("1 face · 0.50 m");
        viewport.MeshTools.IsConfirming.Should().BeFalse();
        JsonNode? row = viewport.Scene.Find("Block")!.Entry["solid"];
        row!["points"]!.AsArray().Count.Should().Be(12, "a box face extruded adds four points");
        row["faces"]!.AsArray().Count.Should().Be(10);
        viewport.IsMeshEntered.Should().BeTrue("Enter keeps the tool and stays in the mesh");
    }

    [Fact]
    public void AnEnteredMeshTakesTheGreyboxKeys()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        viewport.IsGreybox = true;
        Entity block = viewport.Scene.Find("Block")!;
        viewport.EnterMesh(block);
        int count = viewport.Scene.Entities.Count;

        viewport.KeyPressed(ViewportKey.B, ViewportButtons.None);
        bool bevelling = viewport.MeshTools.IsConfirming;
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        bool stillIn = viewport.IsMeshEntered;
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);

        bevelling.Should().BeFalse("nothing is selected to bevel");
        viewport.Scene.Entities.Count.Should().Be(count, "B bevels in a mesh instead of adding a box");
        stillIn.Should().BeFalse("Escape with no tool pending leaves the mesh");
        viewport.IsGreybox.Should().BeFalse("Tab works again once out");
    }

    [Fact]
    public void AReboundKeyStartsTheToolAndTheOldOneNoLonger()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        KeyBindings bindings = viewport.Tools.Bindings;
        KeyBinding extrude = bindings.Get(ViewportBindings.Extrude)!;
        bindings.Set(extrude, new KeyChord(ViewportKey.V));
        Entity block = viewport.Scene.Find("Block")!;
        viewport.EnterMesh(block);
        viewport.Mesh!.MeshSelection.SelectFaces(new int[] { 0 });

        viewport.KeyPressed(ViewportKey.X, ViewportButtons.None);
        bool byOldKey = viewport.MeshTools.IsConfirming;
        viewport.KeyPressed(ViewportKey.V, ViewportButtons.None);

        byOldKey.Should().BeFalse();
        viewport.MeshTools.IsConfirming.Should().BeTrue();
        viewport.ToolRail.Groups[1].Items[0].Key.Should().Be("V", "the rail's tip shows the key as bound");
    }

    [Fact]
    public void AMeshCannotBeEnteredWhilePlaying()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        Entity block = viewport.Scene.Find("Block")!;
        viewport.Play();

        bool entered = viewport.EnterMesh(block);
        viewport.StopPlaying();

        entered.Should().BeFalse();
        viewport.IsMeshEntered.Should().BeFalse();
    }
}
