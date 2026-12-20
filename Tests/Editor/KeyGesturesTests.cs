using Avalonia.Input;

namespace Straylight.Editor.Tests;

public sealed class KeyGesturesTests
{
    [Fact]
    public void ReadsEscapeAsTheBindingsNameIt()
    {
        KeyGesture escape = KeyGesturesTestsBuilder.Read("Esc");

        escape.Key.Should().Be(Key.Escape);
    }

    [Fact]
    public void ReadsADigitWithItsModifier()
    {
        KeyGesture one = KeyGesturesTestsBuilder.Read("Ctrl+1");

        one.Key.Should().Be(Key.D1);
        one.KeyModifiers.Should().Be(KeyModifiers.Control);
    }

    [Fact]
    public void ReadsOtherKeysAsAvaloniaNamesThem()
    {
        KeyGesture add = KeyGesturesTestsBuilder.Read("Shift+A");

        add.Key.Should().Be(Key.A);
        add.KeyModifiers.Should().Be(KeyModifiers.Shift);
    }

    [Fact]
    public void ReadsTheNumberPadsKeysAndSeveralModifiers()
    {
        KeyGesture zero = KeyGesturesTestsBuilder.Read("Numpad 0");
        KeyGesture period = KeyGesturesTestsBuilder.Read("Numpad .");
        KeyGesture reveal = KeyGesturesTestsBuilder.Read("Shift+Alt+H");

        zero.Key.Should().Be(Key.NumPad0);
        period.Key.Should().Be(Key.Decimal);
        reveal.KeyModifiers.Should().Be(KeyModifiers.Shift | KeyModifiers.Alt);
    }
}
