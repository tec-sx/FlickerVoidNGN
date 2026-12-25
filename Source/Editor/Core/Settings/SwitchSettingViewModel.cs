
using Straylight.Engine.Services.Configuration;

namespace Straylight.Editor.Core.Settings;

/// <summary>A boolean setting, shown as a check box.</summary>
public sealed class SwitchSettingViewModel(ConfigVariable variable, Action saved) : SettingViewModel(variable, saved)
{
    public bool IsOn
    {
        get => Variable.Text == "true";
        set => Set(value ? "true" : "false");
    }
}
