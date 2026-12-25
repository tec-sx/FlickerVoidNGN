using System;
using System.Numerics;

namespace Straylight.Editor.Core.Acts;

/// <summary>The colour of each role of an act, the same on the stage, in the panel and on the lanes.</summary>
public static class ActColors
{
    // The colours of the theme's keys beside them.
    private static readonly uint[] Tints = new uint[] { 0xF26A5D, 0x58B0FF, 0x8CC36D, 0xD892E8, 0xE7B643, 0x63B5B4, 0xF08698, 0xE27641 };
    private static readonly string[] Keys = new string[] { "EditorTrack2", "EditorCue3", "EditorCue5", "EditorCue2", "EditorCue4", "EditorCue8", "EditorCue7", "EditorCue6" };

    /// <summary>The theme's key of the colour.</summary>
    public static string GetKey(int role)
    {
        return Keys[role % Keys.Length];
    }

    /// <summary>The colour as red, green and blue bytes.</summary>
    public static uint GetTint(int role)
    {
        return Tints[role % Tints.Length];
    }

    /// <summary>The colour as an overlay draws it.</summary>
    public static Vector4 Get(int role, float opacity)
    {
        uint tint = GetTint(role);
        float red = ((tint >> 16) & 255) / 255f;
        float green = ((tint >> 8) & 255) / 255f;
        float blue = (tint & 255) / 255f;
        return new Vector4(red, green, blue, opacity);
    }
}
