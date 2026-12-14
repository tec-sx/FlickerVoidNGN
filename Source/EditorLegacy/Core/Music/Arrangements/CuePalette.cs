using System.Numerics;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>
/// The eight warm colours a cue can take, each with the name the Cue tab shows and the theme's key the editor draws it with
/// (<c>EditorCue1</c> to <c>EditorCue8</c>). A cue's file keeps the colour itself; the editor shows the nearest of these.
/// </summary>
public static class CuePalette
{
    public static IReadOnlyList<CueColor> Colors { get; } =
    [
        new("Mint", "EditorCue1", FromHex(0x56D1A3)),
        new("Orchid", "EditorCue2", FromHex(0xD892E8)),
        new("Sky", "EditorCue3", FromHex(0x58B0FF)),
        new("Amber", "EditorCue4", FromHex(0xE7B643)),
        new("Moss", "EditorCue5", FromHex(0x8CC36D)),
        new("Ember", "EditorCue6", FromHex(0xE27641)),
        new("Rose", "EditorCue7", FromHex(0xF08698)),
        new("Teal", "EditorCue8", FromHex(0x63B5B4)),
    ];

    /// <summary>The palette's colour nearest to a cue's.</summary>
    public static CueColor Nearest(Vector3 color)
    {
        CueColor best = Colors[0];
        float distance = float.MaxValue;
        foreach (CueColor each in Colors)
        {
            float to = Vector3.DistanceSquared(each.Value, color);
            if (to < distance)
            {
                distance = to;
                best = each;
            }
        }

        return best;
    }

    public static CueColor? Find(string name) => Colors.FirstOrDefault(each => string.Equals(each.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The colour a new cue takes: the first the arrangement's cues don't show yet, else the next in turn.</summary>
    public static CueColor ForNew(IReadOnlyList<Vector3> taken)
    {
        HashSet<string> used = [.. taken.Select(color => Nearest(color).Name)];
        CueColor? free = Colors.FirstOrDefault(each => !used.Contains(each.Name));
        return free ?? Colors[taken.Count % Colors.Count];
    }

    private static Vector3 FromHex(int rgb)
    {
        float red = ((rgb >> 16) & 0xFF) / 255f;
        float green = ((rgb >> 8) & 0xFF) / 255f;
        float blue = (rgb & 0xFF) / 255f;
        return new Vector3(red, green, blue);
    }
}
