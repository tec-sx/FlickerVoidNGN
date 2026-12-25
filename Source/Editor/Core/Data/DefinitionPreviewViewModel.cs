using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Data;

/// <summary>
/// The definition open in the Data tab as the player reads it, and what it does to the numbers of the one it is tried on, worked out
/// again after each edit.
/// </summary>
public sealed partial class DefinitionPreviewViewModel : ObservableObject
{
    private readonly DefinitionLibrary _library;
    private readonly Definition _definition;
    private readonly List<Definition> _standIns = new List<Definition>();
    private readonly List<PreviewLine> _lines = new List<PreviewLine>();

    public DefinitionPreviewViewModel(DefinitionLibrary library, Definition definition, string kind, string standIn)
    {
        _library = library;
        _definition = definition;
        Kind = DisplayNames.FromIdentifier(kind);
        string standInKind = definition.GetStandInKind();
        library.FindAll(standInKind, _standIns);
        List<string> names = new List<string>();
        for (int i = 0; i < _standIns.Count; i++)
        {
            string name = _standIns[i].Name.Text;
            if (name.Length == 0)
            {
                name = "Sheet " + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            names.Add(name);
        }

        StandIns = names;
        StandIn = standIn;
        if (!names.Contains(standIn) && names.Count > 0)
        {
            StandIn = names[0];
        }

        Refresh();
    }

    public string Kind { get; }

    /// <summary>Opens the table of every definition of its kind.</summary>
    public Action? Compare { get; init; }

    /// <summary>Who it can be tried on, by name; none for a definition that changes no numbers.</summary>
    public IReadOnlyList<string> StandIns { get; }

    public bool HasStandIns
    {
        get
        {
            return StandIns.Count > 0;
        }
    }

    [ObservableProperty]
    public partial string StandIn { get; set; }

    [ObservableProperty]
    public partial string Name { get; private set; } = "";

    [ObservableProperty]
    public partial string Description { get; private set; } = "";

    [ObservableProperty]
    public partial bool ChangesNothing { get; private set; }

    public ObservableCollection<PreviewRowViewModel> Rows { get; } = new ObservableCollection<PreviewRowViewModel>();

    /// <summary>Reads the definition again, after an edit of it.</summary>
    public void Refresh()
    {
        Name = _definition.Name.Text;
        Description = _definition.Description.Text;
        Rows.Clear();
        int at = -1;
        for (int i = 0; i < StandIns.Count; i++)
        {
            if (StandIns[i] == StandIn)
            {
                at = i;
                break;
            }
        }

        if (at < 0)
        {
            return;
        }

        _lines.Clear();
        _definition.Preview(_library, _standIns[at], _lines);
        for (int i = 0; i < _lines.Count; i++)
        {
            PreviewRowViewModel row = new PreviewRowViewModel(_lines[i]);
            Rows.Add(row);
        }

        ChangesNothing = Rows.Count == 0;
    }

    [RelayCommand]
    private void CompareAll()
    {
        if (Compare is not null)
        {
            Compare();
        }
    }

    partial void OnStandInChanged(string value)
    {
        Refresh();
    }
}
