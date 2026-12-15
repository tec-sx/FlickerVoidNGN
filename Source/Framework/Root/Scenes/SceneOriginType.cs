namespace Straylight.Framework.Scenes;

/// <summary>How an entity came into its scene, which decides what the editor writes back and what a save keeps.</summary>
internal enum SceneOriginType : byte
{
    /// <summary>An entry of the scene's file.</summary>
    Authored,

    /// <summary>A part of a template placed in the file.</summary>
    Part,

    /// <summary>The root of a copy spawned while the scene was loaded.</summary>
    Spawned,

    /// <summary>A part of a spawned copy.</summary>
    SpawnedPart,

    /// <summary>A traveller that came from another scene, or one of its children.</summary>
    Carried,
}
