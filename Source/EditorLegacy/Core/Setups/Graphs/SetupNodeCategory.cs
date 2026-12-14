namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>What a pose graph node does, as the Nodes dock groups them and their headers are tinted.</summary>
public enum SetupNodeCategory
{
    /// <summary>Gives a pose of its own: a scope, a clip, a blend space, a stored pose.</summary>
    Sample,

    /// <summary>Mixes poses: blends, layers, additives.</summary>
    Combine,

    /// <summary>Changes a pose by rule: IK, look, feet, warps, jiggle.</summary>
    Modify,

    /// <summary>Picks or reshapes what flows: mirrors, masks, switches.</summary>
    Shape,

    /// <summary>Works out a number: parameters, remaps, curves.</summary>
    Values,

    /// <summary>The graph's output.</summary>
    Output,
}
