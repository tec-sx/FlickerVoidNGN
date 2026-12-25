using System.Collections.Generic;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Paint;

/// <summary>What the brushes of the painted layers have beside the brush: the material in hand, which stays as they go from thing to thing.</summary>
public sealed partial class PaintToolSettings : ObservableObject
{
    private PaintMode? _mode;

    /// <summary>The file of the material in hand; empty for none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaterialName))]
    public partial string Material { get; set; } = string.Empty;

    /// <summary>The material in hand as its file is called.</summary>
    public string MaterialName
    {
        get { return Path.GetFileNameWithoutExtension(Material); }
    }

    /// <summary>Takes a layer of a thing in hand by its number; false when it has no such layer.</summary>
    public bool Choose(SceneEntity? thing, int number)
    {
        if (_mode is null || thing is null)
        {
            return false;
        }

        List<string> layers = _mode.Coats.GetLayers(thing);
        if (number < 1 || number > layers.Count || layers[number - 1].Length == 0)
        {
            return false;
        }

        Material = layers[number - 1];
        return true;
    }

    internal void Show(PaintMode mode)
    {
        _mode = mode;
        OnPropertyChanged(string.Empty);
    }

    partial void OnMaterialChanged(string value)
    {
        _mode?.Notify();
    }
}
