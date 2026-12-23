using System;
using System.IO;

using Straylight.Editor.Core.Props;
using Straylight.Editor.Props;
using Straylight.Extensions.Props;

namespace Straylight.Editor;

/// <summary>Opens a prop's file in the prop creator.</summary>
public sealed partial class MainWindowViewModel
{
    private void OpenProp(string path)
    {
        PropsExtension? extension;
        if (!Viewport.Scene.Game.Modules.TryGet(out extension) || extension is null)
        {
            Viewport.Warn("This game has no props. Add the PropsExtension to its modules to make one.");
            return;
        }

        PropEditorViewModel editor;
        try
        {
            editor = new PropEditorViewModel(_content, Viewport.Scene, extension.Props.Matter, path);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException || exception is UnauthorizedAccessException)
        {
            Viewport.Warn("Can't open " + path + ": " + exception.Message);
            return;
        }

        PropStage stage = new PropStage(Viewport.Scene, Viewport.Camera, path, _content.GetHistory(path), editor.Save, editor);
        editor.Attach(stage);
        PropTrialViewModel bar = new PropTrialViewModel(stage);
        OpenCreation(editor, stage, bar);
    }
}
