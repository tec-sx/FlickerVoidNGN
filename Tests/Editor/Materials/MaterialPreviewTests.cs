using System;
using System.Text.Json;

using Straylight.Editor.Materials;
using Straylight.Editor.Tests;
using Straylight.Engine.Managers.Graphics.Materials;

namespace Straylight.Editor.Tests.Materials;

[Collection(GameCollection.Name)]
public sealed class MaterialPreviewTests : IDisposable
{
    private const int Size = 32;

    private readonly MaterialPreviewTestsBuilder _builder = new MaterialPreviewTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(PreviewShape.Sphere)]
    [InlineData(PreviewShape.Cube)]
    [InlineData(PreviewShape.Plane)]
    public void ShowsTheMaterialOnTheShapeInTheMiddleOfTheImage(PreviewShape shape)
    {
        MaterialPreview preview = _builder.Build();
        MaterialFile glowing = MaterialPreviewTestsBuilder.Material("""{ "parameters": { "tint": [0, 0, 0], "emissive": [0, 1, 0] } }""");

        byte[]? pixels = preview.Render(glowing, new PreviewView(shape, 0.6f), Size);

        pixels.Should().NotBeNull().And.HaveCount(Size * Size * 4);
        byte[] middle = MaterialPreviewTestsBuilder.PixelAt(pixels!, Size, Size / 2, Size / 2);
        byte[] corner = MaterialPreviewTestsBuilder.PixelAt(pixels!, Size, 0, 0);
        middle[1].Should().BeGreaterThan(100, "the shape glows green where it covers the middle");
        middle[0].Should().BeLessThan(30);
        corner[1].Should().BeLessThan(30, "the shape leaves the corners empty");
    }

    [Fact]
    public void ShowsAnEditedMaterialOnTheNextRender()
    {
        MaterialPreview preview = _builder.Build();
        MaterialFile material = MaterialPreviewTestsBuilder.Material("""{ "parameters": { "tint": [0, 0, 0], "emissive": [0, 1, 0] } }""");
        preview.Render(material, new PreviewView(PreviewShape.Sphere, 0), Size);

        using JsonDocument blue = JsonDocument.Parse("[0, 0, 1]");
        material.Parameters["emissive"] = blue.RootElement.Clone();
        byte[]? pixels = preview.Render(material, new PreviewView(PreviewShape.Sphere, 0), Size);

        byte[] middle = MaterialPreviewTestsBuilder.PixelAt(pixels!, Size, Size / 2, Size / 2);
        middle[2].Should().BeGreaterThan(100);
        middle[1].Should().BeLessThan(30);
    }

    [Theory]
    [InlineData(PreviewMood.Night)]
    [InlineData(PreviewMood.Indoors)]
    public void LightsTheShapeDimmerOutOfTheDay(PreviewMood mood)
    {
        MaterialPreview preview = _builder.Build();
        MaterialFile white = MaterialPreviewTestsBuilder.Material("""{ "parameters": {} }""");
        byte[]? day = preview.Render(white, new PreviewView(PreviewShape.Sphere, 0), Size);

        byte[]? dim = preview.Render(white, new PreviewView(PreviewShape.Sphere, 0, mood), Size);

        byte[] dayMiddle = MaterialPreviewTestsBuilder.PixelAt(day!, Size, Size / 2, Size / 2);
        byte[] dimMiddle = MaterialPreviewTestsBuilder.PixelAt(dim!, Size, Size / 2, Size / 2);
        dimMiddle[0].Should().BeLessThan(dayMiddle[0]);
        dimMiddle[0].Should().BeGreaterThan(0, "a lamp still lights the shape");
    }

    [Fact]
    public void TurnsTheLightAboutTheShape()
    {
        MaterialPreview preview = _builder.Build();
        MaterialFile white = MaterialPreviewTestsBuilder.Material("""{ "parameters": {} }""");
        byte[]? before = preview.Render(white, new PreviewView(PreviewShape.Sphere, 0), Size);

        byte[]? turned = preview.Render(white, new PreviewView(PreviewShape.Sphere, 0, PreviewMood.Day, MathF.PI), Size);

        turned.Should().NotEqual(before);
    }

    [Fact]
    public void LeavesTheEditPictureToTheWorldLayer()
    {
        MaterialPreview preview = _builder.Build();
        MaterialFile glowing = MaterialPreviewTestsBuilder.Material("""{ "parameters": { "emissive": [0, 1, 0] } }""");

        preview.Render(glowing, new PreviewView(PreviewShape.Sphere, 0), Size);

        _builder.Scene.Game.Scenes.Main.Should().BeNull("the preview's scene is loaded apart from the edited one");
    }

    [Fact]
    public void BuildsAgainInTheGameMadeAfterAReload()
    {
        MaterialPreview preview = _builder.Build();
        MaterialFile glowing = MaterialPreviewTestsBuilder.Material("""{ "parameters": { "tint": [0, 0, 0], "emissive": [0, 1, 0] } }""");
        preview.Render(glowing, new PreviewView(PreviewShape.Sphere, 0), Size);

        _builder.Scene.Restart();
        byte[]? pixels = preview.Render(glowing, new PreviewView(PreviewShape.Sphere, 0), Size);

        byte[] middle = MaterialPreviewTestsBuilder.PixelAt(pixels!, Size, Size / 2, Size / 2);
        middle[1].Should().BeGreaterThan(100);
    }
}
