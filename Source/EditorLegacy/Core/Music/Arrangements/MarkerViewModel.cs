using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>The Marker tab: a marker's name, which gameplay hears, the bar it sits on and the layer it belongs to, and Remove.</summary>
public sealed partial class MarkerViewModel : ObservableObject
{
    public const string WholeArrangement = "Whole arrangement";

    private readonly MusicArrangement _arrangement;
    private readonly string _title;
    private readonly Action _edited;
    private readonly Action<MusicMarker> _remove;

    public MarkerViewModel(MusicMarker marker, MusicArrangement arrangement, string title, Action edited, Action<MusicMarker> remove)
    {
        Marker = marker;
        _arrangement = arrangement;
        _title = title;
        _edited = edited;
        _remove = remove;
    }

    public MusicMarker Marker { get; }

    /// <summary>Where it is, under its name in the panel's header: "Street / marker 1 / bar 6".</summary>
    public string Place
    {
        get
        {
            int index = _arrangement.Markers.IndexOf(Marker) + 1;
            return $"{_title} / marker {index} / bar {Marker.Bar:0.##}";
        }
    }

    public string Name
    {
        get => Marker.Name;
        set
        {
            string name = value.Trim();
            if (name.Length == 0 || name == Marker.Name)
            {
                return;
            }

            Marker.Name = name;
            Edited();
        }
    }

    public decimal Bar
    {
        get => (decimal)Marker.Bar;
        set
        {
            double bar = Math.Max(1, (double)value);
            if (bar == Marker.Bar)
            {
                return;
            }

            Marker.Bar = bar;
            Edited();
        }
    }

    /// <summary>The layers it can belong to, the whole arrangement first.</summary>
    public IReadOnlyList<string> LayerChoices => [WholeArrangement, .. _arrangement.Layers.Select(layer => layer.Name)];

    public string Layer
    {
        get => Marker.Layer.Length > 0 ? Marker.Layer : WholeArrangement;
        set
        {
            string layer = value == WholeArrangement ? string.Empty : value ?? string.Empty;
            if (layer == Marker.Layer)
            {
                return;
            }

            Marker.Layer = layer;
            Edited();
        }
    }

    public string HeardText => "Gameplay hears the marker each time the music passes it, once a pass in a cue; on a layer, only while that layer sounds.";

    public void Refresh() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private void Remove() => _remove(Marker);

    private void Edited()
    {
        _edited();
        Refresh();
    }
}
