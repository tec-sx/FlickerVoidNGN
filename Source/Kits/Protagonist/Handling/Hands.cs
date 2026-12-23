using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Holding;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Kits.Handling;

/// <summary>
/// What people do with props by hand: pick up, carry, turn, put down where it is pointed, throw there, and drag what is too heavy,
/// slower the more it weighs. It holds whatever is asked of it, by the player's click or by a rule, and never by time.
/// </summary>
public sealed class Hands
{
    private const float Gravity = 9.81f;

    // Where a carried thing is: its near side so far before the body's middle, its grip so high over the feet; one with a handle hangs lower.
    private const float Clear = 0.32f;
    private const float CarryHeight = 1;
    private const float HangHeight = 0.72f;
    private const float Shoulders = 1.6f;

    // In metres and seconds: a thing is put once it is this near its place, or after so long.
    private const float PutWithin = 0.05f;
    private const float PutSeconds = 1.5f;

    // Between two places of a throw's path.
    private const float PathSeconds = 0.05f;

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
        SetBurden(who, _props.GetMass(prop) / _setup.CarryMass);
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
        SetBurden(who, _props.GetMass(prop) / _setup.DragMass);
        Show(who, _setup.DragParameter, 1);
        return true;
    }

    /// <summary>
    /// Sends the person to the nearest free seat of the prop, to sit down there, what they hold put down first; false when it has none.
    /// They get up once they are told to go anywhere.
    /// </summary>
    public bool SitOn(Entity who, Entity prop)
    {
        int seat = _props.Seats.FindFreeSeat(prop, GetFeet(who), who);
        if (seat < 0)
        {
            return false;
        }

        PutDown(who);
        return _props.Seats.Send(who, prop, seat, false);
    }

    /// <summary>Turns what is carried about the vertical, in radians; it stays so in the hands and where it is put.</summary>
    public void Turn(Entity who, float angle)
    {
        int at = Find(who);
        if (at >= 0)
        {
            HeldThing thing = _things[at];
            thing.Spin = MathF.IEEERemainder(thing.Spin + angle, MathF.Tau);
            _things[at] = thing;
        }
    }

    /// <summary>How far what is carried is turned from the way its holder looks, in radians.</summary>
    public float GetTurn(Entity who)
    {
        int at = Find(who);
        if (at < 0)
        {
            return 0;
        }

        return _things[at].Spin;
    }

    /// <summary>Says where what is carried would go now: the player is shown the place or the arc of the throw, and <c>throwAt</c> goes there.</summary>
    public void Aim(Entity who, Vector3 point)
    {
        int at = Find(who);
        if (at >= 0)
        {
            HeldThing thing = _things[at];
            thing.IsAimed = !thing.IsDragged;
            thing.Aim = point;
            _things[at] = thing;
        }
    }

    public void StopAiming(Entity who)
    {
        int at = Find(who);
        if (at >= 0)
        {
            HeldThing thing = _things[at];
            thing.IsAimed = false;
            _things[at] = thing;
        }
    }

    /// <summary>Where the holder aims; false for one who carries nothing or aims nowhere.</summary>
    public bool TryGetAim(Entity who, out Vector3 point)
    {
        int at = Find(who);
        point = Vector3.Zero;
        if (at < 0 || !_things[at].IsAimed || _things[at].IsPut)
        {
            return false;
        }

        point = _things[at].Aim;
        return true;
    }

    /// <summary>Lets go of what is held where it is; false for empty hands.</summary>
    public bool PutDown(Entity who)
    {
        bool isHeld = !GetHeld(who).IsNone;
        if (isHeld)
        {
            _props.Holds.Release(who, Vector3.Zero);
        }

        Forget(who);
        return isHeld;
    }

    /// <summary>Whether the point is near enough to set something down on it.</summary>
    public bool CanPutAt(Entity who, Vector3 point)
    {
        return Vector3.Distance(GetFeet(who), point) <= _setup.Reach + 0.4f;
    }

    /// <summary>Sets what is carried down with its foot on the point, turned as the holder is; false when that is out of reach.</summary>
    public bool PutAt(Entity who, Vector3 point)
    {
        int at = Find(who);
        if (at < 0 || _things[at].IsDragged || !CanPutAt(who, point))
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
        thing.Turn = GetFacing(who) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, thing.Spin);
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

    /// <summary>Throws what is carried where its holder aims, or ahead of them.</summary>
    public bool Throw(Entity who)
    {
        Vector3 point;
        if (!TryGetAim(who, out point))
        {
            Vector3 ahead = Vector3.Transform(new Vector3(0, 0, _setup.ThrowRange), GetFacing(who));
            point = GetFeet(who) + ahead;
        }

        return Throw(who, point);
    }

    /// <summary>
    /// The way what is carried would fly if it were thrown at the point, a place every so often from the hand to where it first meets
    /// something, for a picture of the throw; how many of the places were filled, none for one who carries nothing.
    /// </summary>
    public int GetThrowPath(Entity who, Vector3 point, Span<Vector3> path)
    {
        int at = Find(who);
        if (at < 0 || _things[at].IsDragged || path.Length == 0)
        {
            return 0;
        }

        Entity prop = _things[at].Prop;
        Vector3 from = _game.Transforms.GetWorldPosition(prop);
        Vector3 velocity = GetThrow(from, point, _props.GetMass(prop));
        LayerMask solids = LayerMask.Of(PhysicsLayerType.Static).With(PhysicsLayerType.Moving);
        path[0] = from;
        for (int i = 1; i < path.Length; i++)
        {
            Vector3 way = velocity * PathSeconds;
            way.Y -= Gravity * PathSeconds * PathSeconds / 2;
            velocity.Y -= Gravity * PathSeconds;
            float length = way.Length();
            Ray ray = new Ray(path[i - 1], way / length);
            RayHit hit;
            if (_game.Physics.Raycast(in ray, length, solids, out hit))
            {
                path[i] = hit.Point;
                return i + 1;
            }

            path[i] = path[i - 1] + way;
        }

        return path.Length;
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

            facing *= Quaternion.CreateFromAxisAngle(Vector3.UnitY, thing.Spin);
            Vector3 target;
            if (thing.IsDragged)
            {
                Vector3 way = _game.Transforms.GetWorldPosition(thing.Prop) - feet;
                way.Y = 0;
                target = feet + (Vector3.Normalize(way + new Vector3(0, 0, 0.0001f)) * thing.Ahead);
            }
            else
            {
                Vector3 ahead = Vector3.Transform(new Vector3(0, 0, thing.Ahead), GetFacing(thing.Holder));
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
        SetBurden(who, 0);
        Show(who, _setup.CarryParameter, 0);
        Show(who, _setup.DragParameter, 0);
    }

    // The share of the most they could bear.
    private void SetBurden(Entity who, float share)
    {
        if (_game.Navigation.Movers.Has(who))
        {
            float scale = float.Lerp(1, _setup.HeavyStep, Math.Clamp(share, 0, 1));
            _game.Navigation.Movers.SetBurden(who, scale);
        }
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
        return (flags & PropFlags.Loose) == 0 || (flags & (PropFlags.Broken | PropFlags.Seated)) != 0;
    }

    // From the height of the thing itself, as far up as the shoulders are.
    private bool IsInReach(Entity who, Entity prop)
    {
        Vector3 from = GetFeet(who);
        Vector3 near = _game.Physics.GetNearestPoint(prop, from + new Vector3(0, 0.8f, 0));
        from.Y += Math.Clamp(near.Y - from.Y, 0, Shoulders);
        return Vector3.Distance(near, from) <= _setup.Reach;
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
        place.Y -= _game.Navigation.Movers.GetGroundOffset(who);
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
