using System;
using System.IO;
using System.Numerics;

using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Straylight.Editor.Props;

/// <summary>One of the paints for the part chosen, as a chip of its colour, ringed when the part wears it.</summary>
public sealed class PropPaintChoice : ObservableObject
{
    private readonly PropEditorViewModel _editor;
    private bool _isChosen;

    public PropPaintChoice(PropEditorViewModel editor, string file, Vector3 tint)
    {
        _editor = editor;
        File = file;
        Name = Path.GetFileNameWithoutExtension(file);
        Color color = Color.FromRgb(Encode(tint.X), Encode(tint.Y), Encode(tint.Z));
        Brush = new SolidColorBrush(color);
        ChooseCommand = new RelayCommand(Choose);
    }

    public string File { get; }

    public string Name { get; }

    public IBrush Brush { get; }

    public IRelayCommand ChooseCommand { get; }

    public bool IsChosen
    {
        get { return _isChosen; }
        set
        {
            _isChosen = value;
            OnPropertyChanged(nameof(IsChosen));
        }
    }

    // From linear light to the screen's.
    private static byte Encode(float light)
    {
        float curved = MathF.Pow(Math.Clamp(light, 0, 1), 1 / 2.2f);
        return (byte)MathF.Round(curved * 255);
    }

    private void Choose()
    {
        _editor.PaintPart(File);
    }
}
