using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music.Arrangements;

/// <summary>Builds the Marker tab of a marker of the Street arrangement and records the edits and removals it makes.</summary>
internal sealed class MarkerViewModelTestsBuilder
{
    public MusicArrangement Arrangement { get; } = new() { Tempo = 96, Layers = [new MusicLayer { Name = "Bass" }, new MusicLayer { Name = "Drums" }] };

    public List<string> Removed { get; } = [];

    public int Edits { get; private set; }

    public MarkerViewModel Build(string name, double bar, string layer = "")
    {
        MusicMarker marker = new() { Name = name, Bar = bar, Layer = layer };
        Arrangement.Markers.Add(marker);
        return new MarkerViewModel(marker, Arrangement, "Street", () => Edits++, each => Removed.Add(each.Name));
    }
}
