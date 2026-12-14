using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Runtime.Data;

namespace FlickerVoid.EditorLegacy.Assets.Setups;

/// <summary>
/// An animation setup file (<c>.fvanim</c>) being edited: the setup editor edits <see cref="Setup"/> in place, and
/// <see cref="ContentDocument{T}.Hold"/> keeps it unsaved in the content until it is saved or discarded. Throws
/// <see cref="InvalidDataException"/> when the file can't be read.
/// </summary>
public sealed class SetupDocument(UnsavedContent content, DataTypes types, string path)
    : ContentDocument<PoseGraphFile>(content, path, file => PoseGraphFile.Read(path, file, types), (setup, _) => PoseGraphFile.Write(setup, types))
{
    public PoseGraphFile Setup => Value;
}
