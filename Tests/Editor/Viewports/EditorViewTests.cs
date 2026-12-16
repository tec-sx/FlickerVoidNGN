using System;

using Straylight.Editor.Scenes;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

public sealed class EditorViewTests : IDisposable
{
    private readonly EditorViewTestsBuilder _builder = new EditorViewTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void DrawsTheSceneFromTheEditorsCamera()
    {
        EditorView view = _builder.Build();
        SceneDocument document = _builder.Scene(EditorViewTestsBuilder.BoxAt(0, 0, 0));

        view.Show(document);
        byte[] pixels = _builder.Render();

        view.Problem.Should().BeEmpty();
        _builder.Middle(pixels).Should().NotBe(_builder.Corner(pixels), "the box covers the middle and not the corner");
    }

    [Fact]
    public void ShowsAnEditBeforeItIsSaved()
    {
        EditorView view = _builder.Build();
        SceneDocument document = _builder.Scene(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        view.Show(document);
        _builder.Render();

        document.Entities[0].Entry["transform"]!["position"] = new System.Text.Json.Nodes.JsonArray(40, 0, 0);
        document.MarkChanged();
        view.Show(document);
        byte[] pixels = _builder.Render();

        _builder.Middle(pixels).Should().Be(_builder.Corner(pixels), "the box was moved out of the picture");
    }

    [Fact]
    public void MakesThePictureAnewAtANewSize()
    {
        EditorView view = _builder.Build();
        SceneDocument document = _builder.Scene(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        view.Show(document);

        view.Resize(48, 32);
        byte[] pixels = _builder.Render();

        view.Width.Should().Be(48);
        view.Height.Should().Be(32);
        _builder.Middle(pixels).Should().NotBe(_builder.Corner(pixels));
    }

    [Fact]
    public void TellsOfASceneItCouldNotShow()
    {
        EditorView view = _builder.Build();
        SceneDocument document = _builder.Scene("""{ "id": "zz", "name": "Bad" }""");

        view.Show(document);

        view.Problem.Should().NotBeEmpty();
    }
}
