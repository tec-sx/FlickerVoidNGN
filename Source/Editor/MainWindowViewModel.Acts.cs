using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Acts;
using Straylight.Editor.Assets;
using Straylight.Editor.Core.Acts;
using Straylight.Editor.Core.Setups.Files;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Extensions.Acts;

namespace Straylight.Editor;

/// <summary>Opens an act's file with whoever stands in on its marks, and its lanes in a dock under the view.</summary>
public sealed partial class MainWindowViewModel
{
    /// <summary>The lanes of the act being made; null for anything else.</summary>
    public SetupTimelinesViewModel? Lanes
    {
        get { return Creation is ActEditorViewModel ? ((ActEditorViewModel)Creation).Lanes : null; }
    }

    [ObservableProperty]
    public partial double LanesHeight { get; set; } = 332;

    private void OpenAct(string path)
    {
        ActsExtension? extension;
        if (!Viewport.Scene.Game.Modules.TryGet(out extension) || extension is null)
        {
            Viewport.Warn("This game has no acts. Add the ActsExtension to its modules to make one.");
            return;
        }

        ActEditorViewModel editor;
        try
        {
            SetupTypes types = CreateSetupTypes();
            ContentFileFinder files = new ContentFileFinder(_content);
            editor = new ActEditorViewModel(_content, Viewport.Scene, extension.Library, types, files.Find, path);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException || exception is UnauthorizedAccessException)
        {
            Viewport.Warn("Can't open " + path + ": " + exception.Message);
            return;
        }

        ActStage stage = new ActStage(Viewport.Scene, Viewport.Camera, path, _content.GetHistory(path), editor.Save, editor);
        editor.Attach(stage);
        editor.Lanes.StatusChanged += ShowStatus;
        ActBarViewModel bar = new ActBarViewModel(editor, stage);
        OpenCreation(editor, stage, bar);
    }

    partial void OnLanesHeightChanged(double value)
    {
        ShowLanes();
    }

    // The lanes come and go with the creation they are of.
    private void ShowLanes()
    {
        OnPropertyChanged(nameof(Lanes));
        Docks.Update(Docks.Lanes, Lanes is not null, LanesHeight);
    }
}
