using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Props.Matter;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Props.Holding;

/// <summary>
/// Props in hands. A held one stays a body: every frame it is given the speed that brings it to its target within the strength of who
/// holds it, so a wall stops it, and one kept away is let go; one that comes nearer, as when its holder turns about, is not. Whoever holds says where it should be.
/// </summary>
public sealed class HoldTable
{
    /// <summary>What a prop does this long after somebody had it is still their doing.</summary>
    internal const double HandSeconds = 2;

    // The share of the way left that is made in a second, and how fast it turns at most.
    private const float Pull = 12;
    private const float Turn = 10;
    private const float MostTurn = 6;
    private const float Gravity = 9.81f;
    private const float MostFar = 0.25f;

    // From this speed on a thrown one is swept along its way, so that it passes through no wall.
    private const float CastSpeed = 6;

    // In metres a second: a dragged one is heard from it on.
    private const float ScrapeSpeed = 0.2f;

    private readonly Game _game;
    private readonly PropTable _props;
    private readonly List<Hold> _holds = new List<Hold>();

    internal HoldTable(Game game, PropTable props)
    {
        _game = game;
        _props = props;
    }

    public bool IsHeld(Entity prop)
    {
        return _props.Get(prop).Has(PropFlags.Held);
    }

    /// <summary>What the holder holds; none for nothing.</summary>
    public Entity FindHeld(Entity holder)
    {
        int at = Find(holder);
        if (at < 0)
        {
            return Entity.None;
        }

        return _holds[at].Prop;
    }

    /// <summary>Who holds the prop; none for nobody.</summary>
    public Entity GetHolder(Entity prop)
    {
        for (int i = 0; i < _holds.Count; i++)
        {
            if (_holds[i].Prop == prop)
            {
                return _holds[i].Holder;
            }
        }

        return Entity.None;
    }

    public HoldModeType GetMode(Entity holder)
    {
        int at = Find(holder);
        if (at < 0)
        {
            throw new ArgumentException("The entity holds nothing.", nameof(holder));
        }

        return _holds[at].Description.Mode;
    }

    /// <summary>Takes hold of the prop, a still one coming loose; false when it is broken or held, or the holder's hands are full.</summary>
    public bool Hold(Entity holder, Entity prop, in HoldDescription description)
    {
        if (Find(holder) >= 0 || _props.Get(prop).Has(PropFlags.Held | PropFlags.Broken | PropFlags.Seated))
        {
            return false;
        }

        _props.SetBody(prop, PropBodyType.Loose);
        ref PropRow row = ref _props.Get(prop);
        row.Set(PropFlags.Held, true);
        row.Set(PropFlags.Thrown, false);
        row.IsUsed = true;
        row.Hand = holder;
        Hold hold = default(Hold);
        hold.Holder = holder;
        hold.Prop = prop;
        hold.Description = description;
        _holds.Add(hold);
        if (description.Mode == HoldModeType.Carry)
        {
            SetLayer(in row, PhysicsLayerType.Debris);
        }

        _props.Tell(PropEventType.Held, prop, holder, -1, 0);
        return true;
    }

    /// <summary>Where the grip should be and how the prop should be turned.</summary>
    public void SetTarget(Entity holder, Vector3 position, Quaternion rotation)
    {
        int at = Find(holder);
        if (at < 0)
        {
            return;
        }

        Hold hold = _holds[at];
        hold.Position = position;
        hold.Rotation = rotation;
        hold.HasTarget = true;
        _holds[at] = hold;
    }

    /// <summary>Opens the hands: what was held leaves at the velocity, thrown if it is any.</summary>
    public void Release(Entity holder, Vector3 velocity)
    {
        int at = Find(holder);
        if (at < 0)
        {
            return;
        }

        PropEventType type = PropEventType.Dropped;
        float speed = velocity.Length();
        if (speed > 0)
        {
            type = PropEventType.Thrown;
        }

        Entity prop = _holds[at].Prop;
        LetGo(at, type);
        if (speed <= 0)
        {
            return;
        }

        ref PropRow row = ref _props.Get(prop);
        row.Set(PropFlags.Thrown, true);
        _game.Physics.SetVelocity(prop, velocity);
        Vector3 across = Vector3.Cross(Vector3.UnitY, velocity) * 0.35f;
        _game.Physics.SetAngularVelocity(prop, across);
        if (speed > CastSpeed)
        {
            _game.Physics.SetCast(prop, true);
        }
    }

    internal void Forget(Entity prop)
    {
        for (int i = _holds.Count - 1; i >= 0; i--)
        {
            if (_holds[i].Prop == prop)
            {
                LetGo(i, PropEventType.Dropped);
            }
        }
    }

    internal void LetGoOf(Entity holder)
    {
        int at = Find(holder);
        if (at >= 0)
        {
            LetGo(at, PropEventType.Dropped);
        }
    }

    internal void Update(float seconds)
    {
        for (int i = _holds.Count - 1; i >= 0; i--)
        {
            Hold hold = _holds[i];
            if (!hold.HasTarget)
            {
                continue;
            }

            float far = Bring(in hold, seconds);
            hold.Far += seconds;
            if (far < hold.Description.Slack || far < hold.Distance)
            {
                hold.Far = 0;
            }

            hold.Distance = far;

            Scrape(ref hold);
            _holds[i] = hold;
            if (hold.Far > MostFar)
            {
                LetGo(i, PropEventType.Dropped);
            }
        }
    }

    // One that is dragged is heard while it moves.
    private void Scrape(ref Hold hold)
    {
        if (_game.Audio is null || hold.Description.Mode != HoldModeType.Drag)
        {
            return;
        }

        PropMatter matter = _props.GetMatter(hold.Prop);
        Vector3 velocity = _game.Physics.GetVelocity(hold.Prop);
        bool moves = matter.Scrape.Length > 0 && velocity.LengthSquared() > ScrapeSpeed * ScrapeSpeed;
        if (moves && !hold.IsHeard)
        {
            if (!hold.HasScrape)
            {
                hold.HasScrape = true;
                _game.Audio.Emitters.Add(hold.Prop, matter.Scrape, false);
            }

            _game.Audio.Emitters.Start(hold.Prop);
        }
        else if (!moves && hold.IsHeard)
        {
            _game.Audio.Emitters.Stop(hold.Prop, 0.15f);
        }

        hold.IsHeard = moves;
    }

    // How far it is from its target.
    private float Bring(in Hold hold, float seconds)
    {
        PhysicsManager physics = _game.Physics;
        Entity prop = hold.Prop;
        float mass = _props.GetMass(prop);
        Matrix4x4 world = _game.Transforms.GetWorld(prop);
        Vector3 grip = Vector3.Transform(hold.Description.Grip, world);
        Vector3 way = hold.Position - grip;
        Vector3 velocity = physics.GetVelocity(prop);
        bool isCarried = hold.Description.Mode == HoldModeType.Carry;
        if (!isCarried)
        {
            way.Y = 0;
        }

        float far = way.Length();
        Vector3 wanted = Limit(way * Pull, hold.Description.MaxSpeed);
        if (!isCarried)
        {
            wanted.Y = velocity.Y;
        }

        Vector3 change = Limit(wanted - velocity, hold.Description.MaxForce / mass * seconds);
        velocity += change;
        if (isCarried && hold.Description.MaxForce >= mass * Gravity)
        {
            velocity.Y += Gravity * PhysicsManager.StepSeconds;
        }

        physics.Wake(prop);
        physics.SetVelocity(prop, velocity);
        if (!isCarried)
        {
            return far;
        }

        Quaternion now = _game.Transforms.GetWorldRotation(prop);
        Quaternion left = Quaternion.Normalize(hold.Rotation * Quaternion.Inverse(now));
        if (left.W < 0)
        {
            left = Quaternion.Negate(left);
        }

        Vector3 axis = new Vector3(left.X, left.Y, left.Z);
        float sine = axis.Length();
        Vector3 turning = Vector3.Zero;
        if (sine > 0.0001f)
        {
            float angle = 2 * MathF.Atan2(sine, left.W);
            turning = Limit(axis / sine * angle * Turn, MostTurn);
        }

        physics.SetAngularVelocity(prop, turning);
        return far;
    }

    private void LetGo(int at, PropEventType type)
    {
        Hold hold = _holds[at];
        _holds.RemoveAt(at);
        if (hold.HasScrape)
        {
            _game.Audio!.Emitters.Remove(hold.Prop);
        }

        ref PropRow row = ref _props.Get(hold.Prop);
        row.Set(PropFlags.Held, false);
        row.Hand = hold.Holder;
        row.HandUntil = _props.Contacts.Now + HandSeconds;
        if (row.Has(PropFlags.Loose) && hold.Description.Mode == HoldModeType.Carry)
        {
            SetLayer(in row, PhysicsLayerType.Loose);
        }

        _props.Tell(type, hold.Prop, hold.Holder, -1, 0);
    }

    private void SetLayer(in PropRow row, PhysicsLayerType layer)
    {
        PhysicsManager physics = _game.Physics;
        if (physics.HasBody(row.Entity))
        {
            physics.SetLayer(row.Entity, layer);
        }

        for (int i = 0; row.Rig is not null && i < row.Rig.Parts.Length; i++)
        {
            physics.SetLayer(row.Rig.Parts[i], layer);
        }
    }

    private int Find(Entity holder)
    {
        for (int i = 0; i < _holds.Count; i++)
        {
            if (_holds[i].Holder == holder)
            {
                return i;
            }
        }

        return -1;
    }

    private static Vector3 Limit(Vector3 value, float most)
    {
        float length = value.Length();
        if (length <= most)
        {
            return value;
        }

        return value * (most / length);
    }
}
