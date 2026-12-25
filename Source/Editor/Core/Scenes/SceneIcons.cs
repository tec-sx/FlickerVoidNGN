using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Scenes;

/// <summary>The outline's icon of an entity, from the first component it has that names one; <c>Empty</c> when none does.</summary>
public static class SceneIcons
{
    /// <summary>Scene component names and their icons, most telling first: a character with a mesh is a character.</summary>
    private static readonly string[] Components =
    {
        "camera", "animator", "character", "pointLight", "spotLight", "probes", "sceneMood", "sceneEnvironment", "sceneMusic",
        "soundEmitter", "trigger", "cameraCue", "fog", "indoor", "decal", "rigidBody", "solid", "meshLook", "volume",
    };

    private static readonly string[] Icons =
    {
        "Camera", "Character", "Character", "PointLight", "SpotLight", "Probe", "Mood", "Environment", "Music",
        "Sound", "Trigger", "Camera", "Environment", "Grid", "Stamp", "Cube", "Cube", "Model", "Grid",
    };

    public const string Folder = "Folder";

    public static string For(Entity entity)
    {
        for (int index = 0; index < Components.Length; index++)
        {
            if (entity.Entry[Components[index]] is not null)
            {
                return Icons[index];
            }
        }

        return "Empty";
    }
}
