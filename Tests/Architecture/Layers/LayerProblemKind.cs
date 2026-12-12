namespace FlickerVoid.Architecture.Tests.Layers;

/// <summary>What is wrong with a project, a reference or the layer map.</summary>
public enum LayerProblemKind
{
    /// <summary>A project in a solution that the map does not place.</summary>
    Unplaced,

    /// <summary>A project the map places that no solution lists.</summary>
    Missing,

    /// <summary>A place on a layer or in a kit the map does not define.</summary>
    BadPlace,

    /// <summary>A reference to a layer the project's layer may not use.</summary>
    Upward,

    /// <summary>A reference from one kit to another that it does not declare.</summary>
    UndeclaredKit,

    /// <summary>A known crossing that no longer crosses.</summary>
    StaleKnown,

    /// <summary>A kit that needs a kit the map does not define, or kits that need each other in a circle.</summary>
    KitNeeds,
}
