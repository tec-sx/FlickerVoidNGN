using System.Numerics;
using Straylight.Framework.Elements.Tests.Models;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tests;

/// <summary>A glitch or a ripple of a style moves the element and all in it, for as long as it runs, and is drawn again only there.</summary>
public sealed class ViewWarpTests
{
    private readonly ViewScreenTestsBuilder _screen = new ViewScreenTestsBuilder();

    private PaintList List => _screen.Screen.List;

    [Fact]
    public void AGlitchIsOfTheElementAndOfAllInItAndLiveWhereItIs()
    {
        _screen.Build("""
            <Box>
              <Box align="left top" margin="100 0 0 200" size="50" fill="#FFFFFF" glitch="10 6 4"><Box size="20" fill="#000000"/></Box>
              <Box align="left top" size="10" fill="#FFFFFF"/>
            </Box>
            """);

        List.WarpCount.Should().Be(1);
        WarpOf(0).Should().Be(1);
        WarpOf(1).Should().Be(1);
        WarpOf(2).Should().Be(0);
        List.Warps[0].Push.Should().Be(10);
        List.Warps[0].Middle.Should().Be(new Vector2(200, 100));
        PaintArea live = _screen.Screen.Live;
        new[] { live.X, live.Y, live.Width, live.Height }.Should().Equal(186, 86, 78, 78);
    }

    [Fact]
    public void AGlitchGoesOnWithoutThePictureBeingPaintedAgain()
    {
        _screen.Build("""<Box size="50" fill="#FFFFFF" glitch="10"/>""");
        int version = List.Version;

        _screen.Play(1);

        List.Version.Should().Be(version);
        List.Seconds.Should().BeApproximately(1, 0.06f);
    }

    [Fact]
    public void AGlitchInBurstsStopsAndComesAgain()
    {
        _screen.Build("""<Box size="50" fill="#FFFFFF" glitch="10 every 2s"/>""");

        _screen.Screen.Live.IsNone.Should().BeFalse();
        _screen.Play(1);
        _screen.Screen.Live.IsNone.Should().BeTrue();
        List.Warps[0].Push.Should().Be(0);
        _screen.Play(1.1f);
        _screen.Screen.Live.IsNone.Should().BeFalse();
    }

    [Fact]
    public void WhatIsAroundAGlitchCutsItOffWhereItStands()
    {
        _screen.Build("""<Box size="40" clip="true"><Box size="50" glitch="10"><Box clip="true"><Box fill="#FFFFFF"/></Box></Box></Box>""");

        List.Warps[0].Clip.Should().Be(1);
        (List.Groups[GroupOf(0)].Clip & 0xffff).Should().Be(2);
    }

    [Fact]
    public void ARippleRunsFromWhereItIsPressedAndEnds()
    {
        _screen.Build("""<Box><Box id="panel" align="left top" size="100 60" fill="#FFFFFF" ripple="4 #00FF00 0.5s"><Text text="Inn"/></Box></Box>""");
        List.WarpCount.Should().Be(0);

        _screen.Screen.MovePointer(new Vector2(20, 10));
        _screen.Screen.PressPointer();
        _screen.Update(0.01f);

        List.WarpCount.Should().Be(1);
        List.Warps[0].Middle.Should().Be(new Vector2(20, 10));
        List.Warps[0].Reach.Should().BeApproximately(new Vector2(80, 50).Length(), 0.01f, "it runs to the farthest corner");
        List.Warps[0].Color.Should().Be(0xFF00FF00);
        _screen.Screen.Live.IsNone.Should().BeFalse();

        _screen.Play(0.6f);

        List.WarpCount.Should().Be(0);
        _screen.Screen.Live.IsNone.Should().BeTrue();
    }

    [Fact]
    public void AKeyRipplesFromTheMiddle()
    {
        TestModel model = new TestModel().With("Take", new Action(() => { }));
        _screen.Build("""<Box holds-focus="true"><Button id="take" align="left top" size="100 60" fill="#FFFFFF" ripple="4 white" press="{Take}"/></Box>""", model);

        _screen.Screen.Accept().Should().BeTrue();
        _screen.Update(0.01f);

        List.Warps[0].Middle.Should().Be(new Vector2(50, 30));
    }

    private uint WarpOf(int shape) => (List.Groups[GroupOf(shape)].Clip >> 16) & 0x7fff;

    private int GroupOf(int shape) => (int)(List.Shapes[shape].Kind >> 16);
}
