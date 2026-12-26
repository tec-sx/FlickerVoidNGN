using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Settings;

/// <summary>A group of a settings part's rows under its title, such as DISPLAY.</summary>
public sealed partial class SettingGroup : ViewModel
{
    public SettingGroup(LocalizedText title, SettingLine[] lines)
    {
        Title = title;
        Lines = lines;
    }

    public LocalizedText Title { get; }

    public SettingLine[] Lines { get; }
}
