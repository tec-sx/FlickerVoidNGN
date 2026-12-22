using System.Numerics;
using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Rendering.Post;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

public sealed class RendererTransitionTests : IDisposable
{
    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void DrawsThePictureAsItIsWithoutATransition()
    {
        Renderer renderer = BuildFloor();
        uint[] plain = _builder.Render();
        renderer.Transition = new ScreenTransition();

        uint[] drawn = _builder.Render();

        drawn.Should().Equal(plain);
    }

    [Fact]
    public void FadesTheWholePictureToTheColour()
    {
        Renderer renderer = BuildFloor();
        renderer.Transition = ScreenTransition.FadeTo(new Vector3(1, 0, 0), 1);

        uint[] faded = _builder.Render();

        for (int i = 0; i < faded.Length; i++)
        {
            RendererTestsBuilder.Red(faded[i]).Should().Be(255);
            RendererTestsBuilder.Green(faded[i]).Should().Be(0);
            RendererTestsBuilder.Blue(faded[i]).Should().Be(0);
        }
    }

    [Fact]
    public void FadesPartWayByTheAmount()
    {
        Renderer renderer = BuildFloor();
        uint[] plain = _builder.Render();
        renderer.Transition = ScreenTransition.FadeTo(Vector3.Zero, 0.5f);

        uint[] faded = _builder.Render();

        int before = RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(plain, 32, 32));
        int after = RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(faded, 32, 32));
        before.Should().BeGreaterThan(40);
        after.Should().BeCloseTo(before / 2, 2);
    }

    [Fact]
    public void DissolvesFromThePictureHeld()
    {
        Renderer renderer = BuildFloor();
        uint[] other = RenderLookingAhead();
        renderer.HoldPicture();
        uint[] held = _builder.Render();
        _builder.LookAhead();
        renderer.Transition = ScreenTransition.DissolveFrom(1);

        uint[] dissolved = _builder.Render();

        other.Should().NotEqual(held, "the camera turned");
        Colors(dissolved).Should().Equal(Colors(held), "the held picture lies wholly over the new one");
        renderer.HoldsPicture.Should().BeTrue();
    }

    [Fact]
    public void DissolvesPartWayBetweenTheTwoPictures()
    {
        Renderer renderer = BuildFloor();
        uint[] other = RenderLookingAhead();
        renderer.HoldPicture();
        uint[] held = _builder.Render();
        _builder.LookAhead();
        renderer.Transition = ScreenTransition.DissolveFrom(0.5f);

        uint[] dissolved = _builder.Render();

        int pixel = (50 * RendererTestsBuilder.Size) + 32;
        int from = RendererTestsBuilder.Green(held[pixel]);
        int to = RendererTestsBuilder.Green(other[pixel]);
        int between = RendererTestsBuilder.Green(dissolved[pixel]);
        between.Should().BeCloseTo((from + to) / 2, 2);
    }

    [Fact]
    public void DissolvesNothingWithoutAPictureHeld()
    {
        Renderer renderer = BuildFloor();
        uint[] plain = _builder.Render();
        renderer.Transition = ScreenTransition.DissolveFrom(1);

        uint[] drawn = _builder.Render();

        drawn.Should().Equal(plain);
        renderer.HoldsPicture.Should().BeFalse();
    }

    [Fact]
    public void LetsThePictureHeldGoOnceNoDissolveNeedsIt()
    {
        Renderer renderer = BuildFloor();
        renderer.HoldPicture();
        _builder.Render();
        renderer.Transition = ScreenTransition.DissolveFrom(0.5f);
        _builder.Render();
        renderer.Transition = new ScreenTransition();

        _builder.Render();

        renderer.HoldsPicture.Should().BeFalse();
    }

    [Fact]
    public void FadesOverTheDissolve()
    {
        Renderer renderer = BuildFloor();
        renderer.HoldPicture();
        _builder.Render();
        _builder.LookAhead();
        ScreenTransition both = ScreenTransition.DissolveFrom(1);
        both.FadeColor = new Vector3(0, 0, 1);
        both.Fade = 1;
        renderer.Transition = both;

        uint[] drawn = _builder.Render();

        uint middle = RendererTestsBuilder.Pixel(drawn, 32, 32);
        RendererTestsBuilder.Blue(middle).Should().Be(255);
        RendererTestsBuilder.Green(middle).Should().Be(0);
    }

    [Fact]
    public void TimesItsStepAfterTheOutlines()
    {
        Renderer renderer = BuildFloor();
        renderer.Profiling = true;
        renderer.Profile.Window = 2;
        _builder.RenderFrames(3);

        string[] names = renderer.Profile.Names.ToArray();

        Array.IndexOf(names, "Transition").Should().Be(Array.IndexOf(names, "Outlines") + 1);
    }

    [Fact]
    public void AllocatesNothingWhileFadingAndDissolving()
    {
        Renderer renderer = BuildFloor();
        renderer.HoldPicture();
        _builder.Render();
        ScreenTransition both = ScreenTransition.DissolveFrom(0.5f);
        both.Fade = 0.5f;
        renderer.Transition = both;
        _builder.RenderFrames(3);

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0);
    }

    // The pixels' colours without their coverage, which a transition makes whole.
    private static uint[] Colors(uint[] pixels)
    {
        uint[] colors = new uint[pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            colors[i] = pixels[i] & 0x00FFFFFFu;
        }

        return colors;
    }

    // The picture looking ahead, then the camera back looking down at the floor.
    private uint[] RenderLookingAhead()
    {
        _builder.LookAhead();
        uint[] ahead = _builder.Render();
        _builder.AddCamera();
        return ahead;
    }

    [Fact]
    public void ASmallPictureIsTheLastOneDrawnWithoutItsTransition()
    {
        Renderer renderer = BuildFloor();
        SmallPicture? before = renderer.TakePicture(16);
        uint[] plain = _builder.Render();
        renderer.Transition = ScreenTransition.FadeTo(Vector3.Zero, 1);
        _builder.Render();

        SmallPicture picture = renderer.TakePicture(16)!;

        before.Should().BeNull("nothing was drawn yet");
        picture.Width.Should().Be(16);
        picture.Height.Should().Be(16);
        picture.Pixels.Length.Should().Be(16 * 16 * 3);
        uint middle = RendererTestsBuilder.Pixel(plain, 34, 34);
        int at = ((8 * 16) + 8) * 3;
        ((int)picture.Pixels[at]).Should().BeCloseTo(RendererTestsBuilder.Red(middle), 2);
        ((int)picture.Pixels[at + 1]).Should().BeCloseTo(RendererTestsBuilder.Green(middle), 2);
        ((int)picture.Pixels[at + 2]).Should().BeCloseTo(RendererTestsBuilder.Blue(middle), 2);
        picture.Pixels[at + 1].Should().BeGreaterThan(40);
        picture.Pixels[1].Should().BeLessThan(picture.Pixels[at + 1], "the floor leaves the corners empty");
        picture.Pixels[^2].Should().Be(picture.Pixels[1]);
    }

    // A green floor filling the middle of the picture under a white sun.
    private Renderer BuildFloor()
    {
        Renderer renderer = _builder.Build();
        Vector4 green = new Vector4(0.1f, 0.8f, 0.2f, 1);
        MeshHandle floor = _builder.AddFloorMesh("Floor", green);
        _builder.Place(floor, 1, Vector3.Zero);
        return renderer;
    }
}
