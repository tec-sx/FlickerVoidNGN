using Avalonia.Controls;
using Avalonia.Interactivity;

using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Core.Timelines;

namespace Straylight.Editor.Setups;

/// <summary>The cards of the clip or event picked on the lanes, beside a setup's timelines and an act's.</summary>
public sealed partial class TimelineClipView : UserControl
{
    public TimelineClipView()
    {
        InitializeComponent();
    }

    private void HandleDeleteClipClick(object? sender, RoutedEventArgs e)
    {
        SetupTimelinesViewModel? timelines = DataContext as SetupTimelinesViewModel;
        if (timelines is not null)
        {
            TimelineEdit.DeleteSelected(timelines.Timeline);
        }
    }

    private void HandleSnapToFramesClick(object? sender, RoutedEventArgs e)
    {
        SetupTimelinesViewModel? timelines = DataContext as SetupTimelinesViewModel;
        timelines?.SnapToFrames();
    }
}
