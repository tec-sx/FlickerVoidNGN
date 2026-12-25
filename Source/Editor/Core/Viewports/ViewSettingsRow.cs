using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Viewports;

/// <summary>A local label for a canonical mood field, searchable by either name.</summary>
public sealed partial class ViewSettingsRow : ObservableObject
{
    private readonly string _search;
    private bool _rgbFold;

    internal ViewSettingsRow(FieldViewModel field, string label, string path)
    {
        Field = field;
        Label = label;
        _search = path + " " + label + " " + field.Label;
        if (field is ColorFieldViewModel)
        {
            _search += " color colour RGB red green blue";
        }
    }

    public FieldViewModel Field { get; }
    public string Label { get; }

    [ObservableProperty]
    public partial bool IsVisible { get; internal set; } = true;

    [ObservableProperty]
    public partial bool IsRgbExpanded { get; set; }

    internal void Filter(string[] terms, bool wasFiltering, bool showChannels)
    {
        IsVisible = Matches(_search, terms);
        if (Field is ColorFieldViewModel)
        {
            if (!wasFiltering)
            {
                _rgbFold = IsRgbExpanded;
            }

            IsRgbExpanded = IsVisible && (_rgbFold || showChannels);
        }
    }

    internal void RestoreFold(ViewSettingsRow previous, bool wasFiltering)
    {
        IsRgbExpanded = wasFiltering ? previous._rgbFold : previous.IsRgbExpanded;
    }

    internal static bool Matches(string text, string[] terms)
    {
        foreach (string term in terms)
        {
            if (!text.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}
