using Straylight.Engine.Input;
using Straylight.Framework.UI.Menus;
using Straylight.Framework.UI.Tests.Menus;

namespace Straylight.Framework.UI.Tests;

/// <summary>The keyboard is a field's while the player writes in it, and the game's again after.</summary>
public sealed class FieldKeysTests : IDisposable
{
    private readonly UIManagerTestsBuilder _builder = new UIManagerTestsBuilder();
    private readonly NameModel _model = new NameModel();

    [Fact]
    public void WhatIsTypedIsWrittenAndIsNoAction()
    {
        Begin();
        Type("Be", Key.E);

        _model.Name.Should().Be("Be");
        _builder.Game.Input!.IsDown(_builder.Tag("Input.Interact")).Should().BeFalse();
        _builder.Game.Input.KeyboardCaptured.Should().BeTrue();
    }

    [Fact]
    public void EnterKeepsItAndGivesTheKeyboardBack()
    {
        Begin();
        Type("Bread");
        Tap(Key.Enter);

        _model.Kept.Should().Be(1);
        _builder.UI.Screen.IsWriting.Should().BeFalse();
        Tap(Key.E);
        _builder.Game.Input!.KeyboardCaptured.Should().BeFalse();
        _model.Name.Should().Be("Bread");
    }

    [Fact]
    public void EscapeGivesItUpAndIsNotBackToo()
    {
        Begin();
        Type("Bread");

        _builder.Press(Key.Escape);
        _builder.Frame();

        _model.Name.Should().Be("Ale");
        _model.Kept.Should().Be(0);
        _builder.Game.Input!.WasPressed(_builder.Tag("Input.Back")).Should().BeFalse();
        _builder.Frame();
        _builder.Game.Input.WasPressed(_builder.Tag("Input.Back")).Should().BeFalse("it is still held");
        _builder.Release(Key.Escape);
        _builder.Frame();
        _builder.Press(Key.Escape);
        _builder.Frame();
        _builder.Game.Input.WasPressed(_builder.Tag("Input.Back")).Should().BeTrue();
    }

    [Fact]
    public void AKeyHeldGoesOn()
    {
        Begin();
        Type("Bread");
        _builder.Press(Key.Backspace);
        _builder.Frame();
        _builder.Press(Key.Backspace);
        _builder.Press(Key.Backspace);
        _builder.Frame();

        _model.Name.Should().Be("Br");
    }

    [Fact]
    public void TheEnterThatBeganItDoesNotEndItWhileItIsHeld()
    {
        _builder.Build();
        _builder.Show(_model);
        _builder.Frame();
        _builder.Press(Key.Enter);
        _builder.Frame();
        _builder.UI.Screen.Accept();
        _builder.Frame();

        _builder.Press(Key.Enter);
        _builder.Frame();

        _builder.UI.Screen.IsWriting.Should().BeTrue();
        _model.Kept.Should().Be(0);
    }

    [Fact]
    public void TheClipboardsKeysAreThoseTheLettersArePrintedOn()
    {
        Begin();
        _builder.Game.Engine.Input!.Events.NameKey(Key.Q, "A");
        _builder.Press(Key.ControlLeft);
        Tap(Key.Q);
        Tap(Key.X);
        _model.Name.Should().BeEmpty();
        Tap(Key.V);
        Tap(Key.V);

        _model.Name.Should().Be("AleAle");
        _builder.Press(Key.AltRight);
        Tap(Key.V);
        _model.Name.Should().Be("AleAle", "with Alt it writes a sign of its own");
    }

    [Fact]
    public void ShiftSelectsAndControlGoesByWords()
    {
        Begin();
        Type("Old ale");
        _builder.Press(Key.ControlLeft);
        _builder.Press(Key.ShiftLeft);
        Tap(Key.Left);
        _builder.UI.Screen.GetSelected().Should().Be("ale");
        Tap(Key.Home);
        _builder.UI.Screen.GetSelected().Should().Be("Old ale");
        _builder.Release(Key.ShiftLeft);
        Tap(Key.End);
        Tap(Key.Backspace);
        _model.Name.Should().Be("Old ");
        Tap(Key.Home);
        Tap(Key.Delete);
        _model.Name.Should().BeEmpty();
    }

    [Fact]
    public void AGamepadsBackLeavesTheFieldAndNotTheMenu()
    {
        using MenuStackTestsBuilder menus = new MenuStackTestsBuilder();
        MenuStack stack = menus.Build();
        UIManagerTestsBuilder game = menus.Game;
        game.Game.Engine.Input!.Events.ConnectGamepad(0, "Pad");
        MenuNode page = menus.Node("Page");
        Menu menu = new Menu(_model, new MenuNode(MenuStackTestsBuilder.Text("Names"), null, [page]));
        menu.InputContext = menus.MenuContext;
        stack.Open(menu);
        game.Frame();
        game.UI.Screen.Accept();
        game.UI.Screen.WriteText("Bread");

        game.Game.Engine.Input.Events.Add(InputEvent.GamepadButtonDown(0, GamepadButton.East));
        game.Frame();

        _model.Name.Should().Be("Ale");
        menu.IsOpen.Should().BeTrue();
        game.Game.Engine.Input.Events.Add(InputEvent.GamepadButtonUp(0, GamepadButton.East));
        game.Frame();
        game.Game.Engine.Input.Events.Add(InputEvent.GamepadButtonDown(0, GamepadButton.East));
        game.Frame();
        menu.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void APressElsewhereGivesTheKeyboardBack()
    {
        Begin();
        _builder.Click(900, 600);

        _builder.UI.Screen.IsWriting.Should().BeFalse();
        _builder.Game.Input!.KeyboardCaptured.Should().BeFalse();
    }

    public void Dispose() => _builder.Dispose();

    private void Begin()
    {
        _builder.Build();
        _builder.Show(_model);
        _builder.Frame();
        _builder.Click(100, 30);
        _builder.UI.Screen.IsWriting.Should().BeTrue();
        _builder.UI.Screen.SelectAll();
    }

    private void Type(string text, Key? key = null)
    {
        if (key != null)
        {
            _builder.Press(key.Value);
        }

        foreach (char letter in text)
        {
            _builder.Game.Engine.Input!.Events.Add(InputEvent.TextTyped(letter));
        }

        _builder.Frame();
    }

    private void Tap(Key key)
    {
        _builder.Tap(key);
        _builder.Frame();
    }
}
