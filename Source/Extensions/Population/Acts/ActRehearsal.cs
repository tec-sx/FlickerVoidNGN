using System;
using System.Numerics;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Framework;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Acts;

/// <summary>
/// An act a tool shows, stepped by the tool: a version is laid out about the origin, whoever is given for each role stands on their
/// mark at once, and a part of it is played to any time. Nobody is asked, nobody walks, and things are put where the act has them.
/// </summary>
public sealed class ActRehearsal
{
    /// <summary>How long a step the parts are played in is, in seconds.</summary>
    public const float Step = 1 / 60f;

    /// <summary>Further than a planted foot holds on to its place, in metres.</summary>
    private const float Elsewhere = 20;

    private readonly Game _game;
    private readonly ActTable _acts;
    private readonly ActPlacer _placer;
    private readonly ActChooser _chooser;
    private readonly ActMoves _moves;
    private readonly ActLayout _tried = new ActLayout();
    private ActRun? _run;
    private float _time;

    internal ActRehearsal(Game game, ActTable acts, ActPlacer placer, ActChooser chooser, ActMoves moves)
    {
        _game = game;
        _acts = acts;
        _placer = placer;
        _chooser = chooser;
        _moves = moves;
    }

    /// <summary>Where everybody stands and the hands meet; null while nothing is shown.</summary>
    public ActLayout? Layout
    {
        get
        {
            return _run?.Layout;
        }
    }

    /// <summary>What stands for the spot in the world; none while nothing is shown.</summary>
    public Entity Spot
    {
        get
        {
            return _run is null ? Entity.None : _run.Spot;
        }
    }

    /// <summary>Shows the version with those there, none for an empty role, standing as its part <paramref name="state"/> begins; false without its first role.</summary>
    public bool Show(ActFile file, int version, ReadOnlySpan<Entity> cast, ActStateType state)
    {
        End();
        ActRun? run = _acts.FindFree();
        if (run is null || cast.Length < file.Roles.Length || cast[0].IsNone)
        {
            return false;
        }

        run.File = file;
        run.Version = file.Versions[version];
        run.State = state;
        run.IsRehearsed = true;
        run.IsCarrying = false;
        run.Playing = null;
        Array.Clear(run.Cast);
        Array.Clear(run.IsHeld);
        Array.Clear(run.IsWatching);
        cast.Slice(0, file.Roles.Length).CopyTo(run.Cast);
        for (int role = 0; role < file.People; role++)
        {
            run.Parts[role] = cast[role].IsNone ? ActPartType.None : ActPartType.There;
        }

        run.Layout.Spot = Vector3.Zero;
        run.Layout.Yaw = 0;
        run.Layout.Turned = 0;
        _placer.Lay(file, run.Version, run.All, run.Layout);
        _acts.Begin(run);
        _run = run;
        Restart();
        return true;
    }

    /// <summary>Plays the part shown to the time, from its start again for an earlier one.</summary>
    public void PlayTo(float time)
    {
        if (_run is null)
        {
            return;
        }

        if (time < _time - (Step / 2))
        {
            Restart();
        }

        while (_time + (Step / 2) < time)
        {
            _game.Animation.Update(Step);
            _time += Step;
            _moves.MoveThings(_run, _time);
        }
    }

    /// <summary>What each version lacks with those there, none for one that could play, each asked as if it were the first.</summary>
    public void Ask(Span<ActRefusal> why)
    {
        if (_run is null)
        {
            return;
        }

        for (int version = 0; version < _run.File.Versions.Length && version < why.Length; version++)
        {
            why[version] = _chooser.Ask(_run.File, version, _run.All, _tried);
        }
    }

    public void End()
    {
        if (_run is null)
        {
            return;
        }

        if (_game.Entities.IsAlive(_run.Cast[0]))
        {
            _game.Animation.Timelines.Stop(_run.Cast[0]);
        }

        _acts.Close(_run);
        _run = null;
    }

    private void Restart()
    {
        ActRun run = _run!;
        _game.Animation.Timelines.Stop(run.Cast[0]);
        // A planted foot stays where it is until it is far from there, and a short way to the mark would be walked: so all are stood
        // so far off first that they are put there, not moved, each time in a frame that lasts, as one that doesn't measures nothing.
        StandAll(run, new Vector3(0, 0, Elsewhere));
        _game.Animation.Update(Step);
        StandAll(run, Vector3.Zero);
        _moves.KeepThings(run);
        _game.Animation.Update(Step);
        Timeline? part = run.Version.Enter;
        if (run.State == ActStateType.Hold)
        {
            part = run.Version.Hold;
        }
        else if (run.State == ActStateType.Leave)
        {
            part = run.Version.Leave;
        }

        _time = 0;
        if (part is not null)
        {
            _acts.Play(run, part, 0);
            _game.Animation.Update(0);
            _moves.MoveThings(run, 0);
        }
    }

    private void StandAll(ActRun run, Vector3 off)
    {
        for (int role = 0; role < run.File.Roles.Length; role++)
        {
            if (!run.Cast[role].IsNone)
            {
                Stand(run, role, off);
            }
        }
    }

    // A person on their mark, a thing where the part finds it: on the ground before it is taken, carried after.
    private void Stand(ActRun run, int role, Vector3 off)
    {
        Entity who = run.Cast[role];
        if (run.File.Roles[role].IsThing)
        {
            bool isCarried = run.State != ActStateType.Enter && run.Version.Marks[role].IsSet;
            Vector3 place = isCarried ? run.Layout.GetMark(role) : run.Layout.Spot;
            // Nothing falls or is stood on here: where the thing is, is the part's.
            if (_game.Physics.HasBody(who))
            {
                _game.Physics.RemoveBody(who);
            }

            _game.Transforms.SetWorld(who, place + off, Quaternion.Identity);
            return;
        }

        Quaternion facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, run.Layout.GetFacing(role));
        Vector3 lift = new Vector3(0, _placer.GetLift(who), 0);
        _game.Transforms.SetWorld(who, run.Layout.GetMark(role) + lift + off, facing);
    }
}
