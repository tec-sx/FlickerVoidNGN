using System;
using System.Numerics;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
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

        if (run.Parts[role] == ActPartType.Asked)
        {
            Movers.MoveTo(who, stand, false);
            run.Parts[role] = ActPartType.Walking;
            return ActRefusalType.None;
        }

        if (state == MoverStateType.Blocked)
        {
            return ActRefusalType.NoWay;
        }

        // What somebody's own mind told them meanwhile waits; the player's word counts.
        bool isElsewhere = state == MoverStateType.Steered || Vector3.Distance(Movers.GetDestination(who), stand) > 0.05f;
        if (isElsewhere && isPlayer && run.State == ActStateType.Approach)
        {
            return ActRefusalType.Withdrawn;
        }

        if (isElsewhere || state == MoverStateType.Idle)
        {
            Movers.MoveTo(who, stand, false);
        }

        return ActRefusalType.None;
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

    /// <summary>Puts the things back where they were kept.</summary>
    public void PutBackThings(ActRun run)
    {
        for (int role = run.File.People; role < run.File.Roles.Length; role++)
        {
            if (_game.Entities.IsAlive(run.Cast[role]) && _game.Transforms.Has(run.Cast[role]))
            {
                _game.Transforms.SetWorld(run.Cast[role], run.Places[role], run.Rotations[role]);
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
                Vector3 position = Vector3.Lerp(run.Places[role], place.Position, share);
                Quaternion rotation = Quaternion.Slerp(run.Rotations[role], place.Rotation, share);
                _game.Transforms.SetWorld(run.Cast[role], position, rotation);
            }
        }

        for (int role = run.File.People; role < run.File.Roles.Length && run.State == ActStateType.Hold; role++)
        {
            if (run.Version.Marks[role].IsSet && _game.Entities.IsAlive(run.Cast[role]))
            {
                Quaternion facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, run.Layout.GetFacing(role));
                _game.Transforms.SetWorld(run.Cast[role], run.Layout.GetMark(role), facing);
            }
        }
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
