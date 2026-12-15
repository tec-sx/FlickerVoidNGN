using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.Input.Tests;

public sealed class KeyHintsTests : IDisposable
{
    private readonly ActionManagerTestsBuilder _builder = new ActionManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void NamesTheKeyOfAnActionForTheDeviceLastUsed()
    {
        _builder.Build();
        KeyHints hints = _builder.Input.Hints;

        hints.Get(_builder.Tag("Input.Back")).Should().Be("Esc");
        hints.Get(_builder.Tag("Input.Use")).Should().Be("Mouse left");
        _builder.Press(GamepadButton.East);
        _builder.Frame();

        hints.Get(_builder.Tag("Input.Back")).Should().Be("B");
        hints.Get(_builder.Tag("Input.Interact")).Should().Be("E", "an action with no pad binding shows its key");
        hints.Get(_builder.Tag("Input.Move")).Should().Be("Left stick");
        hints.Get(_builder.Game.Tags.Declare("Input.Other")).Should().BeEmpty();
    }

    [Fact]
    public void ChangesItsVersionWhenTheDeviceTheBindingsOrTheLanguageChange()
    {
        _builder.Build();
        KeyHints hints = _builder.Input.Hints;
        int first = hints.Version;

        _builder.Press(GamepadButton.East);
        _builder.Frame();
        int byDevice = hints.Version;
        _builder.Input.Bindings.Bind(_builder.Tag("Input.Back"), Vector2.UnitX, InputBinding.OfGamepadButton(GamepadButton.North));
        int byBinding = hints.Version;
        Dictionary<string, string> polish = new Dictionary<string, string>();
        polish.Add("Pad.North", "Y (pl)");
        _builder.Game.Texts.Add(new StringTable("pl", polish));
        _builder.Game.Engine.Configuration.FindVariable(TextManager.CultureVariable)!.Set("pl");
        int byLanguage = hints.Version;

        byDevice.Should().BeGreaterThan(first);
        byBinding.Should().BeGreaterThan(byDevice);
        byLanguage.Should().BeGreaterThan(byBinding);
        hints.Get(_builder.Tag("Input.Back")).Should().Be("Y (pl)");
        _builder.Frame();
        hints.Version.Should().Be(byLanguage, "nothing changed since");
    }
}
