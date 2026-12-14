namespace FlickerVoid.EditorLegacy.Assets.Models;

/// <summary>
/// A skeleton the import popup offers to pose a model's characters on: the model's own rig (an empty path) or a skeleton file,
/// with how many joints the rig has or how many of the file's joints it has.
/// </summary>
public sealed record SkeletonChoice(string Name, string Path, string Count);
