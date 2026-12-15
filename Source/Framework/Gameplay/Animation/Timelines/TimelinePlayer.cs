using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Playables;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// Plays the characters' timelines on the main thread at the start of each frame, before the characters take what they are asked:
/// starts those asked for once their player is known, steps each on, plays its lanes' clips into the bound characters' scopes
/// (which their machines and animators leave alone until they are given back), cues their procedural nodes with the places of its
/// warps, looks and reaches, and gathers the events, sounds and attachments the frame's end hands on. A character plays one
/// timeline at a time; a new one cuts the old where it can be cut.
/// </summary>
public sealed class TimelinePlayer
{
    private readonly EntityManager _entities;
    private readonly TransformManager _transforms;
    private readonly EntityNames _names;
    private readonly ReachTable _reaches;
    private readonly TagRegistry _tags;
    private readonly LogCategory _log;
    private readonly Func<Entity, AnimatedCharacter?> _find;
    private readonly List<TimelinePlay> _plays = new List<TimelinePlay>();
    private readonly List<TimelinePlay> _stepping = new List<TimelinePlay>();
    private readonly List<TimelineRequest> _requests = new List<TimelineRequest>();
    private readonly List<TimelineRequest> _starting = new List<TimelineRequest>();
    private readonly List<AnimatedCharacter> _cued = new List<AnimatedCharacter>();
    private readonly Dictionary<Entity, Outcome> _outcomes = new Dictionary<Entity, Outcome>();
    private readonly HashSet<string> _fellBack = new HashSet<string>(StringComparer.Ordinal);
    private readonly List<PlaceFinder> _finders = new List<PlaceFinder>();
    private int _frame;
    private int _endedTold;

    internal TimelinePlayer(EntityManager entities, TransformManager transforms, EntityNames names, ReachTable reaches, TagRegistry tags, LogCategory log, Func<Entity, AnimatedCharacter?> find)
    {
        _entities = entities;
        _transforms = transforms;
        _names = names;
        _reaches = reaches;
        _tags = tags;
        _log = log;
        _find = find;
    }

    /// <summary>The events passed this frame, in order.</summary>
    internal readonly List<PassedTimelineEvent> Passed = new List<PassedTimelineEvent>();

    internal readonly List<AnimationSound> SoundList = new List<AnimationSound>();

    internal readonly List<TimelineUsedEvent> UsedList = new List<TimelineUsedEvent>();

    /// <summary>The timelines that ended since the last frame's animation was told.</summary>
    internal readonly List<TimelineEndedEvent> EndedList = new List<TimelineEndedEvent>();

    internal readonly List<TimelineAttachment> Attachments = new List<TimelineAttachment>();

    /// <summary>The sounds the timelines asked for this frame, on the entities their lanes bind.</summary>
    public ReadOnlySpan<AnimationSound> Sounds
    {
        get
        {
            return CollectionsMarshal.AsSpan(SoundList);
        }
    }

    /// <summary>The <c>Use</c> events passed this frame.</summary>
    public ReadOnlySpan<TimelineUsedEvent> Used
    {
        get
        {
            return CollectionsMarshal.AsSpan(UsedList);
        }
    }

    /// <summary>
    /// The timelines that ended since the frame before's animation: played to their end or cut short in this frame's, or cut or
    /// stopped by the game since then.
    /// </summary>
    public ReadOnlySpan<TimelineEndedEvent> Ended
    {
        get
        {
            return CollectionsMarshal.AsSpan(EndedList);
        }
    }

    public IReadOnlyList<TimelinePlay> Plays
    {
        get
        {
            return _plays;
        }
    }

    /// <summary>Asks for the timeline of the setup of <paramref name="player"/> to play toward <paramref name="target"/> from the next frame.</summary>
    public void Play(Entity player, string timeline, Entity target)
    {
        TimelineRequest request = new TimelineRequest(player, timeline, target, null, 0, false);
        _requests.Add(request);
    }

    /// <summary>
    /// Where the timeline of the name stands on the character: asked for and not started, playing, or how it last ended (to its end,
    /// cut short, refused); <see cref="TimelineStatusType.None"/> when it was never asked for, or another was asked for since.
    /// </summary>
    public TimelineStatusType GetStatus(Entity player, string timeline)
    {
        for (int i = 0; i < _requests.Count; i++)
        {
            TimelineRequest request = _requests[i];
            if (request.Player == player && string.Equals(request.Timeline, timeline, StringComparison.Ordinal))
            {
                return TimelineStatusType.Waiting;
            }
        }

        TimelinePlay? play = Find(player);
        if (play is not null)
        {
            if (string.Equals(play.Timeline.Name, timeline, StringComparison.Ordinal))
            {
                return TimelineStatusType.Playing;
            }

            return TimelineStatusType.None;
        }

        Outcome outcome;
        if (_outcomes.TryGetValue(player, out outcome) && string.Equals(outcome.Timeline, timeline, StringComparison.Ordinal))
        {
            return outcome.Status;
        }

        return TimelineStatusType.None;
    }

    /// <summary>The timeline the character plays now, or null.</summary>
    public TimelinePlay? Find(Entity player)
    {
        for (int i = 0; i < _plays.Count; i++)
        {
            if (_plays[i].Player == player)
            {
                return _plays[i];
            }
        }

        return null;
    }

    /// <summary>Cuts short what the character plays, giving its scopes back as its clips blend out; false when it can't be cut or plays nothing.</summary>
    public bool Cut(Entity player)
    {
        Drop(player);
        TimelinePlay? play = Find(player);
        if (play is null || !play.CanBeCut)
        {
            return false;
        }

        End(play, true);
        return true;
    }

    /// <summary>Ends what the character plays, whether or not it can be cut, as a held timeline ends.</summary>
    public void Stop(Entity player)
    {
        Drop(player);
        TimelinePlay? play = Find(player);
        if (play is not null)
        {
            End(play, true);
        }
    }

    /// <summary>Takes back what was asked to play the timeline on the character and has not started yet, telling no one.</summary>
    public void Withdraw(Entity player, string timeline)
    {
        for (int i = _requests.Count - 1; i >= 0; i--)
        {
            if (_requests[i].Player == player && _requests[i].Timeline == timeline)
            {
                _requests.RemoveAt(i);
            }
        }
    }

    /// <summary>Starts the timelines asked for whose players are known, then steps every timeline on by <paramref name="seconds"/>.</summary>
    internal void Step(float seconds)
    {
        _frame++;
        Passed.Clear();
        UsedList.Clear();
        EndedList.RemoveRange(0, _endedTold);
        _endedTold = 0;
        SoundList.Clear();
        Attachments.Clear();
        for (int i = 0; i < _cued.Count; i++)
        {
            _cued[i].Cue.Clear();
        }

        _cued.Clear();
        Start();
        _stepping.Clear();
        _stepping.AddRange(_plays);
        for (int i = 0; i < _stepping.Count; i++)
        {
            StepPlay(_stepping[i], seconds);
        }
    }

    /// <summary>Marks the timelines that ended so far as told, so the next step forgets them and keeps those ended after it.</summary>
    internal void EndFrame()
    {
        _endedTold = EndedList.Count;
    }

    /// <summary>The timeline the character plays, as a save keeps it, its bindings by their entities' ids.</summary>
    public SavedTimeline? Save(Entity player)
    {
        TimelinePlay? play = Find(player);
        if (play is null)
        {
            return null;
        }

        SavedTimeline saved = new SavedTimeline();
        saved.Timeline = play.Timeline.Name;
        saved.Time = play.Time;
        IReadOnlyList<TimelineBinding> bindings = play.Timeline.Bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            Entity entity = play.Entities[i];
            if (i == play.Timeline.Player || !_entities.IsAlive(entity))
            {
                continue;
            }

            EntityId id = _names.GetId(entity);
            if (!id.IsNone)
            {
                saved.Bindings[bindings[i].Name] = id.ToString();
            }
        }

        return saved;
    }

    /// <summary>Plays the saved timeline on from where it was, its bound entities found by their ids.</summary>
    public void Restore(Entity player, SavedTimeline saved)
    {
        Dictionary<string, Entity> given = new Dictionary<string, Entity>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in saved.Bindings)
        {
            Entity entity = FindNamed(pair.Value);
            if (!entity.IsNone)
            {
                given[pair.Key] = entity;
            }
        }

        Stop(player);
        _requests.Add(new TimelineRequest(player, saved.Timeline, Entity.None, given, saved.Time, true));
    }

    /// <summary>Forgets the plays and requests of destroyed characters, telling whoever waits.</summary>
    internal void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Stop(destroyed[i]);
            _outcomes.Remove(destroyed[i]);
        }
    }

    /// <summary>The loaded entity of the id, <see cref="Entity.None"/> for none or for text that is no id.</summary>
    public Entity FindNamed(string id)
    {
        EntityId parsed;
        if (!EntityId.TryParse(id, out parsed))
        {
            return Entity.None;
        }

        return _names.Find(parsed);
    }

    /// <summary>
    /// The timeline of the character's setup that uses what it is played toward and takes it most narrowly, or empty: one whose
    /// target binding accepts nothing in particular takes anything, less narrowly than any that names a tag the target carries.
    /// </summary>
    public string FindUse(Entity player, Entity target, TagTable entityTags)
    {
        AnimatedCharacter? character = _find(player);
        if (character is null)
        {
            return string.Empty;
        }

        string found = string.Empty;
        int narrowest = -1;
        foreach (KeyValuePair<string, Timeline> pair in character.Setup.Graph.Timelines)
        {
            Timeline timeline = pair.Value;
            if (!timeline.HasUse || timeline.Target < 0)
            {
                continue;
            }

            Tag accepts = timeline.Accepts;
            int narrow = 0;
            if (!accepts.IsNone)
            {
                if (!entityTags.Has(target, accepts))
                {
                    continue;
                }

                narrow = CountDepth(accepts);
            }

            bool before = narrow == narrowest && string.CompareOrdinal(pair.Key, found) < 0;
            if (narrow > narrowest || before)
            {
                found = pair.Key;
                narrowest = narrow;
            }
        }

        return found;
    }

    /// <summary>
    /// Where <paramref name="player"/> stands to play the timeline toward <paramref name="target"/>, coming from <paramref name="from"/>;
    /// false when its character is not known yet, its setup has no such timeline, the timeline has no stance or the target is gone.
    /// </summary>
    public bool TryStance(Entity player, string timeline, Entity target, Vector3 from, out Stance stance)
    {
        stance = default;
        AnimatedCharacter? character = _find(player);
        Timeline? found;
        if (character is null || !character.Setup.Graph.Timelines.TryGetValue(timeline, out found))
        {
            return false;
        }

        TimelineStance? wanted = found.Stance;
        if (wanted is null || !_entities.IsAlive(target))
        {
            return false;
        }

        int binding = found.FindBinding(wanted.At.Binding);
        Entity at = Resolve(found.Bindings[binding], player, target);
        return TrySolve(character, wanted, at, from, out stance);
    }

    /// <summary>Adds a finder of places, asked before the finders added earlier and before the timelines look for a place themselves.</summary>
    public void AddFinder(PlaceFinder finder)
    {
        _finders.Add(finder);
    }

    /// <summary>Takes the finder away; false when it was not added.</summary>
    public bool RemoveFinder(PlaceFinder finder)
    {
        return _finders.Remove(finder);
    }

    /// <summary>
    /// Where the place of the name is on the entity: where it stands (no name), else the place the newest finder that finds it gives,
    /// else its reach point facing it (<c>Reach</c>), a joint of its posed character, or a named place of its reach row; false when it
    /// has none of the name.
    /// </summary>
    public bool TryPlace(Entity entity, string name, out AnimationTarget place)
    {
        return TryPlace(entity, name, Entity.None, null, out place);
    }

    /// <summary>
    /// Where the place of the name is on the entity for <paramref name="user"/> playing <paramref name="timeline"/>: as the other
    /// overload finds it, but <c>Reach</c> at the height that suits the user's stance and turned into the face from the user's side,
    /// and <c>Stand</c> where the stance stands the user; false when it has none of the name.
    /// </summary>
    internal bool TryPlace(Entity entity, string name, Entity user, Timeline? timeline, out AnimationTarget place)
    {
        place = default;
        if (!_entities.IsAlive(entity) || !_transforms.Has(entity))
        {
            return false;
        }

        if (name.Length == 0)
        {
            return TryOrigin(entity, out place);
        }

        if (_finders.Count > 0)
        {
            PlaceAsk ask = new PlaceAsk(entity, name, user, timeline);
            for (int index = _finders.Count - 1; index >= 0; index--)
            {
                if (_finders[index].TryFind(in ask, out place))
                {
                    return true;
                }
            }

            place = default;
        }

        if (name == TimelinePlace.Reach)
        {
            TimelineStance? stance = null;
            if (timeline is not null)
            {
                stance = timeline.Stance;
            }

            place = Reach(entity, user, stance);
            return true;
        }

        if (name == TimelinePlace.Stand)
        {
            return TryStand(entity, user, timeline, out place);
        }

        if (TryJoint(entity, name, out place))
        {
            return true;
        }

        Vector3 position;
        Quaternion rotation;
        if (_reaches.TryGetPlace(entity, name, out position, out rotation))
        {
            place = new AnimationTarget(position, rotation, true, 1);
            return true;
        }

        return false;
    }

    private void Start()
    {
        _starting.Clear();
        _starting.AddRange(_requests);
        _requests.Clear();
        for (int i = 0; i < _starting.Count; i++)
        {
            TimelineRequest request = _starting[i];
            if (!_entities.IsAlive(request.Player))
            {
                Refuse(request);
                continue;
            }

            AnimatedCharacter? character = _find(request.Player);
            if (character is null)
            {
                _requests.Add(request);
                continue;
            }

            Timeline? timeline;
            if (!character.Setup.Graph.Timelines.TryGetValue(request.Timeline, out timeline))
            {
                _log.Write(LogLevel.Warning, "The setup " + character.SetupPath + " has no timeline " + request.Timeline + ".");
                Refuse(request);
                continue;
            }

            TimelinePlay? playing = Find(request.Player);
            if (playing is not null)
            {
                if (!playing.CanBeCut && !request.Restored)
                {
                    Refuse(request);
                    continue;
                }

                End(playing, true);
            }

            Entity[] entities = Bind(timeline, request);
            TimelinePlay play = new TimelinePlay(timeline, entities, request.Time);
            play.Restored = request.Restored;
            play.Started = request.Restored;
            play.PastCut = request.Restored && HasPassed(timeline, timeline.File.CutUntil, request.Time);
            play.Used = request.Restored && HasPassed(timeline, Timeline.UseEvent, request.Time);
            FindPlaces(play);
            _plays.Add(play);
        }
    }

    /// <summary>Forgets the timelines asked for on the character that haven't started, telling whoever waits for them.</summary>
    private void Drop(Entity player)
    {
        for (int i = _requests.Count - 1; i >= 0; i--)
        {
            TimelineRequest request = _requests[i];
            if (request.Player == player)
            {
                _requests.RemoveAt(i);
                Refuse(request);
            }
        }
    }

    /// <summary>Keeps that the timeline asked for won't play, for whoever asks how it stands.</summary>
    private void Refuse(TimelineRequest request)
    {
        _outcomes[request.Player] = new Outcome(request.Timeline, TimelineStatusType.Refused);
    }

    /// <summary>Whether an event of the name comes at or before <paramref name="time"/>; false for no name.</summary>
    private static bool HasPassed(Timeline timeline, string name, float time)
    {
        if (name.Length == 0)
        {
            return false;
        }

        for (int track = 0; track < timeline.Tracks.Count; track++)
        {
            TimelineEvent[] events = timeline.Tracks[track].Events;
            for (int i = 0; i < events.Length; i++)
            {
                if (events[i].Name == name && events[i].Time <= time)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The entities of the timeline's bindings: those a save gives, else the player, the target or the loaded entity of the id.</summary>
    private Entity[] Bind(Timeline timeline, TimelineRequest request)
    {
        Entity[] entities = new Entity[timeline.Bindings.Count];
        for (int i = 0; i < entities.Length; i++)
        {
            TimelineBinding binding = timeline.Bindings[i];
            Entity given;
            if (request.Given is not null && request.Given.TryGetValue(binding.Name, out given))
            {
                entities[i] = given;
            }
            else
            {
                entities[i] = Resolve(binding, request.Player, request.Target);
            }
        }

        return entities;
    }

    private Entity Resolve(TimelineBinding binding, Entity player, Entity target)
    {
        switch (binding.Source)
        {
            case TimelineBindingSource.Player:
                return player;
            case TimelineBindingSource.Target:
                return target;
            default:
                return FindNamed(binding.Entity);
        }
    }

    /// <summary>
    /// Checks once, as the play starts, that each clip's place is a joint or a named place of its binding; one that is neither
    /// falls back to the binding's reach point, which is logged once.
    /// </summary>
    private void FindPlaces(TimelinePlay play)
    {
        Timeline timeline = play.Timeline;
        for (int track = 0; track < timeline.Tracks.Count; track++)
        {
            TimelineTrack found = timeline.Tracks[track];
            for (int clip = 0; clip < found.Clips.Length; clip++)
            {
                int binding = found.Places[clip];
                TimelinePlace? wanted = PlaceOf(found.Clips[clip]);
                if (wanted is null || binding < 0 || IsRole(wanted.Place))
                {
                    continue;
                }

                Entity entity = play.Entities[binding];
                if (!_entities.IsAlive(entity) || IsJoint(entity, wanted.Place) || HasReachPlace(entity, wanted.Place))
                {
                    continue;
                }

                play.FellBack ??= MakeFellBack(timeline);
                play.FellBack[track][clip] = true;
                string key = timeline.Name + "|" + wanted.Binding + "|" + wanted.Place;
                if (_fellBack.Add(key))
                {
                    _log.Write(LogLevel.Warning, "The timeline " + timeline.Name + " reaches for " + wanted.Place + " on " + wanted.Binding + ", which has none; it reaches for its reach point.");
                }
            }
        }
    }

    private static bool[][] MakeFellBack(Timeline timeline)
    {
        bool[][] fellBack = new bool[timeline.Tracks.Count][];
        for (int track = 0; track < fellBack.Length; track++)
        {
            fellBack[track] = new bool[timeline.Tracks[track].Clips.Length];
        }

        return fellBack;
    }

    private bool HasReachPlace(Entity entity, string name)
    {
        ReadOnlySpan<ReachPlace> places = _reaches.GetPlaces(entity);
        for (int i = 0; i < places.Length; i++)
        {
            if (string.Equals(places[i].Name, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static TimelinePlace? PlaceOf(TimelineClip clip)
    {
        WarpClip? warp = clip as WarpClip;
        if (warp is not null)
        {
            return warp.Target;
        }

        LookClip? look = clip as LookClip;
        if (look is not null)
        {
            return look.Target;
        }

        ReachClip? reach = clip as ReachClip;
        if (reach is not null)
        {
            return reach.Target;
        }

        return null;
    }

    /// <summary>Whether the place is found without a joint or named place of its own: a role of the thing, or a name a finder knows.</summary>
    private bool IsRole(string place)
    {
        if (place.Length == 0 || place == TimelinePlace.Reach || place == TimelinePlace.Stand)
        {
            return true;
        }

        for (int index = 0; index < _finders.Count; index++)
        {
            if (_finders[index].Knows(place))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the place names a joint of the entity's character.</summary>
    private bool IsJoint(Entity entity, string place)
    {
        AnimatedCharacter? character = _find(entity);
        return character is not null && character.Setup.Binding.Skeleton.Find(place) >= 0;
    }

    private void StepPlay(TimelinePlay play, float seconds)
    {
        Timeline timeline = play.Timeline;
        float from = play.Time;
        bool first = !play.Started;
        play.Started = true;
        play.Time = MathF.Min(from + seconds, timeline.Length);
        float now = play.Time;
        for (int index = 0; index < timeline.Tracks.Count; index++)
        {
            TimelineTrack track = timeline.Tracks[index];
            Entity entity = play.Entities[track.Binding];
            if (!_entities.IsAlive(entity))
            {
                continue;
            }

            AnimatedCharacter? character = _find(entity);
            switch (track.Lane.Kind)
            {
                case TimelineLaneKind.Play:
                    StepScope(play, index, character);
                    break;
                case TimelineLaneKind.Attach:
                    Attach(play, track, entity, now);
                    break;
                case TimelineLaneKind.Sound:
                    Sound(track, entity, from, now, first);
                    break;
                case TimelineLaneKind.Events:
                    break;
                default:
                    Cue(play, index, character);
                    break;
            }

            Pass(play, track, entity, from, now, first);
        }

        play.Restored = false;
        if (!timeline.Motion.IsNone)
        {
            AnimatedCharacter? player = _find(play.Player);
            if (player is not null)
            {
                TimelineCue cue = Take(player);
                cue.Tags.Add(timeline.Motion);
            }
        }

        if (now >= timeline.Length && timeline.File.AtEnd == TimelineEnd.Return)
        {
            End(play, false);
        }
    }

    /// <summary>
    /// Plays the lane's clip that has started into its scope when it changed, and gives the scope back as the last clip blends out
    /// of a timeline that returns; a restored timeline keeps a clip a load left playing there.
    /// </summary>
    private static void StepScope(TimelinePlay play, int index, AnimatedCharacter? character)
    {
        TimelineTrack track = play.Timeline.Tracks[index];
        if (character is null || play.Returned[index] || track.Clips.Length == 0)
        {
            return;
        }

        string scope = track.Lane.Scope;
        if (!HasScope(character, scope))
        {
            return;
        }

        float now = play.Time;
        int target = -1;
        for (int clip = 0; clip < track.Clips.Length; clip++)
        {
            if (track.Clips[clip].Start <= now)
            {
                target = clip;
            }
        }

        if (target >= 0 && target != play.Current[index])
        {
            PlayClip clip = (PlayClip)track.Clips[target];
            if (play.Restored && character.IsPlaying(scope, clip.Plays))
            {
                character.KeepHeld(scope, clip.Plays, play);
            }
            else
            {
                character.PlayHeld(scope, clip.Plays, play, clip.BlendIn, clip.Curve);
            }

            play.Current[index] = target;
        }

        int last = track.Clips.Length - 1;
        TimelineClip ending = track.Clips[last];
        bool returns = play.Timeline.File.AtEnd == TimelineEnd.Return;
        if (returns && play.Current[index] == last && now >= ending.End - ending.BlendOut)
        {
            character.Release(scope, play, ending.BlendOut);
            play.Returned[index] = true;
        }
    }

    private static bool HasScope(AnimatedCharacter character, string scope)
    {
        IReadOnlyList<string> scopes = character.Setup.Graph.Scopes;
        for (int i = 0; i < scopes.Count; i++)
        {
            if (string.Equals(scopes[i], scope, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gives the lane's character the places of its warps, looks and reaches that are on now, as much as each counts.</summary>
    private void Cue(TimelinePlay play, int index, AnimatedCharacter? character)
    {
        TimelineTrack track = play.Timeline.Tracks[index];
        if (character is null)
        {
            return;
        }

        float now = play.Time;
        for (int clip = 0; clip < track.Clips.Length; clip++)
        {
            TimelineClip timed = track.Clips[clip];
            float weight = timed.WeightAt(now);
            AnimationTarget place;
            if (weight <= 0 || !TryPlace(play, index, clip, out place))
            {
                continue;
            }

            TimelineCue cue = Take(character);
            WarpClip? warp = timed as WarpClip;
            if (warp is not null)
            {
                string name = play.Timeline.Tracks[index].WarpNames[clip];
                cue.WarpTargets[name] = place;
                OpenWarp open = new OpenWarp(warp.Joint, name, timed.End - now, timed.Length, JointTransform.Identity, warp.Channels);
                cue.Warps.Add(open);
                continue;
            }

            if (timed is LookClip)
            {
                cue.Targets[AnimationTargets.Look] = new AnimationTarget(place.Position, place.Rotation, place.HasRotation, weight);
                continue;
            }

            ReachClip? reach = timed as ReachClip;
            if (reach is not null)
            {
                cue.Targets[reach.Limb] = new AnimationTarget(place.Position, place.Rotation, reach.Turn, weight);
            }
        }
    }

    private void Attach(TimelinePlay play, TimelineTrack track, Entity carrier, float now)
    {
        for (int clip = 0; clip < track.Clips.Length; clip++)
        {
            TimelineClip timed = track.Clips[clip];
            AttachClip? attach = timed as AttachClip;
            if (attach is null || now < timed.Start || now >= timed.End)
            {
                continue;
            }

            Entity item = play.Entities[track.Items[clip]];
            if (_entities.IsAlive(item))
            {
                Attachments.Add(new TimelineAttachment(item, carrier, attach.Socket, attach.Offset, attach.Rotation));
            }
        }
    }

    private void Sound(TimelineTrack track, Entity entity, float from, float now, bool first)
    {
        for (int i = 0; i < track.Clips.Length; i++)
        {
            SoundClip? sound = track.Clips[i] as SoundClip;
            if (sound is not null && IsPassed(sound.Start, from, now, first) && sound.Sound.Length > 0)
            {
                SoundList.Add(new AnimationSound(entity, sound.Sound, MathF.Max(0, sound.Start - from)));
            }
        }
    }

    private void Pass(TimelinePlay play, TimelineTrack track, Entity entity, float from, float now, bool first)
    {
        string cutUntil = play.Timeline.File.CutUntil;
        for (int i = 0; i < track.Events.Length; i++)
        {
            TimelineEvent moment = track.Events[i];
            if (!IsPassed(moment.Time, from, now, first))
            {
                continue;
            }

            if (cutUntil.Length > 0 && moment.Name == cutUntil)
            {
                play.PastCut = true;
            }

            if (moment.Name == Timeline.UseEvent && !play.Used)
            {
                play.Used = true;
                int bound = play.Timeline.Target;
                Entity target = Entity.None;
                if (bound >= 0)
                {
                    target = play.Entities[bound];
                }

                UsedList.Add(new TimelineUsedEvent(play.Player, target, play.Timeline.Name));
            }

            AnimationEvent sent = new AnimationEvent(entity, moment.Name, play.Timeline.Name, MathF.Max(0, moment.Time - from));
            Passed.Add(new PassedTimelineEvent(sent, play.Player, moment));
        }
    }

    /// <summary>Whether a moment at <paramref name="time"/> falls in the step from <paramref name="from"/> to <paramref name="now"/>, the first step taking its start in.</summary>
    private static bool IsPassed(float time, float from, float now, bool first)
    {
        if (first)
        {
            return time >= from && time <= now;
        }

        return time > from && time <= now;
    }

    private void End(TimelinePlay play, bool cut)
    {
        Timeline timeline = play.Timeline;
        for (int index = 0; index < timeline.Tracks.Count; index++)
        {
            TimelineTrack track = timeline.Tracks[index];
            int current = play.Current[index];
            if (track.Lane.Kind != TimelineLaneKind.Play || current < 0 || play.Returned[index])
            {
                continue;
            }

            Entity entity = play.Entities[track.Binding];
            AnimatedCharacter? character = _find(entity);
            if (character is not null)
            {
                float fade = 0;
                if (cut)
                {
                    fade = track.Clips[current].BlendOut;
                }

                character.Release(track.Lane.Scope, play, fade);
            }

            play.Returned[index] = true;
        }

        play.IsDone = true;
        _plays.Remove(play);
        EndedList.Add(new TimelineEndedEvent(play.Player, timeline.Name, cut));
        TimelineStatusType status = TimelineStatusType.Ended;
        if (cut)
        {
            status = TimelineStatusType.Cut;
        }

        _outcomes[play.Player] = new Outcome(timeline.Name, status);
    }

    private TimelineCue Take(AnimatedCharacter character)
    {
        TimelineCue cue = character.Cue;
        if (cue.Frame != _frame)
        {
            cue.Frame = _frame;
            _cued.Add(character);
        }

        return cue;
    }

    /// <summary>
    /// Where a clip's place is in the world now, for the character of its lane: its binding's reach point when its place named
    /// nothing the binding has, else the place of its binding; false when there is none.
    /// </summary>
    private bool TryPlace(TimelinePlay play, int track, int clip, out AnimationTarget place)
    {
        place = default;
        TimelineTrack found = play.Timeline.Tracks[track];
        int binding = found.Places[clip];
        TimelinePlace? wanted = PlaceOf(found.Clips[clip]);
        if (wanted is null || binding < 0)
        {
            return false;
        }

        Entity entity = play.Entities[binding];
        Entity user = play.Entities[found.Binding];
        if (play.FellBack is not null && play.FellBack[track][clip])
        {
            return TryPlace(entity, TimelinePlace.Reach, user, play.Timeline, out place);
        }

        return TryPlace(entity, wanted.Place, user, play.Timeline, out place);
    }

    private bool TryOrigin(Entity entity, out AnimationTarget place)
    {
        place = default;
        if (!_entities.IsAlive(entity) || !_transforms.Has(entity))
        {
            return false;
        }

        Vector3 position = _transforms.GetWorldPosition(entity);
        Quaternion rotation = _transforms.GetWorldRotation(entity);
        place = new AnimationTarget(position, rotation, true, 1);
        return true;
    }

    /// <summary>
    /// The entity's reach point, at the height that suits the user's stance (when it reaches with a limb), turned into its face from
    /// the user's side; without a face, turned the way the user looks at it, or toward the entity's middle.
    /// </summary>
    private AnimationTarget Reach(Entity entity, Entity user, TimelineStance? stance)
    {
        Vector3 origin = _transforms.GetWorldPosition(entity);
        Quaternion turned = _transforms.GetWorldRotation(entity);
        Vector3 point = _reaches.GetPoint(entity);
        StanceTarget target = _reaches.GetStanceTarget(entity, point);
        bool used = _entities.IsAlive(user) && _transforms.Has(user);
        Vector3 at = Vector3.Zero;
        if (used)
        {
            at = _transforms.GetWorldPosition(user);
        }

        AnimatedCharacter? character = null;
        if (used)
        {
            character = _find(user);
        }

        if (used && stance is not null && character is not null)
        {
            float scale = _transforms.GetLocal(user).Scale.Y;
            StanceBody body = MeasureBody(character, stance.Limb, scale);
            point = StanceSolver.FitHeight(in body, in target, at.Y);
        }

        Vector3 face = target.Face;
        Vector3 into;
        if (face.LengthSquared() > 1e-8f)
        {
            face = Vector3.Normalize(face);
            into = -face;
            if (used && target.TwoSided && Vector3.Dot(at - point, face) < 0)
            {
                into = face;
            }
        }
        else if (used)
        {
            into = point - at;
        }
        else
        {
            into = origin - point;
        }

        Quaternion rotation = Yaw(into, turned);
        return new AnimationTarget(point, rotation, true, 1);
    }

    /// <summary>Where the user stands to use the entity, by the stance of its timeline, from where it stands now.</summary>
    private bool TryStand(Entity entity, Entity user, Timeline? timeline, out AnimationTarget place)
    {
        place = default;
        if (timeline is null || timeline.Stance is null || !_transforms.Has(user))
        {
            return false;
        }

        AnimatedCharacter? character = _find(user);
        if (character is null)
        {
            return false;
        }

        Vector3 from = _transforms.GetWorldPosition(user);
        Stance stance;
        if (!TrySolve(character, timeline.Stance, entity, from, out stance))
        {
            return false;
        }

        place = new AnimationTarget(stance.Position, stance.Rotation, true, 1);
        return true;
    }

    /// <summary>The character's stance before the place the stance names on <paramref name="at"/>, coming from <paramref name="from"/>.</summary>
    private bool TrySolve(AnimatedCharacter character, TimelineStance wanted, Entity at, Vector3 from, out Stance stance)
    {
        stance = default;
        string name = wanted.At.Place;
        if (name == TimelinePlace.Stand)
        {
            name = TimelinePlace.Reach;
        }

        AnimationTarget place;
        if (!TryPlace(at, name, out place) && !TryPlace(at, TimelinePlace.Reach, out place))
        {
            return false;
        }

        Entity entity = character.Entity;
        Quaternion facing = _transforms.GetWorldRotation(entity);
        float scale = _transforms.GetLocal(entity).Scale.Y;
        StanceBody body = MeasureBody(character, wanted.Limb, scale);
        StanceTarget target = _reaches.GetStanceTarget(at, place.Position);
        Vector3 back = Vector3.Transform(-Vector3.UnitZ, facing);
        float distance = TimelineStance.DefaultDistance;
        if (wanted.Distance > 0)
        {
            distance = wanted.Distance;
        }

        stance = StanceSolver.Solve(in body, in target, from, back, distance);
        return true;
    }

    /// <summary>What a stance reads of the character reaching with the limb, measured once and drawn at <paramref name="scale"/>.</summary>
    private static StanceBody MeasureBody(AnimatedCharacter character, string limb, float scale)
    {
        StanceBody body;
        if (!character.StanceBodies.TryGetValue(limb, out body))
        {
            Skeleton skeleton = character.Setup.Graph.Body.Skeleton;
            body = StanceBody.Measure(character.Instance.Rig, skeleton, limb, 1);
            character.StanceBodies[limb] = body;
        }

        return body.Scaled(MathF.Abs(scale));
    }

    /// <summary>Where a joint of the entity's posed character is in the world, as it was last posed.</summary>
    private bool TryJoint(Entity entity, string joint, out AnimationTarget place)
    {
        place = default;
        AnimatedCharacter? character = _find(entity);
        if (character is null)
        {
            return false;
        }

        int index = character.Setup.Binding.Skeleton.Find(joint);
        if (index < 0)
        {
            return false;
        }

        Vector3 position = _transforms.GetWorldPosition(entity);
        Quaternion carrier = _transforms.GetWorldRotation(entity);
        Vector3 scale = _transforms.GetLocal(entity).Scale;
        JointTransform posed = character.Model[index];
        Vector3 scaled = posed.Translation * scale;
        Vector3 turned = Vector3.Transform(scaled, carrier);
        Quaternion rotation = Quaternion.Normalize(carrier * posed.Rotation);
        place = new AnimationTarget(position + turned, rotation, true, 1);
        return true;
    }

    /// <summary>The turn about the up axis that faces the flat way <paramref name="way"/>; <paramref name="otherwise"/> when it has none.</summary>
    private static Quaternion Yaw(Vector3 way, Quaternion otherwise)
    {
        way.Y = 0;
        if (way.LengthSquared() < 1e-8f)
        {
            return otherwise;
        }

        float yaw = MathF.Atan2(way.X, way.Z);
        return Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
    }

    /// <summary>How many names deep the tag is: <c>Interactable.Door</c> is 2.</summary>
    private int CountDepth(Tag tag)
    {
        int depth = 0;
        Tag at = tag;
        while (!at.IsNone)
        {
            depth++;
            at = _tags.GetParent(at);
        }

        return depth;
    }

    private readonly struct Outcome
    {
        public readonly string Timeline;
        public readonly TimelineStatusType Status;

        public Outcome(string timeline, TimelineStatusType status)
        {
            Timeline = timeline;
            Status = status;
        }
    }
}
