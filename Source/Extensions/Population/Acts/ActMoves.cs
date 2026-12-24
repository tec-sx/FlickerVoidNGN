using System;
using System.Numerics;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Holding;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Ground;
using Straylight.Framework.Navigation.Movers;

namespace Straylight.Extensions.Acts;

/// <summary>
/// Moves who takes part in an act: walks them to their marks and holds them there, keeps them beside whom the spot follows, and moves
/// the things of it. Everybody walks and turns at a body's pace; nobody is put anywhere at once.
/// </summary>
internal sealed class ActMoves
{
    // From here the last step is taken straight to the mark, without a way found.
    private const float LastStep = 0.5f;

    private const float FollowSpeed = 1.7f;
    private const float LeastFollowSpeed = 0.9f;
    private const float FollowTurn = 5;
    private const float SpotTurn = 2.5f;

    // How far from a mark ground is looked for: beside a wall the nearest is stood on.
    private const float GroundRange = 1.2f;

    // How near to a prop somebody walks past it on the way to their mark, as a share of how far the mark is from it.
    private const float WayClear = 0.8f;

    // What one pair of hands lifts, in newtons.
    private const float Strength = 600;
    private const float Gravity = 9.81f;

    private readonly Game _game;
    private readonly ActPlacer _placer;

    public ActMoves(Game game, ActPlacer placer)
    {
        _game = game;
        _placer = placer;
    }

    private MoverTable Movers
    {
        get
        {
            return _game.Navigation.Movers;
        }
    }

    // The props of the game; null for one without them.
    private PropTable? Props
    {
        get
        {
            PropsExtension? extension;
            if (!_game.Modules.TryGet(out extension))
            {
                return null;
            }

            return extension!.Props;
        }
    }

    /// <summary>What keeps those who are there from lifting a prop of the act.</summary>
    public ActRefusal AskThings(ActFile file, ReadOnlySpan<Entity> cast)
    {
        PropTable? props = Props;
        int people = 0;
        for (int role = 0; role < file.Roles.Length; role++)
        {
            Entity one = cast[role];
            if (role < file.People)
            {
                people += one.IsNone ? 0 : 1;
                continue;
            }

            if (props is null || one.IsNone || !props.Has(one))
            {
                continue;
            }

            if ((props.GetFlags(one) & (PropFlags.Held | PropFlags.Broken | PropFlags.Seated)) != 0)
            {
                return ActRefusal.Of(ActRefusalType.InUse, role, one);
            }

            if (props.GetMass(one) * Gravity > people * Strength)
            {
                return ActRefusal.Of(ActRefusalType.TooHeavy, role, one);
            }
        }

        return default;
    }

    /// <summary>Has whom the spot follows walk no faster than the slowest of those who are there.</summary>
    public void SetPace(ActRun run)
    {
        int leads = run.File.Spot.Follows;
        if (leads < 0 || !Movers.Has(run.Cast[leads]))
        {
            return;
        }

        float own = Movers.GetDescription(run.Cast[leads]).Speed;
        float slowest = own;
        for (int role = 0; role < run.File.People; role++)
        {
            if (Movers.Has(run.Cast[role]))
            {
                slowest = MathF.Min(slowest, Movers.GetDescription(run.Cast[role]).Speed);
            }
        }

        Movers.SetBurden(run.Cast[leads], slowest / MathF.Max(own, 0.01f));
    }

    /// <summary>
    /// Brings somebody to their mark, a frame's worth; <see cref="ActRefusalType.Withdrawn"/> when the player was sent elsewhere,
    /// <see cref="ActRefusalType.NoWay"/> when they can't get there.
    /// </summary>
    public ActRefusalType Bring(ActRun run, int role)
    {
        Entity who = run.Cast[role];
        if (run.Version.Marks[role].Stays || !Movers.Has(who))
        {
            // Somebody seated is off the ground already, and stays another's.
            if (Movers.Has(who) && Movers.GetState(who) != MoverStateType.Off)
            {
                Take(run, role);
            }

            run.Parts[role] = ActPartType.There;
            return ActRefusalType.None;
        }

        bool isPlayer = who == _game.Player;
        if (run.Parts[role] == ActPartType.Stepping)
        {
            if (isPlayer && Movers.WantsOn(who))
            {
                return ActRefusalType.Withdrawn;
            }

            if (Movers.HasReached(who))
            {
                run.Parts[role] = ActPartType.There;
            }

            return ActRefusalType.None;
        }

        Vector3 stand = FindStand(run, role);
        Vector3 way = stand - Movers.GetGround(who);
        float height = MathF.Abs(way.Y);
        way.Y = 0;
        MoverStateType state = Movers.GetState(who);
        if (way.Length() <= LastStep && height < LastStep && state != MoverStateType.Off)
        {
            Movers.Stop(who);
            float yaw = run.Layout.GetFacing(role);
            Movers.MoveOff(who, stand, stand + WayOf(yaw));
            run.IsHeld[role] = true;
            run.Parts[role] = ActPartType.Stepping;
            return ActRefusalType.None;
        }

        // Who was told to walk to the mark goes there, however near the prop their steps lead them.
        Vector3 aim = stand;
        if (run.Parts[role] == ActPartType.Asked || Vector3.Distance(run.Ways[role], stand) > 0.05f)
        {
            aim = FindWay(run, role, stand);
        }

        if (run.Parts[role] == ActPartType.Asked)
        {
            Movers.MoveTo(who, aim, false);
            run.Ways[role] = aim;
            run.Parts[role] = ActPartType.Walking;
            return ActRefusalType.None;
        }

        if (state == MoverStateType.Blocked)
        {
            return ActRefusalType.NoWay;
        }

        // What somebody's own mind told them meanwhile waits; the player's word counts.
        bool isElsewhere = state == MoverStateType.Steered || Vector3.Distance(Movers.GetDestination(who), run.Ways[role]) > 0.05f;
        if (isElsewhere && isPlayer && run.State == ActStateType.Approach)
        {
            return ActRefusalType.Withdrawn;
        }

        bool isNext = Vector3.Distance(aim, run.Ways[role]) > 0.05f;
        if (isElsewhere || isNext || state == MoverStateType.Idle)
        {
            Movers.MoveTo(who, aim, false);
            run.Ways[role] = aim;
        }

        return ActRefusalType.None;
    }

    /// <summary>Has who waits on their mark look at the nearest of those still on the way; what the act plays looks elsewhere.</summary>
    public void Watch(ActRun run, int role)
    {
        Entity who = run.Cast[role];
        AnimatorTable animators = _game.Animation.Animators;
        if (!animators.Has(who))
        {
            return;
        }

        int comes = -1;
        float nearest = float.MaxValue;
        Vector3 ground = _placer.GetGround(who);
        for (int other = 0; other < run.File.People; other++)
        {
            if (run.Cast[other].IsNone || run.Parts[other] == ActPartType.There)
            {
                continue;
            }

            Vector3 there = _placer.GetGround(run.Cast[other]);
            float distance = Vector3.DistanceSquared(there, ground);
            if (distance < nearest)
            {
                nearest = distance;
                comes = other;
            }
        }

        float height;
        if (comes < 0 || !_placer.TryMeasureHeight(run.Cast[comes], out height))
        {
            Unwatch(run, role);
            return;
        }

        Vector3 face = _placer.GetGround(run.Cast[comes]) + new Vector3(0, height, 0);
        AnimationTarget target = AnimationTarget.At(face);
        animators.SetTarget(who, AnimationTargets.Look, in target);
        run.IsWatching[role] = true;
    }

    public void Unwatch(ActRun run, int role)
    {
        if (run.IsWatching[role] && _game.Animation.Animators.Has(run.Cast[role]))
        {
            _game.Animation.Animators.ClearTarget(run.Cast[role], AnimationTargets.Look);
        }

        run.IsWatching[role] = false;
    }

    /// <summary>Takes somebody off the ground where they are, so that what they are told waits until they are put down.</summary>
    public void Take(ActRun run, int role)
    {
        Entity who = run.Cast[role];
        Vector3 ground = Movers.GetGround(who);
        float yaw = _placer.GetYaw(who);
        Movers.MoveOff(who, ground, ground + WayOf(yaw));
        run.IsHeld[role] = true;
    }

    /// <summary>Stands somebody on their mark at once, as after a load.</summary>
    public void Lay(ActRun run, int role)
    {
        if (Movers.Has(run.Cast[role]) && !run.Version.Marks[role].Stays)
        {
            Take(run, role);
            Vector3 stand = FindStand(run, role);
            Movers.Carry(run.Cast[role], stand, run.Layout.GetFacing(role));
        }
    }

    /// <summary>Lets somebody go on with what they were told to do meanwhile.</summary>
    public void PutDown(ActRun run, int role)
    {
        Entity who = run.Cast[role];
        if (run.IsHeld[role] && Movers.Has(who))
        {
            Movers.PutDown(who);
        }

        run.IsHeld[role] = false;
        if (role == run.File.Spot.Follows && Movers.Has(who))
        {
            Movers.SetBurden(who, 1);
        }
    }

    /// <summary>Opens everybody's hands: a prop that was carried is a loose thing again, where it is.</summary>
    public void DropThings(ActRun run)
    {
        PropTable? props = Props;
        if (props is not null && run.IsCarrying)
        {
            props.Holds.Release(run.Spot, Vector3.Zero);
        }

        run.IsCarrying = false;
    }

    /// <summary>Whether what was carried was lost on the way: broken, taken away or held back by something in its way.</summary>
    public bool HasSlipped(ActRun run)
    {
        PropTable? props = Props;
        return run.IsCarrying && props is not null && props.Holds.FindHeld(run.Spot).IsNone;
    }

    /// <summary>Whether somebody was told to go elsewhere while the act has them.</summary>
    public bool WantsOn(ActRun run, int role)
    {
        return run.IsHeld[role] && Movers.Has(run.Cast[role]) && Movers.WantsOn(run.Cast[role]);
    }

    /// <summary>Moves the spot with whom it follows, their mark staying under their feet; it turns no faster than those around them can walk.</summary>
    public void Follow(ActRun run, float seconds)
    {
        int role = run.File.Spot.Follows;
        if (role < 0 || run.IsHeld[role] || !Movers.Has(run.Cast[role]))
        {
            return;
        }

        ActLayout layout = run.Layout;
        float yaw = _placer.GetYaw(run.Cast[role]);
        float off = MathF.IEEERemainder(yaw - layout.GetFacing(role), MathF.Tau);
        float most = SpotTurn * seconds;
        layout.Yaw += Math.Clamp(off, -most, most);
        Vector3 ground = Movers.GetGround(run.Cast[role]);
        Vector3 mark = layout.GetMark(role);
        layout.Spot += ground - mark;
        _game.Transforms.SetWorld(run.Spot, layout.Spot, layout.Rotation);
    }

    /// <summary>Walks those on their marks after them where the marks moved.</summary>
    public void KeepUp(ActRun run, float seconds)
    {
        if (!(seconds > 0))
        {
            return;
        }

        float speed = LeastFollowSpeed;
        int follows = run.File.Spot.Follows;
        if (follows >= 0 && Movers.Has(run.Cast[follows]))
        {
            speed = MathF.Max(speed, Movers.GetSpeed(run.Cast[follows]) * FollowSpeed);
        }

        for (int role = 0; role < run.File.People; role++)
        {
            if (run.Parts[role] != ActPartType.There || !run.IsHeld[role] || run.Version.Marks[role].Stays)
            {
                continue;
            }

            Entity who = run.Cast[role];
            Vector3 at = Movers.GetGround(who);
            Vector3 way = FindStand(run, role) - at;
            float distance = way.Length();
            float step = speed * seconds;
            if (distance > step)
            {
                way *= step / distance;
            }

            float yaw = _placer.GetYaw(who);
            float off = MathF.IEEERemainder(run.Layout.GetFacing(role) - yaw, MathF.Tau);
            float turn = FollowTurn * seconds;
            Movers.Carry(who, at + way, yaw + Math.Clamp(off, -turn, turn));
        }
    }

    /// <summary>Keeps where the things are, to move them from there.</summary>
    public void KeepThings(ActRun run)
    {
        for (int role = run.File.People; role < run.File.Roles.Length; role++)
        {
            if (_game.Entities.IsAlive(run.Cast[role]) && _game.Transforms.Has(run.Cast[role]))
            {
                run.Places[role] = _game.Transforms.GetWorldPosition(run.Cast[role]);
                run.Rotations[role] = _game.Transforms.GetWorldRotation(run.Cast[role]);
            }
        }
    }

    /// <summary>Takes hold of the prop the act moves where it lies, so that nobody who comes pushes it from under the marks.</summary>
    public void HoldThings(ActRun run)
    {
        PropTable? props = Props;
        for (int i = 0; props is not null && i < run.Version.Enter.Tracks.Count; i++)
        {
            TimelineTrack track = run.Version.Enter.Tracks[i];
            int role = track.Binding;
            bool isMoved = track.Lane.Kind == TimelineLaneKind.Warp && role >= run.File.People && role < run.File.Roles.Length;
            if (isMoved && props.Has(run.Cast[role]))
            {
                Bring(run, role, run.Places[role], run.Rotations[role]);
                return;
            }
        }
    }

    /// <summary>Puts the things back where they were kept; a prop is let go where it is.</summary>
    public void PutBackThings(ActRun run)
    {
        for (int role = run.File.People; role < run.File.Roles.Length; role++)
        {
            if (_game.Entities.IsAlive(run.Cast[role]) && _game.Transforms.Has(run.Cast[role]))
            {
                PropTable? props = Props;
                if (props is null || !props.Has(run.Cast[role]))
                {
                    _game.Transforms.SetWorld(run.Cast[role], run.Places[role], run.Rotations[role]);
                }
            }
        }
    }

    /// <summary>
    /// Moves the things that have no joints of their own by the warp lanes of the part that plays, each from where it was kept to the
    /// clip's place by its end; while the act lasts, one with a mark stays on it.
    /// </summary>
    public void MoveThings(ActRun run, float time)
    {
        Timeline? playing = run.Playing;
        if (playing is null)
        {
            return;
        }

        for (int i = 0; i < playing.Tracks.Count; i++)
        {
            TimelineTrack track = playing.Tracks[i];
            int role = track.Binding;
            if (track.Lane.Kind != TimelineLaneKind.Warp || role < run.File.People || role >= run.File.Roles.Length || !_game.Entities.IsAlive(run.Cast[role]))
            {
                continue;
            }

            for (int clip = 0; clip < track.Clips.Length; clip++)
            {
                TimelineClip window = track.Clips[clip];
                AnimationTarget place;
                if (time < window.Start || window.Place is null)
                {
                    continue;
                }

                Entity on = run.GetBound(track.Places[clip]);
                if (!_game.Animation.Timelines.TryPlace(on, window.Place.Place, out place))
                {
                    continue;
                }

                float share = Math.Clamp((time - window.Start) / MathF.Max(window.Length, 0.01f), 0, 1);
                share = share * share * (3 - (2 * share));
                Quaternion facing = place.Rotation;
                if (on == run.Spot)
                {
                    facing *= Quaternion.CreateFromAxisAngle(Vector3.UnitY, -run.Layout.Turned);
                }

                Vector3 position = Vector3.Lerp(run.Places[role], place.Position, share);
                Quaternion rotation = Quaternion.Slerp(run.Rotations[role], facing, share);
                Bring(run, role, position, rotation);
            }
        }

        for (int role = run.File.People; role < run.File.Roles.Length && run.State == ActStateType.Hold; role++)
        {
            if (run.Version.Marks[role].IsSet && _game.Entities.IsAlive(run.Cast[role]))
            {
                Quaternion upright = Quaternion.CreateFromAxisAngle(Vector3.UnitY, run.Layout.GetFacing(role));
                Bring(run, role, run.Layout.GetMark(role), upright);
            }
        }
    }

    // A prop is held as whatever is carried is, by the act for all of its people, so a wall stops it; anything else is put there.
    private void Bring(ActRun run, int role, Vector3 position, Quaternion rotation)
    {
        Entity thing = run.Cast[role];
        PropTable? props = Props;
        if (props is null || run.IsRehearsed || !props.Has(thing))
        {
            _game.Transforms.SetWorld(thing, position, rotation);
            return;
        }

        if (!run.IsCarrying)
        {
            HoldDescription hold = HoldDescription.Default();
            int people = 0;
            for (int i = 0; i < run.File.People; i++)
            {
                people += run.Cast[i].IsNone ? 0 : 1;
            }

            hold.MaxForce = people * Strength;
            run.IsCarrying = props.Holds.Hold(run.Spot, thing, in hold);
        }

        props.Holds.SetTarget(run.Spot, position, rotation);
    }

    // Straight to the mark, or first to the side of the prop that is between, twice as far from it as the mark is: from there the way is free.
    private Vector3 FindWay(ActRun run, int role, Vector3 stand)
    {
        PropTable? props = Props;
        PathFinder paths = _game.Navigation.Paths;
        if (props is null || !run.IsCarrying || !paths.IsReady)
        {
            return stand;
        }

        Entity thing = props.Holds.FindHeld(run.Spot);
        if (thing.IsNone)
        {
            return stand;
        }

        Vector3 middle = _game.Transforms.GetWorldPosition(thing);
        middle.Y = stand.Y;
        Vector3 apart = stand - middle;
        Vector3 from = Movers.GetGround(run.Cast[role]);
        from.Y = stand.Y;
        Vector3 way = stand - from;
        float along = Math.Clamp(Vector3.Dot(middle - from, way) / MathF.Max(way.LengthSquared(), 0.01f), 0, 1);
        float clear = Vector3.Distance(from + (way * along), middle);
        if (clear > WayClear * apart.Length())
        {
            return stand;
        }

        Vector3 side = new Vector3(apart.Z, 0, -apart.X) * 2;
        if (Vector3.Dot(from - middle, side) < 0)
        {
            side = -side;
        }

        for (int i = 0; i < 2; i++)
        {
            Vector3 ground;
            if (paths.FindNearest(middle + side, GroundRange, out ground) && Vector3.Distance(ground, middle + side) < LastStep / 2)
            {
                return ground;
            }

            side = -side;
        }

        return stand;
    }

    // The mark on the ground there, which is not quite as high as the spot's.
    private Vector3 FindStand(ActRun run, int role)
    {
        Vector3 mark = run.Layout.GetMark(role);
        Vector3 ground;
        PathFinder paths = _game.Navigation.Paths;
        if (paths.IsReady && paths.FindNearest(mark, GroundRange, out ground))
        {
            return ground;
        }

        return mark;
    }

    private static Vector3 WayOf(float yaw)
    {
        return new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
    }
}
