using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

using Silk.NET.Input;

namespace FlickerVoid.EngineLegacy.Platform.Tests.Input;

public sealed class KeyNamesTests
{
    [Fact]
    public void NamesKeysAsThePlayerReadsThem()
    {
        KeyNames.Of(Key.Escape).Text.Should().Be("Esc");
        KeyNames.Of(Key.W).Text.Should().Be("W");
        KeyNames.Of(Key.Number1).Text.Should().Be("1");
        KeyNames.Of(Key.F5).Text.Should().Be("F5");
        KeyNames.Of(MouseButton.Left).Text.Should().Be("Mouse left");
    }

    [Fact]
    public void KeysEachNameAndDeclaresThemAll()
    {
        LocalizedText escape = KeyNames.Of(Key.Escape);

        escape.Key.Should().Be("Key.Escape");
        KeyNames.All.Should().Contain(escape);
        KeyNames.All.Select(text => text.Key).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void NamesABindingsKeyOrButtonAndNotTheMousesMovement()
    {
        InputBinding key = new() { Key = Key.Q };
        InputBinding button = new() { Button = MouseButton.Right };
        InputBinding movement = new() { MouseMovement = true };

        KeyNames.Of(key)!.Text.Should().Be("Q");
        KeyNames.Of(button)!.Text.Should().Be("Mouse right");
        KeyNames.Of(movement).Should().BeNull();
    }

    [Fact]
    public void AreDeclaredToTheLocalizerWithInput()
    {
        using Game game = new(NullLoggerFactory.Instance);

        game.AddInput();

        game.Localization.Declared.Should().Contain(KeyNames.Of(Key.Escape));
    }
}
