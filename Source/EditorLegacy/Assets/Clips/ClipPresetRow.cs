namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>
/// A line of the Compression dock's table: the source or a preset, what the clip takes compressed with it and how far it strays,
/// and how many of the project's clips use it. <paramref name="Preset"/> is what a clip file names it by; empty for the source.
/// </summary>
public sealed record ClipPresetRow(string Name, string Preset, string Size, string Ratio, string Error, bool IsOver, int Clips)
{
    public bool IsSource => Preset.Length == 0;
}
