using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Framework;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Texts;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Abilities;

/// <summary>
/// What people can do and what they are doing. An ability is somebody's while a modifier awake on the sheet grants it, at that
/// modifier's level, so nothing is learned or lost here. <see cref="Use"/> pays for it, rolls its check and plays it or applies it at
/// once; the runs go on each frame until their timeline ends, their input is let go or they are cut short. Of abilities that spend
/// uses or hours, saves keep what is spent; none is saved while the player's runs, so no effect is lost to a save.
/// </summary>
public sealed class AbilityManager
{
    public readonly EventList<AbilityEvent> Events;

    private readonly Game _game;
    private readonly Sheets _sheets;
    private readonly Tag _running;
    private readonly Dictionary<AbilityKey, AbilitySpent> _spent = new Dictionary<AbilityKey, AbilitySpent>();
    private AbilityRun[] _runs = new AbilityRun[8];
    private int _runCount;

    public AbilityManager(Game game, Sheets sheets, Tag running, EventList<AbilityEvent> events)
    {
        _game = game;
        _sheets = sheets;
        _running = running;
        Events = events;
    }

    /// <summary>Whom the player's input uses abilities on, set by the game as the pointer or the focus moves.</summary>
    public Entity PlayerTarget { get; set; }

    internal int RunCount
    {
        get
        {
            return _runCount;
        }
    }

    /// <summary>The ability's level for the entity; 0 when nothing grants it.</summary>
    public int GetLevel(Entity user, AbilityDefinition ability)
    {
        Sheet? sheet = _sheets.Find(user);
        if (sheet is null)
        {
            return 0;
        }

        return sheet.GetGrant(ability.Id);
    }

    /// <summary>Every ability the entity has now, added to the list.</summary>
    public void FindAll(Entity user, List<AbilityDefinition> into)
    {
        ReadOnlySpan<AbilityDefinition> all = _game.Definitions.All<AbilityDefinition>();
        for (int i = 0; i < all.Length; i++)
        {
            if (GetLevel(user, all[i]) > 0)
            {
                into.Add(all[i]);
            }
        }
    }

    public bool IsRunning(Entity user, AbilityDefinition ability)
    {
        return FindRun(user, ability) >= 0;
    }

    /// <summary>The uses left until they come back; -1 for an ability with no end of them.</summary>
    public int GetUsesLeft(Entity user, AbilityDefinition ability)
    {
        if (ability.Uses == 0)
        {
            return -1;
        }

        AbilitySpent spent = GetSpent(user, ability);
        return Math.Max(0, ability.Uses - spent.Uses);
    }

    /// <summary>The hours of the world's clock before it can be used again; 0 when it can.</summary>
    public float GetHoursLeft(Entity user, AbilityDefinition ability)
    {
        AbilitySpent spent = GetSpent(user, ability);
        return (float)Math.Max(0, spent.ReadyAtHour - _game.Clock.TotalHours);
    }

    /// <summary>Whether the entity can use the ability on the target now; <paramref name="needs"/> says what is lacking, empty for one it doesn't have.</summary>
    public bool CanUse(Entity user, AbilityDefinition ability, Entity target, out LocalizedText needs)
    {
        needs = LocalizedText.Empty;
        Sheet? sheet = _sheets.Find(user);
        if (sheet is null)
        {
            return false;
        }

        int level = sheet.GetGrant(ability.Id);
        if (level == 0)
        {
            return false;
        }

        if (IsBlocked(user, ability) || IsBusy(user, ability))
        {
            needs = AbilityTexts.Busy;
            return false;
        }

        if (!CanReach(user, ability, target, out needs))
        {
            return false;
        }

        if (GetUsesLeft(user, ability) == 0)
        {
            needs = AbilityTexts.NoUses;
            return false;
        }

        if (GetHoursLeft(user, ability) > 0)
        {
            needs = AbilityTexts.NotYet;
            return false;
        }

        for (int i = 0; i < ability.Costs.Length; i++)
        {
            AttributeDefinition? attribute = ability.Costs[i].Attribute.Value;
            if (attribute is not null && !CanPay(sheet, attribute, ability.Costs[i].GetValue(level)))
            {
                needs = attribute.Name;
                return false;
            }
        }

        RuleContext context = CreateContext(user, target);
        return ability.Requires.CanTry(in context, _game.Rules.Checks, out needs);
    }

    /// <summary>
    /// Uses the ability on the target, or on nothing: pays for it, rolls its check, cuts short what it cancels, and starts it or, with
    /// nothing to play and nothing held, does it at once. False, and told, when it can't be used; true also when its check failed.
    /// </summary>
    public bool Use(Entity user, AbilityDefinition ability, Entity target)
    {
        return Use(user, ability, target, false);
    }

    /// <summary>Lets go of a running ability: it ends, and its end's effects follow. False when it doesn't run.</summary>
    public bool Release(Entity user, AbilityDefinition ability)
    {
        int at = FindRun(user, ability);
        return Finish(at, AbilityEventType.Ended);
    }

    /// <summary>Cuts a running ability short. False when it doesn't run.</summary>
    public bool Cancel(Entity user, AbilityDefinition ability)
    {
        int at = FindRun(user, ability);
        return Finish(at, AbilityEventType.Cancelled);
    }

    /// <summary>Goes on with what runs: applies what a timeline's <c>Use</c> reached, and ends what ended, was let go or was lost.</summary>
    internal void StepRuns()
    {
        for (int i = _runCount - 1; i >= 0; i--)
        {
            // What an ended one does may end others.
            if (i < _runCount)
            {
                StepRun(i);
            }
        }

        if (_runCount > 0)
        {
            HoldSaves();
        }
    }

    /// <summary>Hears what the sheets' people were told: gives uses back and starts what is used by itself.</summary>
    internal void Hear(ReadOnlySpan<SheetEvent> events)
    {
        ReadOnlySpan<AbilityDefinition> all = _game.Definitions.All<AbilityDefinition>();
        for (int e = 0; e < events.Length; e++)
        {
            if (events[e].Type != SheetEventType.Told)
            {
                continue;
            }

            Sheet sheet = events[e].Sheet;
            Tag told = events[e].Subject;
            for (int i = 0; i < all.Length; i++)
            {
                AbilityDefinition ability = all[i];
                if (!ability.UsesBack.IsNone && _game.Tags.IsA(told, ability.UsesBack))
                {
                    GiveUsesBack(sheet, ability);
                }

                LocalizedText needs;
                bool starts = !ability.Trigger.IsNone && _game.Tags.IsA(told, ability.Trigger);
                if (starts && CanUse(sheet.Entity, ability, Entity.None, out needs))
                {
                    Use(sheet.Entity, ability, Entity.None, false);
                }
            }
        }
    }

    /// <summary>Uses what the player pressed.</summary>
    internal void ReadInput()
    {
        Entity player = _game.Player;
        if (_game.Input is null || player.IsNone)
        {
            return;
        }

        ReadOnlySpan<AbilityDefinition> all = _game.Definitions.All<AbilityDefinition>();
        for (int i = 0; i < all.Length; i++)
        {
            bool pressed = !all[i].Input.IsNone && _game.Input.WasPressed(all[i].Input);
            if (pressed && GetLevel(player, all[i]) > 0)
            {
                Use(player, all[i], PlayerTarget, all[i].Hold);
            }
        }
    }

    /// <summary>Forgets what runs, with no effect of it, as a game is loaded or starts again.</summary>
    internal void Reset()
    {
        for (int i = 0; i < _runCount; i++)
        {
            LetGo(in _runs[i]);
        }

        Array.Clear(_runs, 0, _runCount);
        _runCount = 0;
        _spent.Clear();
        _game.Saves.Hold(_running, false);
    }

    internal void Save(SaveWriter writer)
    {
        writer.Write(_spent.Count);
        foreach (KeyValuePair<AbilityKey, AbilitySpent> pair in _spent)
        {
            writer.Write(pair.Key.Ability);
            writer.Write(pair.Key.Owner);
            writer.Write(pair.Value.Uses);
            writer.Write(pair.Value.ReadyAtHour);
        }
    }

    internal void Load(ref SaveReader reader)
    {
        Reset();
        int count = reader.ReadCount(24);
        for (int i = 0; i < count; i++)
        {
            Tag ability = reader.ReadTag();
            ulong owner = reader.ReadLong();
            AbilitySpent spent = default;
            spent.Uses = reader.ReadInt();
            spent.ReadyAtHour = reader.ReadDouble();
            if (!ability.IsNone)
            {
                AbilityKey key = new AbilityKey(ability, owner);
                _spent[key] = spent;
            }
        }
    }

    private bool Use(Entity user, AbilityDefinition ability, Entity target, bool held)
    {
        LocalizedText needs;
        if (!CanUse(user, ability, target, out needs))
        {
            Tell(AbilityEventType.Refused, user, target, ability, needs);
            return false;
        }

        for (int i = _runCount - 1; i >= 0; i--)
        {
            if (i < _runCount && _runs[i].User == user && Matches(_runs[i].Ability.Tags, ability.Cancels))
            {
                Finish(i, AbilityEventType.Cancelled);
            }
        }

        Pay(user, ability);
        RuleContext context = CreateContext(user, target);
        if (!ability.Requires.Check.IsNone && ability.Requires.Try(in context, _game.Rules.Checks) == RequirementOutcomeType.Failed)
        {
            Tell(AbilityEventType.Failed, user, target, ability, LocalizedText.Empty);
            ability.FailedEffects.Apply(in context);
            return true;
        }

        AbilityRun run = default;
        run.Ability = ability;
        run.User = user;
        run.Target = target;
        run.IsHeld = held;
        run.Plays = CanPlay(user, ability);
        if (_runCount == _runs.Length)
        {
            Array.Resize(ref _runs, _runCount * 2);
        }

        int at = _runCount;
        _runs[at] = run;
        _runCount++;
        for (int i = 0; i < ability.OwnedTags.Length; i++)
        {
            _game.EntityTags.Hold(user, ability.OwnedTags[i]);
        }

        HoldSaves();
        Tell(AbilityEventType.Started, user, target, ability, LocalizedText.Empty);
        _game.RuleChanges.Move();
        if (run.Plays)
        {
            _game.Animation.Timelines.Play(user, ability.Timeline, target);
            return true;
        }

        if (ability.Timeline.Length > 0)
        {
            TellMissing(user, ability);
        }

        Apply(at);
        if (!ability.Hold)
        {
            at = FindRun(user, ability);
            Finish(at, AbilityEventType.Ended);
        }

        return true;
    }

    private void StepRun(int at)
    {
        AbilityRun run = _runs[at];
        if (!_game.Entities.IsAlive(run.User) || GetLevel(run.User, run.Ability) == 0)
        {
            Finish(at, AbilityEventType.Cancelled);
            return;
        }

        if (run.Plays && !run.IsApplied && IsUsed(in run))
        {
            Apply(at);
            at = FindRun(run.User, run.Ability);
        }

        if (run.IsHeld && !_game.Input!.IsDown(run.Ability.Input))
        {
            Finish(at, AbilityEventType.Ended);
            return;
        }

        if (!run.Plays || at < 0)
        {
            return;
        }

        TimelineStatusType played = _game.Animation.Timelines.GetStatus(run.User, run.Ability.Timeline);
        if (played == TimelineStatusType.Ended)
        {
            if (!_runs[at].IsApplied)
            {
                Apply(at);
                at = FindRun(run.User, run.Ability);
            }

            Finish(at, AbilityEventType.Ended);
        }
        else if (played != TimelineStatusType.Waiting && played != TimelineStatusType.Playing)
        {
            Finish(at, AbilityEventType.Cancelled);
        }
    }

    /// <summary>Warns of a timeline the user's setup has not, so the ability is not seen.</summary>
    private void TellMissing(Entity user, AbilityDefinition ability)
    {
        LogCategory log = _game.Engine.Log.Category("Abilities");
        string name = _game.Names.GetName(user);
        string id = _game.Tags.GetName(ability.Id);
        log.Write(LogLevel.Warning, name + " has no timeline " + ability.Timeline + " to play for " + id + ", so its effects are applied at once.");
    }

    private bool IsUsed(in AbilityRun run)
    {
        ReadOnlySpan<TimelineUsedEvent> used = _game.Animation.Timelines.Used;
        for (int i = 0; i < used.Length; i++)
        {
            if (used[i].Player == run.User && string.Equals(used[i].Timeline, run.Ability.Timeline, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private void Apply(int at)
    {
        _runs[at].IsApplied = true;
        RuleContext context = CreateContext(_runs[at].User, _runs[at].Target);
        _runs[at].Ability.Effects.Apply(in context);
    }

    // The run goes before its effects, which may use or end others.
    private bool Finish(int at, AbilityEventType end)
    {
        if (at < 0)
        {
            return false;
        }

        AbilityRun run = _runs[at];
        _runCount--;
        Array.Copy(_runs, at + 1, _runs, at, _runCount - at);
        _runs[_runCount] = default;
        LetGo(in run);
        HoldSaves();
        Tell(end, run.User, run.Target, run.Ability, LocalizedText.Empty);
        _game.RuleChanges.Move();
        EffectList effects = run.Ability.EndEffects;
        if (end == AbilityEventType.Cancelled)
        {
            effects = run.Ability.CancelEffects;
        }

        RuleContext context = CreateContext(run.User, run.Target);
        effects.Apply(in context);
        return true;
    }

    // Takes back the tags and the timeline of a run.
    private void LetGo(in AbilityRun run)
    {
        if (!_game.Entities.IsAlive(run.User))
        {
            return;
        }

        for (int i = 0; i < run.Ability.OwnedTags.Length; i++)
        {
            _game.EntityTags.LetGo(run.User, run.Ability.OwnedTags[i]);
        }

        if (!run.Plays)
        {
            return;
        }

        TimelinePlayer timelines = _game.Animation.Timelines;
        TimelineStatusType played = timelines.GetStatus(run.User, run.Ability.Timeline);
        if (played == TimelineStatusType.Waiting)
        {
            timelines.Withdraw(run.User, run.Ability.Timeline);
        }
        else if (played == TimelineStatusType.Playing)
        {
            timelines.Stop(run.User);
        }
    }

    private bool IsBlocked(Entity user, AbilityDefinition ability)
    {
        for (int i = 0; i < _runCount; i++)
        {
            ref AbilityRun run = ref _runs[i];
            if (run.User != user)
            {
                continue;
            }

            if (run.Ability == ability)
            {
                return true;
            }

            if (Matches(ability.Tags, run.Ability.Blocks) && !Matches(run.Ability.Tags, ability.Cancels))
            {
                return true;
            }
        }

        return false;
    }

    // Whether what its user plays, that no ability it cancels plays, can't be cut for its timeline.
    private bool IsBusy(Entity user, AbilityDefinition ability)
    {
        if (!CanPlay(user, ability))
        {
            return false;
        }

        TimelinePlay? play = _game.Animation.Timelines.Find(user);
        if (play is null || play.CanBeCut)
        {
            return false;
        }

        for (int i = 0; i < _runCount; i++)
        {
            ref AbilityRun run = ref _runs[i];
            if (run.User == user && run.Plays && Matches(run.Ability.Tags, ability.Cancels))
            {
                return false;
            }
        }

        return true;
    }

    private bool CanPlay(Entity user, AbilityDefinition ability)
    {
        return ability.Timeline.Length > 0 && _game.Animation.Animators.Has(user) && _game.Animation.Timelines.FindTimeline(user, ability.Timeline) is not null;
    }

    private bool CanReach(Entity user, AbilityDefinition ability, Entity target, out LocalizedText needs)
    {
        needs = LocalizedText.Empty;
        if (!_game.Entities.IsAlive(target))
        {
            if (ability.NeedsTarget)
            {
                needs = AbilityTexts.NeedsTarget;
            }

            return !ability.NeedsTarget;
        }

        if (ability.Range <= 0)
        {
            return true;
        }

        Vector3 from = _game.Transforms.GetWorldPosition(user);
        Vector3 to = _game.Transforms.GetWorldPosition(target);
        if (Vector3.DistanceSquared(from, to) > ability.Range * ability.Range)
        {
            needs = AbilityTexts.TooFar;
            return false;
        }

        return true;
    }

    // What is added is added as far as it goes, so only what is taken must be there.
    private static bool CanPay(Sheet sheet, AttributeDefinition attribute, float value)
    {
        return !attribute.IsDerived && (value >= 0 || sheet.CanChange(attribute, value));
    }

    private void Pay(Entity user, AbilityDefinition ability)
    {
        Sheet sheet = _sheets.Find(user)!;
        int level = sheet.GetGrant(ability.Id);
        for (int i = 0; i < ability.Costs.Length; i++)
        {
            AttributeDefinition? attribute = ability.Costs[i].Attribute.Value;
            if (attribute is not null)
            {
                float value = ability.Costs[i].GetValue(level);
                _sheets.Change(sheet, attribute, value);
            }
        }

        if (ability.Uses == 0 && ability.Hours <= 0)
        {
            return;
        }

        ulong owner = _sheets.GetKey(user);
        AbilityKey key = new AbilityKey(ability.Id, owner);
        AbilitySpent spent;
        _spent.TryGetValue(key, out spent);
        spent.Uses++;
        spent.ReadyAtHour = _game.Clock.TotalHours + ability.Hours;
        _spent[key] = spent;
    }

    private void GiveUsesBack(Sheet sheet, AbilityDefinition ability)
    {
        ulong owner = _sheets.GetKey(sheet);
        AbilityKey key = new AbilityKey(ability.Id, owner);
        AbilitySpent spent;
        if (_spent.TryGetValue(key, out spent) && spent.Uses > 0)
        {
            spent.Uses = 0;
            _spent[key] = spent;
            _game.RuleChanges.Move();
        }
    }

    private AbilitySpent GetSpent(Entity user, AbilityDefinition ability)
    {
        AbilitySpent spent = default;
        if (_spent.Count > 0)
        {
            ulong owner = _sheets.GetKey(user);
            AbilityKey key = new AbilityKey(ability.Id, owner);
            _spent.TryGetValue(key, out spent);
        }

        return spent;
    }

    private int FindRun(Entity user, AbilityDefinition ability)
    {
        for (int i = 0; i < _runCount; i++)
        {
            if (_runs[i].User == user && _runs[i].Ability == ability)
            {
                return i;
            }
        }

        return -1;
    }

    // Whether any of the tags is one of those named, or under one.
    private bool Matches(Tag[] tags, Tag[] named)
    {
        for (int i = 0; i < tags.Length; i++)
        {
            for (int n = 0; n < named.Length; n++)
            {
                if (_game.Tags.IsA(tags[i], named[n]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void HoldSaves()
    {
        bool held = false;
        for (int i = 0; i < _runCount; i++)
        {
            held |= _runs[i].User == _game.Player;
        }

        _game.Saves.Hold(_running, held);
    }

    private RuleContext CreateContext(Entity user, Entity target)
    {
        return new RuleContext(user, target, _game.Facts, _game.EntityTags, _game.Entities);
    }

    private void Tell(AbilityEventType type, Entity user, Entity target, AbilityDefinition ability, LocalizedText needs)
    {
        AbilityEvent item = new AbilityEvent();
        item.Type = type;
        item.User = user;
        item.Target = target;
        item.Ability = ability.Id;
        item.Needs = needs;
        Events.Add(in item);
    }
}
