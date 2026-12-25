using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Materials;

/// <summary>A foldable group of the shader's own fields with a live count of local values.</summary>
public sealed partial class MaterialSectionViewModel : ObservableObject
{
    private int _overrides = -1;

    public MaterialSectionViewModel(string title, string icon, bool expanded)
    {
        Title = title;
        Icon = icon;
        IsExpanded = expanded;
    }

    public string Title { get; }

    public string Icon { get; }

    public List<MaterialParameterViewModel> Parameters { get; } = new List<MaterialParameterViewModel>();

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    public partial string Note { get; private set; } = string.Empty;

    public void RefreshCount()
    {
        int local = 0;
        int inherited = 0;
        foreach (MaterialParameterViewModel parameter in Parameters)
        {
            if (parameter.IsOverridden)
            {
                local++;
            }
            else if (parameter.Source != Assets.Materials.MaterialParameterValue.DefaultSource)
            {
                inherited++;
            }
        }

        if (_overrides == local)
        {
            return;
        }

        _overrides = local;
        int rest = Parameters.Count - local;
        string note = local.ToString(CultureInfo.InvariantCulture) + " overridden";
        if (rest > 0)
        {
            string source = "kept";
            if (inherited == rest)
            {
                source = "inherited";
            }
            else if (inherited == 0)
            {
                source = rest == 1 ? "default" : "defaults";
            }

            note += " · " + rest.ToString(CultureInfo.InvariantCulture) + " " + source;
        }

        Note = note;
    }
}
