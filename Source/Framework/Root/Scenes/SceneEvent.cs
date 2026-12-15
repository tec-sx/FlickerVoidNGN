using Straylight.Framework.Rules;

namespace Straylight.Framework.Scenes;

/// <summary>Something that happened to a scene; a travel names the arrival it was asked for.</summary>
public readonly struct SceneEvent
{
    public readonly SceneEventType Type;
    public readonly Scene Scene;
    public readonly Tag Arrival;

    public SceneEvent(SceneEventType type, Scene scene, Tag arrival)
    {
        Type = type;
        Scene = scene;
        Arrival = arrival;
    }
}
