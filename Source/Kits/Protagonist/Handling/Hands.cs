using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Holding;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Kits.Handling;

/// <summary>
/// What people do with props by hand: pick up, carry, put down where it is pointed, throw there, and drag what is too heavy. It holds
/// whatever is asked of it, by the player's click or by a rule, and never by time.
/// </summary>
public sealed class Hands
{
    private const float Gravity = 9.81f;

    // Where a carried thing is: its near side so far before the body's middle, its grip so high over the feet; one with a handle hangs lower.
    private const float Clear = 0.32f;
    private const float CarryHeight = 1;
    private const float HangHeight = 0.72f;

    // In metres and seconds: a thing is put once it is this near its place, or after so long.
    private const float PutWithin = 0.05f;
    private const float PutSeconds = 1.5f;

    private readonly Game _game;
    private readonly PropTable _props;
    private readonly HandlingSetup _setup;
    private readonly List<HeldThing> _things = new List<HeldThing>();

    internal Hands(Game game, PropTable props, HandlingSetup setup)
    {
        _game = game;
        _props = props;
        _setup = setup;
    }

    /// <summary>What the person holds; none for nothing.</summary>
    public Entity GetHeld(Entity who)
    {
        return _props.Holds.FindHeld(who);
    }

    /// <summary>Whether a person could lift the prop: its file says so, or its weight and its size do.</summary>
    public bool CanCarry(Entity prop)
    {
        PropFile file = _props.GetFile(prop);
        if (IsFixed(prop) || file.Handle == PropHandleType.None || file.Handle == PropHandleType.Drag)
        {
            return false;
        }

        Vector3 size = _props.GetBounds(prop).Extents * 2;
        float longest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        return file.Handle == PropHandleType.Carry || (_props.GetMass(prop) <= _setup.CarryMass && longest <= _setup.CarrySize);
    }

    /// <summary>Whether a person could pull it along the ground.</summary>
    public bool CanDrag(Entity prop)
    {
        PropFile file = _props.GetFile(prop);
        bool isLight = _props.GetMass(prop) <= _setup.DragMass || file.Handle == PropHandleType.Drag;
        return !IsFixed(prop) && isLight && file.Handle != PropHandleType.None && !CanCarry(prop);
    }

    /// <summary>Takes the prop up, what was held before put down; false when it is out of reach, too heavy or in other hands.</summary>
    public bool PickUp(Entity who, Entity prop)
    {
        if (!CanCarry(prop) || !IsInReach(who, prop))
        {
            return false;
        }

        PutDown(who);
        Bounds box = _props.GetBounds(prop);
        HeldThing thing = default(HeldThing);
        thing.Holder = who;
        thing.Prop = prop;
        thing.Ahead = Clear + MathF.Max(box.Extents.X, box.Extents.Z);
        thing.Height = CarryHeight;
        HoldDescription hold = MakeHold();
        hold.Grip = box.Center;
        Vector3 grip;
        if (TryGetGrip(prop, out grip))
        {
            hold.Grip = grip;
            thing.Height = HangHeight;
        }

        if (!_props.Holds.Hold(who, prop, in hold))
        {
            return false;
        }

        _things.Add(thing);
        Show(who, _setup.CarryParameter, 1);
        return true;
    }

    /// <summary>Takes hold of a heavy prop where it is nearest, or by its shafts; it follows the holder's steps.</summary>
    public bool Drag(Entity who, Entity prop)
    {
        if (!CanDrag(prop) || !IsInReach(who, prop))
        {
            return false;
        }

        PutDown(who);
        Vector3 feet = GetFeet(who);
        Matrix4x4 world = _game.Transforms.GetWorld(prop);
        Vector3 grip;
        if (!TryGetGrip(prop, out grip))
        {
            Matrix4x4 back;
            Matrix4x4.Invert(world, out back);
            Bounds box = _props.GetBounds(prop);
            Vector3 near = Vector3.Transform(feet + new Vector3(0, 0.8f, 0), back);
            grip = Vector3.Clamp(near, box.Min, box.Max);
        }

        HoldDescription hold = MakeHold();
        hold.Mode = HoldModeType.Drag;
        hold.Grip = grip;
        if (!_props.Holds.Hold(who, prop, in hold))
        {
            return false;
        }

        Vector3 way = Vector3.Transform(grip, world) - feet;
        way.Y = 0;
        HeldThing thing = default(HeldThing);
        thing.Holder = who;
        thing.Prop = prop;
        thing.IsDragged = true;
        thing.Ahead = Math.Clamp(way.Length(), 0.3f, 0.7f);
        _things.Add(thing);
        Show(who, _setup.DragParameter, 1);
        return true;
    }

    /// <summary>Lets go of what is held where it is; false for empty hands.</summary>
    public bool PutDown(Entity who)
    {
        if (GetHeld(who).IsNone)
        {
            return false;
        }

        _props.Holds.Release(who, Vector3.Zero);
        Forget(who);
        return true;
    }

    /// <summary>Sets what is carried down with its foot on the point, turned as the holder is; false when that is out of reach.</summary>
    public bool PutAt(Entity who, Vector3 point)
    {
        int at = Find(who);
        if (at < 0 || _things[at].IsDragged || Vector3.Distance(GetFeet(who), point) > _setup.Reach + 0.4f)
        {
            return false;
        }

        HeldThing thing = _things[at];
        Bounds box = _props.GetBounds(thing.Prop);
        Vector3 grip = box.Center;
        Vector3 handle;
        if (TryGetGrip(thing.Prop, out handle))
        {
            grip = handle;
        }

        thing.IsPut = true;
        thing.Turn = GetFacing(who);
        thing.Place = point + new Vector3(0, grip.Y - box.Min.Y + 0.005f, 0);
        thing.Left = PutSeconds;
        _things[at] = thing;
        return true;
    }

    /// <summary>Throws what is carried so that it comes down at the point, or as far that way as the arm can.</summary>
    public bool Throw(Entity who, Vector3 point)
    {
        int at = Find(who);
        if (at < 0 || _things[at].IsDragged)
        {
            return false;
        }

        Entity prop = _things[at].Prop;
        Vector3 from = _game.Transforms.GetWorldPosition(prop);
        Vector3 velocity = GetThrow(from, point, _props.GetMass(prop));
        _props.Holds.Release(who, velocity);
        Forget(who);
        return true;
    }

    /// <summary>The velocity that brings a thing of the mass from one point to the other, held to what an arm gives.</summary>
    public Vector3 GetThrow(Vector3 from, Vector3 to, float mass)
    {
        Vector3 way = to - from;
        Vector2 level = new Vector2(way.X, way.Z);
        float distance = level.Length();
        if (distance > _setup.ThrowRange)
        {
            level *= _setup.ThrowRange / distance;
            distance = _setup.ThrowRange;
        }

        float seconds = Math.Clamp(distance / 8, 0.35f, 1.2f);
        Vector3 velocity = new Vector3(level.X / seconds, (way.Y / seconds) + (Gravity * seconds / 2), level.Y / seconds);
        float most = MathF.Max(_setup.ThrowSpeed * MathF.Sqrt(1 / MathF.Max(1, mass)), 2);
        float speed = velocity.Length();
        if (speed > most)
        {
            velocity *= most / speed;
        }

        return velocity;
    }

    /// <summary>Before the bodies move: says where each held thing should be now.</summary>
    internal void Update(float seconds)
    {
        for (int i = _things.Count - 1; i >= 0; i--)
        {
            HeldThing thing = _things[i];
            bool isHeld = _props.Has(thing.Prop) && _props.Holds.GetHolder(thing.Prop) == thing.Holder;
            if (!isHeld || !_game.Entities.IsAlive(thing.Holder))
            {
                Forget(thing.Holder);
                continue;
            }

            Vector3 feet = GetFeet(thing.Holder);
            Quaternion facing = GetFacing(thing.Holder);
            if (thing.IsPut)
            {
                thing.Left -= seconds;
                _things[i] = thing;
                _props.Holds.SetTarget(thing.Holder, thing.Place, thing.Turn);
                Put(in thing);
                continue;
            }

            Vector3 target;
            if (thing.IsDragged)
            {
                Vector3 way = _game.Transforms.GetWorldPosition(thing.Prop) - feet;
                way.Y = 0;
                target = feet + (Vector3.Normalize(way + new Vector3(0, 0, 0.0001f)) * thing.Ahead);
            }
            else
            {
                Vector3 ahead = Vector3.Transform(new Vector3(0, 0, thing.Ahead), facing);
                target = feet + ahead + new Vector3(0, thing.Height, 0);
            }

            _props.Holds.SetTarget(thing.Holder, target, facing);
        }
    }

    /// <summary>Everybody who holds something, for a save.</summary>
    internal List<HeldThing> GetThings()
    {
        return _things;
    }

    // Down on its place, or as near as it gets.
    private void Put(in HeldThing thing)
    {
        Bounds box = _props.GetBounds(thing.Prop);
        Vector3 grip = box.Center;
        Vector3 handle;
        if (TryGetGrip(thing.Prop, out handle))
        {
            grip = handle;
        }

        Matrix4x4 world = _game.Transforms.GetWorld(thing.Prop);
        Vector3 at = Vector3.Transform(grip, world);
        if (thing.Left <= 0 || Vector3.Distance(at, thing.Place) < PutWithin)
        {
            _props.Holds.Release(thing.Holder, Vector3.Zero);
            Forget(thing.Holder);
        }
    }

    private void Forget(Entity who)
    {
        int at = Find(who);
        if (at < 0)
        {
            return;
        }

        _things.RemoveAt(at);
        Show(who, _setup.CarryParameter, 0);
        Show(who, _setup.DragParameter, 0);
    }

    private void Show(Entity who, string parameter, float value)
    {
        if (parameter.Length > 0 && _game.Animation.Animators.Has(who))
        {
            _game.Animation.Animators.SetParameter(who, parameter, value);
        }
    }

    private HoldDescription MakeHold()
    {
        HoldDescription hold = HoldDescription.Default();
        hold.MaxForce = _setup.Strength;
        return hold;
    }

    private bool IsFixed(Entity prop)
    {
        PropFlags flags = _props.GetFlags(prop);
        return (flags & PropFlags.Loose) == 0 || (flags & PropFlags.Broken) != 0;
    }

    private bool IsInReach(Entity who, Entity prop)
    {
        Vector3 middle = GetFeet(who) + new Vector3(0, 0.8f, 0);
        Vector3 near = _game.Physics.GetNearestPoint(prop, middle);
        return Vector3.Distance(near, middle) <= _setup.Reach;
    }

    private bool TryGetGrip(Entity prop, out Vector3 grip)
    {
        PropHelper[] helpers = _props.GetFile(prop).Helpers;
        for (int i = 0; i < helpers.Length; i++)
        {
            if (helpers[i].Type == PropHelperType.Grip)
            {
                grip = helpers[i].Position;
                return true;
            }
        }

        grip = Vector3.Zero;
        return false;
    }

    private Vector3 GetFeet(Entity who)
    {
        Vector3 place = _game.Transforms.GetWorldPosition(who);
        if (_game.Navigation.Movers.Has(who))
        {
            place.Y -= _game.Navigation.Movers.GetDescription(who).GroundOffset;
        }

        return place;
    }

    // People look along +Z of their own.
    private Quaternion GetFacing(Entity who)
    {
        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, _game.Transforms.GetWorldRotation(who));
        float yaw = MathF.Atan2(ahead.X, ahead.Z);
        return Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
    }

    private int Find(Entity who)
    {
        for (int i = 0; i < _things.Count; i++)
        {
            if (_things[i].Holder == who)
            {
                return i;
            }
        }

        return -1;
    }
}
