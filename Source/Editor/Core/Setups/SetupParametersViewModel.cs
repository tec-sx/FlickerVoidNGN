using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;

namespace Straylight.Editor.Core.Setups;

/// <summary>
/// The setup's parameters in the Parameters dock (boards 10 and 13): added, renamed, removed, their sources and defaults set; while a
/// character plays live, their live values, which the dock can mock (<see cref="Mocked"/>), and the tags the character holds.
/// </summary>
public sealed partial class SetupParametersViewModel : ObservableObject
{
    private readonly PoseGraphFile _setup;
    private readonly Action _edited;

    public SetupParametersViewModel(PoseGraphFile setup, Action edited)
    {
        _setup = setup;
        _edited = edited;
        Reload();
    }

    public ObservableCollection<SetupParameterRow> Rows { get; } = [];

    /// <summary>The tags the live character holds, or the ones previewed.</summary>
    public ObservableCollection<string> Tags { get; } = [];

    /// <summary>The tags the dock holds on the live character on top of the game's.</summary>
    public ObservableCollection<string> MockedTags { get; } = [];

    /// <summary>Raised when a row's live value is mocked: its name and the value held.</summary>
    public event Action<string, float>? Mocked;

    /// <summary>Raised when a mocked row is let go: its name.</summary>
    public event Action<string>? Freed;

    /// <summary>Raised when the tags the dock holds change.</summary>
    public event Action<IReadOnlyList<string>>? TagsMocked;

    /// <summary>Adds a parameter named <c>Parameter</c>, or the first free name after it.</summary>
    public void Add()
    {
        string name = "Parameter";
        int number = 2;
        while (_setup.Parameters.ContainsKey(name))
        {
            name = $"Parameter {number}";
            number++;
        }

        SetupParameter parameter = new();
        _setup.Parameters[name] = parameter;
        Rows.Add(new SetupParameterRow(this, name, parameter));
        _edited();
    }

    public void Remove(SetupParameterRow row)
    {
        if (_setup.Parameters.Remove(row.Name))
        {
            Rows.Remove(row);
            _edited();
        }
    }

    /// <summary>Lets the row's live value be its binding's and the game's again.</summary>
    public void Free(SetupParameterRow row)
    {
        if (row.IsMocked)
        {
            row.IsMocked = false;
            Freed?.Invoke(row.Name);
        }
    }

    /// <summary>Holds the tag on the live character on top of the game's.</summary>
    public void AddTag(string tag)
    {
        string trimmed = tag.Trim();
        if (trimmed.Length > 0 && !MockedTags.Contains(trimmed))
        {
            MockedTags.Add(trimmed);
            TagsMocked?.Invoke([.. MockedTags]);
        }
    }

    public void RemoveTag(string tag)
    {
        if (MockedTags.Remove(tag))
        {
            TagsMocked?.Invoke([.. MockedTags]);
        }
    }

    /// <summary>Shows the live character's values and tags, or none: rows without a value show their defaults, and nothing is held.</summary>
    public void ShowLive(IReadOnlyDictionary<string, float>? values, IReadOnlyList<string> tags)
    {
        foreach (SetupParameterRow row in Rows)
        {
            row.LiveValue = values is not null && values.TryGetValue(row.Name, out float value) ? value : null;
            if (values is null)
            {
                row.IsMocked = false;
            }
        }

        if (values is null)
        {
            MockedTags.Clear();
        }

        if (!Tags.SequenceEqual(tags))
        {
            Tags.Clear();
            foreach (string tag in tags)
            {
                Tags.Add(tag);
            }
        }
    }

    /// <summary>Reads the parameters again, after a change made elsewhere such as an undo.</summary>
    public void Reload()
    {
        Rows.Clear();
        foreach ((string name, SetupParameter parameter) in _setup.Parameters)
        {
            Rows.Add(new SetupParameterRow(this, name, parameter));
        }
    }

    internal bool Rename(SetupParameterRow row, string value)
    {
        string name = value.Trim();
        if (name.Length == 0 || name == row.Name || _setup.Parameters.ContainsKey(name))
        {
            return false;
        }

        Dictionary<string, SetupParameter> renamed = [];
        foreach ((string key, SetupParameter kept) in _setup.Parameters)
        {
            renamed[key == row.Name ? name : key] = kept;
        }

        _setup.Parameters = renamed;
        _edited();
        return true;
    }

    internal void Changed() => _edited();

    internal void Mock(SetupParameterRow row, float value)
    {
        row.IsMocked = true;
        Mocked?.Invoke(row.Name, value);
    }
}
