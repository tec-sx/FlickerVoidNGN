using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.UI.Tests.Drawing;

/// <summary>The interface is drawn over the main view, drawn again only when it looks different, and not at all while nothing shows.</summary>
public sealed class UIPassTests
{
    private const int Corner = (4 * UIPassTestsBuilder.Size) + 60;

    [Fact]
    public void TheViewsAreDrawnOverTheMainView()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Build();
        builder.Show(new PaintedModel());

        builder.Run(2);

        uint[] pixels = builder.ReadView();
        uint left = pixels[(32 * UIPassTestsBuilder.Size) + 8];
        UIPassTestsBuilder.Red(left).Should().Be(255);
        UIPassTestsBuilder.Green(left).Should().Be(0);
        UIPassTestsBuilder.Blue(pixels[Corner]).Should().Be(255);
        builder.UI.IsDrawn.Should().BeTrue();
    }

    [Fact]
    public void AHalfSeenViewIsBlendedOverTheFrame()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Build();
        builder.Run(2);
        uint before = builder.ReadView()[(32 * UIPassTestsBuilder.Size) + 32];
        builder.Show(new VeilModel());

        builder.Run(2);

        uint after = builder.ReadView()[(32 * UIPassTestsBuilder.Size) + 32];
        int expected = UIPassTestsBuilder.Red(before) + ((255 - UIPassTestsBuilder.Red(before)) / 2);
        ((int)UIPassTestsBuilder.Red(after)).Should().BeInRange(expected - 3, expected + 3);
    }

    [Fact]
    public void TheViewsAreDrawnAgainOnlyWhenTheyLookDifferent()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Build();
        PaintedModel model = new PaintedModel();
        builder.Show(model);
        builder.Run(2);
        int first = builder.UI.Statistics.Redrawn;

        builder.Run(4);
        int still = builder.UI.Statistics.Redrawn;
        model.Corner = new PaintColor(0, 255, 0, 255);
        builder.Run(3);

        still.Should().Be(first);
        builder.UI.Statistics.Redrawn.Should().Be(first + 1);
        UIPassTestsBuilder.Green(builder.ReadView()[Corner]).Should().Be(255);
    }

    [Fact]
    public void AScreenThatShowsNothingDrawsNothing()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Build();
        PaintedModel model = new PaintedModel { IsShown = false };
        builder.Show(model);

        builder.Run(3);

        builder.UI.Statistics.Drawn.Should().Be(0);
        builder.UI.Drawing.Should().BeNull();
    }

    [Fact]
    public void APictureComesFromAFileOrFromWhatAModelHas()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Build();
        PaintedModel model = new PaintedModel { Picture = "Images/Quarters.png" };
        builder.Show(model);
        builder.Run(2);
        uint[] file = builder.ReadView();

        model.Picture = new SmallPicture(1, 1, new byte[] { 10, 200, 30 });
        builder.Run(2);

        uint topLeft = file[(50 * UIPassTestsBuilder.Size) + 50];
        uint topRight = file[(50 * UIPassTestsBuilder.Size) + 61];
        topLeft.Should().NotBe(topRight, "each quarter of the picture has a colour of its own");
        UIPassTestsBuilder.Red(topLeft).Should().Be(255);
        uint given = builder.ReadView()[(56 * UIPassTestsBuilder.Size) + 56];
        ((int)UIPassTestsBuilder.Red(given)).Should().BeInRange(9, 11);
        ((int)UIPassTestsBuilder.Green(given)).Should().BeInRange(199, 201);
    }
}
