namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A clip or blend space in the clip picker: its name and path, whether it is a blend space, whether it loops, and its length or clips.</summary>
public sealed record ClipPickerRow(string Name, string Path, bool IsBlend, bool IsLoop, string Detail)
{
    public string Icon => IsBlend ? "Grid" : "Film";
}
