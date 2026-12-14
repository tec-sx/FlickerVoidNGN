using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Sounds;
using FlickerVoid.EngineLegacy.Cameras.Triggers;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>The music areas the scene's listener stands in, which the music hears from it, and where to stand it in an area.</summary>
public static class ListenerAreas
{
    private static readonly QueryDescription Listeners = new QueryDescription().WithAll<AudioListener, Transform>();

    private static readonly QueryDescription Areas = new QueryDescription().WithAll<MusicArea, TriggerArea, Transform>();

    /// <summary>The scene's listener, the player's ears; null when no entity listens.</summary>
    public static Entity? FindListener(World world)
    {
        Entity? found = null;
        world.Query(in Listeners, (Entity entity) => found ??= entity);
        return found;
    }

    /// <summary>The tags the music areas holding the listener ask for, once each and in order; none without a listener.</summary>
    public static IReadOnlyList<string> FindAsks(World world)
    {
        if (FindListener(world) is not { } listener)
        {
            return [];
        }

        Vector3 position = world.Get<Transform>(listener).Position;
        SortedSet<string> asks = new(StringComparer.OrdinalIgnoreCase);
        world.Query(in Areas, (ref MusicArea music, ref TriggerArea area, ref Transform transform) =>
        {
            if (!TriggerAreaSystem.Holds(area, transform, position))
            {
                return;
            }

            foreach (Tag tag in music.Asks)
            {
                asks.Add(tag.Name);
            }
        });

        return [.. asks];
    }

    /// <summary>The middle of an area's floor, where the listener stands to be in it.</summary>
    public static Vector3 FindStandingPoint(World world, Entity area)
    {
        Transform transform = world.Get<Transform>(area);
        TriggerArea trigger = world.Get<TriggerArea>(area);
        Vector3 floor = new(trigger.Offset.X, trigger.Offset.Y - (trigger.Size.Y * 0.5f), trigger.Offset.Z);
        Matrix4x4 matrix = transform.ToMatrix();
        return Vector3.Transform(floor, matrix);
    }
}
