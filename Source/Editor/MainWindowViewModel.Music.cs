using System.ComponentModel;

using Avalonia.Controls;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Music;
using Straylight.Editor.Documents;

namespace Straylight.Editor;

public sealed partial class MainWindowViewModel
{
    /// <summary>
    /// The music editor shown last, which keeps playing while the level is shown: the viewport's chip and music tools, the status
    /// bar's Music tab, line and master volume, and the dock under the level follow it.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMusic), nameof(IsMusicShown), nameof(IsMusicDockShown), nameof(NeedsFrames))]
    public partial MusicEditorViewModel? Music { get; private set; }

    public bool HasMusic => Music is not null;

    /// <summary>Whether the shown document is the music editor, whose line the status bar shows.</summary>
    public bool IsMusicShown => Music is not null && Documents.Selected?.Key == Music.Path;

    /// <summary>Whether the music dock shows under the level: the Music tab opened it while the level is shown.</summary>
    public bool IsMusicDockShown => Music is { DockOpen: true } && Documents.IsLevelShown;

    /// <summary>Runs the music editor's preview a frame, with the listener's areas asked for while the viewport listens from the fox.</summary>
    public void TickMusic(TimeSpan elapsed)
    {
        if (Music is not { } music)
        {
            return;
        }

        if (Viewport.IsListening)
        {
            IReadOnlyList<string> asks = ListenerAreas.FindAsks(Viewport.Scene);
            music.Listen(asks);
        }

        music.Tick(elapsed);
    }

    /// <summary>Shows the music editor that plays, from the viewport's chip.</summary>
    [RelayCommand]
    public void ShowMusicEditor()
    {
        if (Music is { } music && Documents.Find(music.Path) is { } document)
        {
            Documents.Show(document);
        }
    }

    /// <summary>Opens or closes the music dock: under the music editor's lanes, or under the level while the level is shown.</summary>
    [RelayCommand]
    public void ToggleMusicDock()
    {
        if (Assets.IsBusyInDrawer)
        {
            return;
        }

        bool wasHidden = IsMusicDockShown && !Docks.Music.IsShown;
        DismissTemporaryContent();
        if (wasHidden)
        {
            Docks.Selected = Docks.Music;
            return;
        }

        if (Music is { } music)
        {
            music.DockOpen = !music.DockOpen;
        }
    }

    /// <summary>Follows the music editor of the tab selected, so a second open arrangement takes over when it is shown.</summary>
    private void FollowMusicTab()
    {
        if (Documents.Selected?.Content is Control { DataContext: MusicEditorViewModel shown })
        {
            Music = shown;
        }

        OnPropertyChanged(nameof(IsMusicShown));
        OnPropertyChanged(nameof(IsMusicDockShown));
    }

    /// <summary>Lets the music editor of a closed tab go, so nothing plays or draws from it any more.</summary>
    private void ForgetMusic(string path)
    {
        if (Music?.Path != path)
        {
            return;
        }

        Viewport.IsListening = false;
        Music = null;
        EditorDocument? other = Documents.Documents.FirstOrDefault(document => document.Content is Control { DataContext: MusicEditorViewModel });
        if (other?.Content is Control { DataContext: MusicEditorViewModel next })
        {
            Music = next;
        }
    }

    partial void OnMusicChanged(MusicEditorViewModel? oldValue, MusicEditorViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= HandleMusicChanged;
            oldValue.StopListening();
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += HandleMusicChanged;
        }

        Viewport.Music = newValue;
        Viewport.MusicTint = newValue is null ? null : newValue.FindTint;
        if (Focus == EditorFocus.Music)
        {
            WatchHistory();
        }
    }

    private void HandleMusicChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(MusicEditorViewModel.DockHeight))
        {
            UpdateMusicDock();
        }

        if (args.PropertyName == nameof(MusicEditorViewModel.DockOpen))
        {
            OnPropertyChanged(nameof(IsMusicDockShown));
            if (!IsMusicDockShown && Focus == EditorFocus.Music)
            {
                Focus = EditorFocus.Document;
            }
        }
    }
}
