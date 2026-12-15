using System;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Tests.Menus;

/// <summary>Settings rows over a game's variables, named Vertical sync whatever they set.</summary>
public sealed class SettingRowTestsBuilder : IDisposable
{
    public enum WindowModeType
    {
        Window,
        Borderless,
        FullScreen,
    }

    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public SettingRowTestsBuilder()
    {
        Game.Build();
    }

    public ConfigVariable Add(ConfigVariable variable)
    {
        Game.Game.Engine.Configuration.Add(variable);
        return variable;
    }

    public SettingRow Row(ConfigVariable variable)
    {
        LocalizedText name = new LocalizedText("Setting.Vsync", "Vertical sync", null);
        LocalizedText about = new LocalizedText("Setting.Vsync.About", "Waits for the screen to draw each frame", null);
        return new SettingRow(variable, name, about, Game.Game.Texts);
    }

    public void Dispose()
    {
        Game.Dispose();
    }
}
