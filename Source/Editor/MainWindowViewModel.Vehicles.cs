using System;
using System.IO;

using Straylight.Editor.Core.Vehicles;
using Straylight.Editor.Vehicles;
using Straylight.Extensions.Vehicles;

namespace Straylight.Editor;

/// <summary>Opens a vehicle's file in the vehicle creator.</summary>
public sealed partial class MainWindowViewModel
{
    private void OpenVehicle(string path)
    {
        VehiclesExtension? extension;
        if (!Viewport.Scene.Game.Modules.TryGet(out extension))
        {
            Viewport.Warn("This game has no vehicles. Add the VehiclesExtension to its modules to make one.");
            return;
        }

        VehicleEditorViewModel editor;
        try
        {
            editor = new VehicleEditorViewModel(_content, Viewport.Scene, path);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException || exception is UnauthorizedAccessException)
        {
            Viewport.Warn("Can't open " + path + ": " + exception.Message);
            return;
        }

        VehicleStage stage = new VehicleStage(Viewport.Scene, Viewport.Camera, path, _content.GetHistory(path), editor.Save, editor);
        VehicleDriveViewModel bar = new VehicleDriveViewModel(stage);
        OpenCreation(editor, stage, bar);
    }
}
