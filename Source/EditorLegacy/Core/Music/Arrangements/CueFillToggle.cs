using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>A layer's fill at a cue's edge as the Cue tab toggles it: the layer, the kind, the sound it plays and whether it plays here.</summary>
public sealed record CueFillToggle(MusicLayer Layer, MusicFillKind Kind, string Sound, bool IsOn)
{
    public string Name => Layer.Name;

    /// <summary>The row's label, on the first toggle of its kind only.</summary>
    public string Label { get; init; } = string.Empty;
}
