using System.Windows.Input;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Undo;

namespace Straylight.Editor.Documents;

/// <summary>
/// An editor opened in place as a tab over the viewport: its file (the key), its title, its icon, its view, what closing it does and, when it
/// saves on its own, what Ctrl+S runs while it is shown.
/// </summary>
public sealed partial class EditorDocument(string key, string title, object content, Action closed, ICommand? save = null, string? icon = null) : ObservableObject
{
    /// <summary>What makes it one tab: the file it edits, or the editor's name when it edits many.</summary>
    public string Key { get; } = key;

    public bool IsFile { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilePath))]
    public partial string? SelectedFile { get; set; }

    public string? FilePath
    {
        get { return IsFile ? Key : SelectedFile; }
    }

    /// <summary>The history currently edited by the tab and its side column; null for a read-only tab.</summary>
    [ObservableProperty]
    public partial UndoHistory? History { get; set; }

    /// <summary>The tab's name; a tab that shows another file in place, as the references do, renames itself.</summary>
    [ObservableProperty]
    public partial string Title { get; set; } = title;

    /// <summary>The name of the tab's icon (<c>LucideIcons</c>), or null for the plain file icon.</summary>
    public string Icon { get; } = icon ?? "File";

    /// <summary>The view shown in place of the viewport while the tab is selected.</summary>
    public object Content { get; } = content;

    /// <summary>What takes the side column while the tab is shown, in place of the context panel and the outliner; null to leave them.</summary>
    public object? Side { get; init; }

    /// <summary>Runs once when the tab is closed.</summary>
    public Action Closed { get; } = closed;

    /// <summary>Saves it, or null when its edits are saved with the assets (Ctrl+Shift+S).</summary>
    public ICommand? Save { get; } = save;
}
