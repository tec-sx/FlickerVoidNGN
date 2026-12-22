using System.Numerics;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.Input.Tests;

public sealed class InputNamesTests
{
    [Fact]
    public void EveryKeyHasANameThatReadsBackAsTheKey()
    {
        int named = 0;
        for (int code = 1; code < 256; code++)
        {
            string? name = InputNames.GetName((Key)code);
            if (name is null)
            {
                continue;
            }

            Key read;
            InputNames.TryParseKey(name, out read).Should().BeTrue(name);
            read.Should().Be((Key)code);
            named++;
        }

        named.Should().Be(119, "every key the Engine numbers");
        InputNames.GetName(Key.ShiftLeft).Should().Be("ShiftLeft");
        InputNames.GetName(Key.Number1).Should().Be("Number1");
        InputNames.TryParseKey("Hyper", out Key _).Should().BeFalse();
    }

    [Fact]
    public void ButtonsAxesAndSticksReadBackByTheirNames()
    {
        InputNames.TryParseMouseButton("Middle", out MouseButton button).Should().BeTrue();
        button.Should().Be(MouseButton.Middle);
        InputNames.TryParseGamepadButton("DPadLeft", out GamepadButton pad).Should().BeTrue();
        pad.Should().Be(GamepadButton.DPadLeft);
        InputNames.TryParseGamepadAxis("LeftTrigger", out GamepadAxis axis).Should().BeTrue();
        axis.Should().Be(GamepadAxis.LeftTrigger);
        InputNames.TryParseGamepadStick("Right", out GamepadStickType stick).Should().BeTrue();
        stick.Should().Be(GamepadStickType.Right);
        InputNames.GetName(GamepadButton.RightShoulder).Should().Be("RightShoulder");
        InputNames.GetName(MouseButton.Forward).Should().Be("Forward");
    }

    [Fact]
    public void NamesInputsAsThePlayerReadsThem()
    {
        Shown(InputBinding.OfKey(Key.Escape)).Should().Be("Esc");
        Shown(InputBinding.OfKey(Key.Number1)).Should().Be("1");
        Shown(InputBinding.OfKey(Key.Keypad5)).Should().Be("Num 5");
        Shown(InputBinding.OfKey(Key.ShiftLeft)).Should().Be("Shift");
        Shown(InputBinding.OfKey(Key.Q)).Should().Be("Q");
        Shown(InputBinding.OfMouseButton(MouseButton.Left)).Should().Be("Mouse left");
        Shown(InputBinding.OfGamepadButton(GamepadButton.South)).Should().Be("A");
        Shown(InputBinding.OfGamepadAxis(GamepadAxis.RightTrigger, Vector2.UnitX)).Should().Be("RT");
        Shown(InputBinding.OfGamepadStick(GamepadStickType.Left, Vector2.One)).Should().Be("Left stick");
        Shown(InputBinding.OfMouseMovement(Vector2.One)).Should().Be("Mouse");
        Shown(InputBinding.OfScroll(Vector2.UnitX)).Should().Be("Mouse wheel");
        InputNames.GetText(InputBinding.OfKey(Key.Escape)).Key.Should().Be("Key.Escape");
        InputNames.GetText(InputBinding.OfGamepadButton(GamepadButton.South)).Key.Should().Be("Pad.South");
    }

    [Fact]
    public void DeclaresEveryNameAsAKeyedTextOnce()
    {
        List<string> keys = new List<string>();
        foreach (LocalizedText text in InputNames.All)
        {
            keys.Add(text.Key);
            text.Text.Should().NotBeEmpty(text.Key);
            text.Note.Should().NotBeNull();
        }

        keys.Should().OnlyHaveUniqueItems();
        keys.Should().Contain("Key.Escape").And.Contain("Mouse.Left").And.Contain("Pad.North").And.Contain("Pad.Stick.Right");
        keys.Count.Should().Be(119 + 5 + 2 + 15 + 6 + 2 + 12 + 11, "the last two for what PlayStation and Nintendo print otherwise");
    }

    private static string Shown(InputBinding binding)
    {
        return InputNames.GetText(binding).Text;
    }
}
