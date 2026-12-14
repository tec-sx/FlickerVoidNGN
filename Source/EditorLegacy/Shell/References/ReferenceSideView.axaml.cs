using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

using FlickerVoid.EditorLegacy.Assets.References;

namespace FlickerVoid.EditorLegacy.References;

/// <summary>The references' side column: the chosen card's file and names, and the list of every card.</summary>
public partial class ReferenceSideView : UserControl
{
    public ReferenceSideView()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private ReferenceGraphViewModel? Graph => DataContext as ReferenceGraphViewModel;

    /// <summary>A click in the list of files chooses that card.</summary>
    private void HandleFileListSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (Graph is { } graph && sender is ListBox { SelectedItem: ReferenceNodeViewModel node } && graph.Selected != node)
        {
            graph.Select(node);
        }
    }

    /// <summary>A double click on a file named or naming puts it in the middle.</summary>
    private void HandleEntryDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (Graph is { } graph && sender is Control { DataContext: ReferenceEntry entry })
        {
            graph.Center(entry.Path);
        }
    }
}
