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
/// mark at once, and its parts are played one after the other to any time. A second cast may play the same beside it, as bodies of
/// another size would. Nobody is asked, nobody walks, and things are put where the act has them.
/// </summary>
public sealed class ActRehearsal
{
    /// <summary>How long a step the parts are played in is, in seconds.</summary>
    public const float Step = 1 / 60f;

    /// <summary>How long everybody stands on their mark before the first part begins, in seconds, and in how many steps.</summary>
    private const float Settle = 0.1f;
    private const int Settles = 8;

    /// <summary>Further than a planted foot holds on to its place, in metres.</summary>
    private const float Elsewhere = 20;

    private const float Near = 1e-3f;

    private readonly Game _game;
    private readonly ActTable _acts;
    private readonly ActPlacer _placer;
    private readonly ActChooser _chooser;
    private readonly ActMoves _moves;
    private readonly ActLayout _tried = new ActLayout();
    private readonly Vector3[] _stands = new Vector3[ActFile.MostRoles];
    private ActRun? _run;
    private ActRun? _beside;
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

    /// <summary>
    /// Shows the version with those there, none for an empty role, as it begins, and beside it with <paramref name="others"/>, nobody
    /// for none; false without its first role.
    /// </summary>
    public bool Show(ActFile file, int version, ReadOnlySpan<Entity> cast, ReadOnlySpan<Entity> others)
    {
        End();
        _run = Fill(file, version, cast);
        if (_run is null)
        {
            return false;
        }

        _beside = Fill(file, version, others);
        FindStands();
        Restart();
        return true;
    }

    /// <summary>The ground under the role's mark, where whoever is there stands.</summary>
    public Vector3 GetStand(int role)
    {
        return _stands[role];
    }

    /// <summary>
    /// Plays to the time of the part, through those before it as an act goes. What goes round is played on into its next round for an
    /// earlier time of it; any other earlier time is played to from the start again.
    /// </summary>
    public void PlayTo(ActStateType state, float time)
    {
        if (_run is null)
        {
            return;
        }

        bool isBack = state < _run.State || (state == _run.State && time < _time - (Step / 2));
        if (isBack && state == _run.State && state == ActStateType.Hold)
        {
            StepTo(GetLength(state));
            _time = 0;
        }
        else if (isBack)
        {
            Restart();
        }

        while (_run.State < state)
        {
            StepTo(GetLength(_run.State));
            BeginPart(_run.State + 1);
        }

        StepTo(time);
    }

    /// <summary>
    /// What each version lacks about the spot shown, none for one that could play, each asked as if it were the first; whoever has
    /// other ground under their mark by now is stood on it.
    /// </summary>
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

        if (FindStands())
        {
            Restart();
        }
    }

    public void End()
    {
        End(_run);
        End(_beside);
        _run = null;
        _beside = null;
    }

    private ActRun? Fill(ActFile file, int version, ReadOnlySpan<Entity> cast)
    {
        ActRun? run = _acts.FindFree();
        if (run is null || cast.Length < file.Roles.Length || cast[0].IsNone)
        {
            return null;
        }

        run.File = file;
        run.Version = file.Versions[version];
        run.State = ActStateType.Enter;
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
        return run;
    }

    private void End(ActRun? run)
    {
        if (run is null)
        {
            return;
        }

        if (_game.Entities.IsAlive(run.Cast[0]))
        {
            _game.Animation.Timelines.Stop(run.Cast[0]);
        }

        _acts.Close(run);
    }

    // Whether the ground is another than it was.
    private bool FindStands()
    {
        bool isAnother = false;
        for (int role = 0; role < _run!.File.People; role++)
        {
            Vector3 ground;
            _placer.TryFindGround(_run.Layout.GetMark(role), out ground);
            isAnother |= Vector3.Distance(ground, _stands[role]) > Near;
            _stands[role] = ground;
        }

        return isAnother;
    }

    private float GetLength(ActStateType state)
    {
        Timeline? part = GetPart(_run!.Version, state);
        return part is null ? 0 : part.Length;
    }

    private static Timeline? GetPart(ActVersion version, ActStateType state)
    {
        switch (state)
        {
            case ActStateType.Enter:
                return version.Enter;
            case ActStateType.Hold:
                return version.Hold;
            case ActStateType.Leave:
                return version.Leave;
            default:
                return null;
        }
    }

    private void StepTo(float time)
    {
        while (_time + (Step / 2) < time)
        {
            _game.Animation.Update(Step);
            _time += Step;
            _moves.MoveThings(_run!, _time);
            if (_beside is not null)
            {
                _moves.MoveThings(_beside, _time);
            }
        }
    }

    private void Restart()
    {
        // A planted foot stays where it is until it is far from there, and a short way to the mark would be walked: so all are stood
        // so far off first that they are put there, not moved, each time in a frame that lasts, as one that doesn't measures nothing.
        Vector3 off = new Vector3(0, 0, Elsewhere);
        StandAll(_run!, off);
        StandAll(_beside, off);
        _game.Animation.Update(Step);
        StandAll(_run!, Vector3.Zero);
        StandAll(_beside, Vector3.Zero);
        // Feet ease from the ground they were on to that under the mark, and whom nothing draws yet is posed only now and then.
        for (int i = 0; i < Settles; i++)
        {
            _game.Animation.Update(Settle);
        }

        BeginPart(ActStateType.Enter);
    }

    private void BeginPart(ActStateType state)
    {
        BeginPart(_run!, state);
        if (_beside is not null)
        {
            BeginPart(_beside, state);
        }

        _time = 0;
        _game.Animation.Update(0);
        _moves.MoveThings(_run!, 0);
        if (_beside is not null)
        {
            _moves.MoveThings(_beside, 0);
        }
    }

    private void BeginPart(ActRun run, ActStateType state)
    {
        run.State = state;
        Timeline? part = GetPart(run.Version, state);
        if (part is null)
        {
            return;
        }

        if (state != ActStateType.Hold)
        {
            _moves.KeepThings(run);
        }

        _game.Animation.Timelines.Stop(run.Cast[0]);
        _acts.Play(run, part, 0);
    }

    // A person on their mark, a thing on the spot, from where the first part takes it.
    private void StandAll(ActRun? run, Vector3 off)
    {
        if (run is null)
        {
            return;
        }

        _game.Animation.Timelines.Stop(run.Cast[0]);
        for (int role = 0; role < run.File.Roles.Length; role++)
        {
            Entity who = run.Cast[role];
            if (who.IsNone)
            {
                continue;
            }

            if (!run.File.Roles[role].IsThing)
            {
                Quaternion facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, run.Layout.GetFacing(role));
                Vector3 stand = run.Layout.GetMark(role);
                stand.Y = _stands[role].Y + _placer.GetLift(who);
                _game.Transforms.SetWorld(who, stand + off, facing);
                continue;
            }

            // Nothing falls or is stood on here: where the thing is, is the part's.
            if (_game.Physics.HasBody(who))
            {
                _game.Physics.RemoveBody(who);
            }

            _game.Transforms.SetWorld(who, run.Layout.Spot + off, Quaternion.Identity);
        }
    }
}
