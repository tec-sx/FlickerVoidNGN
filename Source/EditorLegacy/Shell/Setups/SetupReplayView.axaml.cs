using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

using FlickerVoid.EditorLegacy.Core.Setups.Live;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>The replay panel: its rows are laid out again as frames are recorded or scrubbed, at most once a frame.</summary>
public partial class SetupReplayView : UserControl
{
    private const double ShortHeight = 150;
    private const double TallHeight = 360;

    private SetupLiveViewModel? _live;
    private bool _laying;

    public SetupReplayView()
    {
        InitializeComponent();
    }

    /// <summary>Where saved replays go; the editor sets it to the project's own folder for them.</summary>
    public Func<string>? Folder { get; set; }

    /// <summary>Shows a line in the editor's status bar.</summary>
    public Action<string>? Status { get; set; }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_live is not null)
        {
            _live.Recorded -= HandleRecorded;
        }

        _live = DataContext as SetupLiveViewModel;
        if (_live is not null)
        {
            _live.Recorded += HandleRecorded;
        }
    }

    private void HandleRecorded()
    {
        if (_laying || !IsVisible)
        {
            return;
        }

        _laying = true;
        Dispatcher.UIThread.Post(Lay, DispatcherPriority.Render);
    }

    private void Lay()
    {
        _laying = false;
        if (_live is { } live)
        {
            Lanes.Lanes = ReplayLanes.Build(live.Replay, live.Shown);
        }
    }

    private void HandleSaveClick(object? sender, RoutedEventArgs e)
    {
        if (_live is not { } live || Folder is not { } folder)
        {
            return;
        }

        string path = live.SaveReplay(folder(), DateTime.Now);
        Status?.Invoke($"Saved the replay to {path}");
    }

    private void HandleTallClick(object? sender, RoutedEventArgs e)
    {
        bool tall = Rows.Height < TallHeight;
        Rows.Height = tall ? TallHeight : ShortHeight;
        TallIcon.Data = tall ? LucideIcons.Shrink : LucideIcons.Maximize;
    }
}
