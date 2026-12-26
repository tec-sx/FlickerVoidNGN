using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Tests.Models;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tests.Controls;

/// <summary>What is larger than its room is dragged and scaled in it, and a scene is shown and turned.</summary>
public sealed class PanZoomControlTests
{
    // A map of 2000 by 1000 in a room of 400 by 200.
    private const string Map = """
        <Box holds-focus="true">
          <PanZoom id="map" size="400 200" align="left top" zoom="{Zoom}" center="{Center}" least-zoom="0.5" most-zoom="3" visible="{HasMap}">
            <Box size="2000 1000">
              <Button id="inn" align="left top" margin="480 0 0 480" size="40" press="{Track}"/>
              <Button id="mill" align="left top" margin="480 0 0 1500" size="40"/>
            </Box>
          </PanZoom>
        </Box>
        """;

    private readonly ViewScreenTestsBuilder _screen = new ViewScreenTestsBuilder();
    private readonly TestModel _model = new TestModel();
    private int _tracked;

    public PanZoomControlTests()
    {
        _model.With("HasMap", true).With("Zoom", 1f).With("Center", new Vector2(500, 500)).With("Track", (Action)(() => _tracked++));
    }

    [Fact]
    public void ThePointTheModelSaysIsInTheMiddle()
    {
        _screen.Build(Map, _model);
        _screen.Middle("inn").Should().Be(new Vector2(200, 100));

        _model["Zoom"] = 2f;
        _screen.Update();

        _screen.Bounds("inn").Should().Be((new Vector2(160, 60), new Vector2(240, 140)));
        _screen.Click("inn");
        _tracked.Should().Be(1, "what lies in it is pressed where it shows");
    }

    [Fact]
    public void ThePointSaidBeforeItShowsStays()
    {
        _model["HasMap"] = false;
        _screen.Build(Map, _model);

        _model["Center"] = new Vector2(1520, 500);
        _screen.Update();
        _model["HasMap"] = true;
        _screen.Update();

        _model["Center"].Should().Be(new Vector2(1520, 500));
        _screen.Middle("mill").Should().Be(new Vector2(200, 100));
    }

    [Fact]
    public void DraggingMovesItWithThePointerAndTellsTheModel()
    {
        _model["Zoom"] = 2f;
        _screen.Build(Map, _model);

        _screen.Drag(new Vector2(20, 20), new Vector2(120, 60));

        _model["Center"].Should().Be(new Vector2(450, 480));
        _screen.Middle("inn").Should().Be(new Vector2(300, 140));
        _screen.Drag(new Vector2(20, 20), new Vector2(3000, 20));
        _model["Center"].Should().Be(new Vector2(0, 480), "its middle stays on it");
    }

    [Fact]
    public void TheWheelScalesItAboutThePointer()
    {
        _screen.Build(Map, _model);
        _screen.Screen.MovePointer(new Vector2(200, 100) + new Vector2(20, 0));

        _screen.Screen.TurnWheel(1);
        _screen.Update();
        ((float)_model["Zoom"]!).Should().BeApproximately(1.2f, 0.001f);
        _screen.Bounds("inn").Most.X.Should().BeApproximately(220, 0.01f, "its edge was under the pointer");

        _screen.Screen.TurnWheel(100);
        _model["Zoom"].Should().Be(3f);
        _screen.Screen.TurnWheel(-100);
        _model["Zoom"].Should().Be(0.5f);
    }

    [Fact]
    public void WhatTheModelSaysIsHeldToWhatThereIs()
    {
        _screen.Build(Map, _model);

        _model.With("Zoom", 9f).With("Center", new Vector2(-50, 5000));
        _screen.Update();

        _model["Zoom"].Should().Be(3f);
        _model["Center"].Should().Be(new Vector2(0, 1000));
    }

    [Fact]
    public void TheKeysBringWhatTheyGoToIntoSight()
    {
        _screen.Build(Map, _model);
        _screen.Focused.Should().Be("inn");

        _screen.Step(FocusDirectionType.Right).Should().Be("mill");

        _screen.Bounds("mill").Most.X.Should().BeApproximately(350, 0.01f, "an eighth of the room stays free beside it");
    }

    [Fact]
    public void AStageShowsItsPictureAsLargeAsItIsOnTheScreenAndTakesDrags()
    {
        TestPicture picture = new TestPicture();
        _model.With("Stage", picture).With("IsOpen", true);
        _screen.Build("""<Box visible="{IsOpen}"><Stage id="stage" scene="{Stage}" size="100 50" align="left top"/></Box>""", _model);
        picture.Size.Should().Be(new Vector2(100, 50));
        _screen.Screen.Live.Should().Be(new PaintArea(0, 0, 100, 50));

        _screen.Drag(new Vector2(20, 20), new Vector2(50, 20));
        picture.Dragged.Should().Be(new Vector2(30, 0));
        _screen.Screen.Resize(new Vector2(1000, 500), 2);
        _screen.Update();
        picture.Size.Should().Be(new Vector2(200, 100));

        _model["IsOpen"] = false;
        _screen.Update();
        picture.Size.Should().Be(Vector2.Zero);
        _screen.Screen.Live.IsNone.Should().BeTrue();
    }

    [Fact]
    public void AStageIsPaintedAgainOnceItsPictureCame()
    {
        TestPicture picture = new TestPicture();
        _screen.Build("""<Stage id="stage" scene="{Stage}"/>""", new TestModel().With("Stage", picture));
        int version = _screen.Screen.List.Version;
        _screen.Update();
        _screen.Screen.List.Version.Should().Be(version);

        picture.Texture = (GpuTexture)RuntimeHelpers.GetUninitializedObject(typeof(GpuTexture));
        _screen.Update();

        _screen.Screen.List.Version.Should().BeGreaterThan(version);
        version = _screen.Screen.List.Version;
        _screen.Update();
        _screen.Screen.List.Version.Should().Be(version);
    }

    private sealed class TestPicture : StagePicture
    {
        public GpuTexture? Texture { get; set; }

        public Vector2 Size { get; private set; }

        public Vector2 Dragged { get; private set; }

        public override bool Find(out PaintPicture picture)
        {
            picture = new PaintPicture(Texture!, (GpuSampler)RuntimeHelpers.GetUninitializedObject(typeof(GpuSampler)));
            return Texture != null;
        }

        public override void Show(int width, int height) => Size = new Vector2(width, height);

        public override void Hide() => Size = Vector2.Zero;

        public override void Drag(Vector2 way) => Dragged += way;
    }
}
