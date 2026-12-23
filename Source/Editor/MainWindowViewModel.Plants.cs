using System;
using System.IO;

using Straylight.Editor.Assets;
using Straylight.Editor.Game;
using Straylight.Editor.Plants;

namespace Straylight.Editor;

/// <summary>The New Plant creator, which edits plants' files too, each in a tab of its own.</summary>
public sealed partial class MainWindowViewModel
{
    private PlantPreview? _plantTiles;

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

    /// <summary>Has the content's tiles draw plants with this window's game.</summary>
    internal void StartPlantTiles()
    {
        AssetThumbnails.Shared.PlantPainter = DrawPlantTile;
    }

    /// <summary>Takes the tiles' plants out of this window's game before it goes.</summary>
    internal void StopPlantTiles()
    {
        AssetThumbnails.Shared.PlantPainter = null;
        _plantTiles?.Dispose();
        _plantTiles = null;
    }

    private PlantPicture? DrawPlantTile(string text, int width, int height)
    {
        if (_plantTiles is null)
        {
            _plantTiles = new PlantPreview(Viewport.Scene);
        }

        return _plantTiles.DrawTile(text, width, height);
    }
}
