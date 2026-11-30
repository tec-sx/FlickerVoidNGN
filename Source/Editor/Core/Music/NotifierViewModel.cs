using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>A marker of the arrangement as a row of the Cue tab: its name, which gameplay hears, and the bar it sits on.</summary>
public sealed partial class NotifierViewModel : ObservableObject
{
    private readonly Action _edited;

    public NotifierViewModel(MusicMarker marker, Action edited)
    {
        Marker = marker;
        _edited = edited;
    }

    public MusicMarker Marker { get; }

    public string Name
    {
        get => Marker.Name;
        set
        {
            Marker.Name = value;
            OnPropertyChanged();
            _edited();
        }
    }

    public decimal Bar
    {
        get => (decimal)Marker.Bar;
        set
        {
            Marker.Bar = (double)Math.Max(1, value);
            OnPropertyChanged();
            _edited();
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Bar));
    }
}
