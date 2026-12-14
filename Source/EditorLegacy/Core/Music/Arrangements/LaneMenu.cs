using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>
/// What the lanes' right-click menu offers where it opened: an empty clip on the free bars of a layer (a region on a scatter
/// layer's, a block on a shot layer's), at a time; removing what is picked (the sections of loops alone, X or Delete); and removing
/// the whole loops they are in (Ctrl+X or Ctrl+Delete). Each is null where it is not offered.
/// </summary>
public sealed record LaneMenu(object? AddTo, double Time, string? Remove, string? RemoveWhole)
{
    /// <summary>The words of the add item.</summary>
    public string AddText
    {
        get
        {
            switch (AddTo)
            {
                case MusicShot:
                    return "Add a block here";
                case MusicLayer { Scatters: true }:
                    return "Add a scatter region here";
                default:
                    return "Add an empty clip here";
            }
        }
    }
}
