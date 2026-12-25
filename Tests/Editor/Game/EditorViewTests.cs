using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Game;
using Straylight.Editor.Viewports;
using Straylight.Engine.Graphics.Rendering;

namespace Straylight.Editor.Tests.Game;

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
        _builder.Show(EditorViewTestsBuilder.BoxAt(0, 0, 0));

        byte[] pixels = _builder.Render();

        view.Problem.Should().BeEmpty();
        _builder.Middle(pixels).Should().NotBe(_builder.Corner(pixels), "the box covers the middle and not the corner");
    }

    [Fact]
    public void ShowsTheViewsOnSurfacesInTheWorld()
    {
        EditorView view = _builder.Build();
        view.Game.UI!.AddViews(typeof(EditorViewTests).Assembly);
        _builder.Show("{ \"id\": \"0000000000000007\", \"name\": \"Sign\", \"transform\": { \"position\": [0, 0, 0] }, \"screen\": { \"view\": \"Sign.slview\", \"size\": [12, 12], \"density\": 4 } }");
        view.IsDrawn("0000000000000007").Should().BeTrue("it needs no icon, not even before its first picture is drawn");
        _builder.Render();

        _builder.Render();
        uint middle = _builder.Middle(_builder.Render());

        int red = (int)(middle & 0xFF);
        int green = (int)((middle >> 8) & 0xFF);
        red.Should().BeGreaterThan(2 * green, "the sign fills the middle");
    }

    [Fact]
    public void ShowsAnEditBeforeItIsSaved()
    {
        _builder.Build();
        _builder.Show(EditorViewTestsBuilder.BoxAt(40, 0, 0));
        uint background = _builder.Middle(_builder.Render());
        _builder.Show(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        _builder.Middle(_builder.Render()).Should().NotBe(background);

        _builder.Show(EditorViewTestsBuilder.BoxAt(40, 0, 0));
        byte[] pixels = _builder.Render();

        _builder.Middle(pixels).Should().Be(background, "the box was moved out of the picture");
    }

    [Fact]
    public void MovesAnEntityAtOnceForADrag()
    {
        EditorView view = _builder.Build();
        _builder.Show(EditorViewTestsBuilder.BoxAt(40, 0, 0));
        uint background = _builder.Middle(_builder.Render());
        SceneDocument document = EditorViewTestsBuilder.Document(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        view.Show(document.Path, document.ToText());
        _builder.Render();
        SceneEntity box = document.Entities[0];

        box.Entry["transform"]!["position"] = new JsonArray(40.0, 0.0, 0.0);
        view.ShowLive(box);
        byte[] pixels = _builder.Render();

        Vector3 position;
        Quaternion rotation;
        view.TryGetWorld(EditorViewTestsBuilder.BoxId, out position, out rotation).Should().BeTrue();
        position.X.Should().Be(40);
        _builder.Middle(pixels).Should().Be(background, "the box was moved out of the picture");
    }

    [Fact]
    public void PlaysTheGameThroughItsOwnPictureAtTheViewsSize()
    {
        EditorView view = _builder.Build();
        _builder.Show(EditorViewTestsBuilder.BoxAt(0, 0, 0));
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
    public void PlaysAgainInTheGameMadeAnewAfterAStop()
    {
        EditorView first = _builder.Build();
        _builder.Show(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        first.Play();
        _builder.RenderRan();
        _builder.RenderRan();
        EditorView second = _builder.Rebuild();
        _builder.Show(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        _builder.RenderRan();
        second.Play();
        long before = second.Game.Engine.Time.FrameCount;

        bool ran = _builder.RenderRan();
        ran = ran && _builder.RenderRan();

        ran.Should().BeTrue();
        second.Game.IsPlaying.Should().BeTrue();
        second.Game.Engine.Time.FrameCount.Should().BeGreaterThan(before);
        second.Game.Graphics!.MainView.Enabled.Should().BeTrue();
    }

    [Fact]
    public void ShowsTheSelectedCamerasViewInTheCornerWhileEditing()
    {
        EditorView view = _builder.Build();
        string camera = "{ \"id\": \"0000000000000003\", \"name\": \"Shot\", \"transform\": { \"position\": [0, 0, 10] }, \"camera\": { \"fieldOfView\": 40 } }";
        _builder.Show(EditorViewTestsBuilder.BoxAt(0, 0, 0) + ", " + camera);
        view.Resize(320, 240);
        int x = 320 - 80 - 12 + 40;
        int y = 240 - 60 - 12 + 30;
        uint background = _builder.At(_builder.Render(), x, y);

        view.SetPreview("0000000000000003");
        _builder.Render();
        uint previewed = _builder.At(_builder.Render(), x, y);

        previewed.Should().NotBe(background, "the camera looks at the box, which fills the preview's middle");
    }

    [Fact]
    public void MakesThePictureAnewAtANewSize()
    {
        EditorView view = _builder.Build();
        _builder.Show(EditorViewTestsBuilder.BoxAt(0, 0, 0));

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

        _builder.Show("{ \"id\": \"zz\", \"name\": \"Bad\" }");

        view.Problem.Should().NotBeEmpty();
    }

    [Fact]
    public void PicksTheMeshUnderAClick()
    {
        EditorView view = _builder.Build();
        SceneDocument document = EditorViewTestsBuilder.Document(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        view.Show(document.Path, document.ToText());
        _builder.Render();
        Vector2 middle = new Vector2(EditorViewTestsBuilder.Size / 2f, EditorViewTestsBuilder.Size / 2f);

        string picked = view.Pick(_builder.Camera, middle, document.Entities);

        picked.Should().Be(EditorViewTestsBuilder.BoxId);
    }

    [Fact]
    public void PicksOnlyTheShapesItIsGivenSeeingThroughTheRest()
    {
        EditorView view = _builder.Build();
        string block = "{ \"id\": \"0000000000000003\", \"name\": \"Block\", \"transform\": { \"position\": [0, -0.5, 0] }, \"solid\": { \"box\": [1, 1, 1] } }";
        SceneDocument document = EditorViewTestsBuilder.Document(EditorViewTestsBuilder.BoxOnlyAt(0, 0, 0) + ", " + block);
        view.Show(document.Path, document.ToText());
        _builder.Render();
        Vector2 middle = new Vector2(EditorViewTestsBuilder.Size / 2f, EditorViewTestsBuilder.Size / 2f);
        List<SceneEntity> shapes = new List<SceneEntity>();
        shapes.Add(document.Entities[1]);

        string any = view.Pick(_builder.Camera, middle, document.Entities);
        string shape = view.PickShape(_builder.Camera, middle, shapes);

        any.Should().Be(EditorViewTestsBuilder.BoxId, "the mesh's box is met first");
        shape.Should().Be("0000000000000003");
    }

    [Fact]
    public void DrawsGreyboxFlatWithoutTheSkyAndAsBeforeAfter()
    {
        EditorView view = _builder.Build();

        view.IsFlat = true;
        bool flat = view.Renderer.FlatLook;
        bool sky = view.Renderer.Sky;
        view.IsFlat = false;

        flat.Should().BeTrue();
        sky.Should().BeFalse();
        view.Renderer.FlatLook.Should().BeFalse();
        view.Renderer.Sky.Should().BeTrue();
    }

    [Fact]
    public void ShowsAnEditedRowAtOnceByReadingItAgain()
    {
        EditorView view = _builder.Build();
        string block = "{ \"id\": \"0000000000000003\", \"name\": \"Block\", \"transform\": {}, \"solid\": { \"box\": [1, 1, 1] } }";
        SceneDocument document = EditorViewTestsBuilder.Document(block);
        view.Show(document.Path, document.ToText());
        _builder.Render();
        SceneEntity entity = document.Entities[0];
        Straylight.Framework.Entities.Entity before = view.Game.Names.Find(Straylight.Framework.Entities.EntityId.Parse("0000000000000003"));
        entity.Entry["solid"] = System.Text.Json.Nodes.JsonNode.Parse("{ \"box\": [3, 1, 1] }");

        bool shown = view.ShowLiveRow(entity, "solid");

        shown.Should().BeTrue();
        view.Game.Solids.GetDescription(before).Box.X.Should().Be(3);
        view.Game.Names.Find(Straylight.Framework.Entities.EntityId.Parse("0000000000000003")).Should().Be(before, "the scene was not loaded again");
    }

    [Fact]
    public void PicksNothingWhereNoEntityIsSeen()
    {
        EditorView view = _builder.Build();
        SceneDocument document = EditorViewTestsBuilder.Document(EditorViewTestsBuilder.BoxOnlyAt(40, 0, 0));
        view.Show(document.Path, document.ToText());
        _builder.Render();

        Vector2 middle = new Vector2(EditorViewTestsBuilder.Size / 2f, EditorViewTestsBuilder.Size / 2f);

        string picked = view.Pick(_builder.Camera, middle, document.Entities);

        picked.Should().BeEmpty();
    }

    [Fact]
    public void UnderMsaaItPicksAsBeforeAndItsGridAndGizmosAreDrawnAsWithout()
    {
        EditorView view = _builder.Build();
        GraphicsSettings settings = view.Game.Engine.Graphics!.Settings;
        SceneDocument document = EditorViewTestsBuilder.Document(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        view.Show(document.Path, document.ToText());
        Vector2 middle = new Vector2(EditorViewTestsBuilder.Size / 2f, EditorViewTestsBuilder.Size / 2f);
        settings.ViewportAntiAliasing.TrySet("Off").Should().BeTrue();
        byte[] plain = RenderWithAGizmo(view);
        byte[] plainBare = RenderBare(view);
        settings.ViewportAntiAliasing.TrySet("Msaa4x").Should().BeTrue();

        byte[] covered = RenderWithAGizmo(view);
        string picked = view.Pick(_builder.Camera, middle, document.Entities);
        byte[] coveredBare = RenderBare(view);

        view.Renderer.Statistics.Covered.Should().BeTrue("the viewport draws with MSAA 4x when its setting says so");
        picked.Should().Be(EditorViewTestsBuilder.BoxId, "a pick is a ray, whatever smooths the edges");
        plain.Should().NotEqual(plainBare, "the gizmo's line is in the picture");
        coveredBare.Should().NotEqual(plainBare, "MSAA mixes the box's edges in the viewport as it does in the game");
        _builder.Middle(covered).Should().Be(_builder.Middle(plain), "the gizmo's line lies over the box in both");
        int same = 0;
        for (int pixel = 0; pixel < plain.Length; pixel += 4)
        {
            bool below = plainBare.AsSpan(pixel, 4).SequenceEqual(coveredBare.AsSpan(pixel, 4));
            if (!below)
            {
                continue;
            }

            same++;
            bool over = plain.AsSpan(pixel, 4).SequenceEqual(covered.AsSpan(pixel, 4));
            over.Should().BeTrue("the grid and the gizmo are drawn after the samples are mixed, so where the scene's picture is the same they are the same, at pixel {0}", pixel / 4);
        }

        same.Should().BeGreaterThan(plain.Length / 8, "MSAA changes edges, not the whole picture");
    }

    [Fact]
    public void DrawsTheMoodItIsGivenInPlaceOfTheGamesAndTheGamesAgainWithout()
    {
        EditorView view = _builder.Build();
        _builder.Show(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        int sky = _builder.RenderCornerBrightness();

        view.DrawnMood = ViewportViewModel.GetWorkshopMood();
        int workshop = _builder.RenderCornerBrightness();
        view.DrawnMood = null;
        int again = _builder.RenderCornerBrightness();

        workshop.Should().BeInRange(18, 40, "the workshop is the old editor's dark grey room, its picture kept as a screen shows it");
        sky.Should().BeGreaterThan(workshop + 20, "the game's mood draws its sky");
        again.Should().BeCloseTo(sky, 2);
    }

    [Fact]
    public void DrawsAsTheProjectsGraphicsSettingsSayWithItsOwnSwitchesOver()
    {
        EditorView view = _builder.Build();
        GraphicsSettings settings = view.Game.Engine.Graphics!.Settings;

        settings.LocalLights.Set(false);
        view.SetSwitch(ViewSwitchType.DepthFades, false);
        view.SetSwitch(ViewSwitchType.Canvas, false);

        view.Renderer.LocalLights.Should().BeFalse("the viewport follows the project's settings, as the old one did");
        view.Renderer.DepthFades.Should().BeFalse();
        view.Renderer.Canvas.Should().BeFalse();
        view.Renderer.Sky.Should().BeTrue();
        view.GetSwitch(ViewSwitchType.Canvas).Should().BeFalse();
        view.Game.Graphics!.MainView.Renderer.Canvas.Should().BeTrue("the game's own view keeps its canvas");
    }

    [Fact]
    public void LaysTheViewTabsMoodOverTheGamesAndPlaysWithTheMoodItIsGiven()
    {
        EditorView view = _builder.Build();
        _builder.Show(EditorViewTestsBuilder.BoxAt(0, 0, 0));
        view.ShowFile("Moods/Test.slmood", "{ \"exposure\": 3 }");

        view.MoodPath = "Moods/Test.slmood";
        _builder.Render();
        float edited = view.Game.Direction!.Mood.Current.Exposure;
        view.Play();
        _builder.RenderRan();
        float played = view.Game.Direction.Mood.Current.Exposure;
        view.PlayMood = "Moods/Test.slmood";
        _builder.RenderRan();

        edited.Should().BeApproximately(3, 1e-5f);
        played.Should().Be(1, "the game plays with its own mood unless given one");
        view.Game.Direction.Mood.Current.Exposure.Should().BeApproximately(3, 1e-5f);
    }

    /// <summary>The picture, once what is kept from frame to frame has settled, with a wide line of the overlay through the scene's middle.</summary>
    private byte[] RenderWithAGizmo(EditorView view)
    {
        for (int frame = 0; frame < 16; frame++)
        {
            _builder.Render();
        }

        view.Overlay.Begin(_builder.Camera, EditorViewTestsBuilder.Size);
        view.Overlay.AddLine(new Vector3(-3, 0, 0), new Vector3(3, 0, 0), new Vector4(0, 1, 0, 1), 5);
        return _builder.Render();
    }

    /// <summary>The picture a frame later with nothing in the overlay.</summary>
    private byte[] RenderBare(EditorView view)
    {
        view.Overlay.Begin(_builder.Camera, EditorViewTestsBuilder.Size);
        return _builder.Render();
    }
}
