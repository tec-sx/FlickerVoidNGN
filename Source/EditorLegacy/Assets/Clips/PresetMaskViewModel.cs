using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>A joint mask of a compression preset in the Preset tab: the mask's name and how much it scales the tolerance.</summary>
public sealed partial class PresetMaskViewModel : ObservableObject
{
    private readonly Action<string, double> _write;
    private bool _reading;

    public PresetMaskViewModel(string name, double multiplier, Action<string, double> write)
    {
        Name = name;
        _write = write;
        Read(multiplier);
    }

    public string Name { get; }

    [ObservableProperty]
    public partial double Multiplier { get; set; }

    /// <summary>Shows the file's value without writing it back.</summary>
    public void Read(double multiplier)
    {
        _reading = true;
        Multiplier = multiplier;
        _reading = false;
    }

    partial void OnMultiplierChanged(double value)
    {
        if (!_reading)
        {
            _write(Name, value);
        }
    }
}
