using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Assets.Data;

/// <summary>A column of the table of a kind: its field's name, its place in a row and whether the rows are sorted by it.</summary>
public sealed partial class DefinitionColumn : ObservableObject
{
    public DefinitionColumn(string label, int index)
    {
        Label = label;
        Index = index;
    }

    public string Label { get; }

    /// <summary>Its cell in each row; -1 for the names.</summary>
    public int Index { get; internal set; }

    /// <summary>Whether its cells hold values, which can be copied from row to row; the names can't.</summary>
    public bool HasValues
    {
        get
        {
            return Index >= 0;
        }
    }

    [ObservableProperty]
    public partial bool IsRising { get; set; }

    [ObservableProperty]
    public partial bool IsFalling { get; set; }
}
