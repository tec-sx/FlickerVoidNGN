using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Runtime.Entities;

/// <summary>
/// Draws the entities with <see cref="SmoothedMotion"/> between their last two fixed steps, by the fraction of the next step the frame
/// is into, so a character moved 60 times a second still moves on every frame of a faster screen and a camera following it does not
/// judder. Each frame's transform is the drawn one; before the next step each goes back to where the last step left it, unless
/// something put it elsewhere since it was drawn, which it then keeps. A game service: <c>Game</c> shows the entities before each frame,
/// puts them back before each step and notes them after it. Nested entities follow their parents and are left to the hierarchy.
/// </summary>
public sealed class MotionSmoothing
{
    /// <summary>A step longer than this is a jump, such as getting out of a car or a load, drawn at once rather than slid over.</summary>
    public const float MaxStepDistance = 5;

    private static readonly QueryDescription Smoothed = new QueryDescription().WithAll<Transform, SmoothedMotion>().WithNone<EntityParent, NestedUnder>();

    private long _step;
    private bool _shown;

    public MotionSmoothing()
    {
        ArrayRegistry.Add<SmoothedMotion>();
    }

    /// <summary>Draws the entity between its steps from now on, as a module does for what its fixed systems move.</summary>
    public static void Smooth(World world, Entity entity)
    {
        if (!world.Has<SmoothedMotion>(entity))
        {
            world.Add(entity, new SmoothedMotion());
        }
    }

    /// <summary>Puts each entity back where the last step left it, before the next step, unless it was put elsewhere since it was drawn.</summary>
    public void Restore(World world)
    {
        if (!_shown)
        {
            return;
        }

        _shown = false;
        long step = _step;
        world.Query(in Smoothed, (ref Transform transform, ref SmoothedMotion motion) =>
        {
            if (motion.Step == 0 || motion.Step != step)
            {
                // The last step did not see it (it is new, or was nested), so it stands where it was put.
                return;
            }

            if (Same(transform, motion.Shown))
            {
                transform = motion.Current;
                return;
            }

            motion.Previous = transform;
            motion.Current = transform;
        });
    }

    /// <summary>Notes where the step left each entity; one the step before did not see starts from here.</summary>
    public void Capture(World world)
    {
        _step++;
        long step = _step;
        world.Query(in Smoothed, (ref Transform transform, ref SmoothedMotion motion) =>
        {
            bool followed = motion.Step > 0 && motion.Step == step - 1;
            float distance = Vector3.Distance(motion.Current.Position, transform.Position);
            if (followed && distance <= MaxStepDistance)
            {
                motion.Previous = motion.Current;
            }
            else
            {
                motion.Previous = transform;
            }

            motion.Current = transform;
            motion.Step = step;
        });
    }

    /// <summary>Draws each entity <paramref name="fraction"/> of the way from its step before the last to its last.</summary>
    public void Show(World world, float fraction)
    {
        long step = _step;
        bool shown = _shown;
        world.Query(in Smoothed, (ref Transform transform, ref SmoothedMotion motion) =>
        {
            if (shown && !Same(transform, motion.Shown))
            {
                // Put somewhere by a frame's system: drawn there, and the next step starts there.
                motion.Previous = transform;
                motion.Current = transform;
            }

            if (motion.Step > 0 && motion.Step == step)
            {
                transform = Between(motion.Previous, motion.Current, fraction);
            }

            motion.Shown = transform;
        });
        _shown = true;
    }

    private static Transform Between(in Transform from, in Transform to, float fraction)
    {
        return new Transform
        {
            Position = Vector3.Lerp(from.Position, to.Position, fraction),
            Rotation = Quaternion.Slerp(from.Rotation, to.Rotation, fraction),
            Scale = Vector3.Lerp(from.Scale, to.Scale, fraction),
        };
    }

    private static bool Same(in Transform first, in Transform second)
    {
        return first.Position == second.Position && first.Rotation == second.Rotation && first.Scale == second.Scale;
    }
}
