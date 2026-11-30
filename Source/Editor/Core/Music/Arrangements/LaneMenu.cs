using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music.Arrangements;

/// <summary>
/// What the lanes' right-click menu offers where it opened: an empty clip on the free bars of a layer (a region on a scatter
/// layer's), at a time; removing what is picked (the sections of loops alone, X or Delete); and removing the whole loops they are
/// in (Ctrl+X or Ctrl+Delete). Each is null where it is not offered.
/// </summary>
public sealed record LaneMenu(MusicLayer? AddTo, double Time, string? Remove, string? RemoveWhole)
{
    /// <summary>The words of the add item.</summary>
    public string AddText => AddTo is { Scatters: true } ? "Add a scatter region here" : "Add an empty clip here";
}
