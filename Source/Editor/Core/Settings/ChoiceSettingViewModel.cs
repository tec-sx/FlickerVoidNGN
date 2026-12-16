
using Straylight.Engine.Services.Configuration;

namespace Straylight.Editor.Core.Settings;

/// <summary>A setting with named values, such as an enum's, shown as a list to pick from.</summary>
public sealed class ChoiceSettingViewModel(ConfigVariable variable, Action saved) : SettingViewModel(variable, saved)
{
    public IReadOnlyList<string> Choices => Variable.Choices;

    public string Selected
    {
        get => Variable.Text;
        set => Set(value);
    }
}
