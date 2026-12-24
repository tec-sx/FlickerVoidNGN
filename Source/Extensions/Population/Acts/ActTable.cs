using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Extensions.Character.Stances;
using Straylight.Framework;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Acts;

/// <summary>
/// What people do together, in the scenes that are loaded: starts acts with the cast each asks for, brings everybody to their marks,
/// plays the parts in step, goes round until somebody ends it and lets everybody go where they stand.
/// </summary>
public sealed class ActTable
{
    public const int Most = 16;

    private const float LetGoSeconds = 0.3f;

    private readonly Game _game;
    private readonly ActLibrary _library;
    private readonly LogCategory _log;
    private readonly Tag _engaged;
    private readonly ActPlacer _placer;
    private readonly ActChooser _chooser;
    private readonly ActMoves _moves;
    private readonly ActRun[] _runs = new ActRun[Most];
    private readonly Entity[] _cast = new Entity[ActFile.MostRoles];
    private readonly ActRefusal[] _why = new ActRefusal[ActFile.MostVersions];
    private readonly Vector3[] _taken = new Vector3[Most * ActFile.MostPeople];
    private readonly ActLayout _layout = new ActLayout();
    private List<ActEvent> _told = new List<ActEvent>();
    private List<ActEvent> _next = new List<ActEvent>();
    private int _lastId;

    internal ActTable(Game game, ActLibrary library, StanceFinder stances, LogCategory log)
    {
        _game = game;
        _library = library;
        _log = log;
        _engaged = game.Tags.Declare(ActsExtension.Engaged);
        _placer = new ActPlacer(game, stances);
        _chooser = new ActChooser(game, _placer);
        _moves = new ActMoves(game, _placer);
        for (int i = 0; i < _runs.Length; i++)
        {
            _runs[i] = new ActRun();
        }

        Finder = new ActFinder(game.Transforms, _runs);
        Rehearsal = new ActRehearsal(game, this, _placer, _chooser, _moves);
    }

    /// <summary>Shows an act where nobody plays, for a tool.</summary>
    public ActRehearsal Rehearsal { get; }

    internal readonly ActFinder Finder;

    /// <summary>What happened up to the end of the last update.</summary>
    public ReadOnlySpan<ActEvent> Events
    {
        get
        {
            return CollectionsMarshal.AsSpan(_told);
        }
    }

    internal ReadOnlySpan<ActRun> Runs
    {
        get
        {
            return _runs;
        }
    }

    /// <summary>Whether the act could start now with the two; <paramref name="why"/> is what its first version lacks.</summary>
    public bool CanStart(string act, Entity lead, Entity target, IReadOnlyDictionary<string, Entity>? given, out ActRefusal why)
    {
        ActFile? file = _library.Find(act);
        return Choose(file, lead, target, given, out why) >= 0;
    }

    /// <summary>
    /// Starts the act with who leads it, whom it is with and those given by their roles' names; the number of the run, or -1 when it
    /// is refused, which is told in the log for each version and as an event.
    /// </summary>
    public int Start(string act, Entity lead, Entity target, IReadOnlyDictionary<string, Entity>? given)
    {
        ActFile? file = _library.Find(act);
        ActRefusal why;
        int version = Choose(file, lead, target, given, out why);
        if (version < 0)
        {
            TellRefusal(act, file, why);
            Tell(ActEventType.Refused, -1, act, lead, why);
            return -1;
        }

        ActRun run = FindFree()!;
        _lastId++;
        run.Id = _lastId;
        run.File = file!;
        run.Version = file!.Versions[version];
        run.State = ActStateType.Approach;
        run.Layout.CopyFrom(_layout);
        run.Playing = null;
        run.PlayedTo = 0;
        run.Waited = 0;
        run.IsEnding = false;
        run.IsUsed = false;
        run.IsCarrying = false;
        run.Given.Clear();
        Array.Clear(run.IsHeld);
        Array.Clear(run.IsWatching);
        Array.Clear(run.IsLeaving);
        Array.Clear(run.Parts);
        Array.Copy(_cast, run.Cast, _cast.Length);
        MakeSpot(run);
        for (int role = 0; role < run.File.Roles.Length; role++)
        {
            if (!run.Cast[role].IsNone)
            {
                Engage(run, role);
            }
        }

        _moves.KeepThings(run);
        _moves.HoldThings(run);
        return run.Id;
    }

    /// <summary>
    /// Has somebody take an empty role of an act that lasts: they walk to their mark and take part once it comes round; false when
    /// there is no such role free, or the act does not last.
    /// </summary>
    public bool Join(int run, string role, Entity who)
    {
        ActRun? found = Find(run);
        if (found is null || found.State != ActStateType.Hold || found.IsEnding || IsEngaged(who) || !_game.Transforms.Has(who))
        {
            return false;
        }

        int part = found.File.FindRole(role);
        if (part < 0 || part >= found.File.People || !found.Cast[part].IsNone || !Accepts(found.File.Roles[part], who))
        {
            return false;
        }

        found.Cast[part] = who;
        Engage(found, part);
        ActPlacer.Close(found.Version, found.All, found.Layout);
        return true;
    }

    /// <summary>Ends an act: one that has not begun is called off, a lasting one goes to its end from where it comes round, a short one is cut while it may be.</summary>
    public void End(int run)
    {
        ActRun? found = Find(run);
        if (found is null || found.State == ActStateType.Leave)
        {
            return;
        }

        if (found.State == ActStateType.Approach)
        {
            Withdraw(run);
            return;
        }

        if (found.State == ActStateType.Enter && _game.Animation.Timelines.Cut(found.Cast[0]))
        {
            Finish(found, ActEventType.Cut);
            return;
        }

        found.IsEnding = found.Version.Hold is not null;
    }

    /// <summary>Has somebody leave the act they are in, by their role's rule; false for one who is in none.</summary>
    public bool Leave(Entity who)
    {
        int id;
        int role;
        if (!TryFindRun(who, out id, out role))
        {
            return false;
        }

        ActRun run = Find(id)!;
        ActRole part = run.File.Roles[role];
        if (part.Leave == ActLeaveType.Stop || part.IsThing || run.State == ActStateType.Approach && !part.IsOptional)
        {
            End(id);
        }
        else if (run.State == ActStateType.Hold && run.Parts[role] == ActPartType.There)
        {
            run.IsLeaving[role] = true;
        }
        else
        {
            Drop(run, role);
        }

        return true;
    }

    /// <summary>Calls off an act that has not begun: everybody is let go where they are and nothing was played.</summary>
    public void Withdraw(int run)
    {
        ActRun? found = Find(run);
        if (found is not null && found.State == ActStateType.Approach)
        {
            Withdraw(found, ActRefusal.Of(ActRefusalType.Withdrawn, 0, found.Cast[0]));
        }
    }

    /// <summary>The act somebody or something is in, and their role; false for one who is in none.</summary>
    public bool TryFindRun(Entity who, out int run, out int role)
    {
        run = -1;
        role = -1;
        if (who.IsNone)
        {
            return false;
        }

        for (int i = 0; i < _runs.Length; i++)
        {
            if (_runs[i].Id == 0)
            {
                continue;
            }

            role = _runs[i].FindRole(who);
            if (role >= 0)
            {
                run = _runs[i].Id;
                return true;
            }
        }

        return false;
    }

    public ActStateType GetState(int run)
    {
        ActRun? found = Find(run);
        return found is null ? ActStateType.None : found.State;
    }

    /// <summary>What stands for the spot in the world, for a camera to follow or a sequence to play on; none once the act is over.</summary>
    public Entity GetSpot(int run)
    {
        ActRun? found = Find(run);
        return found is null ? Entity.None : found.Spot;
    }

    /// <summary>The name of the version that plays; empty once the act is over.</summary>
    public string GetVersion(int run)
    {
        ActRun? found = Find(run);
        return found is null ? string.Empty : found.Version.Name;
    }

    /// <summary>The act's file; null once it is over.</summary>
    public ActFile? GetFile(int run)
    {
        ActRun? found = Find(run);
        return found is null ? null : found.File;
    }

    /// <summary>Who takes part, by role, none for an empty one, and the things after them; empty once the act is over.</summary>
    public ReadOnlySpan<Entity> GetCast(int run)
    {
        ActRun? found = Find(run);
        return found is null ? ReadOnlySpan<Entity>.Empty : found.All;
    }

    internal void Update(float seconds)
    {
        for (int i = 0; i < _runs.Length; i++)
        {
            if (_runs[i].Id != 0 && !_runs[i].IsRehearsed)
            {
                Update(_runs[i], seconds);
            }
        }

        List<ActEvent> told = _told;
        told.Clear();
        _told = _next;
        _next = told;
    }

    /// <summary>Takes back an act a save kept, everybody on their marks, its part playing on from its time.</summary>
    internal void Resume(ActRun run, float time)
    {
        Begin(run);
        for (int role = 0; role < run.File.Roles.Length; role++)
        {
            if (run.Cast[role].IsNone)
            {
                continue;
            }

            ActPartType part = run.Parts[role];
            Engage(run, role);
            if (part == ActPartType.There && role < run.File.People)
            {
                run.Parts[role] = ActPartType.There;
                _moves.Lay(run, role);
            }
        }

        _moves.KeepThings(run);
        if (run.State == ActStateType.Approach)
        {
            _moves.HoldThings(run);
            return;
        }

        Timeline? playing = run.Version.Enter;
        if (run.State == ActStateType.Hold)
        {
            playing = run.Version.Hold;
            LetLead(run);
        }
        else if (run.State == ActStateType.Leave)
        {
            playing = run.Version.Leave;
        }

        Play(run, playing!, time);
    }

    /// <summary>Gives a run that was filled a number and its spot in the world.</summary>
    internal void Begin(ActRun run)
    {
        _lastId++;
        run.Id = _lastId;
        MakeSpot(run);
    }

    /// <summary>Lets go of a run that was rehearsed.</summary>
    internal void Close(ActRun run)
    {
        Free(run);
        run.IsRehearsed = false;
    }

    /// <summary>A run nothing takes place in, for a save to fill; null when there is none.</summary>
    internal ActRun? FindFree()
    {
        for (int i = 0; i < _runs.Length; i++)
        {
            if (_runs[i].Id == 0)
            {
                return _runs[i];
            }
        }

        return null;
    }

    /// <summary>Lets everybody go at once, as a scene is left or a save is laid back.</summary>
    internal void Clear()
    {
        for (int i = 0; i < _runs.Length; i++)
        {
            if (_runs[i].Id != 0)
            {
                _game.Animation.Timelines.Stop(_runs[i].Cast[0]);
                Free(_runs[i]);
            }
        }

        _told.Clear();
        _next.Clear();
    }

    private void Update(ActRun run, float seconds)
    {
        if (!LoseTheGone(run))
        {
            return;
        }

        if (run.State == ActStateType.Approach)
        {
            Approach(run, seconds);
            return;
        }

        if (_moves.HasSlipped(run))
        {
            _log.Write(LogLevel.Information, run.File.Path + " ends: what they carried slipped from their hands.");
            _game.Animation.Timelines.Stop(run.Cast[0]);
            Finish(run, ActEventType.Cut);
            return;
        }

        if (run.Id == 0 || !StepPart(run))
        {
            return;
        }

        if (run.State == ActStateType.Hold)
        {
            _moves.Follow(run, seconds);
            BringThoseWhoJoin(run);
            LeaveWithThePlayer(run);
        }

        _moves.KeepUp(run, seconds);
        _moves.MoveThings(run, run.PlayedTo + seconds);
    }

    private void Approach(ActRun run, float seconds)
    {
        run.Waited += seconds;
        bool areThere = true;
        for (int role = 0; role < run.File.People; role++)
        {
            if (run.Cast[role].IsNone)
            {
                continue;
            }

            if (run.Parts[role] != ActPartType.There)
            {
                ActRefusalType wrong = _moves.Bring(run, role);
                if (wrong != ActRefusalType.None)
                {
                    Withdraw(run, ActRefusal.Of(wrong, role, run.Cast[role]));
                    return;
                }
            }
            else if (run.Cast[role] == _game.Player && _moves.WantsOn(run, role))
            {
                Withdraw(run, ActRefusal.Of(ActRefusalType.Withdrawn, role, run.Cast[role]));
                return;
            }

            areThere &= run.Parts[role] == ActPartType.There;
        }

        for (int role = 0; role < run.File.People; role++)
        {
            if (run.Parts[role] == ActPartType.There)
            {
                _moves.Watch(run, role);
            }
        }

        if (areThere)
        {
            run.State = ActStateType.Enter;
            _moves.KeepThings(run);
            Play(run, run.Version.Enter, 0);
            Tell(ActEventType.Started, run.Id, run.File.Path, run.Cast[0], default);
        }
        else if (run.File.Patience > 0 && run.Waited > run.File.Patience)
        {
            Withdraw(run, ActRefusal.Of(ActRefusalType.NoWay, 0, run.Cast[0]));
        }
    }

    // Whether the act goes on: the part that plays is watched to its end or to where it comes round.
    private bool StepPart(ActRun run)
    {
        TimelinePlayer timelines = _game.Animation.Timelines;
        Entity lead = run.Cast[0];
        TimelineStatusType status = timelines.GetStatus(lead, run.Playing!.Name);
        if (status == TimelineStatusType.Waiting)
        {
            return true;
        }

        if (status != TimelineStatusType.Playing)
        {
            Finish(run, status == TimelineStatusType.Ended ? ActEventType.Ended : ActEventType.Cut);
            return false;
        }

        TimelinePlay play = timelines.Find(lead)!;
        if (play.Used && !run.IsUsed)
        {
            run.IsUsed = true;
            Tell(ActEventType.Used, run.Id, run.File.Path, lead, default);
        }

        bool isRound = play.Time < run.PlayedTo;
        run.PlayedTo = play.Time;
        if (run.State == ActStateType.Enter && play.IsHolding)
        {
            run.State = ActStateType.Hold;
            timelines.Stop(lead);
            Play(run, run.Version.Hold!, 0);
            LetLead(run);
            Tell(ActEventType.Held, run.Id, run.File.Path, lead, default);
        }
        else if (run.State == ActStateType.Hold && isRound)
        {
            return ComeRound(run);
        }
        else if (run.State == ActStateType.Enter && run.Version.Hold is null && LeadsThePlayerOn(run))
        {
            End(run.Id);
        }

        return run.Id != 0;
    }

    // Where the hold comes round those who want to leave do, those who came take part, and the act ends when it was asked to.
    private bool ComeRound(ActRun run)
    {
        TimelinePlayer timelines = _game.Animation.Timelines;
        Entity lead = run.Cast[0];
        if (run.IsEnding)
        {
            timelines.Stop(lead);
            if (run.Version.Leave is null)
            {
                Finish(run, ActEventType.Ended);
                return false;
            }

            for (int role = 0; role < run.File.People; role++)
            {
                if (!run.Cast[role].IsNone && run.Parts[role] != ActPartType.There)
                {
                    Drop(run, role);
                }
                else if (!run.Cast[role].IsNone && !run.IsHeld[role] && _game.Navigation.Movers.Has(run.Cast[role]))
                {
                    _moves.Take(run, role);
                }
            }

            run.State = ActStateType.Leave;
            _moves.KeepThings(run);
            Play(run, run.Version.Leave, 0);
            return true;
        }

        bool isJoined = false;
        for (int role = 0; role < run.File.People; role++)
        {
            Entity who = run.Cast[role];
            if (run.IsLeaving[role])
            {
                Drop(run, role);
            }
            else if (!who.IsNone && run.Parts[role] == ActPartType.There && !run.Given.ContainsKey(run.File.Roles[role].Name))
            {
                isJoined = true;
                Tell(ActEventType.Joined, run.Id, run.File.Path, who, default);
            }
        }

        _moves.SetPace(run);
        if (isJoined)
        {
            timelines.Stop(lead);
            Play(run, run.Version.Hold!, 0);
        }

        return true;
    }

    private void BringThoseWhoJoin(ActRun run)
    {
        for (int role = 0; role < run.File.People; role++)
        {
            if (run.Cast[role].IsNone || run.Parts[role] == ActPartType.There)
            {
                continue;
            }

            if (_moves.Bring(run, role) != ActRefusalType.None)
            {
                Drop(run, role);
            }
        }
    }

    // The player who is led along and clicks elsewhere wants out; the one whose steps the act follows walks it there.
    private void LeaveWithThePlayer(ActRun run)
    {
        int role = run.FindRole(_game.Player);
        if (role >= 0 && !_game.Player.IsNone && run.Parts[role] == ActPartType.There && _moves.WantsOn(run, role))
        {
            Leave(_game.Player);
        }
    }

    private bool LeadsThePlayerOn(ActRun run)
    {
        int role = run.FindRole(_game.Player);
        return role >= 0 && !_game.Player.IsNone && _moves.WantsOn(run, role);
    }

    // The one the spot follows walks as they are told while the act lasts.
    private void LetLead(ActRun run)
    {
        int role = run.File.Spot.Follows;
        if (role >= 0 && !run.Cast[role].IsNone)
        {
            _moves.PutDown(run, role);
            _moves.SetPace(run);
        }
    }

    internal void Play(ActRun run, Timeline part, float time)
    {
        run.Given.Clear();
        for (int role = 0; role < run.File.Roles.Length; role++)
        {
            bool isThere = run.File.Roles[role].IsThing || run.Parts[role] == ActPartType.There;
            if (!run.Cast[role].IsNone && isThere)
            {
                run.Given.Add(run.File.Roles[role].Name, run.Cast[role]);
            }
        }

        run.Given.Add(ActFile.SpotName, run.Spot);
        run.Playing = part;
        run.PlayedTo = time;
        _game.Animation.Timelines.Play(run.Cast[0], part, Entity.None, run.Given, time);
    }

    // Takes those out who are no more, by their roles' rules; false when the act is over with them.
    private bool LoseTheGone(ActRun run)
    {
        for (int role = 0; role < run.File.Roles.Length; role++)
        {
            Entity who = run.Cast[role];
            if (who.IsNone || (_game.Entities.IsAlive(who) && _game.Entities.IsActive(who)))
            {
                continue;
            }

            ActRole part = run.File.Roles[role];
            bool isNeeded = !part.IsThing && part.Leave == ActLeaveType.Stop && !(part.IsOptional && run.State == ActStateType.Approach);
            if (role == 0 || (isNeeded && run.State == ActStateType.Approach))
            {
                _game.Animation.Timelines.Stop(run.Cast[0]);
                Finish(run, run.State == ActStateType.Approach ? ActEventType.Withdrawn : ActEventType.Cut);
                return false;
            }

            Drop(run, role);
            if (isNeeded)
            {
                End(run.Id);
            }

            if (run.Id == 0)
            {
                return false;
            }
        }

        return true;
    }

    private void Drop(ActRun run, int role)
    {
        Entity who = run.Cast[role];
        _game.Animation.Timelines.Unbind(run.Cast[0], run.File.Roles[role].Name, LetGoSeconds);
        LetGo(run, role);
        Tell(ActEventType.Left, run.Id, run.File.Path, who, default);
        if (run.File.Roles[role].Leave == ActLeaveType.Close)
        {
            ActPlacer.Close(run.Version, run.All, run.Layout);
        }
    }

    private void Withdraw(ActRun run, ActRefusal why)
    {
        _log.Write(LogLevel.Information, run.File.Path + " is called off: " + why.Describe(run.File, _game.Names));
        Tell(ActEventType.Withdrawn, run.Id, run.File.Path, run.Cast[0], why);
        StopTheWalkers(run);
        Free(run);
    }

    private void Finish(ActRun run, ActEventType how)
    {
        Tell(how, run.Id, run.File.Path, run.Cast[0], default);
        if (how == ActEventType.Cut && !run.IsUsed && run.State == ActStateType.Enter)
        {
            _moves.PutBackThings(run);
        }

        Free(run);
    }

    // Those on the way to a mark that is no more stand still, but for the player, who was sent elsewhere.
    private void StopTheWalkers(ActRun run)
    {
        for (int role = 0; role < run.File.People; role++)
        {
            if (run.Parts[role] == ActPartType.Walking && run.Cast[role] != _game.Player && _game.Entities.IsAlive(run.Cast[role]))
            {
                _game.Navigation.Movers.Stop(run.Cast[role]);
            }
        }
    }

    private void Free(ActRun run)
    {
        _moves.DropThings(run);
        for (int role = 0; role < run.File.Roles.Length; role++)
        {
            if (!run.Cast[role].IsNone)
            {
                LetGo(run, role);
            }
        }

        if (_game.Entities.IsAlive(run.Spot))
        {
            _game.Entities.Destroy(run.Spot);
        }

        run.Id = 0;
        run.State = ActStateType.None;
        run.Playing = null;
    }

    private void Engage(ActRun run, int role)
    {
        Entity who = run.Cast[role];
        run.Parts[role] = ActPartType.Asked;
        run.IsLeaving[role] = false;
        run.IsHeld[role] = false;
        _game.EntityTags.Hold(who, _engaged);
        if (!run.File.Tag.IsNone)
        {
            _game.EntityTags.Hold(who, run.File.Tag);
        }
    }

    private void LetGo(ActRun run, int role)
    {
        Entity who = run.Cast[role];
        if (_game.Entities.IsAlive(who))
        {
            _moves.Unwatch(run, role);
            _moves.PutDown(run, role);
            _game.EntityTags.LetGo(who, _engaged);
            if (!run.File.Tag.IsNone)
            {
                _game.EntityTags.LetGo(who, run.File.Tag);
            }
        }

        run.Cast[role] = Entity.None;
        run.Parts[role] = ActPartType.None;
        run.IsLeaving[role] = false;
        run.IsHeld[role] = false;
        run.Given.Remove(run.File.Roles[role].Name);
    }

    private void MakeSpot(ActRun run)
    {
        run.Spot = _game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = run.Layout.Spot;
        place.Rotation = run.Layout.Rotation;
        _game.Transforms.Add(run.Spot, in place, Entity.None);
    }

    // The version that can start now, laid out, with the cast it would start with.
    private int Choose(ActFile? file, Entity lead, Entity target, IReadOnlyDictionary<string, Entity>? given, out ActRefusal why)
    {
        why = default;
        if (file is null)
        {
            why = ActRefusal.Of(ActRefusalType.Unknown, 0, lead);
            return -1;
        }

        if (FindFree() is null)
        {
            why = ActRefusal.Of(ActRefusalType.TooMany, 0, lead);
            return -1;
        }

        Array.Clear(_cast);
        for (int role = 0; role < file.Roles.Length; role++)
        {
            why = Cast(file, role, lead, target, given);
            if (why.Type != ActRefusalType.None)
            {
                return -1;
            }
        }

        why = _moves.AskThings(file, _cast);
        if (why.Type != ActRefusalType.None)
        {
            return -1;
        }

        int count = 0;
        for (int i = 0; i < _runs.Length; i++)
        {
            for (int role = 0; _runs[i].Id != 0 && role < _runs[i].File.People; role++)
            {
                if (!_runs[i].Cast[role].IsNone)
                {
                    _taken[count] = _runs[i].Layout.GetMark(role);
                    count++;
                }
            }
        }

        Array.Clear(_why);
        ReadOnlySpan<Entity> cast = new ReadOnlySpan<Entity>(_cast, 0, file.Roles.Length);
        int version = _chooser.Choose(file, cast, new ReadOnlySpan<Vector3>(_taken, 0, count), _why, _layout);
        if (version < 0)
        {
            why = _why[0];
        }

        return version;
    }

    private ActRefusal Cast(ActFile file, int index, Entity lead, Entity target, IReadOnlyDictionary<string, Entity>? given)
    {
        ActRole role = file.Roles[index];
        Entity who = Entity.None;
        if (given is null || !given.TryGetValue(role.Name, out who))
        {
            switch (role.From)
            {
                case ActSourceType.Instigator:
                    who = lead;
                    break;
                case ActSourceType.Target:
                    who = target;
                    break;
                case ActSourceType.Found:
                    who = FindAround(role, target);
                    break;
            }
        }

        if (!_game.Entities.IsAlive(who) || !_game.Transforms.Has(who))
        {
            return role.IsOptional ? default : ActRefusal.Of(ActRefusalType.Missing, index, Entity.None);
        }

        ActRefusalType wrong = ActRefusalType.None;
        if (IsEngaged(who) || Array.IndexOf(_cast, who) >= 0)
        {
            wrong = ActRefusalType.Engaged;
        }
        else if (!Accepts(role, who))
        {
            wrong = ActRefusalType.NotAccepted;
        }

        if (wrong != ActRefusalType.None)
        {
            return role.IsOptional ? default : ActRefusal.Of(wrong, index, who);
        }

        _cast[index] = who;
        return default;
    }

    private bool Accepts(ActRole role, Entity who)
    {
        return role.Accepts.IsNone || _game.EntityTags.Has(who, role.Accepts);
    }

    private bool IsEngaged(Entity who)
    {
        return TryFindRun(who, out _, out _);
    }

    // The nearest one around the first role who is free, and not whom it is with.
    private Entity FindAround(ActRole role, Entity target)
    {
        if (role.Accepts.IsNone)
        {
            return Entity.None;
        }

        TagTable tags = _game.EntityTags;
        tags.Watch(role.Accepts);
        ReadOnlySpan<Entity> carriers = tags.GetCarriers(role.Accepts);
        Vector3 around = _game.Transforms.GetWorldPosition(_cast[0]);
        float nearest = role.Within * role.Within;
        Entity found = Entity.None;
        for (int i = 0; i < carriers.Length; i++)
        {
            Entity one = carriers[i];
            if (one == target || !_game.Transforms.Has(one) || !_game.Entities.IsActive(one) || Array.IndexOf(_cast, one) >= 0 || IsEngaged(one))
            {
                continue;
            }

            float distance = Vector3.DistanceSquared(_game.Transforms.GetWorldPosition(one), around);
            if (distance < nearest)
            {
                nearest = distance;
                found = one;
            }
        }

        return found;
    }

    private void TellRefusal(string act, ActFile? file, ActRefusal why)
    {
        if (file is null || why.Version < 0)
        {
            _log.Write(LogLevel.Information, act + " does not start: " + why.Describe(file, _game.Names));
            return;
        }

        for (int version = 0; version < file.Versions.Length; version++)
        {
            _log.Write(LogLevel.Information, act + " does not start: " + _why[version].Describe(file, _game.Names));
        }
    }

    private ActRun? Find(int id)
    {
        for (int i = 0; i < _runs.Length; i++)
        {
            if (_runs[i].Id == id && id > 0)
            {
                return _runs[i];
            }
        }

        return null;
    }

    private void Tell(ActEventType type, int run, string act, Entity who, ActRefusal why)
    {
        ActEvent happened = new ActEvent();
        happened.Type = type;
        happened.Run = run;
        happened.Act = act;
        happened.Who = who;
        happened.Why = why;
        _next.Add(happened);
    }
}
