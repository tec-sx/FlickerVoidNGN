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
        SceneDocument empty = _builder.Scene(EditorViewTestsBuilder.BoxAt(40, 0, 0));
        view.Show(empty);
        uint background = _builder.Middle(_builder.Render());
        SceneDocument document = _builder.Scene(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        view.Show(document);
        _builder.Middle(_builder.Render()).Should().NotBe(background);

        document.Entities[0].Entry["transform"]!["position"] = new System.Text.Json.Nodes.JsonArray(40, 0, 0);
        document.MarkChanged();
        view.Show(document);
        byte[] pixels = _builder.Render();

        _builder.Middle(pixels).Should().Be(background, "the box was moved out of the picture");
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

    [Fact]
    public void PicksTheEntitySeenNearestAClick()
    {
        EditorView view = _builder.Build();
        SceneDocument document = _builder.Scene(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        view.Show(document);
        _builder.Render();
        System.Numerics.Vector2 middle = new System.Numerics.Vector2(EditorViewTestsBuilder.Size / 2f, EditorViewTestsBuilder.Size / 2f);

        string picked = view.Pick(_builder.Camera, middle);

        picked.Should().Be("0000000000000001");
    }
}
