using System.Numerics;

using Arch.Core;
using Arch.System;

using FlickerVoid.EngineLegacy.Physics;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Events;
using FlickerVoid.EngineLegacy.Runtime.Geometry;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Characters.Movement;

/// <summary>
/// Walks characters to their destinations each fixed step: through the corners of the path the <see cref="PathFinder"/> finds (or in a
/// straight line without one) at their speed, turning to face where they walk, standing on whatever physics finds below them, and
/// sending an <see cref="ArrivedEvent"/> at the last corner; characters steered along a direction (<see cref="SteerCommand"/>) the same
/// way, kept on the ground the path finder knows, with no end until the steering ends; turns characters in place to face a point
/// (<see cref="FaceCommand"/>); and lets every character fall onto the ground below it.
/// </summary>
public sealed class CharacterMovementSystem : BaseSystem<World, GameTime>
{
    /// <summary>How far above its feet a character looks for ground, so it climbs small steps and slopes.</summary>
    public const float StepHeight = 0.4f;

    /// <summary>How fast a character falls onto the ground below it, in metres a second.</summary>
    public const float FallSpeed = 8;

    /// <summary>How far below its feet a character looks for ground to fall onto.</summary>
    private const float GroundSearch = 100;

    /// <summary>How near the paths' end must come to a point walked onto for the last straight stretch to be left out.</summary>
    private const float OntoSlack = 0.05f;

    private static readonly QueryDescription Walking = new QueryDescription().WithAll<CharacterMover, Destination, Transform>();
    private static readonly QueryDescription Turning = new QueryDescription().WithAll<CharacterMover, Facing, Transform>();
    private static readonly QueryDescription Steered = new QueryDescription().WithAll<CharacterMover, Heading, Transform>();
    private static readonly QueryDescription Handed = new QueryDescription().WithAll<CharacterMover, RootMotionHandover, Transform>();
    private static readonly QueryDescription Standing = new QueryDescription().WithAll<CharacterMover, Transform>().WithNone<Destination, Heading, NestedUnder>();

    private readonly EventBus _events;
    private readonly IPhysicsSystem? _physics;
    private readonly List<(Entity Entity, Vector3 Point)> _arrived = [];
    private readonly List<Entity> _faced = [];

    public CharacterMovementSystem(World world, EventBus events, IPhysicsSystem? physics)
        : base(world)
    {
        _events = events;
        _physics = physics;
        ArrayRegistry.Add<Destination>();
        ArrayRegistry.Add<Facing>();
        ArrayRegistry.Add<Heading>();
        ArrayRegistry.Add<RootMotionHandover>();
        events.Handle((in MoveCommand command) => Move(command));
        events.Handle((in SteerCommand command) => Steer(command));
        events.Handle((in FaceCommand command) => Face(command));
        events.Handle((in StopCommand command) => Halt(command.Character));
    }

    /// <summary>Finds the way around obstacles; set by the module that provides paths, such as Ai.</summary>
    public IPathFinder? PathFinder { get; set; }

    public override void Update(in GameTime t)
    {
        World.Query(in Handed, (Entity entity, ref RootMotionHandover handover, ref Transform transform) => TakeRootMotion(entity, ref handover, ref transform));
        float seconds = (float)t.Elapsed.TotalSeconds;
        _arrived.Clear();
        World.Query(in Walking, (Entity entity, ref CharacterMover mover, ref Destination destination, ref Transform transform) =>
        {
            Vector3 corner = destination.Corners[destination.Corner];
            float speed = SpeedOf(mover, destination.Run);
            if (!Walk(entity, mover, corner, speed, ref transform, seconds))
            {
                return;
            }

            if (destination.Corner == destination.Corners.Count - 1)
            {
                _arrived.Add((entity, corner));
            }
            else
            {
                destination.Corner++;
            }
        });

        World.Query(in Steered, (Entity entity, ref CharacterMover mover, ref Heading heading, ref Transform transform) =>
        {
            float speed = SpeedOf(mover, heading.Run);
            Step(entity, mover, heading.Direction, speed, ref transform, seconds);
        });
        World.Query(in Standing, (Entity entity, ref Transform transform) =>
        {
            Vector3 position = transform.Position;
            position.Y = Settle(entity, position, position.Y, seconds);
            transform.Position = position;
        });

        foreach ((Entity entity, Vector3 point) in _arrived)
        {
            World.Remove<Destination>(entity);
            _events.Send(new ArrivedEvent(entity, point));
        }

        _faced.Clear();
        World.Query(in Turning, (Entity entity, ref CharacterMover mover, ref Facing facing, ref Transform transform) =>
        {
            Quaternion turned = Turn(transform.Rotation, facing.Direction, mover.TurnSpeed * seconds);
            transform.Rotation = turned;
            Quaternion target = Face(facing.Direction);
            if (turned == target)
            {
                _faced.Add(entity);
            }
        });

        foreach (Entity entity in _faced)
        {
            World.Remove<Facing>(entity);
            _events.Send(new FacedEvent(entity));
        }
    }

    private static float SpeedOf(in CharacterMover mover, bool run) => run ? mover.RunSpeed : mover.Speed;

    /// <summary>Moves one step toward the point at the speed; true once there.</summary>
    private bool Walk(Entity entity, in CharacterMover mover, Vector3 point, float speed, ref Transform transform, float seconds)
    {
        Vector3 position = transform.Position;
        Vector3 toPoint = point - position;
        toPoint.Y = 0;
        float distance = toPoint.Length();
        if (distance <= mover.ArriveDistance)
        {
            return true;
        }

        Vector3 direction = toPoint / distance;
        float step = MathF.Min(speed * seconds, distance);
        Advance(entity, mover, direction, step, ref transform, seconds);
        return distance - step <= mover.ArriveDistance;
    }

    /// <summary>Moves and turns the character by the root motion its animation handed over, kept to its paths and its ground.</summary>
    private void TakeRootMotion(Entity entity, ref RootMotionHandover handover, ref Transform transform)
    {
        if (handover.IsEmpty)
        {
            return;
        }

        Vector3 position = transform.Position;
        Vector3 wanted = position + new Vector3(handover.Moved.X, 0, handover.Moved.Z);
        if (PathFinder is not null)
        {
            wanted = PathFinder.Constrain(position, wanted);
        }

        wanted.Y = Settle(entity, wanted, position.Y + handover.Moved.Y, 0);
        transform.Position = wanted;
        Quaternion turned = handover.Turned * transform.Rotation;
        transform.Rotation = Quaternion.Normalize(turned);
        handover = new RootMotionHandover();
    }

    /// <summary>Moves one step along a steered direction, at the speed scaled by its length.</summary>
    private void Step(Entity entity, in CharacterMover mover, Vector3 direction, float speed, ref Transform transform, float seconds)
    {
        float length = direction.Length();
        float scale = MathF.Min(length, 1);
        Vector3 unit = direction / length;
        float step = speed * scale * seconds;
        Vector3 position = transform.Position;
        Vector3 wanted = position + (unit * step);
        if (PathFinder is not null)
        {
            wanted = PathFinder.Constrain(position, wanted);
        }

        Vector3 moved = wanted - position;
        moved.Y = 0;
        float distance = moved.Length();
        if (distance < 1e-6f)
        {
            transform.Rotation = Turn(transform.Rotation, unit, mover.TurnSpeed * seconds);
            position.Y = Settle(entity, position, position.Y, seconds);
            transform.Position = position;
            return;
        }

        Advance(entity, mover, moved / distance, distance, ref transform, seconds);
    }

    /// <summary>Moves the step along the unit direction on the ground, turning toward it.</summary>
    private void Advance(Entity entity, in CharacterMover mover, Vector3 direction, float step, ref Transform transform, float seconds)
    {
        Vector3 position = transform.Position;
        Vector3 moved = position + (direction * step);
        moved.Y = Settle(entity, moved, position.Y, seconds);
        transform.Position = moved;
        transform.Rotation = Turn(transform.Rotation, direction, mover.TurnSpeed * seconds);
    }

    /// <summary>
    /// The height a character standing over a point at <paramref name="height"/> moves to this step: onto ground within a step of its
    /// feet, falling toward ground further below, or staying where physics finds none; its own body is never ground.
    /// </summary>
    private float Settle(Entity character, Vector3 point, float height, float seconds)
    {
        if (_physics is null)
        {
            return height;
        }

        Vector3 origin = new(point.X, height + StepHeight, point.Z);
        Ray down = new(origin, -Vector3.UnitY);
        if (!_physics.RayCast(down, GroundSearch, character, out RayHit hit))
        {
            return height;
        }

        float ground = hit.Point.Y;
        if (ground >= height - StepHeight)
        {
            return ground;
        }

        float fallen = height - (FallSpeed * seconds);
        return MathF.Max(fallen, ground);
    }

    /// <summary>Turns the yaw toward the direction by at most the given degrees; a character faces down its +Z axis, the front of a glTF model.</summary>
    private static Quaternion Turn(Quaternion rotation, Vector3 direction, float maxDegrees)
    {
        Quaternion target = Face(direction);
        float dot = MathF.Abs(Quaternion.Dot(rotation, target));
        float angle = float.RadiansToDegrees(2 * MathF.Acos(MathF.Min(dot, 1)));
        if (angle <= maxDegrees)
        {
            return target;
        }

        return Quaternion.Slerp(rotation, target, maxDegrees / angle);
    }

    /// <summary>The rotation whose +Z points down the direction on the ground plane.</summary>
    private static Quaternion Face(Vector3 direction)
    {
        float yaw = MathF.Atan2(direction.X, direction.Z);
        return Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
    }

    private void Face(in FaceCommand command)
    {
        Entity character = command.Character;
        if (!World.IsAlive(character) || !World.Has<CharacterMover>(character) || !World.Has<Transform>(character))
        {
            return;
        }

        Stop(character);
        Transform transform = World.Get<Transform>(character);
        Vector3 direction = command.Point - transform.Position;
        direction.Y = 0;
        if (direction.LengthSquared() < 1e-6f)
        {
            _events.Send(new FacedEvent(character));
            return;
        }

        Vector3 way = Vector3.Normalize(direction);
        Quaternion wanted = Face(way);
        if (MathF.Abs(Quaternion.Dot(transform.Rotation, wanted)) > 1 - 1e-6f)
        {
            _events.Send(new FacedEvent(character));
            return;
        }

        Facing facing = new() { Direction = way };
        if (World.Has<Facing>(character))
        {
            World.Set(character, facing);
        }
        else
        {
            World.Add(character, facing);
        }
    }

    private void Move(in MoveCommand command)
    {
        Entity character = command.Character;
        if (!World.IsAlive(character) || !World.Has<CharacterMover>(character) || !World.Has<Transform>(character))
        {
            return;
        }

        List<Vector3> corners = [];
        if (PathFinder is null)
        {
            corners.Add(command.Point);
        }
        else
        {
            Vector3 from = World.Get<Transform>(character).Position;
            if (!PathFinder.TryFindPath(from, command.Point, corners) || corners.Count == 0)
            {
                Stop(character);
                return;
            }

            if (command.Onto && Vector2.Distance(Flat(corners[^1]), Flat(command.Point)) > OntoSlack)
            {
                corners.Add(command.Point);
            }
        }

        if (World.Has<Facing>(character))
        {
            World.Remove<Facing>(character);
        }

        RemoveHeading(character);
        Destination destination = new() { Point = command.Point, Corners = corners, Run = command.Run };
        if (World.Has<Destination>(character))
        {
            World.Set(character, destination);
        }
        else
        {
            World.Add(character, destination);
        }
    }

    private static Vector2 Flat(Vector3 point) => new(point.X, point.Z);

    /// <summary>Steers the character along the direction flattened onto the ground, replacing where it was going; a zero direction ends the steering.</summary>
    private void Steer(in SteerCommand command)
    {
        Entity character = command.Character;
        if (!World.IsAlive(character) || !World.Has<CharacterMover>(character))
        {
            return;
        }

        Vector3 direction = command.Direction;
        direction.Y = 0;
        if (direction.LengthSquared() < 1e-6f)
        {
            RemoveHeading(character);
            return;
        }

        if (World.Has<Destination>(character))
        {
            World.Remove<Destination>(character);
        }

        if (World.Has<Facing>(character))
        {
            World.Remove<Facing>(character);
        }

        Heading heading = new() { Direction = direction, Run = command.Run };
        if (World.Has<Heading>(character))
        {
            World.Set(character, heading);
        }
        else
        {
            World.Add(character, heading);
        }
    }

    /// <summary>Stops the character walking, steered or turning to face a point.</summary>
    private void Halt(Entity character)
    {
        Stop(character);
        if (World.IsAlive(character) && World.Has<Facing>(character))
        {
            World.Remove<Facing>(character);
        }
    }

    private void Stop(Entity character)
    {
        if (World.IsAlive(character) && World.Has<Destination>(character))
        {
            World.Remove<Destination>(character);
        }

        RemoveHeading(character);
    }

    private void RemoveHeading(Entity character)
    {
        if (World.IsAlive(character) && World.Has<Heading>(character))
        {
            World.Remove<Heading>(character);
        }
    }
}
