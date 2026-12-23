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
                return "m";
            case "water.heading":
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
