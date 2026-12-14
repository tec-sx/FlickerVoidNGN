using FlickerVoid.EngineLegacy.Platform.Windowing;
using FlickerVoid.EngineLegacy.Runtime.Debugging;

namespace FlickerVoid.EngineLegacy.Platform.Tests.Windowing;

/// <summary>
/// Builds the window's settings for a window opened at 1280 by 720, registered in a console, beside a window that only records how it
/// was asked to show.
/// </summary>
internal sealed class WindowSettingsTestsBuilder
{
    public IGameWindow Window { get; } = Substitute.For<IGameWindow>();

    public DebugConsole Console { get; } = new();

    public WindowSettings Build()
    {
        WindowSettings settings = new(new WindowSize(1280, 720));
        settings.Register(Console);
        return settings;
    }
}
