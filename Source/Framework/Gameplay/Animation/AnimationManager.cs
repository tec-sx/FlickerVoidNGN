using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Threads;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Time;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tasks;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Gameplay.Navigation;
using Straylight.Framework.Gameplay.Navigation.Movers;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation;

/// <summary>
/// Everything that is animated. Each frame it steps the timelines and gathers the actors on the main thread; on the Engine's
/// workers each actor takes its place and the values and targets the game gave it, steps its machines, lets its traits prepare
/// and is posed when its pose changed (one whose motions may play timelines is stepped on the main thread first); then, on the main thread again, moves the actors by their clips'
/// root motion (or hands it to their movers), lists the events they passed, applies the timelines' effects and puts what hangs
/// on their joints in place. It declares the scene kinds <c>animator</c>, <c>socket</c> and <c>reach</c>, the state tree tasks
/// <c>playTimeline</c> and <c>setParameter</c>, and the effect <c>playTimeline</c>.
/// </summary>
public sealed class AnimationManager : IDisposable
{
    /// <summary>Actors a worker poses at a time.</summary>
    private const int Batch = 16;

    public readonly AnimatorTable Animators;
    public readonly SocketTable Sockets;
    public readonly ReachTable Reaches;
    public readonly TimelinePlayer Timelines;
    public readonly AnimationLibrary Library;
    public readonly AnimationTypes Types;

    /// <summary>The game's values a setup's parameters bind to by name (<c>Motion.Speed</c> is built in), read for each actor as it is gathered.</summary>
    public readonly AnimationBindings Bindings;

    private readonly EntityManager _entities;
    private readonly TransformManager _transforms;
    private readonly TagRegistry _tags;
    private readonly TagTable _entityTags;
    private readonly FactDatabase _facts;
    private readonly MoverTable _movers;
    private readonly ThreadManager _threads;
    private readonly LogCategory _log;
    private readonly LogicSources _sources;
    private readonly List<AnimatedActor> _unclaimed = new List<AnimatedActor>();
    private readonly List<int> _unclaimedFrames = new List<int>();
    private AnimatedActor[] _gathered = new AnimatedActor[64];
    private int _gatheredCount;
    private int _madeCount;
    private int _filesRead;
    private Entity[] _posed = new Entity[64];
    private int _posedCount;
    private AnimationEvent[] _events = new AnimationEvent[64];
    private ulong[] _eventKeys = new ulong[64];
    private int _eventCount;
    private Entity[] _placeEntities = new Entity[16];
    private Vector3[] _placePositions = new Vector3[16];
    private Quaternion[] _placeRotations = new Quaternion[16];
    private int _placeCount;
    private AnimationStatistics _statistics;
    private int _frame;

    public AnimationManager(EntityManager entities, TransformManager transforms, EntityNames names, ComponentKinds kinds, BehaviourTaskTypes tasks, TagRegistry tags, TagTable entityTags, FactDatabase facts, RuleTypes rules, NavigationManager navigation, ResourceManager resources, ThreadManager threads, LogCategory log)
    {
        _entities = entities;
        _transforms = transforms;
        _tags = tags;
        _entityTags = entityTags;
        _facts = facts;
        _movers = navigation.Movers;
        _threads = threads;
        _log = log;
        Types = new AnimationTypes();
        Library = new AnimationLibrary(resources, tags, rules, Types, log);
        Bindings = new AnimationBindings();
        Animators = new AnimatorTable(transforms);
        Sockets = new SocketTable(transforms);
        Reaches = new ReachTable(transforms);
        Timelines = new TimelinePlayer(entities, transforms, names, Reaches, tags, log, Animators);
        _sources = new LogicSources(entities, facts, entityTags, Bindings, Timelines);
        kinds.Register(new AnimatorKind(Animators, Timelines));
        kinds.Register(new SocketKind(Sockets, names));
        kinds.Register(new ReachKind(Reaches));
        tasks.Register(PlayTimelineTask.Name, ReadPlayTimelineTask);
        tasks.Register(SetParameterTask.Name, ReadSetParameterTask);
        rules.RegisterEffect(PlayTimelineEffect.Name, ReadPlayTimelineEffect);
    }

    /// <summary>The actors whose pose changed in the last update, in the table's order.</summary>
    public ReadOnlySpan<Entity> Posed
    {
        get
        {
            return new ReadOnlySpan<Entity>(_posed, 0, _posedCount);
        }
    }

    /// <summary>
    /// The events the actors' clips and timelines passed in the last update, by when in the frame they were passed (the
    /// soonest first), then in the order they were passed.
    /// </summary>
    public ReadOnlySpan<AnimationEvent> Events
    {
        get
        {
            return new ReadOnlySpan<AnimationEvent>(_events, 0, _eventCount);
        }
    }

    public AnimationStatistics Statistics
    {
        get
        {
            return _statistics;
        }
    }

    /// <summary>
    /// Steps the timelines, gathers, poses on the workers and finishes, as the type's summary tells; a frame of no time (editing,
    /// paused) holds every pose but for what the game changed.
    /// </summary>
    public void Update(float seconds)
    {
        Update(seconds, seconds);
    }

    /// <summary>A frame of the game's seconds and real ones: the animators that keep real time (<see cref="AnimatorTable.SetRealTime"/>) play by the real.</summary>
    public void Update(float seconds, float unscaled)
    {
        long start = TimeManager.GetTimestamp();
        _frame++;
        _posedCount = 0;
        _eventCount = 0;
        MakeAdded();
        Timelines.Step(seconds);
        ReleaseUnclaimed();
        Gather(seconds, unscaled);
        long gathered = TimeManager.GetTimestamp();
        PoseJob job = new PoseJob(_gathered, _transforms);
        _threads.For(ref job, _gatheredCount, Batch);
        long posed = TimeManager.GetTimestamp();
        Finish();
        Timelines.EndFrame();
        long end = TimeManager.GetTimestamp();
        _statistics.Animators = Animators.Count;
        _statistics.Animated = _gatheredCount;
        _statistics.ActorsMade = _madeCount;
        _statistics.FilesRead = Library.FilesRead - _filesRead;
        _madeCount = 0;
        _filesRead = Library.FilesRead;
        _statistics.Posed = _posedCount;
        _statistics.Events = _eventCount;
        _statistics.Timelines = Timelines.Plays.Count;
        _statistics.GatherMilliseconds = TimeManager.GetMilliseconds(start, gathered);
        _statistics.PoseMilliseconds = TimeManager.GetMilliseconds(gathered, posed);
        _statistics.FinishMilliseconds = TimeManager.GetMilliseconds(posed, end);
        _statistics.UpdateMilliseconds = TimeManager.GetMilliseconds(start, end);
        Array.Clear(_gathered, 0, _gatheredCount);
    }

    /// <summary>Forgets the destroyed entities in every part: their timelines first (telling the lanes they bound), then the tables.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        Timelines.RemoveDestroyed(destroyed);
        Animators.RemoveDestroyed(destroyed);
        Sockets.RemoveDestroyed(destroyed);
        Reaches.RemoveDestroyed(destroyed);
    }

    public void Dispose()
    {
        Library.Dispose();
    }

    /// <summary>Gives back, a frame after a load, the scopes it left held for timelines that did not come back to claim them.</summary>
    private void ReleaseUnclaimed()
    {
        for (int i = _unclaimed.Count - 1; i >= 0; i--)
        {
            if (_unclaimedFrames[i] >= _frame - 1)
            {
                continue;
            }

            AnimatedActor actor = _unclaimed[i];
            if (ReferenceEquals(Animators.Find(actor.Entity), actor))
            {
                actor.ReleaseUnclaimed();
            }

            _unclaimed.RemoveAt(i);
            _unclaimedFrames.RemoveAt(i);
        }
    }

    /// <summary>The first phase, on the main thread: each active animator's actor, made when needed, with its motions, view and seconds.</summary>
    private void Gather(float seconds, float unscaled)
    {
        _gatheredCount = 0;
        int version = Library.Version;
        int count = Animators.Count;
        ReadOnlySpan<Entity> entities = Animators.Entities;
        for (int row = 0; row < count; row++)
        {
            Entity entity = entities[row];
            if (!_entities.IsActive(entity))
            {
                continue;
            }

            AnimatedActor? actor = FindOrMake(row, entity, version);
            if (actor is null)
            {
                continue;
            }

            AnimatorDescription description = Animators.GetDescriptionAt(row);
            actor.StackMotions(description.Motions, Library);
            LayBack(row, actor);
            SetView(actor, row);
            float step = seconds;
            if (Animators.IsRealTimeAt(row))
            {
                step = unscaled;
            }

            actor.Begin(description, step, _frame);
            if (actor.Logic is not null && actor.Logic.UsesTimelines)
            {
                actor.Prepare(_transforms);
            }

            if (_gatheredCount == _gathered.Length)
            {
                Array.Resize(ref _gathered, _gathered.Length * 2);
            }

            _gathered[_gatheredCount] = actor;
            _gatheredCount++;
        }
    }

    /// <summary>
    /// Makes the actors of the animators added since the last frame, and lays back what a load gave them, before the timelines
    /// start: a timeline asked for on a new actor, or laid back by a load, plays from this frame.
    /// </summary>
    private void MakeAdded()
    {
        List<Entity> added = Animators.TakeAdded();
        if (added.Count == 0)
        {
            return;
        }

        int version = Library.Version;
        for (int i = 0; i < added.Count; i++)
        {
            Entity entity = added[i];
            int row = Animators.FindRow(entity);
            if (row < 0 || !_entities.IsActive(entity))
            {
                continue;
            }

            AnimatedActor? actor = FindOrMake(row, entity, version);
            if (actor is not null)
            {
                LayBack(row, actor);
            }
        }

        added.Clear();
    }

    /// <summary>Restores what a load gave the row's actor, keeping its held scopes a frame for their timelines to claim.</summary>
    private void LayBack(int row, AnimatedActor actor)
    {
        SavedAnimation? saved = Animators.TakeRestoreAt(row);
        if (saved is null)
        {
            return;
        }

        actor.Restore(saved);
        if (actor.HasUnclaimed)
        {
            _unclaimed.Add(actor);
            _unclaimedFrames.Add(_frame);
        }
    }

    private void SetView(AnimatedActor actor, int row)
    {
        actor.Instance.OnScreen = Animators.IsOnScreenAt(row);
        actor.IsDrawn = Animators.IsDrawnAt(row);
        actor.Instance.Lod = Animators.GetLodAt(row);
    }

    /// <summary>
    /// The row's actor when it was made from the same files the animator names and the library has not changed since; else one
    /// made again, playing on where the old one was. Null while its files can't be played, tried again once a file changes.
    /// </summary>
    private AnimatedActor? FindOrMake(int row, Entity entity, int version)
    {
        AnimatorDescription description = Animators.GetDescriptionAt(row);
        AnimatedActor? actor = Animators.GetActorAt(row);
        if (actor is not null && actor.Version == version && IsMadeFrom(actor, description))
        {
            return actor;
        }

        if (actor is null && Animators.GetFailedAt(row) == version)
        {
            return null;
        }

        AnimatedActor? made = Make(row, entity, description, version);
        if (made is not null)
        {
            _madeCount++;
        }

        if (made is not null && actor is not null)
        {
            SavedAnimation playing = actor.Save();
            made.Restore(playing);
        }

        return made;
    }

    private AnimatedActor? Make(int row, Entity entity, AnimatorDescription description, int version)
    {
        ActorFile? file = null;
        if (description.Actor.Length > 0)
        {
            file = Library.FindActor(description.Actor);
            if (file is null)
            {
                Animators.SetActorAt(row, null, "", version);
                return null;
            }
        }

        string setupPath = description.Setup;
        string skeletonPath = description.Skeleton;
        string model = description.Model;
        IReadOnlyList<string> motions = Array.Empty<string>();
        if (file is not null)
        {
            if (setupPath.Length == 0)
            {
                setupPath = file.Setup;
            }

            if (skeletonPath.Length == 0)
            {
                skeletonPath = file.Skeleton;
            }

            if (model.Length == 0)
            {
                model = file.FindBody();
            }

            motions = file.Motions;
        }

        if (model.Length == 0)
        {
            _log.Write(LogLevel.Warning, "An animator names no model and no actor with a body, so nothing plays on it.");
            Animators.SetActorAt(row, null, "", version);
            return null;
        }

        ActorSetup? setup = Library.FindSetup(setupPath, skeletonPath, model);
        if (setup is null)
        {
            Animators.SetActorAt(row, null, "", version);
            return null;
        }

        ActorRig? rig = null;
        if (file is not null)
        {
            rig = Library.FindRig(description.Actor, file, setup);
        }

        Dictionary<string, float> parameters = Animators.GetParametersAt(row);
        Dictionary<string, AnimationTarget> targets = Animators.GetTargetsAt(row);
        AnimatedActor actor = new AnimatedActor(entity, description, setupPath, setup, rig, Types.Traits, motions, _sources, _tags, version, parameters, targets);
        Animators.SetActorAt(row, actor, model, -1);
        return actor;
    }

    private static bool IsMadeFrom(AnimatedActor actor, AnimatorDescription description)
    {
        return ResourcePath.Comparer.Equals(actor.ActorPath, description.Actor)
            && ResourcePath.Comparer.Equals(actor.SetupPath, description.Setup)
            && ResourcePath.Comparer.Equals(actor.SkeletonPath, description.Skeleton)
            && ResourcePath.Comparer.Equals(actor.ModelPath, description.Model);
    }

    /// <summary>The last phase, on the main thread: root motion, the posed list, events, the timelines' effects, then sockets and attachments.</summary>
    private void Finish()
    {
        for (int i = 0; i < _gatheredCount; i++)
        {
            AnimatedActor actor = _gathered[i];
            if (actor.PoseVersion != actor.ToldVersion)
            {
                actor.ToldVersion = actor.PoseVersion;
                AddPosed(actor.Entity);
            }

            if (!actor.Changed)
            {
                continue;
            }

            MoveByRootMotion(actor);
            CollectEvents(actor);
        }

        CollectTimelineEvents();
        SortEvents();
        ApplyTimelineEffects();
        _placeCount = 0;
        PlaceSockets();
        PlaceAttachments();
        if (_placeCount > 0)
        {
            ReadOnlySpan<Entity> placed = new ReadOnlySpan<Entity>(_placeEntities, 0, _placeCount);
            ReadOnlySpan<Vector3> positions = new ReadOnlySpan<Vector3>(_placePositions, 0, _placeCount);
            ReadOnlySpan<Quaternion> rotations = new ReadOnlySpan<Quaternion>(_placeRotations, 0, _placeCount);
            _transforms.SetWorld(placed, positions, rotations);
        }
    }

    /// <summary>
    /// Moves the actor by the root motion of what it played, at its size and turned as it faces in the world; a mover (its own
    /// or its parent's) is handed the step and the turn instead, which it takes on its next update, along its ground.
    /// </summary>
    private void MoveByRootMotion(AnimatedActor actor)
    {
        JointTransform motion = actor.Instance.RootMotion;
        if (motion.Translation == Vector3.Zero && motion.Rotation == Quaternion.Identity)
        {
            return;
        }

        Entity entity = actor.Entity;
        ref readonly Matrix4x4 world = ref _transforms.GetWorld(entity);
        Vector3 scale = PlaceMath.GetScale(in world);
        Quaternion facing = _transforms.GetWorldRotation(entity);
        Vector3 scaled = motion.Translation * scale;
        Vector3 moved = Vector3.Transform(scaled, facing);
        Entity mover = entity;
        if (!_movers.Has(entity))
        {
            mover = _transforms.GetParent(entity);
        }

        if (!mover.IsNone && _movers.Has(mover))
        {
            float turn = PlaceMath.GetYaw(motion.Rotation);
            _movers.ApplyRootMotion(mover, moved, turn);
            return;
        }

        Quaternion turned = facing * motion.Rotation;
        Vector3 position = world.Translation + moved;
        _transforms.SetWorld(entity, position, Quaternion.Normalize(turned));
    }

    private void CollectEvents(AnimatedActor actor)
    {
        IReadOnlyList<PassedClipEvent> passed = actor.Instance.Events;
        for (int i = 0; i < passed.Count; i++)
        {
            PassedClipEvent clipEvent = passed[i];
            float delay = clipEvent.Delay;
            if (actor.Speed > 0)
            {
                delay /= actor.Speed;
            }

            AddEvent(new AnimationEvent(actor.Entity, clipEvent.Name, clipEvent.Clip, delay));
        }
    }

    private void CollectTimelineEvents()
    {
        List<PassedTimelineEvent> passed = Timelines.Passed;
        for (int i = 0; i < passed.Count; i++)
        {
            AddEvent(passed[i].Event);
        }
    }

    /// <summary>Each event's key is when in the frame it was passed, then the order it was passed in, so the sort keeps that order among equals.</summary>
    private void AddEvent(AnimationEvent passed)
    {
        if (_eventCount == _events.Length)
        {
            Array.Resize(ref _events, _events.Length * 2);
            Array.Resize(ref _eventKeys, _eventKeys.Length * 2);
        }

        float delay = passed.Delay;
        if (!(delay > 0))
        {
            delay = 0;
        }

        ulong when = BitConverter.SingleToUInt32Bits(delay);
        _eventKeys[_eventCount] = (when << 32) | (uint)_eventCount;
        _events[_eventCount] = passed;
        _eventCount++;
    }

    private void SortEvents()
    {
        if (_eventCount > 1)
        {
            Array.Sort(_eventKeys, _events, 0, _eventCount);
        }
    }

    /// <summary>Applies the effects of the timelines' events passed this frame, the player acting on the lane's entity.</summary>
    private void ApplyTimelineEffects()
    {
        List<PassedTimelineEvent> passed = Timelines.Passed;
        for (int i = 0; i < passed.Count; i++)
        {
            PassedTimelineEvent happened = passed[i];
            List<Effect> effects = happened.Moment.Effects;
            if (effects.Count == 0)
            {
                continue;
            }

            RuleContext context = new RuleContext(happened.Player, happened.Event.Actor, _facts, _entityTags, _entities);
            for (int e = 0; e < effects.Count; e++)
            {
                effects[e].Apply(in context);
            }
        }
    }

    /// <summary>Puts each socket's entity where its carrier's joint is, as the carrier was posed this frame; one whose carrier wasn't stays.</summary>
    private void PlaceSockets()
    {
        int count = Sockets.Count;
        ReadOnlySpan<Entity> entities = Sockets.Entities;
        for (int row = 0; row < count; row++)
        {
            Entity entity = entities[row];
            Entity carrier = Sockets.FindCarrierAt(row, entity);
            AnimatedActor? actor = FindPosedThisFrame(carrier);
            if (actor is null)
            {
                continue;
            }

            int joint = Sockets.FindJointAt(row, actor.Setup);
            if (joint < 0)
            {
                continue;
            }

            AddPlace(entity, carrier, actor, joint, Sockets.GetOffsetAt(row), Sockets.GetTurnAt(row));
        }
    }

    /// <summary>Puts what the timelines hang on actors' joints in place, as the actors were posed this frame.</summary>
    private void PlaceAttachments()
    {
        List<TimelineAttachment> attachments = Timelines.Attachments;
        for (int i = 0; i < attachments.Count; i++)
        {
            TimelineAttachment attachment = attachments[i];
            if (!_entities.IsAlive(attachment.Item) || !_transforms.Has(attachment.Item))
            {
                continue;
            }

            AnimatedActor? actor = FindPosedThisFrame(attachment.Carrier);
            if (actor is null)
            {
                continue;
            }

            int joint = actor.Setup.Binding.Skeleton.Find(attachment.Socket);
            if (joint < 0)
            {
                continue;
            }

            AddPlace(attachment.Item, attachment.Carrier, actor, joint, attachment.Offset, attachment.Rotation);
        }
    }

    private AnimatedActor? FindPosedThisFrame(Entity carrier)
    {
        if (carrier.IsNone)
        {
            return null;
        }

        AnimatedActor? actor = Animators.Find(carrier);
        if (actor is null || actor.Frame != _frame || actor.PoseVersion == 0)
        {
            return null;
        }

        return actor;
    }

    private void AddPlace(Entity entity, Entity carrier, AnimatedActor actor, int joint, Vector3 offset, Quaternion turn)
    {
        if (_placeCount == _placeEntities.Length)
        {
            int size = _placeEntities.Length * 2;
            Array.Resize(ref _placeEntities, size);
            Array.Resize(ref _placePositions, size);
            Array.Resize(ref _placeRotations, size);
        }

        Vector3 position;
        Quaternion rotation;
        Animators.ToWorld(carrier, in actor.Model[joint], offset, turn, out position, out rotation);
        _placeEntities[_placeCount] = entity;
        _placePositions[_placeCount] = position;
        _placeRotations[_placeCount] = rotation;
        _placeCount++;
    }

    private void AddPosed(Entity entity)
    {
        if (_posedCount == _posed.Length)
        {
            Array.Resize(ref _posed, _posed.Length * 2);
        }

        _posed[_posedCount] = entity;
        _posedCount++;
    }

    /// <summary>The second phase, on the workers: each gathered actor takes its frame and works out its pose, skins and box; each writes only its own memory.</summary>
    private struct PoseJob : IRangeJob
    {
        private readonly AnimatedActor[] _actors;
        private readonly TransformManager _transforms;

        public PoseJob(AnimatedActor[] actors, TransformManager transforms)
        {
            _actors = actors;
            _transforms = transforms;
        }

        public void Execute(int start, int end)
        {
            for (int i = start; i < end; i++)
            {
                _actors[i].Update(_transforms);
            }
        }
    }

    private BehaviourTask ReadPlayTimelineTask(FieldReader fields)
    {
        return PlayTimelineTask.Read(this, _tags, fields);
    }

    private BehaviourTask ReadSetParameterTask(FieldReader fields)
    {
        return SetParameterTask.Read(this, fields);
    }

    private Effect ReadPlayTimelineEffect(FieldReader fields)
    {
        return PlayTimelineEffect.Read(this, fields);
    }
}
