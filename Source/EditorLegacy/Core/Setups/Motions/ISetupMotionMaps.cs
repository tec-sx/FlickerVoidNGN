using FlickerVoid.EngineLegacy.Animation.Logic;

namespace FlickerVoid.EditorLegacy.Core.Setups.Motions;

/// <summary>The motion maps the setup editor edits, each held unsaved like the setup itself once edited.</summary>
public interface ISetupMotionMaps
{
    /// <summary>The map at the content path, edited in place; null when it can't be read.</summary>
    MotionMapFile? Open(string path);

    /// <summary>Keeps the map at the path unsaved after an edit.</summary>
    void Edited(string path);
}
