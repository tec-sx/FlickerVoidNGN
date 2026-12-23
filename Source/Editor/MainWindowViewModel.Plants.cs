using System;
using System.IO;

using Straylight.Editor.Plants;

namespace Straylight.Editor;

/// <summary>The New Plant creator, which edits plants' files too, each in a tab of its own.</summary>
public sealed partial class MainWindowViewModel
{
    /// <summary>A plant's file was opened: the window shows the creator on it.</summary>
    public event Action<PlantEditorViewModel>? PlantRequested;

    private void OpenPlant(string path)
    {
        PlantEditorViewModel editor;
        try
        {
            editor = new PlantEditorViewModel(_content, Viewport.Scene, path);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException || exception is UnauthorizedAccessException)
        {
            Viewport.Status = "Can't open " + path + ": " + exception.Message;
            return;
        }

        PlantRequested?.Invoke(editor);
    }
}
