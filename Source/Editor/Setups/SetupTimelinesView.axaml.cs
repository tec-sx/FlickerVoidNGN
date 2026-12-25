using System.ComponentModel;
using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Core.Timelines;
using Straylight.Framework.Animation.Timelines;

using TimelineLane = Straylight.Framework.Animation.Timelines.TimelineLane;

namespace Straylight.Editor.Setups;

/// <summary>
/// The Timelines view's stage and lanes: plays the timeline on while it plays, a frame at a time; a double click on a free lane adds
/// a clip there and the right button opens the lanes' menu (an events lane's adds the Use event too); the headers pick, fold and edit their lanes; the middle button on a tab
/// closes it.
/// </summary>
public partial class SetupTimelinesView : UserControl
{
    private const double ShortPanel = 332;
    private const double TallPanel = 560;
    private const string UseItem = "Add Use event";

    private readonly DispatcherTimer _player = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch _clock = new();
    private SetupTimelinesViewModel? _watched;

    public SetupTimelinesView()
    {
        InitializeComponent();
        _player.Tick += HandlePlayerTick;
        Lanes.EmptyDoubleClicked += HandleEmptyDoubleClicked;
        Lanes.MenuRequested += ShowLaneMenu;
        Stage.JointPicked += joint => Timelines?.PickJoint(joint);
    }

    /// <summary>Whether it is the lanes alone in a dock, as an act's: the stage is the view over it, and its tabs and bindings are given.</summary>
    public bool IsDocked
    {
        get { return !Stage.IsVisible; }
        set
        {
            if (!value)
            {
                return;
            }

            Layout.RowDefinitions = new RowDefinitions("0,*");
            Bottom.Height = double.NaN;
            Stage.IsVisible = false;
            CloseArea.IsVisible = false;
            AddBinding.IsVisible = false;
            TallToggle.IsVisible = false;
            Grip.IsVisible = false;
            Ruler.SecondsPerUnit = 1;
        }
    }

    private SetupTimelinesViewModel? Timelines => DataContext as SetupTimelinesViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_watched is not null)
        {
            _watched.PropertyChanged -= HandleTimelinesChanged;
        }

        _watched = Timelines;
        if (_watched is not null)
        {
            _watched.PropertyChanged += HandleTimelinesChanged;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Timelines is not { } timelines || e.Source is TextBox || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Space:
                timelines.TogglePlay();
                break;
            case Key.OemComma:
                timelines.StepFrames(-1);
                break;
            case Key.OemPeriod:
                timelines.StepFrames(1);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    /// <summary>Plays on while playing, by the time that passed since the last frame.</summary>
    private void HandleTimelinesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SetupTimelinesViewModel.IsPlaying) || Timelines is not { } timelines)
        {
            return;
        }

        if (timelines.IsPlaying)
        {
            _clock.Restart();
            _player.Start();
        }
        else
        {
            _player.Stop();
        }
    }

    private void HandlePlayerTick(object? sender, EventArgs e)
    {
        double seconds = _clock.Elapsed.TotalSeconds;
        _clock.Restart();
        Timelines?.Tick(seconds);
    }

    private void HandleEmptyDoubleClicked(Core.Timelines.TimelineLane row, double time)
    {
        if (row.Source is TimelineLane lane)
        {
            Timelines?.AddAt(lane, time);
        }
    }

    /// <summary>The lanes' menu: a clip added where the button pressed on a lane, and the picked clips or events deleted.</summary>
    private void ShowLaneMenu(TimelineHit hit, double time)
    {
        if (Timelines is not { } timelines)
        {
            return;
        }

        MenuFlyout menu = new();
        if (hit.Row?.Lane.Source is TimelineLane lane)
        {
            MenuItem add = MakeItem(lane.Kind == TimelineLaneKind.Events ? "Add event" : "Add clip", LucideIcons.Add);
            add.Click += (_, _) => timelines.AddAt(lane, time);
            menu.Items.Add(add);
            if (lane.Kind == TimelineLaneKind.Events)
            {
                MenuItem use = MakeItem(UseItem, LucideIcons.Hand);
                use.IsEnabled = timelines.CanAddUse;
                use.Click += (_, _) =>
                {
                    timelines.Time = time;
                    timelines.AddUse();
                };
                menu.Items.Add(use);
            }
        }

        if (hit.Item is not null)
        {
            MenuItem delete = MakeItem("Delete", LucideIcons.Delete);
            delete.Classes.Add("warning");
            delete.Click += (_, _) => TimelineEdit.DeleteSelected(timelines.Timeline);
            menu.Items.Add(delete);
        }

        if (menu.Items.Count > 0)
        {
            menu.ShowAt(Lanes, true);
        }
    }

    private static MenuItem MakeItem(string header, Avalonia.Media.Geometry icon)
    {
        return new MenuItem { Header = header, Icon = new PathIcon { Data = icon } };
    }

    private void HandleCloseTabClick(object? sender, RoutedEventArgs e)
    {
        if (Timelines is { ChosenTab: { } tab } timelines)
        {
            timelines.CloseTab(tab);
        }
    }

    private void HandleTabReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Middle && !IsDocked && sender is Control { DataContext: TimelineTab tab })
        {
            Timelines?.CloseTab(tab);
            e.Handled = true;
        }
    }

    private void HandleAddClipClick(object? sender, RoutedEventArgs e) => Timelines?.AddClip();

    private void HandleAddUseClick(object? sender, RoutedEventArgs e) => Timelines?.AddUse();

    private void HandleAddLaneClick(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: TimelineLaneKind kind })
        {
            Timelines?.AddLane(kind);
        }
    }

    private void HandleAddBindingClick(object? sender, RoutedEventArgs e) => Timelines?.AddBinding();

    private void HandleTallClick(object? sender, RoutedEventArgs e)
    {
        if (Timelines is { } timelines && sender is ToggleButton toggle)
        {
            timelines.PanelHeight = toggle.IsChecked == true ? TallPanel : ShortPanel;
        }
    }

    private void HandleHeaderTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: TimelineHeaderRow row })
        {
            Timelines?.SelectHeader(row);
        }
    }

    private void HandleFoldClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: TimelineHeaderRow row })
        {
            Timelines?.ToggleFold(row);
            e.Handled = true;
        }
    }

    /// <summary>Picks the lane whose menu opens and lists the scopes a play lane may play into.</summary>
    private void HandleLaneMenuOpening(object? sender, EventArgs e)
    {
        if (sender is not MenuFlyout { Target: Control { DataContext: TimelineHeaderRow { Lane: { } lane } row } } menu || Timelines is not { } timelines)
        {
            return;
        }

        timelines.SelectHeader(row);
        if (menu.Items.OfType<MenuItem>().FirstOrDefault(static item => Equals(item.Header, UseItem)) is { } use)
        {
            use.IsVisible = lane.Kind == TimelineLaneKind.Events;
            use.IsEnabled = timelines.CanAddUse;
        }

        MenuItem? scopes = menu.Items.OfType<MenuItem>().FirstOrDefault(static item => Equals(item.Header, "Scope"));
        if (scopes is null)
        {
            return;
        }

        scopes.IsVisible = lane.Kind == TimelineLaneKind.Play;
        scopes.Items.Clear();
        foreach (string scope in timelines.Scopes)
        {
            MenuItem item = new() { Header = scope, ToggleType = MenuItemToggleType.Radio, IsChecked = lane.Scope == scope };
            item.Click += (_, _) => timelines.SetScope(lane, scope);
            scopes.Items.Add(item);
        }
    }

    private void HandleDeleteLaneClick(object? sender, RoutedEventArgs e)
    {
        if (Timelines is { SelectedLane: { } lane } timelines)
        {
            timelines.RemoveLane(lane);
        }
    }
}
