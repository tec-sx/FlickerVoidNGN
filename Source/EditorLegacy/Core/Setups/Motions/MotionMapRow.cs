namespace FlickerVoid.EditorLegacy.Core.Setups.Motions;

/// <summary>A map of the preview's stack, the top first, with how many entries it holds.</summary>
public sealed record MotionMapRow(string Path, int Count)
{
    public string Name => System.IO.Path.GetFileName(Path);
}
