using Straylight.Editor.Assets.Textures;
using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Assets.Tests.Textures;

public sealed class TextureEditorViewModelTests : IDisposable
{
    private readonly TextureEditorViewModelTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void OffersTheTexturesSettingsAsFields()
    {
        TextureEditorViewModel editor = _builder.WithImage("Wall.tga", 8, 4).Build("Wall.tga");

        editor.Fields.Select(static field => field.Label).Should().Contain(["Compression", "Max Size", "Tint", "Crop X", "Crop Width"]);
    }

    [Fact]
    public void HoldsEditsInTheSettingsBesideTheImageUntilSaved()
    {
        TextureEditorViewModel editor = _builder.WithImage("Wall.tga", 8, 4).Build("Wall.tga");
        NumberField(editor, "Max Size").Value = 4;

        _builder.Content.IsUnsaved("Wall.tga.sltexture").Should().BeTrue();
        _builder.Exists("Wall.tga.sltexture").Should().BeFalse();
        editor.SaveCommand.Execute(null);

        _builder.ReadFile("Wall.tga.sltexture").Should().Contain("\"maxSize\": 4");
    }

    [Fact]
    public void PutsOnlyTheEditedSettingInAFileThatHasOthers()
    {
        TextureEditorViewModel editor = _builder.WithImage("Wall.tga", 8, 4).WithFile("Wall.tga.sltexture", "{ \"relief\": true } // rough\n").Build("Wall.tga");

        NumberField(editor, "Max Size").Value = 4;
        editor.SaveCommand.Execute(null);

        _builder.ReadFile("Wall.tga.sltexture").Should().Be("{ \"relief\": true, \"maxSize\": 4 } // rough\n");
    }

    [Fact]
    public void SaysWhatTheBuildMakesOfTheImage()
    {
        TextureEditorViewModel editor = _builder.WithImage("Wall.tga", 8, 4).Build("Wall.tga");

        editor.Summary.Should().Be("8 × 4, BC7");
        NumberField(editor, "Max Size").Value = 4;
        editor.Summary.Should().Be("4 × 2, BC7");
    }

    [Fact]
    public void PreviewsTheCropAndTint()
    {
        _builder.WithImage("Wall.tga", 8, 4).WithFile("Wall.tga.sltexture", """{ "cropX": 4, "tint": [1, 1, 0.5] }""");

        TextureEditorViewModel editor = _builder.Build("Wall.tga");

        (byte red, _, byte blue) = TextureEditorViewModelTestsBuilder.PixelAt(editor, 128, 128);
        red.Should().Be(0, "the red half is cropped off");
        blue.Should().BeInRange(126, 129, "the blue half is tinted by half");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DiscardGoesBackToTheSavedSettings(bool global)
    {
        TextureEditorViewModel editor = _builder.WithImage("Wall.tga", 8, 4).Build("Wall.tga");
        NumberField(editor, "Max Size").Value = 4;

        int reloads = 0;
        editor.PropertyChanged += CountFields;
        if (global)
        {
            _builder.Content.DiscardAll();
        }
        else
        {
            editor.DiscardCommand.Execute(null);
        }

        reloads.Should().Be(1);
        _builder.Content.IsUnsaved("Wall.tga.sltexture").Should().BeFalse();
        editor.Summary.Should().Be("8 × 4, BC7");

        void CountFields(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(editor.Fields))
            {
                reloads++;
            }
        }
    }

    private static NumberFieldViewModel NumberField(TextureEditorViewModel editor, string label)
    {
        return editor.Fields.OfType<NumberFieldViewModel>().Single(field => field.Label == label);
    }
}
