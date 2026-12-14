using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Serialization;

namespace FlickerVoid.EditorLegacy.Assets.Setups;

/// <summary>
/// A motion map file (<c>.fvmotions</c>) being edited in the setup editor's Motion map view: edited in place, kept unsaved in the
/// content by <see cref="ContentDocument{T}.Hold"/> until it is saved or discarded. Throws <see cref="InvalidDataException"/> when the
/// file can't be read.
/// </summary>
public sealed class MotionMapDocument(UnsavedContent content, string path)
    : ContentDocument<MotionMapFile>(content, path, AnimationJsonContext.Default.MotionMapFile)
{
    public MotionMapFile Map => Value;
}
