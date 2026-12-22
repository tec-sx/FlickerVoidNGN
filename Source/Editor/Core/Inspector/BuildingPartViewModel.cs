using System.ComponentModel;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A wall, opening, room or pillar named by its authored identity, never by its list index.</summary>
public sealed class BuildingPartViewModel : ObservableObject
{
    private readonly string _identity;
    private readonly TextFieldViewModel? _name;

    internal BuildingPartViewModel(JsonFieldValue item, FindContentFiles files, List<FieldViewModel> fields)
    {
        JsonObject? row = item.Get() as JsonObject;
        _identity = "";
        if (row?["id"] is not null)
        {
            _identity = "#" + row["id"]!.ToJsonString();
        }

        if (row?["from"] is not null && row["to"] is not null)
        {
            _identity += "   ·   #" + row["from"] + " → #" + row["to"];
        }
        else if (row?["wall"] is not null)
        {
            _identity += "   ·   Wall #" + row["wall"];
        }

        List<FieldViewModel> shown = new List<FieldViewModel>();
        foreach (JsonFieldValue child in item.GetChildren())
        {
            if (child.Key == "id")
            {
                continue;
            }

            FieldViewModel field = BuildingViewModel.MakeField(child, files);
            if (child.Key == "name")
            {
                _name = field as TextFieldViewModel;
                field.PropertyChanged += NameChanged;
            }

            fields.Add(field);
            shown.Add(field);
        }

        Fields = shown;
    }

    public string Name
    {
        get
        {
            if (_name is not null && !string.IsNullOrWhiteSpace(_name.Value))
            {
                return (_identity + " " + _name.Value).TrimStart();
            }

            return _identity.Length > 0 ? _identity : "Unnamed";
        }
    }

    public IReadOnlyList<FieldViewModel> Fields { get; }

    private void NameChanged(object? sender, PropertyChangedEventArgs change)
    {
        OnPropertyChanged(nameof(Name));
    }
}
