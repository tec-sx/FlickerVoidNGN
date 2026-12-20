using System;
using System.Collections.Generic;
using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tools;

namespace Straylight.Editor.Core.Settings;

/// <summary>
/// The settings page, opened from the gear: the Editor and Project tabs, each with its own categories down the side, and the chosen
/// category's page of collapsible sections. The categories and sections come from the tools and extensions in the editor's list of
/// tools (<see cref="EditorTools.AddSettings"/>), made again when the game is made again.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly EditorScene _scene;
    private SettingsPages _pages = new SettingsPages();
    private readonly List<KeyBindingRowViewModel> _keyRows = new List<KeyBindingRowViewModel>();

    public SettingsViewModel(EditorScene scene, SettingsScope scope)
    {
        _scene = scene;
        _scope = scope;
        _scene.Opened += Rebuild;
        _scene.SettingsChanged += Refresh;
        _scene.Tools.Bindings.Changed += Refresh;
        Build();
        Category = FindFirst();
    }

    private SettingsScope _scope;

    /// <summary>The tab shown: the editor's settings or the project's.</summary>
    public SettingsScope Scope
    {
        get { return _scope; }
    }

    public bool IsEditor
    {
        get { return _scope == SettingsScope.Editor; }
    }

    public bool IsProject
    {
        get { return _scope == SettingsScope.Project; }
    }

    /// <summary>The shown tab's categories, down the side.</summary>
    public IReadOnlyList<SettingsCategory> Categories
    {
        get { return _pages.GetCategories(_scope); }
    }

    /// <summary>The category whose page is shown.</summary>
    [ObservableProperty]
    public partial SettingsCategory? Category { get; set; }

    /// <summary>The shown category's sections.</summary>
    public IReadOnlyList<SettingsSection> Sections
    {
        get
        {
            if (Category is null)
            {
                return Array.Empty<SettingsSection>();
            }

            return Category.Sections;
        }
    }

    /// <summary>Where the shown category's settings are kept.</summary>
    public string Note
    {
        get
        {
            if (Category is null)
            {
                return string.Empty;
            }

            return Category.Note;
        }
    }

    public bool CanReset
    {
        get { return Category is not null && Category.CanReset; }
    }

    /// <summary>Shows the editor's settings.</summary>
    [RelayCommand]
    public void ChooseEditor()
    {
        Choose(SettingsScope.Editor);
    }

    /// <summary>Shows the project's settings.</summary>
    [RelayCommand]
    public void ChooseProject()
    {
        Choose(SettingsScope.Project);
    }

    public void Choose(SettingsScope scope)
    {
        StopListening(null);
        _scope = scope;
        OnPropertyChanged(nameof(Scope));
        OnPropertyChanged(nameof(IsEditor));
        OnPropertyChanged(nameof(IsProject));
        OnPropertyChanged(nameof(Categories));
        Category = FindFirst();
    }

    /// <summary>Shows the category with the name in the shown tab; false when it has none.</summary>
    public bool ChooseCategory(string name)
    {
        IReadOnlyList<SettingsCategory> categories = Categories;
        for (int index = 0; index < categories.Count; index++)
        {
            if (categories[index].Name == name)
            {
                Category = categories[index];
                return true;
            }
        }

        return false;
    }

    /// <summary>Puts the shown category's settings back to their defaults.</summary>
    [RelayCommand]
    public void ResetToDefaults()
    {
        if (Category is null)
        {
            return;
        }

        Category.Reset();
        Category.Refresh();
    }

    /// <summary>A key pressed on the page: a binding listening for one takes it. True when taken.</summary>
    public bool TakeKey(ViewportKey key, ChordModifiers modifiers)
    {
        for (int index = 0; index < _keyRows.Count; index++)
        {
            if (_keyRows[index].Take(key, modifiers))
            {
                return true;
            }
        }

        return false;
    }

    public void Dispose()
    {
        _scene.Opened -= Rebuild;
        _scene.SettingsChanged -= Refresh;
        _scene.Tools.Bindings.Changed -= Refresh;
        ForgetRows();
    }

    partial void OnCategoryChanged(SettingsCategory? value)
    {
        StopListening(null);
        OnPropertyChanged(nameof(Sections));
        OnPropertyChanged(nameof(Note));
        OnPropertyChanged(nameof(CanReset));
    }

    private void Build()
    {
        ForgetRows();
        SettingsPages pages = new SettingsPages();
        IReadOnlyList<ISettingsProvider> providers = _scene.Tools.Settings;
        for (int index = 0; index < providers.Count; index++)
        {
            providers[index].AddTo(pages, _scene);
        }

        _pages = pages;
        KeepKeyRows(SettingsScope.Editor);
        KeepKeyRows(SettingsScope.Project);
    }

    private void Rebuild()
    {
        string? shown = null;
        if (Category is not null)
        {
            shown = Category.Name;
        }

        Build();
        OnPropertyChanged(nameof(Categories));
        if (shown is null || !ChooseCategory(shown))
        {
            Category = FindFirst();
        }
    }

    private SettingsCategory? FindFirst()
    {
        IReadOnlyList<SettingsCategory> categories = Categories;
        if (categories.Count == 0)
        {
            return null;
        }

        return categories[0];
    }

    private void Refresh()
    {
        _pages.Refresh();
    }

    // One binding listens at a time: a row that starts listening stops the others.
    private void KeepKeyRows(SettingsScope scope)
    {
        IReadOnlyList<SettingsCategory> categories = _pages.GetCategories(scope);
        for (int category = 0; category < categories.Count; category++)
        {
            IReadOnlyList<SettingsSection> sections = categories[category].Sections;
            for (int section = 0; section < sections.Count; section++)
            {
                IReadOnlyList<ISettingsRow> rows = sections[section].Rows;
                for (int row = 0; row < rows.Count; row++)
                {
                    if (rows[row] is KeyBindingRowViewModel)
                    {
                        KeyBindingRowViewModel keyRow = (KeyBindingRowViewModel)rows[row];
                        keyRow.PropertyChanged += HandleKeyRowChanged;
                        _keyRows.Add(keyRow);
                    }
                }
            }
        }
    }

    private void ForgetRows()
    {
        for (int index = 0; index < _keyRows.Count; index++)
        {
            _keyRows[index].PropertyChanged -= HandleKeyRowChanged;
        }

        _keyRows.Clear();
    }

    private void HandleKeyRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(KeyBindingRowViewModel.IsListening) || sender is null)
        {
            return;
        }

        KeyBindingRowViewModel row = (KeyBindingRowViewModel)sender;
        if (row.IsListening)
        {
            StopListening(row);
        }
    }

    private void StopListening(KeyBindingRowViewModel? kept)
    {
        for (int index = 0; index < _keyRows.Count; index++)
        {
            KeyBindingRowViewModel row = _keyRows[index];
            if (row != kept && row.IsListening)
            {
                row.Listen();
            }
        }
    }
}
