using Avalonia.Input;

using Straylight.Editor.Viewports;

using EngineKey = Straylight.Engine.Managers.Input.Key;
using EngineButton = Straylight.Engine.Managers.Input.MouseButton;

namespace Straylight.Editor.Tests.Viewports;

public sealed class ViewportKeysTests
{
    [Fact]
    public void GivesTheGameTheKeyInTheSamePlaceOfTheKeyboard()
    {
        ViewportKeys.ToKey(PhysicalKey.A).Should().Be(EngineKey.A);
        ViewportKeys.ToKey(PhysicalKey.Z).Should().Be(EngineKey.Z);
        ViewportKeys.ToKey(PhysicalKey.Digit0).Should().Be(EngineKey.Number0);
        ViewportKeys.ToKey(PhysicalKey.Digit9).Should().Be(EngineKey.Number9);
        ViewportKeys.ToKey(PhysicalKey.F12).Should().Be(EngineKey.F12);
        ViewportKeys.ToKey(PhysicalKey.Escape).Should().Be(EngineKey.Escape);
        ViewportKeys.ToKey(PhysicalKey.ArrowUp).Should().Be(EngineKey.Up);
        ViewportKeys.ToKey(PhysicalKey.ShiftLeft).Should().Be(EngineKey.ShiftLeft);
        ViewportKeys.ToKey(PhysicalKey.None).Should().Be(EngineKey.Unknown);
    }

    [Fact]
    public void GivesTheGameTheMouseButtons()
    {
        ViewportKeys.ToButton(MouseButton.Left).Should().Be(EngineButton.Left);
        ViewportKeys.ToButton(MouseButton.Middle).Should().Be(EngineButton.Middle);
        ViewportKeys.ToButton(MouseButton.Right).Should().Be(EngineButton.Right);
    }
}
