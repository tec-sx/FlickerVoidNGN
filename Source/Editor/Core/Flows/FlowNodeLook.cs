namespace Straylight.Editor.Core.Flows;

/// <summary>What kind of node a type is, which tints its header, and the icon beside its title (named as in the shell's icon set).</summary>
public sealed record FlowNodeLook(string Kind, string Icon)
{
    private static readonly Dictionary<string, FlowNodeLook> Known = new()
    {
        ["start"] = new("Start", "Play"),
        ["end"] = new("Finish", "Stop"),
        ["line"] = new("Dialogue", "Talk"),
        ["choice"] = new("Choice", "Branch"),
        ["switchCamera"] = new("Camera", "Camera"),
        ["fadeScreen"] = new("Camera", "Camera"),
        ["shakeCamera"] = new("Camera", "Camera"),
        ["branch"] = new("Condition", "Branch"),
        ["waitFor"] = new("Condition", "Clock"),
        ["wait"] = new("Condition", "Clock"),
    };

    private static readonly FlowNodeLook Other = new("Effect", "Effects");

    /// <summary>The look of a node type; types not listed look like effects.</summary>
    public static FlowNodeLook For(string type)
    {
        if (Known.TryGetValue(type, out FlowNodeLook? look))
        {
            return look;
        }

        return Other;
    }
}
