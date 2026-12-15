using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Threads;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Time;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Characters;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tasks;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Gameplay.Navigation;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation;

/// <summary>
/// Everything that is animated. Each frame it steps the timelines and gathers what each animated character needs on the main
/// thread (its place, the values and targets the game gave it, its machines' steps, the ground under its feet), poses every
/// character whose pose changed on the Engine's workers, then, on the main thread again, moves the characters by their clips'
/// root motion (or hands it to their movers), lists the events they passed, applies the timelines' effects and puts what hangs
/// on their joints in place. It declares the scene kinds <c>animator</c>, <c>socket</c> and <c>reach</c>, the state tree tasks
/// <c>playTimeline</c> and <c>setParameter</c>, and the effect <c>playTimeline</c>.
/// </summary>
public sealed class AnimationManager : IDisposable
{
    /// <summary>Characters a worker poses at a time.</summary>
    private const int Batch = 16;

    public readonly AnimatorTable Animators;
    public readonly SocketTable Sockets;
    public readonly ReachTable Reaches;
    public readonly TimelinePlayer Timelines;
    public readonly AnimationLibrary Library;
    public readonly AnimationTypes Types;

    /// <summary>The game's values a setup's parameters bind to by name (<c>Motion.Speed</c> is built in), read for each character as it is gathered.</summary>
    public readonly AnimationBindings Bindings;

    private readonly EntityManager _entities;
    private readonly TransformManager _transforms;
    private readonly TagRegistry _tags;
    private readonly TagTable _entityTags;
    private readonly FactDatabase _facts;
    private readonly PhysicsManager _physics;
    private readonly MoverTable _movers;
    private readonly ThreadManager _threads;
    private readonly LogCategory _log;
    private readonly LogicSources _sources;
    private readonly List<AnimatedCharacter> _unclaimed = new List<AnimatedCharacter>();
    private readonly List<int> _unclaimedFrames = new List<int>();
    private AnimatedCharacter[] _gathered = new AnimatedCharacter[64];
    private int _gatheredCount;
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

    public AnimationManager(EntityManager entities, TransformManager transforms, EntityNames names, ComponentKinds kinds, BehaviourTaskTypes tasks, TagRegistry tags, TagTable entityTags, FactDatabase facts, RuleTypes rules, PhysicsManager physics, NavigationManager navigation, ResourceManager resources, ThreadManager threads, LogCategory log)
    {
        _entities = entities;
        _transforms = transforms;
        _tags = tags;
        _entityTags = entityTags;
        _facts = facts;
        _physics = physics;
        _movers = navigation.Movers;
        _threads = threads;
        _log = log;
        Types = new AnimationTypes();
        Library = new AnimationLibrary(resources, tags, rules, Types, log);
        Bindings = new AnimationBindings();
        Animators = new AnimatorTable(transforms);
        Sockets = new SocketTable(transforms);
        Reaches = new ReachTable(transforms);
        Timelines = new TimelinePlayer(entities, transforms, names, Reaches, tags, log, Animators.Find);
        _sources = new LogicSources(entities, facts, entityTags, Bindings, Timelines);
        kinds.Register(new AnimatorKind(Animators, Timelines));
        kinds.Register(new SocketKind(Sockets, names));
        kinds.Register(new ReachKind(Reaches));
        tasks.Register(PlayTimelineTask.Name, ReadPlayTimelineTask);
        tasks.Register(SetParameterTask.Name, ReadSetParameterTask);
        rules.RegisterEffect(PlayTimelineEffect.Name, ReadPlayTimelineEffect);
    }

    /// <summary>The characters whose pose changed in the last update, in the table's order.</summary>
    public ReadOnlySpan<Entity> Posed
    {
        get
        {
            return new ReadOnlySpan<Entity>(_posed, 0, _posedCount);
        }
    }

    /// <summary>
    /// The events the characters' clips and timelines passed in the last update, by when in the frame they were passed (the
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
        long start = TimeManager.GetTimestamp();
        _frame++;
        _posedCount = 0;
        _eventCount = 0;
        MakeAdded();
        Timelines.Step(seconds);
        ReleaseUnclaimed();
        Gather(seconds);
        long gathered = TimeManager.GetTimestamp();
        PoseJob job = new PoseJob(_gathered);
        _threads.For(ref job, _gatheredCount, Batch);
        long posed = TimeManager.GetTimestamp();
        Finish();
        Timelines.EndFrame();
        long end = TimeManager.GetTimestamp();
        _statistics.Animators = Animators.Count;
        _statistics.Animated = _gatheredCount;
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

            AnimatedCharacter character = _unclaimed[i];
            if (ReferenceEquals(Animators.Find(character.Entity), character))
            {
                character.ReleaseUnclaimed();
            }

            _unclaimed.RemoveAt(i);
            _unclaimedFrames.RemoveAt(i);
        }
    }

    /// <summary>The first phase, on the main thread: each active animator's character, made when needed, takes the frame's place and asks.</summary>
    private void Gather(float seconds)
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

            AnimatedCharacter? character = FindOrMake(row, entity, version);
            if (character is null)
            {
                continue;
            }

            AnimatorDescription description = Animators.GetDescriptionAt(row);
            character.StackMotions(description.Motions, Library);
            LayBack(row, character);
            SetView(character, row);
            ref readonly Matrix4x4 world = ref _transforms.GetWorld(entity);
            Vector3 scale = PlaceMath.GetScale(in world);
            Quaternion rotation = _transforms.GetWorldRotation(entity);
            character.Prepare(description, world.Translation, rotation, scale, seconds);
            character.Frame = _frame;
            if (character.Changed)
            {
                character.StartImpulses();
                character.FindGround(_physics);
                character.PrepareTraits();
            }

            if (_gatheredCount == _gathered.Length)
            {
                Array.Resize(ref _gathered, _gathered.Length * 2);
            }

            _gathered[_gatheredCount] = character;
            _gatheredCount++;
        }
    }

    /// <summary>
    /// Makes the characters of the animators added since the last frame, and lays back what a load gave them, before the timelines
    /// start: a timeline asked for on a new character, or laid back by a load, plays from this frame.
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

            AnimatedCharacter? character = FindOrMake(row, entity, version);
            if (character is not null)
            {
                LayBack(row, character);
            }
        }

        added.Clear();
    }

    /// <summary>Restores what a load gave the row's character, keeping its held scopes a frame for their timelines to claim.</summary>
    private void LayBack(int row, AnimatedCharacter character)
    {
        SavedAnimation? saved = Animators.TakeRestoreAt(row);
        if (saved is null)
        {
            return;
        }

        character.Restore(saved);
        if (character.HasUnclaimed)
        {
            _unclaimed.Add(character);
            _unclaimedFrames.Add(_frame);
        }
    }

    private void SetView(AnimatedCharacter character, int row)
    {
        character.Instance.OnScreen = Animators.IsOnScreenAt(row);
        character.Instance.Lod = Animators.GetLodAt(row);
    }

    /// <summary>
    /// The row's character when it was made from the same files the animator names and the library has not changed since; else one
    /// made again, playing on where the old one was. Null while its files can't be played, tried again once a file changes.
    /// </summary>
    private AnimatedCharacter? FindOrMake(int row, Entity entity, int version)
    {
        AnimatorDescription description = Animators.GetDescriptionAt(row);
        AnimatedCharacter? character = Animators.GetCharacterAt(row);
        if (character is not null && character.Version == version && IsMadeFrom(character, description))
        {
            return character;
        }

        if (character is null && Animators.GetFailedAt(row) == version)
        {
            return null;
        }

        AnimatedCharacter? made = Make(row, entity, description, version);
        if (made is not null && character is not null)
        {
            SavedAnimation playing = character.Save();
            made.Restore(playing);
        }

        return made;
    }

    private AnimatedCharacter? Make(int row, Entity entity, AnimatorDescription description, int version)
    {
        CharacterFile? file = null;
        if (description.Character.Length > 0)
        {
            file = Library.FindCharacter(description.Character);
            if (file is null)
            {
                Animators.SetCharacterAt(row, null, "", version);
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
            _log.Write(LogLevel.Warning, "An animator names no model and no character with a body, so nothing plays on it.");
            Animators.SetCharacterAt(row, null, "", version);
            return null;
        }

        CharacterSetup? setup = Library.FindSetup(setupPath, skeletonPath, model);
        if (setup is null)
        {
            Animators.SetCharacterAt(row, null, "", version);
            return null;
        }

        CharacterRig? rig = null;
        if (file is not null)
        {
            rig = Library.FindRig(description.Character, file, setup);
        }

        Dictionary<string, float> parameters = Animators.GetParametersAt(row);
        Dictionary<string, AnimationTarget> targets = Animators.GetTargetsAt(row);
        AnimatedCharacter character = new AnimatedCharacter(entity, description, setup, rig, Types.Traits, motions, _sources, _tags, version, parameters, targets);
        Animators.SetCharacterAt(row, character, model, -1);
        return character;
    }

    private static bool IsMadeFrom(AnimatedCharacter character, AnimatorDescription description)
    {
        return ResourcePath.Comparer.Equals(character.CharacterPath, description.Character)
            && ResourcePath.Comparer.Equals(character.SetupPath, description.Setup)
            && ResourcePath.Comparer.Equals(character.SkeletonPath, description.Skeleton)
            && ResourcePath.Comparer.Equals(character.ModelPath, description.Model);
    }

    /// <summary>The last phase, on the main thread: root motion, the posed list, events, the timelines' effects, then sockets and attachments.</summary>
    private void Finish()
    {
        for (int i = 0; i < _gatheredCount; i++)
        {
            AnimatedCharacter character = _gathered[i];
            if (character.PoseVersion != character.ToldVersion)
            {
                character.ToldVersion = character.PoseVersion;
                AddPosed(character.Entity);
            }

            if (!character.Changed)
            {
                continue;
            }

            MoveByRootMotion(character);
            CollectEvents(character);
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
    /// Moves the character by the root motion of what it played, at its size and turned as it faces in the world; a mover (its own
    /// or its parent's) is handed the step and the turn instead, which it takes on its next update, along its ground.
    /// </summary>
    private void MoveByRootMotion(AnimatedCharacter character)
    {
        JointTransform motion = character.Instance.RootMotion;
        if (motion.Translation == Vector3.Zero && motion.Rotation == Quaternion.Identity)
        {
            return;
        }

        Entity entity = character.Entity;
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

    private void CollectEvents(AnimatedCharacter character)
    {
        IReadOnlyList<PassedClipEvent> passed = character.Instance.Events;
        for (int i = 0; i < passed.Count; i++)
        {
            PassedClipEvent clipEvent = passed[i];
            float delay = clipEvent.Delay;
            if (character.Speed > 0)
            {
                delay /= character.Speed;
            }

            AddEvent(new AnimationEvent(character.Entity, clipEvent.Name, clipEvent.Clip, delay));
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

            RuleContext context = new RuleContext(happened.Player, happened.Event.Character, _facts, _entityTags, _entities);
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
            AnimatedCharacter? character = FindPosedThisFrame(carrier);
            if (character is null)
            {
                continue;
            }

            int joint = Sockets.FindJointAt(row, character.Setup);
            if (joint < 0)
            {
                continue;
            }

            AddPlace(entity, carrier, character, joint, Sockets.GetOffsetAt(row), Sockets.GetTurnAt(row));
        }
    }

    /// <summary>Puts what the timelines hang on characters' joints in place, as the characters were posed this frame.</summary>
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

            AnimatedCharacter? character = FindPosedThisFrame(attachment.Carrier);
            if (character is null)
            {
                continue;
            }

            int joint = character.Setup.Binding.Skeleton.Find(attachment.Socket);
            if (joint < 0)
            {
                continue;
            }

            AddPlace(attachment.Item, attachment.Carrier, character, joint, attachment.Offset, attachment.Rotation);
        }
    }

    private AnimatedCharacter? FindPosedThisFrame(Entity carrier)
    {
        if (carrier.IsNone)
        {
            return null;
        }

        AnimatedCharacter? character = Animators.Find(carrier);
        if (character is null || character.Frame != _frame || character.PoseVersion == 0)
        {
            return null;
        }

        return character;
    }

    private void AddPlace(Entity entity, Entity carrier, AnimatedCharacter character, int joint, Vector3 offset, Quaternion turn)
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
        Animators.ToWorld(carrier, in character.Model[joint], offset, turn, out position, out rotation);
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

    /// <summary>The second phase, on the workers: each gathered character works out its pose, skins and box; each keeps to its own memory.</summary>
    private struct PoseJob : IRangeJob
    {
        private readonly AnimatedCharacter[] _characters;

        public PoseJob(AnimatedCharacter[] characters)
        {
            _characters = characters;
        }

        public void Execute(int start, int end)
        {
            for (int i = start; i < end; i++)
            {
                _characters[i].Update();
            }
        }
    }

    private BehaviourTask ReadPlayTimelineTask(JsonElement data)
    {
        return PlayTimelineTask.Read(this, _tags, data);
    }

    private BehaviourTask ReadSetParameterTask(JsonElement data)
    {
        return SetParameterTask.Read(this, data);
    }

    private Effect ReadPlayTimelineEffect(JsonElement data)
    {
        return PlayTimelineEffect.Read(this, data);
    }
}
