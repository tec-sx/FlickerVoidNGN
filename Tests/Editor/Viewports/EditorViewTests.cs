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
    public void MovesAnEntityAtOnceForADrag()
    {
        EditorView view = _builder.Build();
        SceneDocument away = _builder.Scene(EditorViewTestsBuilder.BoxAt(40, 0, 0));
        view.Show(away);
        uint background = _builder.Middle(_builder.Render());
        SceneDocument document = _builder.Scene(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        view.Show(document);
        _builder.Render();
        object drag = new object();

        document.SetPosition(document.Entities[0], new System.Numerics.Vector3(40, 0, 0), drag);
        view.ShowLive(document, document.Entities[0]);
        view.Show(document);
        byte[] pixels = _builder.Render();

        System.Numerics.Vector3 position;
        System.Numerics.Quaternion rotation;
        view.TryGetWorld("0000000000000001", out position, out rotation).Should().BeTrue();
        position.X.Should().Be(40);
        _builder.Middle(pixels).Should().Be(background, "the box was moved out of the picture");
    }

    [Fact]
    public void PlaysTheGameThroughItsOwnPictureAtTheViewsSize()
    {
        EditorView view = _builder.Build();
        SceneDocument document = _builder.Scene(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        view.Show(document);
        view.Resize(48, 32);

        view.Play();
        bool ran = _builder.RenderRan();

        ran.Should().BeTrue();
        view.IsPlaying.Should().BeTrue();
        view.Game.IsPlaying.Should().BeTrue();
        view.Game.Graphics!.MainView.Target!.Description.Width.Should().Be(48);
        view.Game.Graphics.MainView.Enabled.Should().BeTrue();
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
