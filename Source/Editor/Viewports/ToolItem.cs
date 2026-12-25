using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Straylight.Editor.Viewports;

/// <summary>One tool of the <see cref="ToolRailViewModel"/>: a name, an icon, a key and what it does, lit while it is the tool in hand.</summary>
public sealed partial class ToolItem : ObservableObject
{
    public ToolItem(string name, string? key, string icon, Action run, bool isActive)
    {
        Name = name;
        Key = key;
        Icon = icon;
        Command = new RelayCommand(run);
        IsActive = isActive;
    }

    public string Name { get; }

    /// <summary>What it does, a line under the name in the tooltip; empty for none.</summary>
    public string Detail { get; set; } = string.Empty;

    /// <summary>The key that chooses the tool, as the tooltip shows it; null for none.</summary>
    public string? Key { get; }

    /// <summary>The icon's name in <see cref="LucideIcons"/>.</summary>
    public string Icon { get; }

    public IRelayCommand Command { get; }

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    /// <summary>False while another tool waits for Apply or Cancel.</summary>
    [ObservableProperty]
    public partial bool IsEnabled { get; set; } = true;

    public string Tip
    {
        get
        {
            string tip = Name;
            if (Key is not null)
            {
                tip = tip + " (" + Key + ")";
            }

            if (Detail.Length > 0)
            {
                tip = tip + "\n" + Detail;
            }

            return tip;
        }
    }
}
