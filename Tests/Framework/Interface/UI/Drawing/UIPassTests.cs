using Straylight.Framework.UI.Views;

namespace Straylight.Framework.UI.Tests.Drawing;

/// <summary>The interface is drawn over the main view, drawn again only when it looks different, and not at all with no layers.</summary>
public sealed class UIPassTests
{
    // A red block over the left half of the screen, a box on the right whose color the view model's title names.
    private const string HalfRed = "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">"
        + "<Border Width=\"32\" Background=\"#FFFF0000\" HorizontalAlignment=\"Left\" />"
        + "<Border Width=\"16\" Height=\"16\" Background=\"{Binding Title}\" HorizontalAlignment=\"Right\" VerticalAlignment=\"Top\" /></Grid>";

    private const string HalfWhite = "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">"
        + "<Border Background=\"#80FFFFFF\" /></Grid>";

    [Fact]
    public void TheViewsAreDrawnOverTheMainView()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Build();
        TitledModel model = new TitledModel();
        model.Title = "#FF0000FF";
        builder.Show(HalfRed, model);

        builder.Run(2);

        uint[] pixels = builder.ReadView();
        uint left = pixels[(32 * UIPassTestsBuilder.Size) + 8];
        uint corner = pixels[(4 * UIPassTestsBuilder.Size) + 60];
        UIPassTestsBuilder.Red(left).Should().Be(255);
        UIPassTestsBuilder.Green(left).Should().Be(0);
        UIPassTestsBuilder.Blue(corner).Should().Be(255);
        builder.UI.IsDrawn.Should().BeTrue();
    }

    [Fact]
    public void AHalfSeenViewIsBlendedOverTheFrame()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Build();
        builder.Run(2);
        uint before = builder.ReadView()[(32 * UIPassTestsBuilder.Size) + 32];
        builder.Show(HalfWhite, new EmptyModel());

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
        TitledModel model = new TitledModel();
        model.Title = "#FF0000FF";
        builder.Show(HalfRed, model);
        builder.Run(2);
        int first = builder.UI.Statistics.Redrawn;

        builder.Run(4);
        int still = builder.UI.Statistics.Redrawn;
        model.Title = "#FF00FF00";
        builder.Run(3);

        still.Should().Be(first);
        builder.UI.Statistics.Redrawn.Should().Be(first + 1);
        uint corner = builder.ReadView()[(4 * UIPassTestsBuilder.Size) + 60];
        UIPassTestsBuilder.Green(corner).Should().Be(255);
    }

    [Fact]
    public void AScreenWithNoLayersDrawsNothing()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Build();

        builder.Run(3);

        builder.UI.Statistics.Drawn.Should().Be(0);
        builder.UI.Drawing.Should().BeNull();
    }

    [Fact]
    public void ThePipelinesAreMadeAsTheFirstLayerComesEvenHiddenAndNotBefore()
    {
        using UIPassTestsBuilder builder = new UIPassTestsBuilder();
        builder.Build();
        builder.Run(2);
        bool before = builder.UI.IsWarm;
        View view = builder.Show(HalfWhite, new EmptyModel());
        view.IsVisible = false;

        builder.Run(1);

        before.Should().BeFalse("a game with no interface does not wait for its pipelines");
        builder.UI.IsWarm.Should().BeTrue("they are made while the game loads, not as the layer first shows");
        builder.UI.Statistics.Drawn.Should().Be(0);
    }
}
