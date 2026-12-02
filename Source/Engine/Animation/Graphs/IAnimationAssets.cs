using FlickerVoid.Engine.Animation.Clips;

namespace FlickerVoid.Engine.Animation.Graphs;

/// <summary>Finds the assets pose graphs play, by their content paths.</summary>
public interface IAnimationAssets
{
    /// <summary>The clip at the path, or null when there is none.</summary>
    Clip? FindClip(string path);
}
