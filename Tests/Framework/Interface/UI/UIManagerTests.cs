using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework.Rules;

namespace Straylight.Framework.UI.Tests;

/// <summary>The interface is laid out for its size and scaled to the screen, and takes the pointer from the game where it should.</summary>
public sealed class UIManagerTests
{
    [Fact]
    public void TheScaleFitsTheLayoutToTheScreen()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();

        builder.Frame();

        builder.UI.Screen.Size.Should().Be(new Vector2(1920, 1080));
        builder.UI.Screen.Scale.Should().BeApproximately(1280f / 1920f, 0.0001f);
    }

    [Fact]
    public void ThePlayersSizeScalesTheInterface()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        Game game = builder.Build();
        ConfigVariable size = game.Engine.Configuration.FindVariable(UIManager.SizeVariable)!;

        size.Set(1.5f);
        builder.Frame();

        builder.UI.Screen.Scale.Should().BeApproximately(1, 0.0001f);
    }

    [Fact]
    public void AnotherLayoutSizeScalesTheInterfaceToIt()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();

        builder.UI.LayoutSize = new Vector2(640, 480);
        builder.Frame();

        builder.UI.Screen.Scale.Should().BeApproximately(1.5f, 0.0001f);
    }

    [Fact]
    public void ThePointerOverAViewKeepsTheMouseFromTheGame()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        Game game = builder.Build();
        builder.Show(new RingModel());
        builder.Frame();
        Tag use = builder.Tag("Input.Use");

        builder.Point(50, 50);
        builder.Press(MouseButton.Left);
        builder.Frame();
        bool overView = game.Input!.WasPressed(use);
        bool over = builder.UI.IsPointerOver;
        builder.Release(MouseButton.Left);
        builder.Frame();
        builder.Point(900, 600);
        builder.Press(MouseButton.Left);
        builder.Frame();

        over.Should().BeTrue();
        overView.Should().BeFalse();
        builder.UI.IsPointerOver.Should().BeFalse();
        game.Input.WasPressed(use).Should().BeTrue();
    }

    [Fact]
    public void AClickOnAButtonRunsItsMethod()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        RingModel model = new RingModel();
        builder.Show(model);
        builder.Frame();

        builder.Click(100, 50);

        model.Rings.Should().Be(1);
    }

    [Fact]
    public void AClickHappensWhereThePointerWasThenNotWhereTheFrameLeftIt()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        RingModel model = new RingModel();
        builder.Show(model);
        builder.Frame();

        builder.Point(100, 50);
        builder.Press(MouseButton.Left);
        builder.Release(MouseButton.Left);
        builder.Point(900, 600);
        builder.Frame();

        model.Rings.Should().Be(1);
        builder.UI.IsPointerOver.Should().BeFalse();
    }

    [Fact]
    public void LosingTheWindowsFocusLetsGoOfAButtonWithoutPressingIt()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        RingModel model = new RingModel();
        builder.Show(model);
        builder.Frame();
        builder.Point(100, 50);
        builder.Press(MouseButton.Left);
        builder.Frame();

        builder.LoseFocus();
        builder.Frame();
        int atTheLoss = model.Rings;
        builder.Click(100, 50);

        atTheLoss.Should().Be(0);
        model.Rings.Should().Be(1);
    }

    [Fact]
    public void WhatAModelThrowsAndWhatNoViewShowsIsLoggedOnce()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.ExpectingProblems();
        builder.Build();
        builder.Show(new RingModel { Throws = true });
        builder.Show(new UnseenModel());
        builder.Frame();

        builder.Click(100, 50);
        builder.Click(100, 50);

        string[] warnings = builder.Warnings().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        warnings.Count(static line => line.Contains("The bell cracked.")).Should().Be(1);
        warnings.Count(static line => line.Contains("No view is made for") && line.Contains("UnseenModel")).Should().Be(1);
        builder.UI.Statistics.Problems.Should().Be(2);
    }

    [Fact]
    public void TheFrameTimesTheInterface()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        Game game = builder.Build();

        builder.Frame();

        bool found = false;
        for (int i = 0; i < game.Frame.Profile.Count; i++)
        {
            if (game.Frame.Profile.GetName(i) == "UI")
            {
                found = true;
            }
        }

        found.Should().BeTrue();
    }

    [Fact]
    public void AGameWithoutAnInterfaceHasNoUI()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.WithoutInterface();

        Game game = builder.Build();

        game.UI.Should().BeNull();
    }
}

/// <summary>A model no view is made for.</summary>
public sealed partial class UnseenModel : Straylight.Framework.Elements.Models.ViewModel
{
}
