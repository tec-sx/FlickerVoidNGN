using Avalonia.Media.Imaging;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets;
using Straylight.Extensions.Props.Files;

namespace Straylight.Editor.Props;

/// <summary>One of the props to start from, as a tile of the gallery.</summary>
public sealed class PropPresetChoice
{
    private readonly PropEditorViewModel _editor;
    private readonly int _preset;
    private Bitmap? _picture;

    public PropPresetChoice(PropEditorViewModel editor, int preset)
    {
        _editor = editor;
        _preset = preset;
        Name = PropPresets.GetName(preset);
        ChooseCommand = new RelayCommand(Choose);
    }

    public string Name { get; }

    /// <summary>Drawn when it is first shown.</summary>
    public Bitmap? Picture
    {
        get
        {
            if (_picture is null)
            {
                PropFile? file = _editor.ReadPreset(_preset);
                if (file is not null)
                {
                    uint[] pixels = PropPicture.Draw(file, _editor.Resources);
                    _picture = ThumbnailSource.CreateBitmap(pixels);
                }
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
