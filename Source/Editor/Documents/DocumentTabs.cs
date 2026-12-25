using System.Collections.ObjectModel;
using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets;

namespace Straylight.Editor.Documents;

/// <summary>
/// The document tabs over the viewport (rule R6, everything opens in place): the level first, then one tab per opened editor;
/// selecting one shows its editor where the viewport was.
/// </summary>
public sealed partial class DocumentTabs : ObservableObject
{
    public ObservableCollection<EditorDocument> Documents { get; } = [];

    /// <summary>The document shown in place of the viewport, or null while the level is.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLevelShown), nameof(HasSide))]
    public partial EditorDocument? Selected { get; set; }

    public event Action? HistoryChanged;
    public event Action? SaveChanged;

    partial void OnSelectedChanged(EditorDocument? oldValue, EditorDocument? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= DocumentChanged;
            if (oldValue.Save is not null)
            {
                oldValue.Save.CanExecuteChanged -= CanSaveChanged;
            }
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += DocumentChanged;
            if (newValue.Save is not null)
            {
                newValue.Save.CanExecuteChanged += CanSaveChanged;
            }
        }

        HistoryChanged?.Invoke();
        SaveChanged?.Invoke();
    }

    private void DocumentChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(EditorDocument.History))
        {
            HistoryChanged?.Invoke();
        }
    }

    private void CanSaveChanged(object? sender, EventArgs args)
    {
        SaveChanged?.Invoke();
    }

    public bool IsLevelShown => Selected is null;

    /// <summary>Whether the shown document brings its own side column.</summary>
    public bool HasSide => Selected?.Side is not null;

    /// <summary>Whether the tab strip shows: only once a document is open, so the level alone takes the whole height.</summary>
    public bool HasDocuments => Documents.Count > 0;

    public bool NeedsOverflow
    {
        get { return Documents.Count > 2; }
    }

    /// <summary>Selects the tab of the document's file, opening the document when its file has none.</summary>
    public EditorDocument Show(EditorDocument document)
    {
        EditorDocument? open = Find(document.Key);
        if (open is null)
        {
            Documents.Add(document);
            OnPropertyChanged(nameof(HasDocuments));
            OnPropertyChanged(nameof(NeedsOverflow));
            open = document;
        }

        Selected = open;
        return open;
    }

    /// <summary>The open document with the key, if any.</summary>
    public EditorDocument? Find(string key)
    {
        foreach (EditorDocument document in Documents)
        {
            if (ContentManager.PathComparer.Equals(document.Key, key))
            {
                return document;
            }
        }

        return null;
    }

    [RelayCommand]
    public void Close(EditorDocument? document)
    {
        if (document is null || !Documents.Remove(document))
        {
            return;
        }

        if (Selected == document)
        {
            Selected = null;
        }

        OnPropertyChanged(nameof(HasDocuments));
        OnPropertyChanged(nameof(NeedsOverflow));
        document.Closed();
    }

    [RelayCommand]
    public void ShowLevel() => Selected = null;
}
