using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Inspector;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Viewports;

/// <summary>The Tool tab inside a building or while one is drawn.</summary>
public sealed partial class ArchitectToolsView : UserControl
{
    private PlanOpening? _draft;
    private int _pair;
    private OpeningCorner _first;
    private OpeningCorner _second;

    public ArchitectToolsView()
    {
        AvaloniaXamlLoader.Load(this);
        AddHandler(DragNumberBox.DragStartedEvent, StartDrag);
        AddHandler(DragNumberBox.DragCancelledEvent, FinishDrag);
        AddHandler(DragNumberBox.DragCompletedEvent, FinishDrag);
    }

    private void FitKinds(object? sender, SizeChangedEventArgs e)
    {
        Control? group = sender as Control;
        group?.Classes.Set("compact", e.NewSize.Width < 286);
    }

    // Placed openings have scene history. A draft has none, so preserve both corner records before a scalar drag.
    private void StartDrag(object? sender, RoutedEventArgs e)
    {
        ArchitectToolsViewModel? tools = DataContext as ArchitectToolsViewModel;
        ArchitectMode? mode = tools?.Mode;
        if (mode is null || !mode.EditsDraft)
        {
            return;
        }

        DragNumberBox? box = e.Source as DragNumberBox;
        if (box is null)
        {
            return;
        }

        if (box.Name == "TopLeftSize" || box.Name == "TopRightSize")
        {
            _pair = 0;
        }
        else if (box.Name == "BottomLeftSize" || box.Name == "BottomRightSize")
        {
            _pair = 2;
        }
        else
        {
            return;
        }

        _draft = mode.Draft;
        _first = _draft.Corners[_pair];
        _second = _draft.Corners[_pair + 1];
    }

    private void FinishDrag(object? sender, RoutedEventArgs e)
    {
        PlanOpening? draft = _draft;
        _draft = null;
        if (draft is null || e.RoutedEvent != DragNumberBox.DragCancelledEvent)
        {
            return;
        }

        ArchitectToolsViewModel? tools = DataContext as ArchitectToolsViewModel;
        ArchitectMode? mode = tools?.Mode;
        if (mode is not null && mode.EditsDraft && mode.Draft == draft)
        {
            draft.Corners[_pair] = _first;
            draft.Corners[_pair + 1] = _second;
            mode.EditDraft();
        }
    }
}
