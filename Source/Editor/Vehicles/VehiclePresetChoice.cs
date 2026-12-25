using System;
using System.IO;

using Avalonia.Media.Imaging;
using Avalonia.Platform;

using CommunityToolkit.Mvvm.Input;

namespace Straylight.Editor.Vehicles;

/// <summary>One of the vehicles to start from, as a tile of the gallery.</summary>
public sealed class VehiclePresetChoice
{
    private readonly VehicleEditorViewModel _editor;
    private readonly int _preset;
    private Bitmap? _picture;

    public VehiclePresetChoice(VehicleEditorViewModel editor, int preset)
    {
        _editor = editor;
        _preset = preset;
        Name = VehiclePresets.GetName(preset);
        ChooseCommand = new RelayCommand(Choose);
    }

    public string Name { get; }

    /// <summary>Read when it is first shown.</summary>
    public Bitmap? Picture
    {
        get
        {
            Uri picture = VehiclePresets.GetPicture(_preset);
            if (_picture is null && AssetLoader.Exists(picture))
            {
                using Stream stream = AssetLoader.Open(picture);
                _picture = new Bitmap(stream);
            }

            return _picture;
        }
    }

    public IRelayCommand ChooseCommand { get; }

    private void Choose()
    {
        _editor.Start(_preset);
    }
}
