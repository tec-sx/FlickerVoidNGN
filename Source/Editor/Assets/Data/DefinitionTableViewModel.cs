using System.Collections.ObjectModel;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Assets.Data;

/// <summary>
/// Every definition of a kind in the project as a table to compare, sort and change: a row each, a column for each definition their
/// lines give a number (each attribute the modifiers change), then one for each plain value of the kind. An edit in a chosen row is
/// made in every chosen row that is shown, and a value is copied from the first of them to the others.
/// </summary>
public sealed partial class DefinitionTableViewModel : ObservableObject
{
    private static readonly string[] Extensions = new string[] { DefinitionLibrary.Extension };

    private readonly List<DefinitionRowViewModel> _all = new List<DefinitionRowViewModel>();
    private readonly Action<string> _open;
    private DefinitionColumn _sorted;

    public DefinitionTableViewModel(UnsavedContent content, DefinitionLibrary definitions, TagRegistry tags, string kind, Action<string> open)
    {
        _open = open;
        Title = DisplayNames.FromIdentifier(kind);
        ContentFileFinder files = new ContentFileFinder(content);
        IReadOnlyList<string> paths = files.Find(Extensions, kind);
        for (int i = 0; i < paths.Count; i++)
        {
            try
            {
                DataDocument document = new DataDocument(content, definitions, paths[i]);
                DefinitionRowViewModel row = new DefinitionRowViewModel(this, paths[i], document, files.Find);
                _all.Add(row);
            }
            catch (InvalidDataException exception)
            {
                Problem = exception.Message;
            }
        }

        AddLines(definitions, tags);
        _sorted = new DefinitionColumn("Name", -1);
        List<DefinitionColumn> columns = new List<DefinitionColumn>();
        columns.Add(_sorted);
        for (int i = 0; _all.Count > 0 && i < _all[0].Cells.Count; i++)
        {
            DefinitionColumn column = new DefinitionColumn(_all[0].Cells[i].Field.Label, i);
            columns.Add(column);
        }

        Columns = columns;
        Sort(_sorted);
    }

    public string Title { get; }

    /// <summary>The names first, then a column for each value.</summary>
    public IReadOnlyList<DefinitionColumn> Columns { get; }

    /// <summary>The rows the search leaves, in the order of the column they are sorted by.</summary>
    public ObservableCollection<DefinitionRowViewModel> Rows { get; } = new ObservableCollection<DefinitionRowViewModel>();

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    /// <summary>Whether every row shown is chosen.</summary>
    [ObservableProperty]
    public partial bool ChoosesAll { get; set; }

    /// <summary>Whether two rows shown are chosen or more, so a value can be copied from one to others.</summary>
    [ObservableProperty]
    public partial bool HasSeveralChosen { get; private set; }

    /// <summary>The last file that could not be read, and why; null for none.</summary>
    public string? Problem { get; }

    /// <summary>Sorts by the column, the other way round when it is sorted by it already.</summary>
    [RelayCommand]
    private void Sort(DefinitionColumn column)
    {
        bool falling = column.IsRising;
        _sorted.IsRising = false;
        _sorted.IsFalling = false;
        _sorted = column;
        column.IsRising = !falling;
        column.IsFalling = falling;
        _all.Sort(Compare);
        ShowRows();
    }

    [RelayCommand]
    private void Open(DefinitionRowViewModel row)
    {
        _open(row.Path);
    }

    /// <summary>Gives the value of the first chosen row shown to the other chosen ones.</summary>
    [RelayCommand]
    private void CopyDown(DefinitionColumn column)
    {
        DefinitionCell? first = null;
        for (int i = 0; i < Rows.Count; i++)
        {
            if (!Rows[i].IsChosen)
            {
                continue;
            }

            DefinitionCell cell = Rows[i].Cells[column.Index];
            if (first is null)
            {
                first = cell;
            }
            else
            {
                cell.Take(first.Value);
            }
        }
    }

    internal void FollowChosen()
    {
        int chosen = 0;
        for (int i = 0; i < Rows.Count; i++)
        {
            if (Rows[i].IsChosen)
            {
                chosen++;
            }
        }

        HasSeveralChosen = chosen > 1;
    }

    /// <summary>Makes an edit of a chosen row in the other chosen rows shown.</summary>
    internal void Spread(DefinitionRowViewModel from, int column, object? value)
    {
        if (!from.IsChosen)
        {
            return;
        }

        for (int i = 0; i < Rows.Count; i++)
        {
            if (Rows[i] != from && Rows[i].IsChosen)
            {
                Rows[i].Cells[column].Take(value);
            }
        }
    }

    partial void OnSearchChanged(string value)
    {
        ShowRows();
    }

    partial void OnChoosesAllChanged(bool value)
    {
        for (int i = 0; i < Rows.Count; i++)
        {
            Rows[i].IsChosen = value;
        }
    }

    // A column for each definition the lines of any row name, by name.
    private void AddLines(DefinitionLibrary definitions, TagRegistry tags)
    {
        if (_all.Count == 0)
        {
            return;
        }

        LineShape? shape = _all[0].FindLines();
        if (shape is null)
        {
            return;
        }

        List<Tag> ids = new List<Tag>();
        for (int i = 0; i < _all.Count; i++)
        {
            _all[i].AddNamed(shape, ids);
        }

        for (int i = 0; i < ids.Count; i++)
        {
            string label = tags.GetName(ids[i]);
            Definition? named;
            if (definitions.TryGet(ids[i], out named) && named is not null && named.Name.Text.Length > 0)
            {
                label = named.Name.Text;
            }

            for (int r = 0; r < _all.Count; r++)
            {
                _all[r].InsertLine(i, shape, ids[i], label);
            }
        }
    }

    private void ShowRows()
    {
        Rows.Clear();
        string wanted = Search.Trim();
        for (int i = 0; i < _all.Count; i++)
        {
            DefinitionRowViewModel row = _all[i];
            if (row.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase) || row.Path.Contains(wanted, StringComparison.OrdinalIgnoreCase))
            {
                Rows.Add(row);
            }
        }

        FollowChosen();
    }

    // By the column, and by the name where that says nothing.
    private int Compare(DefinitionRowViewModel first, DefinitionRowViewModel second)
    {
        int order = 0;
        if (_sorted.Index >= 0)
        {
            order = first.Cells[_sorted.Index].CompareTo(second.Cells[_sorted.Index]);
        }

        if (order == 0)
        {
            order = string.Compare(first.Name, second.Name, StringComparison.OrdinalIgnoreCase);
        }

        if (_sorted.IsFalling)
        {
            return -order;
        }

        return order;
    }
}
