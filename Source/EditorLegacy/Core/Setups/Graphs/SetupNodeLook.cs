using System.Collections.Frozen;

using FlickerVoid.EditorLegacy.Core.Inspector;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>How the Pose graph view shows a node type, by its <c>$type</c>: its title, its category and its icon's name.</summary>
public sealed record SetupNodeLook(string Title, SetupNodeCategory Category, string Icon)
{
    private static readonly FrozenDictionary<string, SetupNodeLook> s_looks = new Dictionary<string, SetupNodeLook>(StringComparer.Ordinal)
    {
        ["output"] = new("Output", SetupNodeCategory.Output, "Person"),
        ["scope"] = new("Scope", SetupNodeCategory.Sample, "Play"),
        ["clip"] = new("Clip", SetupNodeCategory.Sample, "Clip"),
        ["blendSpace"] = new("Blend space", SetupNodeCategory.Sample, "ChartScatter"),
        ["storedPose"] = new("Stored pose", SetupNodeCategory.Sample, "Pin"),
        ["blend"] = new("Blend", SetupNodeCategory.Combine, "Layers"),
        ["blendByMask"] = new("Blend by mask", SetupNodeCategory.Combine, "Group"),
        ["additive"] = new("Additive", SetupNodeCategory.Combine, "Add"),
        ["override"] = new("Override", SetupNodeCategory.Combine, "Swap"),
        ["smoothBlend"] = new("Smooth blend", SetupNodeCategory.Combine, "Activity"),
        ["blendByValue"] = new("Blend by value", SetupNodeCategory.Combine, "Gauge"),
        ["mirror"] = new("Mirror", SetupNodeCategory.Shape, "Mirror"),
        ["lodMask"] = new("LOD mask", SetupNodeCategory.Shape, "Filter"),
        ["switchByLod"] = new("Switch by LOD", SetupNodeCategory.Shape, "Branch"),
        ["switchByTag"] = new("Switch by tag", SetupNodeCategory.Shape, "Tag"),
        ["parameter"] = new("Parameter", SetupNodeCategory.Values, "Variable"),
        ["remap"] = new("Remap", SetupNodeCategory.Values, "Ruler"),
        ["curve"] = new("Curve", SetupNodeCategory.Values, "Line"),
        ["spring"] = new("Spring", SetupNodeCategory.Values, "Waveform"),
        ["select"] = new("Select", SetupNodeCategory.Values, "List"),
        ["limbIk"] = new("Limb IK", SetupNodeCategory.Modify, "Bone"),
        ["look"] = new("Look", SetupNodeCategory.Modify, "Look"),
        ["feet"] = new("Feet", SetupNodeCategory.Modify, "Steps"),
        ["jiggle"] = new("Jiggle", SetupNodeCategory.Modify, "AudioLines"),
        ["impulse"] = new("Impulse", SetupNodeCategory.Modify, "Zap"),
        ["warp"] = new("Warp to target", SetupNodeCategory.Modify, "Route"),
        ["strideWarp"] = new("Stride warp", SetupNodeCategory.Modify, "Walk"),
        ["orientationWarp"] = new("Orientation warp", SetupNodeCategory.Modify, "Rotate"),
        ["lean"] = new("Lean", SetupNodeCategory.Modify, "Transform"),
        ["locomotionStyle"] = new("Locomotion style", SetupNodeCategory.Modify, "Wind"),
        ["twist"] = new("Twist", SetupNodeCategory.Modify, "Repeat"),
        ["slopeWarp"] = new("Slope warp", SetupNodeCategory.Modify, "Roof"),
        ["steeringWarp"] = new("Steering warp", SetupNodeCategory.Modify, "Where"),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>The tint a node of the category takes, as the theme names its brushes (<c>Flow{Kind}HeaderBrush</c>).</summary>
    public string Kind => $"Graph{Category}";

    /// <summary>The look of the node type; a type no look names is a Modify node titled from its name.</summary>
    public static SetupNodeLook Find(string type)
    {
        if (s_looks.TryGetValue(type, out SetupNodeLook? look))
        {
            return look;
        }

        return new SetupNodeLook(DisplayNames.FromIdentifier(type), SetupNodeCategory.Modify, "Data");
    }
}
