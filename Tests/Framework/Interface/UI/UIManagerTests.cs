using System.Numerics;
using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework.Interface.UI.Views;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.UI.Tests;

/// <summary>The interface is laid out for its size and scaled to the screen, and takes the pointer and the keys from the game where it should.</summary>
public sealed class UIManagerTests
{
    private const string Block = "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">"
        + "<Border Width=\"300\" Height=\"300\" Background=\"White\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" /></Grid>";

    private const string PressButton = "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">"
        + "<Button Width=\"300\" Height=\"150\" Content=\"Ring\" Command=\"{Binding Press}\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" /></Grid>";

    private const string HandBlock = "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">"
        + "<Border Width=\"200\" Height=\"200\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" Background=\"Black\" Cursor=\"Hand\" /></Grid>";

    private const string Typing = "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">"
        + "<TextBox x:Name=\"Name\" Width=\"300\" Height=\"60\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\" /></Grid>";

    [Fact]
    public void TheScaleFitsTheLayoutToTheScreen()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();

        builder.Frame();

        builder.UI.Width.Should().Be(1280);
        builder.UI.Height.Should().Be(720);
        builder.UI.Scale.Should().BeApproximately(1280f / 1920f, 0.0001f);
    }

    [Fact]
    public void ThePlayersSizeScalesTheInterface()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        Game game = builder.Build();
        ConfigVariable size = game.Engine.Configuration.FindVariable(UIManager.SizeVariable)!;

        size.Set(1.5f);
        builder.Frame();

        builder.UI.Scale.Should().BeApproximately(1, 0.0001f);
    }

    [Fact]
    public void AnotherLayoutSizeScalesTheInterfaceToIt()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();

        builder.UI.LayoutSize = new Vector2(640, 480);
        builder.Frame();

        builder.UI.Scale.Should().BeApproximately(1.5f, 0.0001f);
    }

    [Fact]
    public void ThePointerOverAViewKeepsTheMouseFromTheGame()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        Game game = builder.Build();
        builder.Show(Block, new EmptyModel(), 0);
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
    public void AClickOnAButtonRunsItsCommand()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        CommandModel model = new CommandModel();
        builder.Show(PressButton, model, 0);
        builder.Frame();

        builder.Click(100, 50);

        model.Press.Runs.Should().Be(1);
    }

    [Fact]
    public void ATextBoxInFocusTakesTheKeysAndTheTypedText()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        Game game = builder.Build();
        View view = builder.Show(Typing, new EmptyModel(), 0);
        builder.Frame();
        Tag interact = builder.Tag("Input.Interact");
        builder.Click(100, 20);

        builder.Press(Key.E);
        builder.Type("Eli");
        builder.Frame();

        builder.UI.CapturesKeyboard.Should().BeTrue();
        game.Input!.KeyboardCaptured.Should().BeTrue();
        game.Input.WasPressed(interact).Should().BeFalse();
        UIManagerTestsBuilder.Find<Noesis.TextBox>(view, "Name").Text.Should().Be("Eli");
    }

    [Fact]
    public void ATextBoxGetsTheFramesKeysAndTextInTheOrderTheyWereTyped()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        View view = builder.Show(Typing, new EmptyModel(), 0);
        builder.Frame();
        builder.Click(100, 20);

        builder.Type("xyz");
        builder.Tap(Key.Backspace);
        builder.Type("ab");
        builder.Tap(Key.Left);
        builder.Type("c");
        builder.Frame();

        UIManagerTestsBuilder.Find<Noesis.TextBox>(view, "Name").Text.Should().Be("xyacb");
    }

    [Fact]
    public void AKeyHeldInATextBoxRepeats()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        View view = builder.Show(Typing, new EmptyModel(), 0);
        builder.Frame();
        builder.Click(100, 20);
        builder.Type("Straylight");
        builder.Frame();

        builder.Press(Key.Backspace);
        builder.Frame();
        builder.Press(Key.Backspace);
        builder.Press(Key.Backspace);
        builder.Frame();

        UIManagerTestsBuilder.Find<Noesis.TextBox>(view, "Name").Text.Should().Be("Strayli");
    }

    [Fact]
    public void ACharacterPastTheFirst65536ArrivesWhole()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        View view = builder.Show(Typing, new EmptyModel(), 0);
        builder.Frame();
        builder.Click(100, 20);

        builder.Type("a\U0001F600b");
        builder.Frame();

        UIManagerTestsBuilder.Find<Noesis.TextBox>(view, "Name").Text.Should().Be("a\U0001F600b");
    }

    [Fact]
    public void ASecondClickSoonAfterReachesAControlAsADoubleClick()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        View view = builder.Show(Typing, new EmptyModel(), 0);
        List<int> clicks = new List<int>();
        UIManagerTestsBuilder.Find<Noesis.TextBox>(view, "Name").PreviewMouseDown += (_, pressed) => clicks.Add(pressed.ClickCount);
        builder.Frame();

        builder.Click(100, 20);
        builder.DoubleClick(100, 20);

        clicks.Should().Equal(1, 2);
    }

    [Fact]
    public void TextIsCopiedAndPastedWithTheKeys()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        View view = builder.Show(Typing, new EmptyModel(), 0);
        builder.Frame();
        builder.Click(100, 20);

        builder.Type("fox");
        builder.Press(Key.ControlLeft);
        builder.Tap(Key.A);
        builder.Tap(Key.C);
        builder.Tap(Key.V);
        builder.Tap(Key.V);
        builder.Release(Key.ControlLeft);
        builder.Frame();

        UIManagerTestsBuilder.Find<Noesis.TextBox>(view, "Name").Text.Should().Be("foxfox", "the first takes the place of what was selected");
    }

    [Fact]
    public void ThePointerLooksAsTheControlUnderItAsksAndAsTheGameAsksElsewhere()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        Game game = builder.Build();
        builder.Show(HandBlock, new EmptyModel(), 0);
        builder.Frame();
        game.Input!.Pointer.Shape = CursorShape.Cross;

        builder.Point(900, 600);
        builder.Frame();
        CursorShape overTheWorld = game.Input.Cursor;
        builder.Point(50, 50);
        builder.Frame();
        CursorShape overTheControl = game.Input.Cursor;
        builder.Point(900, 600);
        builder.Frame();
        CursorShape back = game.Input.Cursor;

        overTheWorld.Should().Be(CursorShape.Cross);
        overTheControl.Should().Be(CursorShape.Hand);
        back.Should().Be(CursorShape.Cross);
    }

    [Fact]
    public void AClickHappensWhereThePointerWasThenNotWhereTheFrameLeftIt()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        CommandModel model = new CommandModel();
        builder.Show(PressButton, model, 0);
        builder.Frame();

        builder.Point(100, 50);
        builder.Press(MouseButton.Left);
        builder.Release(MouseButton.Left);
        builder.Point(900, 600);
        builder.Frame();

        model.Press.Runs.Should().Be(1);
        builder.UI.IsPointerOver.Should().BeFalse();
    }

    [Fact]
    public void LosingTheWindowsFocusLetsGoOfAButtonWithoutPressingIt()
    {
        using UIManagerTestsBuilder builder = new UIManagerTestsBuilder();
        builder.Build();
        CommandModel model = new CommandModel();
        builder.Show(PressButton, model, 0);
        builder.Frame();
        builder.Point(100, 50);
        builder.Press(MouseButton.Left);
        builder.Frame();

        builder.LoseFocus();
        builder.Frame();
        int atTheLoss = model.Press.Runs;
        builder.Click(100, 50);

        atTheLoss.Should().Be(0);
        model.Press.Runs.Should().Be(1);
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
