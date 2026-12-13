using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>Adds the interface's settings to a game, before its settings are read, so a game's view can follow them.</summary>
public static class UiGameExtensions
{
    /// <summary>Registers the interface's size in the console and as a service.</summary>
    public static UiSettings AddUiSettings(this Game game)
    {
        UiSettings settings = new();
        settings.Register(game.DebugConsole);
        game.Services.AddService(settings);
        return settings;
    }
}
