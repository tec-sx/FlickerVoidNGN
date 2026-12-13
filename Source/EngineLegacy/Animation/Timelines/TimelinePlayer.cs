using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Playables;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Events;
using FlickerVoid.EngineLegacy.Runtime.Saves;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>
/// Plays the characters' timelines on the calling thread at the start of each frame, before the characters take what they are
/// asked: starts those asked for once their player is known, steps each on, plays its lanes' clips into the bound characters'
/// scopes (which their machines and animators leave alone until they are given back), cues their procedural nodes with the
/// places of its warps, looks and reaches, and gathers the events, sounds and attachments the frame's end sends and places.
/// A character plays one timeline at a time; a new one cuts the old where it can be cut.
/// </summary>
internal sealed class TimelinePlayer(World world, Func<Entity, Character?> find)
{
    private static readonly QueryDescription Named = new QueryDescription().WithAll<EntityName>();
    private static readonly QueryDescription Saved = new QueryDescription().WithAll<Saveable>();
    private static readonly QueryDescription Children = new QueryDescription().WithAll<EntityName, Transform>().WithAny<EntityParent, NestedUnder>();

    private readonly List<TimelinePlay> _plays = [];
    private readonly List<TimelineRequest> _requests = [];
    private readonly List<GraphCharacter> _cued = [];
    private readonly List<(object Owner, TimelinePlay Play, Action Done)> _waits = [];
    private readonly Dictionary<(Entity Entity, string Place), Entity> _children = [];
    private readonly HashSet<(string Timeline, string Binding, string Place)> _fellBack = [];
    private int _frame;

    public EventBus? Events { get; init; }

    public ILogger? Logger { get; init; }

    /// <summary>The events passed this frame, in order.</summary>
    public List<PassedTimelineEvent> Passed { get; } = [];

    public List<AnimationSound> Sounds { get; } = [];

    /// <summary>The <c>Use</c> events passed this frame.</summary>
    public List<TimelineUsedEvent> Used { get; } = [];

    public List<TimelineAttachment> Attachments { get; } = [];

    public IReadOnlyList<TimelinePlay> Plays => _plays;

    public void Request(TimelineRequest request) => _requests.Add(request);

    /// <summary>The timeline the character plays now, or null.</summary>
    public TimelinePlay? Find(Entity player)
    {
        foreach (TimelinePlay play in _plays)
        {
            if (play.Player == player)
            {
                return play;
            }
        }

        return null;
    }

    /// <summary>Cuts short what the character plays, giving its scopes back as its clips blend out; false when it can't be cut or plays nothing.</summary>
    public bool Cut(Entity player)
    {
        Drop(player);
        if (Find(player) is not { } play || !play.CanBeCut)
        {
            return false;
        }

        End(play, cut: true);
        return true;
    }

    /// <summary>Ends what the character plays, whether or not it can be cut, as a held timeline ends.</summary>
    public void Stop(Entity player)
    {
        Drop(player);
        if (Find(player) is { } play)
        {
            End(play, cut: true);
        }
    }

    /// <summary>
    /// Has <paramref name="wait"/> told once the timeline of the name the character plays, or was asked to play, ends; at once
    /// when it neither plays nor was asked to play it.
    /// </summary>
    public void WhenEnded(Entity player, string timeline, TimelineWait wait)
    {
        for (int index = _requests.Count - 1; index >= 0; index--)
        {
            TimelineRequest request = _requests[index];
            if (request.Player == player && request.Timeline == timeline && request.Wait is null)
            {
                _requests[index] = request with { Wait = wait };
                return;
            }
        }

        if (Find(player) is { } play && play.Timeline.Name == timeline)
        {
            _waits.Add((wait.Owner, play, wait.Done));
            return;
        }

        wait.Done();
    }

    /// <summary>Takes back what was asked to play the timeline on the character and has not started yet, telling no one.</summary>
    public void Withdraw(Entity player, string timeline) => _requests.RemoveAll(request => request.Player == player && request.Timeline == timeline);

    public void CancelWaits(object owner)
    {
        _waits.RemoveAll(wait => Equals(wait.Owner, owner));
        for (int index = 0; index < _requests.Count; index++)
        {
            TimelineRequest request = _requests[index];
            if (request.Wait is { } wait && Equals(wait.Owner, owner))
            {
                _requests[index] = request with { Wait = null };
            }
        }
    }

    /// <summary>Starts the timelines asked for whose players are known, then steps every timeline on by <paramref name="seconds"/>.</summary>
    public void Step(float seconds)
    {
        _frame++;
        Passed.Clear();
        Used.Clear();
        Sounds.Clear();
        Attachments.Clear();
        foreach (GraphCharacter character in _cued)
        {
            character.Cue.Clear();
        }

        _cued.Clear();
        Start();
        TimelinePlay[] plays = [.. _plays];
        foreach (TimelinePlay play in plays)
        {
            StepPlay(play, seconds);
        }
    }

    /// <summary>The timeline the character plays, as a save keeps it, its bindings by their entities' save ids or names.</summary>
    public SavedTimeline? Save(Entity player)
    {
        if (Find(player) is not { } play)
        {
            return null;
        }

        SavedTimeline saved = new() { Timeline = play.Timeline.Name, Time = play.Time };
        IReadOnlyList<TimelineBinding> bindings = play.Timeline.Bindings;
        for (int index = 0; index < bindings.Count; index++)
        {
            Entity entity = play.Entities[index];
            if (index == play.Timeline.Player || !world.IsAlive(entity))
            {
                continue;
            }

            string id = "";
            if (world.TryGet(entity, out Saveable saveable))
            {
                id = saveable.Id;
            }
            else if (world.TryGet(entity, out EntityName name))
            {
                id = name.Value;
            }

            if (id.Length > 0)
            {
                saved.Bindings[bindings[index].Name] = id;
            }
        }

        return saved;
    }

    /// <summary>Plays the saved timeline on from where it was, its bound entities found by their save ids or names.</summary>
    public void Restore(Entity player, SavedTimeline saved)
    {
        Dictionary<string, Entity> given = new(StringComparer.Ordinal);
        foreach ((string binding, string id) in saved.Bindings)
        {
            Entity entity = FindSaved(id);
            if (entity != Entity.Null)
            {
                given[binding] = entity;
            }
        }

        Stop(player);
        _requests.Add(new TimelineRequest(player, saved.Timeline, Entity.Null, given, saved.Time, Restored: true));
    }

    private void Start()
    {
        TimelineRequest[] requests = [.. _requests];
        _requests.Clear();
        foreach (TimelineRequest request in requests)
        {
            if (!world.IsAlive(request.Player))
            {
                Refuse(request);
                continue;
            }

            if (find(request.Player) is not GraphCharacter character)
            {
                _requests.Add(request);
                continue;
            }

            if (!character.Setup.Graph.Timelines.TryGetValue(request.Timeline, out Timeline? timeline))
            {
                Logger?.LogWarning("The setup {Setup} has no timeline {Timeline}.", character.SetupPath, request.Timeline);
                Refuse(request);
                continue;
            }

            if (Find(request.Player) is { } playing)
            {
                if (!playing.CanBeCut && !request.Restored)
                {
                    Refuse(request);
                    continue;
                }

                End(playing, cut: true);
            }

            Entity[] entities = Bind(timeline, request);
            TimelinePlay play = new(timeline, entities, request.Time) { Restored = request.Restored, Started = request.Restored };
            play.PastCut = request.Restored && HasPassed(timeline, timeline.File.CutUntil, request.Time);
            play.Used = request.Restored && HasPassed(timeline, Timeline.UseEvent, request.Time);
            FindPlaces(play);
            _plays.Add(play);
            if (request.Wait is { } wait)
            {
                _waits.Add((wait.Owner, play, wait.Done));
            }
        }
    }

    /// <summary>Forgets the timelines asked for on the character that haven't started, telling whoever waits for them.</summary>
    private void Drop(Entity player)
    {
        TimelineRequest[] dropped = [.. _requests.Where(request => request.Player == player)];
        _requests.RemoveAll(request => request.Player == player);
        foreach (TimelineRequest request in dropped)
        {
            Refuse(request);
        }
    }

    /// <summary>Tells whoever waits for a timeline asked for that it won't play.</summary>
    private static void Refuse(TimelineRequest request) => request.Wait?.Done();

    /// <summary>Whether an event of the name comes at or before <paramref name="time"/>; false for no name.</summary>
    private static bool HasPassed(Timeline timeline, string name, float time)
    {
        if (name.Length == 0)
        {
            return false;
        }

        foreach (TimelineTrack track in timeline.Tracks)
        {
            foreach (TimelineEvent moment in track.Events)
            {
                if (moment.Name == name && moment.Time <= time)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The entities of the timeline's bindings: those a save gives, else the player, the target or the scene's of the name.</summary>
    private Entity[] Bind(Timeline timeline, TimelineRequest request)
    {
        Entity[] entities = new Entity[timeline.Bindings.Count];
        for (int index = 0; index < entities.Length; index++)
        {
            TimelineBinding binding = timeline.Bindings[index];
            if (request.Given is not null && request.Given.TryGetValue(binding.Name, out Entity given))
            {
                entities[index] = given;
            }
            else
            {
                entities[index] = Resolve(binding, request.Player, request.Target);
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
                string name = binding.Entity.Length > 0 ? binding.Entity : binding.Name;
                return FindNamed(name);
        }
    }

    /// <summary>
    /// Finds once, as the play starts, the entity each clip's place names nested under its binding; a place its binding has neither
    /// as a joint nor nested under it falls back to its use point, which is logged once.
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
                if (PlaceOf(found.Clips[clip]) is not { } wanted || binding < 0 || IsRole(wanted.Place))
                {
                    continue;
                }

                Entity entity = play.Entities[binding];
                if (!world.IsAlive(entity) || IsJoint(entity, wanted.Place))
                {
                    continue;
                }

                Entity child = FindChild(entity, wanted.Place);
                if (child != Entity.Null)
                {
                    play.Nested[track][clip] = child;
                    continue;
                }

                play.FellBack[track][clip] = true;
                if (_fellBack.Add((timeline.Name, wanted.Binding, wanted.Place)))
                {
                    Logger?.LogWarning("The timeline {Timeline} reaches for {Place} on {Binding}, which has none; it reaches for its use point.", timeline.Name, wanted.Place, wanted.Binding);
                }
            }
        }
    }

    private static TimelinePlace? PlaceOf(TimelineClip clip) => clip switch
    {
        WarpClip warp => warp.Target,
        LookClip look => look.Target,
        ReachClip reach => reach.Target,
        _ => null,
    };

    private static bool IsRole(string place) => place.Length == 0 || place == TimelinePlace.Reach || place == TimelinePlace.Stand;

    /// <summary>Whether the place names a joint of the entity's character, or the entity is a character not posed yet, whose joints are found as it plays.</summary>
    private bool IsJoint(Entity entity, string place)
    {
        if (find(entity) is { } character)
        {
            return character.Binding.Skeleton.Find(place) >= 0;
        }

        return world.Has<Animator>(entity);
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
            if (!world.IsAlive(entity))
            {
                continue;
            }

            GraphCharacter? character = find(entity) as GraphCharacter;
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
        if (timeline.Motion.IsValid && find(play.Player) is GraphCharacter player)
        {
            TimelineCue cue = Take(player);
            cue.Tags.Add(timeline.Motion);
        }

        if (now >= timeline.Length && timeline.File.AtEnd == TimelineEnd.Return)
        {
            End(play, cut: false);
        }
    }

    /// <summary>
    /// Plays the lane's clip that has started into its scope when it changed, and gives the scope back as the last clip blends out
    /// of a timeline that returns; a restored timeline keeps a clip a load left playing there.
    /// </summary>
    private static void StepScope(TimelinePlay play, int index, GraphCharacter? character)
    {
        TimelineTrack track = play.Timeline.Tracks[index];
        if (character is null || play.Returned[index] || track.Clips.Length == 0)
        {
            return;
        }

        string scope = track.Lane.Scope;
        if (!character.Setup.Graph.Scopes.Contains(scope))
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

    /// <summary>Gives the lane's character the places of its warps, looks and reaches that are on now, as much as each counts.</summary>
    private void Cue(TimelinePlay play, int index, GraphCharacter? character)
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
            if (weight <= 0 || !TryPlace(play, index, clip, out AnimationTarget place))
            {
                continue;
            }

            AnimationTarget weighted = place with { Weight = weight };
            TimelineCue cue = Take(character);
            switch (timed)
            {
                case WarpClip warp:
                    string name = play.TargetNames[index][clip];
                    cue.WarpTargets[name] = place;
                    OpenWarp open = new(warp.Joint, name, timed.End - now, timed.Length, JointTransform.Identity, warp.Channels);
                    cue.Warps.Add(open);
                    break;
                case LookClip:
                    cue.Targets[AnimationTargets.Look] = weighted;
                    break;
                case ReachClip reach:
                    cue.Targets[reach.Limb] = weighted with { HasRotation = reach.Turn };
                    break;
            }
        }
    }

    private void Attach(TimelinePlay play, TimelineTrack track, Entity carrier, float now)
    {
        for (int clip = 0; clip < track.Clips.Length; clip++)
        {
            TimelineClip timed = track.Clips[clip];
            if (timed is not AttachClip attach || now < timed.Start || now >= timed.End)
            {
                continue;
            }

            Entity item = play.Entities[track.Items[clip]];
            if (world.IsAlive(item))
            {
                Attachments.Add(new TimelineAttachment(item, carrier, attach.Socket, attach.Offset, attach.Rotation));
            }
        }
    }

    private void Sound(TimelineTrack track, Entity entity, float from, float now, bool first)
    {
        foreach (TimelineClip clip in track.Clips)
        {
            if (clip is SoundClip sound && IsPassed(clip.Start, from, now, first) && sound.Sound.Length > 0)
            {
                Sounds.Add(new AnimationSound(entity, sound.Sound, MathF.Max(0, clip.Start - from)));
            }
        }
    }

    private void Pass(TimelinePlay play, TimelineTrack track, Entity entity, float from, float now, bool first)
    {
        string cutUntil = play.Timeline.File.CutUntil;
        foreach (TimelineEvent moment in track.Events)
        {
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
                Entity target = bound < 0 ? Entity.Null : play.Entities[bound];
                Used.Add(new TimelineUsedEvent(play.Player, target, play.Timeline.Name));
            }

            AnimationEvent sent = new(entity, moment.Name, play.Timeline.Name, MathF.Max(0, moment.Time - from));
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
            if (find(entity) is GraphCharacter character)
            {
                float fade = cut ? track.Clips[current].BlendOut : 0;
                character.Release(track.Lane.Scope, play, fade);
            }

            play.Returned[index] = true;
        }

        play.IsDone = true;
        _plays.Remove(play);
        TimelineEndedEvent ended = new(play.Player, timeline.Name, cut);
        Events?.Send(in ended);
        (object Owner, TimelinePlay Play, Action Done)[] waits = [.. _waits.Where(wait => ReferenceEquals(wait.Play, play))];
        _waits.RemoveAll(wait => ReferenceEquals(wait.Play, play));
        foreach ((object _, TimelinePlay _, Action done) in waits)
        {
            done();
        }
    }

    private TimelineCue Take(GraphCharacter character)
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
    /// Where a clip's place is in the world now, for the character of its lane: the entity nested under its binding it found as
    /// it started, its use point when it found none, or a place of its binding; false when there is none.
    /// </summary>
    private bool TryPlace(TimelinePlay play, int track, int clip, out AnimationTarget place)
    {
        place = default;
        TimelineTrack found = play.Timeline.Tracks[track];
        int binding = found.Places[clip];
        if (PlaceOf(found.Clips[clip]) is not { } wanted || binding < 0)
        {
            return false;
        }

        Entity entity = play.Entities[binding];
        Entity user = play.Entities[found.Binding];
        if (play.FellBack[track][clip])
        {
            return TryPlace(entity, TimelinePlace.Reach, user, play.Timeline, out place);
        }

        Entity nested = play.Nested[track][clip];
        if (nested != Entity.Null)
        {
            return TryOrigin(nested, out place);
        }

        return TryPlace(entity, wanted.Place, user, play.Timeline, out place);
    }

    /// <summary>
    /// Where the place of the name is on the entity: where it stands (no name), its use point facing it (<c>Reach</c>), a joint of
    /// its posed character, or the entity of the name nested under it; false when it has none of the name.
    /// </summary>
    public bool TryPlace(Entity entity, string name, out AnimationTarget place) => TryPlace(entity, name, Entity.Null, null, out place);

    /// <summary>
    /// Where the place of the name is on the entity for <paramref name="user"/> playing <paramref name="timeline"/>: as the other
    /// overload finds it, but <c>Reach</c> at the height that suits the user's stance and turned into the face from the user's side,
    /// and <c>Stand</c> where the stance stands the user; false when it has none of the name.
    /// </summary>
    public bool TryPlace(Entity entity, string name, Entity user, Timeline? timeline, out AnimationTarget place)
    {
        place = default;
        if (!world.IsAlive(entity) || !world.Has<Transform>(entity))
        {
            return false;
        }

        if (name.Length == 0)
        {
            return TryOrigin(entity, out place);
        }

        if (name == TimelinePlace.Reach)
        {
            place = Reach(entity, user, timeline?.Stance);
            return true;
        }

        if (name == TimelinePlace.Stand)
        {
            return TryStand(entity, user, timeline, out place);
        }

        Transform transform = world.Get<Transform>(entity);
        if (TryJoint(entity, name, transform, out place))
        {
            return true;
        }

        Entity child = FindChild(entity, name);
        return child != Entity.Null && TryOrigin(child, out place);
    }

    /// <summary>
    /// Where <paramref name="player"/> stands to play the timeline toward <paramref name="target"/>, coming from <paramref name="from"/>;
    /// false when its character is not known yet, its setup has no such timeline, the timeline has no stance or the target is gone.
    /// </summary>
    public bool TryStance(Entity player, string timeline, Entity target, Vector3 from, out Stance stance)
    {
        stance = default;
        if (find(player) is not GraphCharacter character || !character.Setup.Graph.Timelines.TryGetValue(timeline, out Timeline? found))
        {
            return false;
        }

        if (found.Stance is not { } wanted || !world.IsAlive(target))
        {
            return false;
        }

        int binding = found.FindBinding(wanted.At.Binding);
        Entity at = Resolve(found.Bindings[binding], player, target);
        return TrySolve(character, wanted, at, from, out stance);
    }

    /// <summary>
    /// The timeline of the character's setup that uses what it is played toward and takes the kind most narrowly, or empty: one
    /// whose target binding accepts nothing in particular takes any kind, less narrowly than any it names.
    /// </summary>
    public static string FindUse(GraphCharacter character, Tag kind)
    {
        string found = "";
        int narrowest = -1;
        foreach ((string name, Timeline timeline) in character.Setup.Graph.Timelines)
        {
            if (!timeline.HasUse || timeline.Target < 0)
            {
                continue;
            }

            Tag accepts = timeline.Accepts;
            int narrow = 0;
            if (accepts.IsValid)
            {
                if (!kind.MatchesTag(accepts))
                {
                    continue;
                }

                narrow = accepts.Name.Count(static letter => letter == '.') + 1;
            }

            bool before = narrow == narrowest && string.CompareOrdinal(name, found) < 0;
            if (narrow > narrowest || before)
            {
                found = name;
                narrowest = narrow;
            }
        }

        return found;
    }

    private bool TryOrigin(Entity entity, out AnimationTarget place)
    {
        place = default;
        if (!world.IsAlive(entity) || !world.TryGet(entity, out Transform transform))
        {
            return false;
        }

        place = new AnimationTarget(transform.Position, transform.Rotation, true);
        return true;
    }

    /// <summary>
    /// The entity's use point, at the height that suits the user's stance (when it reaches with a limb), turned into its face from
    /// the user's side; without a face, turned the way the user looks at it, or toward the entity's middle.
    /// </summary>
    private AnimationTarget Reach(Entity entity, Entity user, TimelineStance? stance)
    {
        Transform transform = world.Get<Transform>(entity);
        Vector3 point = InteractionSystem.GetUsePoint(world, entity);
        StanceTarget target = StanceTarget.From(world, entity, point);
        Transform at = default;
        bool used = world.IsAlive(user) && world.TryGet(user, out at);
        if (used && stance is not null && find(user) is GraphCharacter character)
        {
            StanceBody body = MeasureBody(character, stance.Limb, at.Scale.Y);
            point = StanceSolver.FitHeight(in body, in target, at.Position.Y);
        }

        Vector3 face = target.Face;
        Vector3 into;
        if (face.LengthSquared() > 1e-8f)
        {
            face = Vector3.Normalize(face);
            into = -face;
            if (used && target.TwoSided && Vector3.Dot(at.Position - point, face) < 0)
            {
                into = face;
            }
        }
        else if (used)
        {
            into = point - at.Position;
        }
        else
        {
            into = transform.Position - point;
        }

        Quaternion rotation = Yaw(into, transform.Rotation);
        return new AnimationTarget(point, rotation, true);
    }

    /// <summary>Where the user stands to use the entity, by the stance of its timeline, from where it stands now.</summary>
    private bool TryStand(Entity entity, Entity user, Timeline? timeline, out AnimationTarget place)
    {
        place = default;
        if (timeline?.Stance is not { } wanted || find(user) is not GraphCharacter character || !world.TryGet(user, out Transform at))
        {
            return false;
        }

        if (!TrySolve(character, wanted, entity, at.Position, out Stance stance))
        {
            return false;
        }

        place = new AnimationTarget(stance.Position, stance.Rotation, true);
        return true;
    }

    /// <summary>The character's stance before the place the stance names on <paramref name="at"/>, coming from <paramref name="from"/>.</summary>
    private bool TrySolve(GraphCharacter character, TimelineStance wanted, Entity at, Vector3 from, out Stance stance)
    {
        stance = default;
        string name = wanted.At.Place;
        if (name == TimelinePlace.Stand)
        {
            name = TimelinePlace.Reach;
        }

        if (!TryPlace(at, name, out AnimationTarget place) && !TryPlace(at, TimelinePlace.Reach, out place))
        {
            return false;
        }

        Transform player = world.Get<Transform>(character.Entity);
        StanceBody body = MeasureBody(character, wanted.Limb, player.Scale.Y);
        StanceTarget target = StanceTarget.From(world, at, place.Position);
        Vector3 back = Vector3.Transform(-Vector3.UnitZ, player.Rotation);
        float distance = wanted.Distance > 0 ? wanted.Distance : TimelineStance.DefaultDistance;
        stance = StanceSolver.Solve(in body, in target, from, back, distance);
        return true;
    }

    /// <summary>What a stance reads of the character reaching with the limb, measured once and drawn at <paramref name="scale"/>.</summary>
    private static StanceBody MeasureBody(GraphCharacter character, string limb, float scale)
    {
        if (!character.StanceBodies.TryGetValue(limb, out StanceBody body))
        {
            Skeleton skeleton = character.Setup.Graph.Body.Skeleton;
            body = StanceBody.Measure(character.Instance.Rig, skeleton, limb, 1);
            character.StanceBodies[limb] = body;
        }

        return body.Scaled(MathF.Abs(scale));
    }

    /// <summary>Where a joint of the entity's posed character is in the world, as it was last posed.</summary>
    private bool TryJoint(Entity entity, string joint, in Transform carrier, out AnimationTarget place)
    {
        place = default;
        if (find(entity) is not { } character)
        {
            return false;
        }

        Skeleton skeleton = character.Binding.Skeleton;
        int index = skeleton.Find(joint);
        if (index < 0)
        {
            return false;
        }

        JointTransform posed = character.Model[index];
        Vector3 scaled = posed.Translation * carrier.Scale;
        Vector3 turned = Vector3.Transform(scaled, carrier.Rotation);
        Quaternion rotation = Quaternion.Normalize(carrier.Rotation * posed.Rotation);
        place = new AnimationTarget(carrier.Position + turned, rotation, true);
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

    /// <summary>The entity of the name that follows <paramref name="parent"/> itself, not any parent of the same name; <see cref="Entity.Null"/> for none.</summary>
    private Entity FindChild(Entity parent, string name)
    {
        if (_children.TryGetValue((parent, name), out Entity known) && IsChild(known, parent))
        {
            return known;
        }

        Entity found = Entity.Null;
        world.Query(in Children, (Entity entity, ref EntityName childName) =>
        {
            if (found == Entity.Null && childName.Value == name && IsChild(entity, parent))
            {
                found = entity;
            }
        });

        if (found != Entity.Null)
        {
            _children[(parent, name)] = found;
        }

        return found;
    }

    private bool IsChild(Entity entity, Entity parent) => world.IsAlive(entity) && TransformHierarchy.TryGetParent(world, entity, out Entity found) && found == parent;

    public Entity FindNamed(string name)
    {
        Entity found = Entity.Null;
        world.Query(in Named, (Entity entity, ref EntityName named) =>
        {
            if (found == Entity.Null && named.Value == name)
            {
                found = entity;
            }
        });

        return found;
    }

    private Entity FindSaved(string id)
    {
        Entity found = Entity.Null;
        world.Query(in Saved, (Entity entity, ref Saveable saveable) =>
        {
            if (found == Entity.Null && saveable.Id == id)
            {
                found = entity;
            }
        });

        if (found == Entity.Null)
        {
            found = FindNamed(id);
        }

        return found;
    }
}
