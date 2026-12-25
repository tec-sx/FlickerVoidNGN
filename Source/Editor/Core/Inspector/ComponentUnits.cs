namespace Straylight.Editor.Core.Inspector;

/// <summary>The units of the components' numbers that are written without one in a scene.</summary>
internal static class ComponentUnits
{
    /// <summary>The unit beside a field's number, or null for a plain one.</summary>
    public static string? Find(string component, string field)
    {
        switch (component + "." + field)
        {
            case "water.depth":
            case "water.bank":
            case "water.shore":
            case "floats.extent":
            case "wades.floatDepth":
            case "perceiver.sightRange":
            case "perceiver.hearingRange":
            case "perceiver.eyeHeight":
            case "perceiver.nearRange":
            case "senses.smellRange":
            case "senses.tellRange":
            case "footsteps.stride":
            case "soundPortal.size":
            case "soundPortal.closedLoss":
            case "soundMask.range":
            case "sightScreen.size":
            case "screen.size":
            case "screen.laid":
                return "m";
            case "perceiver.interval":
            case "senses.noticeSeconds":
            case "senses.holdSeconds":
            case "senses.loseSeconds":
            case "senses.calmSeconds":
                return "s";
            case "senses.rememberHours":
                return "h";
            case "water.heading":
            case "perceiver.sightAngle":
            case "senses.focusAngle":
                return "°";
            case "floats.linearDrag":
            case "floats.angularDrag":
                return "/s";
            case "floats.buoyancy":
                return "x";
            default:
                return null;
        }
    }
}
