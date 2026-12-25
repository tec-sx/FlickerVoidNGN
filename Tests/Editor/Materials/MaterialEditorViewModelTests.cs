using System.Numerics;

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Assets.Materials;
using Straylight.Editor.Assets.Tests.Materials;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Inspector;
using Straylight.Editor.Materials;
using Straylight.Engine.Graphics.Materials;

using NSubstitute;

namespace Straylight.Editor.Tests.Materials;

public sealed class MaterialEditorViewModelTests : IDisposable
{
    private readonly MaterialEditorViewModelTestsBuilder _builder = new();

    private const string Master = """
        { "shadingModel": "Painted", "parameters": [{ "name": "grime", "type": "color", "default": [0, 0, 0] }] }
        """;

    public void Dispose() => _builder.Dispose();

    [Fact]
    public async Task PreviewAndParameterControlsFollowTheOpenInstance()
    {
        await HeadlessEditor.Session.Dispatch(CheckInstance, CancellationToken.None);
    }

    private void CheckInstance()
    {
        _builder.WithMaterial("Metal.slmaster", """{ "shadingModel": "Metal", "parameters": [{ "name": "metalness", "type": "float", "default": 1 }] }""");
        _builder.WithMaterial("Metal.slmat", """{ "parent": "Metal.slmaster", "parameters": { "metalness": 0.75 } }""");
        _builder.WithMaterial("Copper.slmat", """{ "parent": "Metal.slmat", "parameters": { "tint": [0.65, 0.18, 0.06], "glossiness": 0.64 } }""");
        using MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Copper.slmat";
        Window window = _builder.Show(editor);
        try
        {
            MaterialEditorView view = (MaterialEditorView)window.Content!;
            Image preview = view.GetControl<Image>("Preview");
            Image sample = view.GetControl<Image>("Sample");
            sample.Source.Should().NotBeNull().And.BeSameAs(preview.Source);
            MaterialSectionViewModel surface = editor.Sections[0];
            surface.Note.Should().Be("2 overridden · 1 inherited");
            MaterialParameterViewModel tint = surface.Parameters[0];
            ColorFieldView color = view.FindDescendantOfType<ColorFieldView>()!;
            color.DataContext.Should().BeSameAs(tint.Field);
            color.ShowHex.Should().BeTrue();
            color.IsExpanded.Should().BeTrue();
            editor.IsUnsaved.Should().BeFalse();

            ToggleButton origin = FindOrigin(view, tint);
            origin.IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            tint.IsOverridden.Should().BeFalse();
            color.IsEffectivelyEnabled.Should().BeFalse();
            origin.IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            tint.IsOverridden.Should().BeTrue();
            color.IsEffectivelyEnabled.Should().BeTrue();
            sample.Source.Should().BeSameAs(preview.Source);
        }
        finally
        {
            window.Close();
        }
    }

    private static ToggleButton FindOrigin(MaterialEditorView view, MaterialParameterViewModel parameter)
    {
        foreach (Avalonia.Visual visual in view.GetVisualDescendants())
        {
            ToggleButton? button = visual as ToggleButton;
            if (button is not null && button.DataContext == parameter && button.Classes.Contains("origin"))
            {
                return button;
            }
        }

        throw new InvalidOperationException(parameter.Label);
    }

    [Fact]
    public void ListsTheMaterialsOfTheContentFolder()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": {} }""");

        MaterialEditorViewModel editor = _builder.Build();

        editor.Materials.Should().Equal("Brick.slmat");
    }

    [Fact]
    public void ShowsAFieldForEveryParameterTheSceneShaderDeclares()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": { "wrap": 0.5 } }""");
        MaterialEditorViewModel editor = _builder.Build();

        editor.SelectedMaterial = "Brick.slmat";

        string[] labels = [.. editor.Parameters.Select(field => field.Label)];
        labels.Should().StartWith(["Tint", "Ramp Softness", "Wrap", "Shadow Tint"]);
        NumberFieldViewModel wrap = editor.Fields.OfType<NumberFieldViewModel>().Single(field => field.Label == "Wrap");
        wrap.Value.Should().Be(0.5);
        wrap.Maximum.Should().Be(1);
        editor.Fields.Single(field => field.Label == "Tint").Should().BeOfType<ColorFieldViewModel>();
    }

    [Fact]
    public void PicksTheTextureAmongTheImagesAndPaintings()
    {
        _builder.WithMaterial("Wall.slmat", """{ "parameters": { "texture": "Paintings/Wall.reb" } }""");
        _builder.WithMaterial("Paintings/Wall.reb", "painting");
        _builder.WithMaterial("Paper.png", "image");
        MaterialEditorViewModel editor = _builder.Build();

        editor.SelectedMaterial = "Wall.slmat";

        AssetFieldViewModel texture = editor.Fields.OfType<AssetFieldViewModel>().Single(field => field.Label == "Texture");
        texture.Picker.Current.Should().Be("Paintings/Wall.reb");
        texture.Picker.IsOpen = true;
        texture.Picker.Matches.Should().Equal("Paintings/Wall.reb", "Paper.png");
        texture.Picker.AcceptsNone.Should().BeTrue();
    }

    [Fact]
    public void HoldsAnEditUnsavedAndTellsTheSceneTheMaterialChanged()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";
        List<string> changed = [];
        _builder.Content.Changed += changed.Add;

        NumberFieldViewModel specular = editor.Fields.OfType<NumberFieldViewModel>().Single(field => field.Label == "Specular");
        specular.Value = 2;

        string onDisk = _builder.ReadMaterial("Brick.slmat");
        onDisk.Should().NotContain("specular");
        changed.Should().ContainSingle().Which.Should().EndWith("Brick.slmat");
        editor.IsUnsaved.Should().BeTrue();
        editor.Heading.Should().Be("Brick.slmat *");
    }

    [Fact]
    public void SavesTheEditedMaterial()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";
        NumberFieldViewModel specular = editor.Fields.OfType<NumberFieldViewModel>().Single(field => field.Label == "Specular");
        specular.Value = 2;

        editor.SaveCommand.Execute(null);

        string saved = _builder.ReadMaterial("Brick.slmat");
        saved.Should().Contain("\"specular\": 2");
        editor.IsUnsaved.Should().BeFalse();
        editor.SaveCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public void DiscardsTheEditsAndShowsTheSavedValues()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": { "specular": 0.5 } }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";
        NumberFieldViewModel edited = editor.Fields.OfType<NumberFieldViewModel>().Single(field => field.Label == "Specular");
        edited.Value = 2;

        editor.DiscardCommand.Execute(null);

        editor.IsUnsaved.Should().BeFalse();
        NumberFieldViewModel shown = editor.Fields.OfType<NumberFieldViewModel>().Single(field => field.Label == "Specular");
        shown.Value.Should().Be(0.5);
        string onDisk = _builder.ReadMaterial("Brick.slmat");
        onDisk.Should().Contain("0.5");
    }

    [Fact]
    public void ShowsTheMaterialAgainWhenItsFileChangesOnDisk()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": { "specular": 0.5 } }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";

        File.WriteAllText(Path.Combine(_builder.Folder, "Brick.slmat"), """{ "parameters": { "specular": 0.25 } }""");
        _builder.Content.NotifyChanged("Brick.slmat");

        NumberFieldViewModel shown = editor.Fields.OfType<NumberFieldViewModel>().Single(field => field.Label == "Specular");
        shown.Value.Should().Be(0.25);
    }

    [Fact]
    public void PreviewsTheEditedMaterialOnTheChosenShape()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";

        editor.Fields.OfType<ColorFieldViewModel>().Single(field => field.Label == "Emissive").Color = Vector3.One;
        editor.IsCube = true;

        _builder.Preview.Received().Render(
            Arg.Is<MaterialFile>(material => material.Parameters.ContainsKey("emissive")),
            Arg.Is<PreviewView>(view => view.Shape == PreviewShape.Cube),
            MaterialEditorViewModel.DefaultPreviewSize);
        editor.PreviewPixels.Should().NotBeNull();
    }

    [Fact]
    public void CreatesAMaterialAndSelectsIt()
    {
        MaterialEditorViewModel editor = _builder.Build();

        editor.CreateMaterialCommand.Execute(null);

        editor.Materials.Should().Equal("New Material.slmat");
        editor.SelectedMaterial.Should().Be("New Material.slmat");
    }

    [Fact]
    public void TurnsThePreviewWhenDragged()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";
        float before = editor.PreviewYaw;

        editor.DragPreview(new Vector2(50, 0));

        editor.PreviewYaw.Should().NotBe(before);
    }

    [Fact]
    public void ListsTheMaterialsUnderTheirMasters()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parent": "Masters/Surface.slmaster", "parameters": {} }""");

        MaterialEditorViewModel editor = _builder.Build();

        editor.Tree.Should().ContainSingle().Which.Path.Should().Be("Masters/Surface.slmaster");
        editor.Tree[0].Children.Should().ContainSingle().Which.Path.Should().Be("Brick.slmat");
    }

    [Fact]
    public void OpensAMaterialPickedInTheTree()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parent": "Masters/Surface.slmaster", "parameters": {} }""");
        _builder.WithMaterial("Masters/Surface.slmaster", Master);
        MaterialEditorViewModel editor = _builder.Build();

        editor.SelectedNode = editor.Tree[0].Children[0];

        editor.SelectedMaterial.Should().Be("Brick.slmat");
        editor.Parameters.Should().NotBeEmpty();
    }

    [Fact]
    public void MakesAnInstanceOfTheMasterPickedAndOpensIt()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parent": "Masters/Surface.slmaster", "parameters": {} }""");
        _builder.WithMaterial("Masters/Surface.slmaster", Master);
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedNode = editor.Tree[0];

        editor.CreateInstanceCommand.Execute(null);

        editor.SelectedMaterial.Should().Be("Surface Instance.slmat");
        editor.SelectedNode!.Path.Should().Be("Surface Instance.slmat");
        _builder.ReadMaterial("Surface Instance.slmat").Should().Contain("Masters/Surface.slmaster");
    }

    [Fact]
    public void ShowsTheMastersParametersAfterTheSceneShaders()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parent": "Masters/Surface.slmaster", "parameters": {} }""");
        _builder.WithMaterial("Masters/Surface.slmaster", Master);
        MaterialEditorViewModel editor = _builder.Build();

        editor.SelectedMaterial = "Brick.slmat";

        editor.Parameters[^1].Label.Should().Be("Grime");
        editor.Parameters[^1].Source.Should().Be(MaterialParameterValue.DefaultSource);
    }

    [Fact]
    public void ShowsTheParentsValueUntilTheMaterialOverridesIt()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": { "specular": 0.5 } }""");
        _builder.WithMaterial("Red Brick.slmat", """{ "parent": "Brick.slmat", "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Red Brick.slmat";
        MaterialParameterViewModel specular = editor.Parameters.Single(parameter => parameter.Label == "Specular");

        specular.IsOverridden.Should().BeFalse();
        specular.Source.Should().Be("Brick.slmat");
        ((NumberFieldViewModel)specular.Field).Value.Should().Be(0.5);

        ((NumberFieldViewModel)specular.Field).Value = 2;

        specular.IsOverridden.Should().BeTrue("editing a kept value overrides it");
        specular.IsOverridden = false;
        ((NumberFieldViewModel)specular.Field).Value.Should().Be(0.5);
        editor.IsUnsaved.Should().BeTrue();
    }

    [Fact]
    public void GroupsAllDeclaredFieldsAndTracksTheSourceWithoutRoundingInheritedColors()
    {
        _builder.WithMaterial("Metal.slmat", """{ "parent": "Paint.slmaster", "parameters": { "tint": [0.0123456, 0.7654321, 1.25] } }""");
        _builder.WithMaterial("Paint.slmaster", Master);
        _builder.WithMaterial("Copper.slmat", """{ "parent": "Metal.slmat", "parameters": { "glossiness": 0.6 } }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Copper.slmat";

        editor.MaterialKind.Should().Be("Material instance");
        List<MaterialParameterViewModel> shown = new List<MaterialParameterViewModel>();
        foreach (MaterialSectionViewModel section in editor.Sections)
        {
            shown.AddRange(section.Parameters);
        }

        shown.Should().BeEquivalentTo(editor.Parameters);
        MaterialSectionViewModel surface = editor.Sections[0];
        MaterialParameterViewModel tint = surface.Parameters[0];
        tint.Source.Should().Be("Metal.slmat");
        tint.Origin.Should().Be("Inherited");
        surface.Note.Should().Contain("1 overridden");
        editor.IsUnsaved.Should().BeFalse();

        tint.IsOverridden = true;
        tint.Origin.Should().Be("Overridden");
        surface.Note.Should().Contain("2 overridden");
        editor.SaveCommand.Execute(null);
        string saved = _builder.ReadMaterial("Copper.slmat");
        saved.Should().Contain("0.0123456").And.Contain("0.7654321").And.Contain("1.25");

        tint.IsOverridden = false;
        surface.Note.Should().Contain("1 overridden");
        tint.Origin.Should().Be("Inherited");
    }

    [Fact]
    public void GroupsWhatSaysHowTheMaterialLies()
    {
        _builder.WithMaterial("Moss.slmat", """{ "parameters": { "settle": 0.8 } }""");
        MaterialEditorViewModel editor = _builder.Build();

        editor.SelectedMaterial = "Moss.slmat";

        MaterialSectionViewModel laying = editor.Sections.Single(static section => section.Title == "Laying");
        laying.Parameters.Select(static row => row.Label).Should().Equal("Parallax", "Settle", "Edge", "Flatten", "Stain", "Thickness");
        laying.Note.Should().Contain("1 overridden");
        editor.Sections[0].Parameters.Should().NotContain(static row => row.Label == "Settle");
    }

    [Fact]
    public void ClearsThePreviousPreviewWhenTheNextMaterialCannotBeRendered()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": {} }""");
        _builder.WithMaterial("Stone.slmat", """{ "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";
        editor.PreviewPixels.Should().NotBeNull();
        _builder.Preview.Render(Arg.Any<MaterialFile>(), Arg.Any<PreviewView>(), Arg.Any<int>()).Returns((byte[]?)null);

        editor.SelectedMaterial = "Stone.slmat";

        editor.PreviewPixels.Should().BeNull();
        editor.MaterialKind.Should().Be("Material");
        editor.Sections[0].Parameters[0].Origin.Should().Be("Default");
    }

    [Fact]
    public void OpensTheMaterialAgainWhenItsParentChanges()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": {} }""");
        _builder.WithMaterial("Masters/Surface.slmaster", Master);
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";

        AssetFieldViewModel parent = (AssetFieldViewModel)editor.Parent!;
        parent.Picker.Current.Should().BeNull();
        parent.Picker.IsOpen = true;
        parent.Picker.Matches.Should().Contain("Masters/Surface.slmaster");
        parent.Picker.Choose("Masters/Surface.slmaster");

        editor.Parameters[^1].Label.Should().Be("Grime");
        editor.Tree.Should().ContainSingle().Which.Path.Should().Be("Masters/Surface.slmaster");
    }

    [Fact]
    public void PreviewsOnAPlaneInTheMoodPicked()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";

        editor.IsPlane = true;
        editor.Mood = PreviewMood.Night;

        editor.IsSphere.Should().BeFalse();
        _builder.Preview.Received().Render(
            Arg.Any<MaterialFile>(),
            Arg.Is<PreviewView>(view => view.Shape == PreviewShape.Plane && view.Mood == PreviewMood.Night),
            MaterialEditorViewModel.DefaultPreviewSize);
    }

    [Fact]
    public void TurnsTheLightWhenDragged()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";
        float shape = editor.PreviewYaw;

        editor.DragLight(new Vector2(50, 0));

        editor.LightYaw.Should().NotBe(0);
        editor.PreviewYaw.Should().Be(shape);
        _builder.Preview.Received().Render(Arg.Any<MaterialFile>(), Arg.Is<PreviewView>(view => view.LightYaw != 0), MaterialEditorViewModel.DefaultPreviewSize);
    }

    [Fact]
    public void RendersThePreviewAtTheSizeItIsGivenWithinItsLimits()
    {
        _builder.WithMaterial("Brick.slmat", """{ "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();
        editor.SelectedMaterial = "Brick.slmat";

        editor.ResizePreview(500);
        editor.ResizePreview(5000);
        editor.ResizePreview(20);

        _builder.Preview.Received().Render(Arg.Any<MaterialFile>(), Arg.Any<PreviewView>(), 480);
        _builder.Preview.Received().Render(Arg.Any<MaterialFile>(), Arg.Any<PreviewView>(), MaterialEditorViewModel.MaximumPreviewSize);
        _builder.Preview.Received().Render(Arg.Any<MaterialFile>(), Arg.Any<PreviewView>(), MaterialEditorViewModel.MinimumPreviewSize);
        editor.PreviewSize.Should().Be(MaterialEditorViewModel.MinimumPreviewSize);
    }

    [Fact]
    public void ListsTheEnginesMastersAndOffersThemAsParents()
    {
        _builder.WithBuilt("Engine/Rendering/Masters/Metal.slmaster", Master);
        _builder.WithMaterial("Brass.slmat", """{ "parent": "Engine/Rendering/Masters/Metal.slmaster", "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();

        editor.Tree.Should().ContainSingle().Which.Path.Should().Be("Engine/Rendering/Masters/Metal.slmaster");
        editor.SelectedMaterial = "Brass.slmat";
        editor.Parameters[^1].Label.Should().Be("Grime");
        AssetFieldViewModel parent = (AssetFieldViewModel)editor.Parent!;
        parent.Picker.IsOpen = true;
        parent.Picker.Matches.Should().Contain("Engine/Rendering/Masters/Metal.slmaster");
    }

    [Fact]
    public void OffersAnEngineMaterialForInstancesOnly()
    {
        _builder.WithBuilt("Engine/Rendering/Masters/Metal.slmaster", Master);
        _builder.WithBuilt("Engine/Rendering/Materials/Brass.slmat", """{ "parent": "Engine/Rendering/Masters/Metal.slmaster", "parameters": {} }""");
        MaterialEditorViewModel editor = _builder.Build();

        editor.SelectedNode = editor.Tree[0].Children[0];

        editor.SelectedMaterial.Should().BeNull("the engine's files are only read");
        editor.MasterSummary.Should().Contain("Brass");
        editor.CreateInstanceCommand.Execute(null);
        editor.SelectedMaterial.Should().Be("Brass Instance.slmat");
        editor.MasterSummary.Should().BeEmpty("the instance opened is the project's");
        _builder.ReadMaterial("Brass Instance.slmat").Should().Contain("Engine/Rendering/Materials/Brass.slmat");
    }

    [Fact]
    public void DescribesTheMasterPicked()
    {
        _builder.WithMaterial("Masters/Surface.slmaster", Master);
        MaterialEditorViewModel editor = _builder.Build();

        editor.SelectedNode = editor.Tree[0];

        editor.MasterSummary.Should().Contain("Painted").And.Contain("Grime");
        editor.SelectedMaterial.Should().BeNull();
        editor.CreateInstanceCommand.CanExecute(null).Should().BeTrue();
    }
}
