using System;

using Straylight.Editor.Assets.Models;
using Straylight.Editor.Tests;

namespace Straylight.Editor.Assets.Tests.Models;

[Collection(GameCollection.Name)]
public sealed class ModelPreviewTests : IDisposable
{
    private readonly ModelPreviewTestsBuilder _builder = new ModelPreviewTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void DrawsTheBuiltModelInTheMiddleOfThePicture()
    {
        ModelPreview preview = _builder.Build();
        ModelPreviewView view = new ModelPreviewView(_builder.Ball, null, false, true, 0.6f, -0.2f);

        byte[]? pixels = preview.Render(view, 0, ModelPreviewTestsBuilder.Width, ModelPreviewTestsBuilder.Height);

        pixels.Should().NotBeNull();
        pixels!.Length.Should().Be(ModelPreviewTestsBuilder.Width * ModelPreviewTestsBuilder.Height * 4);
        byte[] middle = ModelPreviewTestsBuilder.PixelAt(pixels, ModelPreviewTestsBuilder.Width / 2, ModelPreviewTestsBuilder.Height / 2);
        byte[] corner = ModelPreviewTestsBuilder.PixelAt(pixels, 1, 1);
        middle.Should().NotEqual(corner, "the ball fills the middle and the background the corner");
    }

    [Fact]
    public void LeavesTheMeshOutWhenAskedAndTheGameKeepsItsEditPicture()
    {
        ModelPreview preview = _builder.Build();
        ModelPreviewView shown = new ModelPreviewView(_builder.Ball, null, false, true, 0.6f, -0.2f);
        ModelPreviewView hidden = new ModelPreviewView(_builder.Ball, null, false, false, 0.6f, -0.2f);

        byte[] withMesh = preview.Render(shown, 0, ModelPreviewTestsBuilder.Width, ModelPreviewTestsBuilder.Height)!;
        byte[] withoutMesh = preview.Render(hidden, 0, ModelPreviewTestsBuilder.Width, ModelPreviewTestsBuilder.Height)!;

        byte[] middle = ModelPreviewTestsBuilder.PixelAt(withoutMesh, ModelPreviewTestsBuilder.Width / 2, ModelPreviewTestsBuilder.Height / 2);
        byte[] corner = ModelPreviewTestsBuilder.PixelAt(withoutMesh, 1, 1);
        middle.Should().Equal(corner);
        withMesh.Should().NotEqual(withoutMesh);
        _builder.Scene.View.Game.Graphics!.MainView.Should().NotBeNull();
    }

    [Fact]
    public void DrawsNothingForAModelNotBuiltYet()
    {
        ModelPreview preview = _builder.Build();
        ModelPreviewView view = new ModelPreviewView("Tests/Missing.glb", null, false, true, 0.6f, -0.2f);

        byte[]? pixels = preview.Render(view, 0, ModelPreviewTestsBuilder.Width, ModelPreviewTestsBuilder.Height);

        pixels.Should().NotBeNull("the empty stage is still drawn");
        byte[] middle = ModelPreviewTestsBuilder.PixelAt(pixels!, ModelPreviewTestsBuilder.Width / 2, ModelPreviewTestsBuilder.Height / 2);
        byte[] corner = ModelPreviewTestsBuilder.PixelAt(pixels!, 1, 1);
        middle.Should().Equal(corner);
    }
}
