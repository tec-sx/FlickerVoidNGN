using System.Collections.ObjectModel;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Data;
using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Editor.Assets.Data;

/// <summary>
/// A definition in the table of its kind: its file, its name, a cell for each number its lines give (what a modifier changes) and one
/// for each plain value, each edit held unsaved in its own file.
/// </summary>
public sealed partial class DefinitionRowViewModel : ObservableObject
{
    private const string IdProperty = "id";

    private readonly DefinitionTableViewModel _table;
    private readonly DataDocument _document;
    private readonly ObservableCollection<DefinitionCell> _cells = new ObservableCollection<DefinitionCell>();

    public DefinitionRowViewModel(DefinitionTableViewModel table, string path, DataDocument document, FindContentFiles files)
    {
        _table = table;
        _document = document;
        Path = path;
        Definition definition = (Definition)document.Asset;
        Name = definition.Name.Text;
        if (Name.Length == 0)
        {
            Name = System.IO.Path.GetFileNameWithoutExtension(path);
        }

        foreach (JsonPropertyInfo info in document.TypeInfo.Properties)
        {
            if (info.Get is null || info.Name == IdProperty || info.PropertyType == typeof(LocalizedText))
            {
                continue;
            }

            ObjectProperty property = new ObjectProperty(definition, info, HandleEdited);
            FieldViewModel field = FieldFactory.Create(property, files);
            if (IsPlain(field))
            {
                DefinitionCell cell = new DefinitionCell(property, field);
                _cells.Add(cell);
            }
        }
    }

    public string Path { get; }

    public string Name { get; }

    public IReadOnlyList<DefinitionCell> Cells
    {
        get
        {
            return _cells;
        }
    }

    /// <summary>Whether an edit in another chosen row is made here too.</summary>
    [ObservableProperty]
    public partial bool IsChosen { get; set; }

    /// <summary>The list of its kind that gives other definitions numbers; null for none.</summary>
    internal LineShape? FindLines()
    {
        return LineShape.Find(_document.TypeInfo);
    }

    /// <summary>Adds what its lines name to the ids, for a column each.</summary>
    internal void AddNamed(LineShape shape, List<Tag> into)
    {
        LineValue.AddNamed(_document.Asset, shape, into);
    }

    /// <summary>Puts the cell of what its lines give the id at the place.</summary>
    internal void InsertLine(int at, LineShape shape, Tag id, string label)
    {
        LineValue value = new LineValue(_document.Asset, shape, id, label, HandleEdited);
        FieldViewModel field = FieldFactory.Create(value);
        DefinitionCell cell = new DefinitionCell(value, field);
        _cells.Insert(at, cell);
    }

    partial void OnIsChosenChanged(bool value)
    {
        _table.FollowChosen();
    }

    private static bool IsPlain(FieldViewModel field)
    {
        return field is NumberFieldViewModel || field is RangedNumberFieldViewModel || field is BoolFieldViewModel || field is EnumFieldViewModel
            || field is ChoiceFieldViewModel || field is TextFieldViewModel;
    }

    private void HandleEdited()
    {
        _document.Hold();
        for (int i = 0; i < _cells.Count; i++)
        {
            if (_cells[i].Follow())
            {
                _table.Spread(this, i, _cells[i].Value);
            }
        }
    }
}
