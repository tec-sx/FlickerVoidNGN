using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

using Arch.Core;
using Arch.System;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Animation.Scripting;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Sockets;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Cameras.Directing;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Events;
using FlickerVoid.EngineLegacy.Runtime.Geometry;
using FlickerVoid.EngineLegacy.Runtime.Jobs;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>
/// Plays a world's animators once a frame and fills its <see cref="SkinPalette"/> with the skins of every drawn character, in
/// phases: it gathers the characters on the calling thread, taking what their animators, parameters and targets ask, the
/// impulses sent for them (<see cref="AnimationImpulse"/>) and the ground under their feet, and reserving their room in the
/// palette; updates and evaluates each on the worker threads; syncs (nothing reaches beyond its own character yet);
/// turns each pose into skins and a box on the workers; and finishes on the calling thread, moving characters by their root
/// motion, sending the events they passed on the game's events in the order they passed them, and putting what hangs on sockets
/// in place. A paused game holds every pose, and a pose that did not change is copied, not worked out again. The results are the
/// same on one thread and on many, and <see cref="Statistics"/> keeps each phase's time and the characters it gathered.
/// </summary>
public sealed class AnimationSystem : ISystem<GameTime>
{
    private const int Batch = 16;

    private static readonly QueryDescription MeshAnimators = new QueryDescription().WithAll<MeshRenderer, MeshAnimator>().WithNone<Hidden, Undrawn, Animator>();
    private static readonly QueryDescription Animators = new QueryDescription().WithAll<MeshRenderer, Animator, Transform>().WithNone<Hidden, Undrawn>();
    private static readonly QueryDescription Sockets = new QueryDescription().WithAll<SocketAttachment, Transform>();
    private static readonly QueryDescription Named = new QueryDescription().WithAll<EntityName>();

    private readonly World _world;
    private readonly Func<IContentManager?> _content;
    private readonly Func<IJobs> _jobs;
    private readonly Dictionary<int, Character> _characters = [];
    private readonly List<Character> _gathered = [];
    private readonly List<int> _gone = [];
    private readonly UpdateJob _update;
    private readonly SkinJob _skin;
    private readonly List<PendingEvent> _events = [];
    private readonly Dictionary<int, Entity> _targets = [];
    private readonly Dictionary<string, Entity> _byName = new(StringComparer.Ordinal);
    private readonly Dictionary<int, (string Name, int Named)> _missed = [];
    private readonly Dictionary<int, List<AnimationImpulse>> _impulses = [];
    private readonly List<int> _unclaimedImpulses = [];
    private readonly Dictionary<int, SavedAnimation> _restores = [];
    private readonly List<(GraphCharacter Character, int Frame)> _unclaimed = [];
    private AnimationLibrary? _library;
    private TimelinePlayer? _timelines;
    private IFactDatabase? _ownFacts;
    private LogicSources? _logic;
    private EventBus? _bus;
    private int _frame;
    private bool _named;

    /// <summary>
    /// A system over the world, filling <paramref name="palette"/>, which finds what characters play through the content
    /// <paramref name="content"/> gives once it has one and runs its jobs on <paramref name="jobs"/>, asked for only when there is
    /// more than one batch of work.
    /// </summary>
    public AnimationSystem(World world, SkinPalette palette, Func<IContentManager?> content, Func<IJobs> jobs)
    {
        ArrayRegistry.Add<Animator>();
        ArrayRegistry.Add<AnimationParameters>();
        ArrayRegistry.Add<SocketAttachment>();
        ArrayRegistry.Add<AnimationTargets>();
        ArrayRegistry.Add<RootMotionHandover>();
        _world = world;
        Palette = palette;
        _content = content;
        _jobs = jobs;
        _update = new UpdateJob(_gathered);
        _skin = new SkinJob(_gathered, palette);
    }

    /// <summary>The skins of the frame last played, which the world's renderers draw.</summary>
    public SkinPalette Palette { get; }

    /// <summary>What the frames cost, phase by phase, and how many characters the last one posed or held.</summary>
    public AnimationStatistics Statistics { get; } = new();

    /// <summary>The node types setups are read with; without them only animators without a setup play.</summary>
    public DataTypes? Types { get; init; }

    /// <summary>Where the events characters pass are sent and the impulses for them are heard; without it they go nowhere.</summary>
    public EventBus? Events
    {
        get => _bus;
        init
        {
            _bus = value;
            if (value is not null)
            {
                value.Handle<AnimationImpulse>(HandleImpulse);
                ShotTimelineStarter shots = new(_world, this);
                value.Handle<ShotChangedEvent>(shots.HandleChanged);
                value.Handle<ShotMarkerEvent>(shots.HandleMarker);
            }
        }
    }

    /// <summary>The facts setups' conditions read; without them they read an empty set of their own.</summary>
    public IFactDatabase? Facts { get; init; }

    /// <summary>The sources setups' bindings fill parameters from, beside the motion each character measures.</summary>
    public AnimationBindings Bindings { get; } = new();

    /// <summary>Finds the ground under characters' feet, once there is one (physics gives it); without one their feet find none.</summary>
    public Func<IGroundProbe?>? Ground { get; init; }

    public ILogger Logger { get; init; } = NullLogger.Instance;

    /// <summary>The game's services, which the effects of timelines' events find what they act on through.</summary>
    public IServiceProvider? Services { get; init; }

    /// <summary>The game's facts, or an empty set of the system's own.</summary>
    private IFactDatabase FactsOrOwn => Facts ?? (_ownFacts ??= new FactDatabase(new FactSettings()));

    private TimelinePlayer Timelines => _timelines ??= new TimelinePlayer(_world, FindCharacter) { Events = _bus, Logger = Logger };

    public void Initialize()
    {
    }

    public void BeforeUpdate(in GameTime t)
    {
    }

    /// <summary>Advances every animator by the frame's time, unless the game is paused, and poses the frame.</summary>
    public void Update(in GameTime t)
    {
        float seconds = 0;
        if (!t.Paused)
        {
            seconds = (float)t.Elapsed.TotalSeconds;
        }

        Play(seconds);
    }

    public void AfterUpdate(in GameTime t)
    {
    }

    public void Dispose()
    {
        _library?.Dispose();
    }

    /// <summary>Advances every animator by <paramref name="seconds"/> and fills the palette with the frame's skins.</summary>
    public void Play(float seconds)
    {
        long started = Stopwatch.GetTimestamp();
        Gather(seconds);
        long gathered = Stopwatch.GetTimestamp();
        Evaluate();
        long evaluated = Stopwatch.GetTimestamp();

        // The sync point: nothing a character does reaches beyond it yet. Rays the second half needs, such as feet finding the
        // ground, will be cast here, all at once, between the two halves.
        Skin();
        long skinned = Stopwatch.GetTimestamp();
        Finish();
        long finished = Stopwatch.GetTimestamp();
        Statistics.Record(gathered - started, evaluated - gathered, skinned - evaluated, finished - skinned);
        Statistics.Count(_gathered);
    }

    /// <summary>The first phase, on the calling thread: gathers the drawn characters, taking what their animators ask, and reserves their rooms.</summary>
    internal void Gather(float seconds)
    {
        _frame++;
        _named = false;
        Palette.Begin();
        _gathered.Clear();
        AnimationLibrary? library = FindLibrary();
        Timelines.Step(seconds);
        ReleaseUnclaimed();
        if (library is not null)
        {
            GatherMeshes gatherMeshes = new(this, library, seconds);
            _world.InlineEntityQuery<GatherMeshes, MeshRenderer, MeshAnimator>(in MeshAnimators, ref gatherMeshes);
            GatherAnimators gatherAnimators = new(this, library, seconds);
            _world.InlineEntityQuery<GatherAnimators, MeshRenderer, Animator, Transform>(in Animators, ref gatherAnimators);
        }

        Forget();
    }

    /// <summary>The second phase, on the workers: updates and evaluates the gathered characters whose pose changed.</summary>
    internal void Evaluate() => Run(_update);

    /// <summary>The third phase, on the workers: turns the gathered characters' poses into skins in their rooms.</summary>
    internal void Skin() => Run(_skin);

    /// <summary>The play of the entity's setup, as the last frame left it; null for an entity no animator poses.</summary>
    /// <summary>The logic of the entity's character, its machines' states and what they play; null for one whose setup has none.</summary>
    public CharacterLogic? FindLogic(Entity entity)
    {
        if (_characters.TryGetValue(entity.Id, out Character? character) && character is GraphCharacter graph && graph.Entity == entity)
        {
            return graph.Logic;
        }

        return null;
    }

    /// <summary>
    /// Plays the timeline of the character's setup on it from the next frame its character is known, bound to
    /// <paramref name="target"/> where a binding takes what it is played toward; what the character played before is cut first,
    /// and a timeline that can't be cut keeps playing in place of the new one. The <paramref name="wait"/> is told once it ends, or
    /// once it is refused (no such timeline, a timeline that can't be cut, a cut or stop before it started), unless its owner's
    /// waits are cancelled first.
    /// </summary>
    public void PlayTimeline(Entity player, string timeline, Entity target = default, TimelineWait? wait = null)
    {
        TimelineRequest request = new(player, timeline, target, null, Wait: wait);
        Timelines.Request(request);
    }

    /// <summary>
    /// The timeline of the character's setup that uses <paramref name="target"/>: the one with a <c>Use</c> event whose target
    /// binding accepts the target's kind most narrowly; empty when none does or the character is not known yet.
    /// </summary>
    public string FindUseTimeline(Entity player, Entity target)
    {
        if (FindGraph(player) is not { } character)
        {
            return "";
        }

        Tag kind = FindKind(target);
        return TimelinePlayer.FindUse(character, kind);
    }

    /// <summary>
    /// Where the character stands to play the timeline toward <paramref name="target"/>, coming from <paramref name="from"/>, as the
    /// game walks it and the editor's preview stands it; false when the character is not known yet, its setup has no such timeline,
    /// the timeline has no stance or the target is gone.
    /// </summary>
    public bool TryFindStance(Entity player, string timeline, Entity target, Vector3 from, out Stance stance) =>
        Timelines.TryStance(player, timeline, target, from, out stance);

    /// <summary>The first entity of the name, or <see cref="Entity.Null"/>; for starters that name their players and targets.</summary>
    public Entity FindNamed(string name) => Timelines.FindNamed(name);

    /// <summary>
    /// Where a place a timeline's clips name is on the entity: where it stands (no name), its use point facing it
    /// (<see cref="TimelinePlace.Reach"/>), a joint of its posed character, or the entity of the name nested under it; false when
    /// it has none of the name.
    /// </summary>
    public bool TryFindPlace(Entity entity, string place, out AnimationTarget target) => Timelines.TryPlace(entity, place, out target);

    /// <summary>
    /// Where a place is on the entity for <paramref name="user"/> playing the timeline of its setup: its <see cref="TimelinePlace.Reach"/>
    /// at the height that suits the user's stance, its <see cref="TimelinePlace.Stand"/> where that stance stands the user, else as
    /// the overload without a user finds it.
    /// </summary>
    public bool TryFindPlace(Entity entity, string place, Entity user, string timeline, out AnimationTarget target)
    {
        Timeline? found = null;
        if (FindGraph(user) is { } character)
        {
            character.Setup.Graph.Timelines.TryGetValue(timeline, out found);
        }

        return Timelines.TryPlace(entity, place, user, found, out target);
    }

    /// <summary>The timeline the character plays now, or null.</summary>
    public TimelinePlay? FindTimeline(Entity player) => Timelines.Find(player);

    /// <summary>Cuts short the timeline the character plays, as its clips blend out; false when it plays none or it can't be cut now.</summary>
    public bool CutTimeline(Entity player) => Timelines.Cut(player);

    /// <summary>Ends the timeline the character plays, whether or not it can be cut, as a timeline that holds is ended.</summary>
    public void StopTimeline(Entity player) => Timelines.Stop(player);

    /// <summary>
    /// Has <paramref name="wait"/> told once the timeline of the name the character plays, or was asked to play (such as by a save
    /// being loaded), ends, unless its owner's waits are cancelled first; at once when it neither plays nor was asked to play it.
    /// </summary>
    public void WhenTimelineEnds(Entity player, string timeline, TimelineWait wait) => Timelines.WhenEnded(player, timeline, wait);

    public void CancelTimelineWaits(object owner) => Timelines.CancelWaits(owner);

    /// <summary>What the entity's character plays and its logic, as a save keeps them; null for an entity no setup poses.</summary>
    public SavedAnimation? Save(Entity entity)
    {
        if (_characters.TryGetValue(entity.Id, out Character? character) && character is GraphCharacter graph && graph.Entity == entity)
        {
            SavedAnimation saved = graph.Save();
            saved.Timeline = Timelines.Save(entity);
            return saved;
        }

        return null;
    }

    /// <summary>Plays the entity's character on where the save left it, from the next frame its animator is gathered.</summary>
    public void Restore(Entity entity, SavedAnimation saved)
    {
        _restores[entity.Id] = saved;
        if (saved.Timeline is { } timeline)
        {
            Timelines.Restore(entity, timeline);
        }
    }

    /// <summary>The setup the entity's character plays, or null for an entity no animator poses.</summary>
    internal CharacterSetup? FindSetup(Entity entity)
    {
        if (_characters.TryGetValue(entity.Id, out Character? character) && character is GraphCharacter graph && graph.Entity == entity)
        {
            return graph.Setup;
        }

        return null;
    }

    /// <summary>The setup file the entity's character plays, its animator's or its character file's; null for one no setup poses.</summary>
    public string? FindSetupPath(Entity entity) => FindGraph(entity)?.PlayedSetup;

    /// <summary>Holds the parameter of the entity's character at the value, against its binding and the game, until it is freed.</summary>
    public void Mock(Entity entity, string parameter, float value)
    {
        if (FindGraph(entity) is { } graph)
        {
            graph.Mocks.Parameters[parameter] = value;
        }
    }

    /// <summary>Lets the parameter be its binding's and the game's again.</summary>
    public void Unmock(Entity entity, string parameter)
    {
        FindGraph(entity)?.Mocks.Parameters.Remove(parameter);
    }

    /// <summary>The parameters held on the entity's character, by name.</summary>
    public IReadOnlyDictionary<string, float> GetMockedParameters(Entity entity)
    {
        return FindGraph(entity)?.Mocks.Parameters ?? (IReadOnlyDictionary<string, float>)ImmutableDictionary<string, float>.Empty;
    }

    /// <summary>Holds these tags on the entity's character on top of the game's, taking off those held before.</summary>
    public void MockTags(Entity entity, IReadOnlyList<Tag> tags)
    {
        if (FindGraph(entity) is not { } graph)
        {
            return;
        }

        foreach (Tag held in graph.Mocks.Tags)
        {
            graph.Instance.RemoveTag(held);
        }

        graph.Mocks.Tags.Clear();
        graph.Mocks.Tags.AddRange(tags);
    }

    public IReadOnlyList<Tag> GetMockedTags(Entity entity) => FindGraph(entity)?.Mocks.Tags ?? [];

    /// <summary>Lets go of every parameter and tag held on the entity's character.</summary>
    public void ClearMocks(Entity entity) => FindGraph(entity)?.ClearMocks();

    public PoseGraphInstance? FindInstance(Entity entity) => FindGraph(entity)?.Instance;

    /// <summary>
    /// The skeleton the entity's character is posed on and the pose it was last skinned in, each joint in the model's space (its
    /// rig's size), whose parents draw its bones; false for an entity no animator poses.
    /// </summary>
    public bool TryGetPose(Entity entity, [NotNullWhen(true)] out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose)
    {
        if (_characters.TryGetValue(entity.Id, out Character? character) && character.Entity == entity)
        {
            skeleton = character.Binding.Skeleton;
            pose = character.Model;
            return true;
        }

        skeleton = null;
        pose = default;
        return false;
    }

    /// <summary>What the entity is as an interactable, as the game's interaction finds it, else its use point's kind; none for neither.</summary>
    public Tag FindKind(Entity entity)
    {
        if (Services?.GetService(typeof(InteractionSystem)) is InteractionSystem interaction)
        {
            return interaction.GetKind(entity);
        }

        if (_world.IsAlive(entity) && _world.TryGet(entity, out UsePoint use))
        {
            return use.Kind;
        }

        return Tag.None;
    }

    private GraphCharacter? FindGraph(Entity entity)
    {
        if (_characters.TryGetValue(entity.Id, out Character? character) && character is GraphCharacter graph && graph.Entity == entity)
        {
            return graph;
        }

        return null;
    }

    /// <summary>The files the characters play, read and kept as the content gives them; null until there is content.</summary>
    public AnimationLibrary? Library => FindLibrary();

    private AnimationLibrary? FindLibrary()
    {
        if (_library is null)
        {
            IContentManager? content = _content();
            if (content is null)
            {
                return null;
            }

            _library = new AnimationLibrary(content, Types, Logger);
        }

        return _library;
    }

    private void AddMesh(Entity entity, ref MeshRenderer renderer, ref MeshAnimator animator, AnimationLibrary library, float seconds)
    {
        MeshCharacter? character = FindMeshCharacter(entity, renderer.Mesh, library);
        if (character is null)
        {
            return;
        }

        animator.Time = character.Play(animator.Animation, animator.Clip, animator.Time, seconds * animator.Speed);
        Reserve(character);
    }

    private void AddAnimator(Entity entity, ref MeshRenderer renderer, ref Animator animator, ref Transform transform, AnimationLibrary library, float seconds)
    {
        GraphCharacter? character = FindGraphCharacter(entity, renderer.Mesh, in animator, library);
        if (character is null)
        {
            return;
        }

        bool hasParameters = _world.TryGet(entity, out AnimationParameters parameters);
        bool hasTargets = _world.TryGet(entity, out AnimationTargets targets);
        character.StackMotions(animator.Motions, library);
        if (_restores.Remove(entity.Id, out SavedAnimation? saved))
        {
            character.Restore(saved);
            if (character.HasUnclaimed)
            {
                _unclaimed.Add((character, _frame));
            }
        }

        character.Instance.OnScreen = Palette.WasSeen(entity.Id);
        IReadOnlyList<Tag> owned = FindOwnedTags(entity);
        character.Prepare(in animator, hasParameters, in parameters, owned, in transform, hasTargets, in targets, seconds);
        if (character.Changed)
        {
            List<AnimationImpulse>? impulses = _impulses.GetValueOrDefault(entity.Id);
            character.StartImpulses(impulses);
            if (Ground?.Invoke() is { } ground)
            {
                Entity ignored = FindBody(entity);
                character.FindGround(ground, ignored);
            }
        }

        WarnUnknownScopes(character, animator.Plays, library);
        Reserve(character);
    }

    /// <summary>The entity whose body a character's rays pass through: the one its body part is nested under, else its own.</summary>
    private Entity FindBody(Entity entity)
    {
        if (_world.TryGet(entity, out NestedUnder nested) && _world.IsAlive(nested.Parent))
        {
            return nested.Parent;
        }

        return entity;
    }

    private void HandleImpulse(in AnimationImpulse impulse)
    {
        int id = impulse.Entity.Id;
        if (!_impulses.TryGetValue(id, out List<AnimationImpulse>? pending))
        {
            pending = [];
            _impulses.Add(id, pending);
        }

        pending.Add(impulse);
    }

    /// <summary>The tags granted to the character, by modifiers, outfits and abilities: its own, else those of the entity its body is nested under.</summary>
    private IReadOnlyList<Tag> FindOwnedTags(Entity entity)
    {
        if (_world.TryGet(entity, out OwnedTags owned))
        {
            return owned.Tags;
        }

        Entity body = FindBody(entity);
        if (body != entity && _world.TryGet(body, out OwnedTags placed))
        {
            return placed.Tags;
        }

        return [];
    }

    /// <summary>Warns, once for each setup and name, of a scope the animator plays into that its setup doesn't have.</summary>
    private static void WarnUnknownScopes(GraphCharacter character, Dictionary<string, string> plays, AnimationLibrary library)
    {
        IReadOnlyList<string> scopes = character.Setup.Graph.Scopes;
        foreach (string scope in plays.Keys)
        {
            if (!scopes.Contains(scope))
            {
                string setup = character.SetupPath.Length == 0 ? character.Mesh : character.SetupPath;
                library.WarnUnknownScope(setup, scope);
            }
        }
    }

    private void Reserve(Character character)
    {
        Rig rig = character.Binding.Rig;
        character.Room = Palette.Reserve(character.Entity.Id, rig.JointCount, character.Scaled, character.Changed, rig.Morphs.Length);
        character.Frame = _frame;
        _gathered.Add(character);
    }

    // The entity's character, made again when its mesh or the library changed; null for a mesh without a rig.
    private MeshCharacter? FindMeshCharacter(Entity entity, string mesh, AnimationLibrary library)
    {
        if (_characters.TryGetValue(entity.Id, out Character? found)
            && found is MeshCharacter character
            && character.Entity == entity
            && character.Version == library.Version
            && ContentManager.PathComparer.Equals(character.Mesh, mesh))
        {
            return character;
        }

        if (mesh.Length == 0 || library.FindPlayback(mesh) is not { } playback)
        {
            return null;
        }

        MeshCharacter made = new(entity, mesh, playback, library.Version);
        _characters[entity.Id] = made;
        return made;
    }

    // The entity's character, made again when its mesh, setup, skeleton or character file or the library changed; null when it
    // can't be made. The character file gives the setup and skeleton the animator leaves out, and its rig.
    private GraphCharacter? FindGraphCharacter(Entity entity, string mesh, in Animator animator, AnimationLibrary library)
    {
        if (_characters.TryGetValue(entity.Id, out Character? found)
            && found is GraphCharacter character
            && character.Entity == entity
            && character.Version == library.Version
            && ContentManager.PathComparer.Equals(character.Mesh, mesh)
            && ContentManager.PathComparer.Equals(character.SetupPath, animator.Setup)
            && ContentManager.PathComparer.Equals(character.SkeletonPath, animator.Skeleton)
            && ContentManager.PathComparer.Equals(character.CharacterPath, animator.Character))
        {
            return character;
        }

        if (mesh.Length == 0)
        {
            return null;
        }

        CharacterFile? file = null;
        if (animator.Character.Length > 0)
        {
            file = library.FindCharacter(animator.Character);
        }

        string setupPath = animator.Setup;
        string skeletonPath = animator.Skeleton;
        if (file is not null && setupPath.Length == 0)
        {
            setupPath = file.Setup;
        }

        if (file is not null && skeletonPath.Length == 0)
        {
            skeletonPath = file.Skeleton;
        }

        if (library.FindSetup(setupPath, skeletonPath, mesh) is not { } setup)
        {
            return null;
        }

        CharacterRig? rig = null;
        if (file is not null)
        {
            rig = library.FindRig(animator.Character, file, setup);
        }

        IReadOnlyList<string> motions = file?.Motions ?? [];
        _logic ??= new LogicSources(_world, FactsOrOwn, Bindings, Timelines);
        GraphCharacter made = new(entity, mesh, in animator, setup, rig, motions, _logic, library.Version) { PlayedSetup = setupPath };
        _characters[entity.Id] = made;
        return made;
    }

    // Characters not gathered this frame are forgotten once their entity is gone or nothing poses it; a hidden one keeps its play,
    // so it plays on where it stopped when it shows again.
    private void Forget()
    {
        _gone.Clear();
        foreach ((int entity, Character character) in _characters)
        {
            if (character.Frame != _frame && !IsKept(character))
            {
                _gone.Add(entity);
            }
        }

        foreach (int entity in _gone)
        {
            _characters.Remove(entity);
        }

        // Impulses for an entity no animator poses go nowhere.
        _unclaimedImpulses.Clear();
        foreach (int entity in _impulses.Keys)
        {
            if (!_characters.ContainsKey(entity))
            {
                _unclaimedImpulses.Add(entity);
            }
        }

        foreach (int entity in _unclaimedImpulses)
        {
            _impulses.Remove(entity);
        }
    }

    private bool IsKept(Character character)
    {
        Entity entity = character.Entity;
        if (!_world.IsAlive(entity) || !_world.Has<MeshRenderer>(entity))
        {
            return false;
        }

        bool animated = _world.Has<Animator>(entity);
        if (character is GraphCharacter)
        {
            return animated;
        }

        return !animated && _world.Has<MeshAnimator>(entity);
    }

    private void Run(IRangeJob job)
    {
        int batches = (_gathered.Count + Batch - 1) / Batch;
        if (batches > 1)
        {
            IJobs jobs = _jobs();
            jobs.For(job, _gathered.Count, Batch);
        }
        else
        {
            job.Execute(0, _gathered.Count);
        }
    }

    /// <summary>The last phase, on the calling thread: moves characters by their root motion, sends their events and places what hangs on sockets.</summary>
    internal void Finish()
    {
        _events.Clear();
        foreach (Character character in _gathered)
        {
            if (character is GraphCharacter graph && graph.Changed)
            {
                Move(graph);
                Collect(graph);
            }
        }

        CollectTimelines();
        Send();
        ApplyTimelineEffects();
        PlaceSockets placeSockets = new(this);
        _world.InlineEntityQuery<PlaceSockets, SocketAttachment, Transform>(in Sockets, ref placeSockets);
        PlaceAttachments();
    }

    /// <summary>The character of the entity, posed or held, or null.</summary>
    private Character? FindCharacter(Entity entity)
    {
        if (_characters.TryGetValue(entity.Id, out Character? character) && character.Entity == entity)
        {
            return character;
        }

        return null;
    }

    /// <summary>Gives back, a frame after a load, the scopes it left held for timelines that did not come back to claim them.</summary>
    private void ReleaseUnclaimed()
    {
        for (int index = _unclaimed.Count - 1; index >= 0; index--)
        {
            (GraphCharacter character, int frame) = _unclaimed[index];
            if (frame < _frame - 1)
            {
                character.ReleaseUnclaimed();
                _unclaimed.RemoveAt(index);
            }
        }
    }

    /// <summary>Adds the events the timelines passed this frame to the characters' own, and sends the sounds they asked for.</summary>
    private void CollectTimelines()
    {
        if (Events is null || _timelines is null)
        {
            return;
        }

        foreach (PassedTimelineEvent passed in _timelines.Passed)
        {
            _events.Add(new PendingEvent(passed.Event, _events.Count));
        }

        foreach (AnimationSound sound in _timelines.Sounds)
        {
            Events.Send(in sound);
        }

        foreach (TimelineUsedEvent used in _timelines.Used)
        {
            Events.Send(in used);
        }
    }

    /// <summary>Applies the effects of the timelines' events passed this frame, the player acting on the lane's entity.</summary>
    private void ApplyTimelineEffects()
    {
        if (_timelines is null)
        {
            return;
        }

        foreach (PassedTimelineEvent passed in _timelines.Passed)
        {
            List<Effect> effects = passed.Moment.Effects;
            if (effects.Count == 0)
            {
                continue;
            }

            WorldEntityView instigator = new(_world, passed.Player);
            WorldEntityView target = new(_world, passed.Event.Character);
            ConditionContext context = new(FactsOrOwn) { Instigator = instigator, Target = target, Services = Services };
            foreach (Effect effect in effects)
            {
                effect.Apply(context);
            }
        }
    }

    /// <summary>Puts what the timelines hang on characters' joints in place, as the characters were posed this frame.</summary>
    private void PlaceAttachments()
    {
        if (_timelines is null)
        {
            return;
        }

        foreach (TimelineAttachment attachment in _timelines.Attachments)
        {
            if (_world.IsAlive(attachment.Item) && _world.Has<Transform>(attachment.Item))
            {
                ref Transform transform = ref _world.Get<Transform>(attachment.Item);
                HangOn(attachment.Carrier, attachment.Socket, attachment.Offset, attachment.Rotation, ref transform);
            }
        }
    }

    /// <summary>
    /// Moves the character by the root motion of what it played, in its own space and at its own size, or hands it to what moves
    /// the character, its own or its body's <see cref="RootMotionHandover"/>, which a mover takes on its next step.
    /// </summary>
    private void Move(GraphCharacter character)
    {
        JointTransform motion = character.Instance.RootMotion;
        if (motion == JointTransform.Identity)
        {
            return;
        }

        Entity entity = character.Entity;
        ref Transform transform = ref _world.Get<Transform>(entity);
        Vector3 scale = transform.Scale;
        Quaternion facing = transform.Rotation;
        Entity mover = entity;
        if (!_world.Has<RootMotionHandover>(entity))
        {
            Entity body = FindBody(entity);
            if (body != entity && _world.Has<RootMotionHandover>(body) && _world.TryGet(body, out Transform placed))
            {
                mover = body;
                scale *= placed.Scale;
                facing = placed.Rotation * facing;
            }
        }

        Vector3 scaled = motion.Translation * scale;
        Vector3 moved = Vector3.Transform(scaled, facing);
        if (_world.Has<RootMotionHandover>(mover))
        {
            ref RootMotionHandover handover = ref _world.Get<RootMotionHandover>(mover);
            Quaternion turn = facing * motion.Rotation * Quaternion.Conjugate(facing);
            handover.Moved += moved;
            handover.Turned = Quaternion.Normalize(turn * handover.Turned);
            return;
        }

        Quaternion turned = transform.Rotation * motion.Rotation;
        transform.Position += moved;
        transform.Rotation = Quaternion.Normalize(turned);
    }

    private void Collect(GraphCharacter character)
    {
        if (Events is null)
        {
            return;
        }

        IReadOnlyList<PassedClipEvent> passed = character.Instance.Events;
        for (int index = 0; index < passed.Count; index++)
        {
            PassedClipEvent clipEvent = passed[index];
            float delay = clipEvent.Delay;
            if (character.Speed > 0)
            {
                delay /= character.Speed;
            }

            AnimationEvent sent = new(character.Entity, clipEvent.Name, clipEvent.Clip, delay);
            _events.Add(new PendingEvent(sent, _events.Count));
        }
    }

    /// <summary>Sends the frame's events by when in the frame they were passed, then by character, then in each character's order.</summary>
    private void Send()
    {
        if (Events is null || _events.Count == 0)
        {
            return;
        }

        _events.Sort(PendingEventOrder.Instance);
        foreach (PendingEvent pending in _events)
        {
            AnimationEvent passed = pending.Event;
            Events.Send(in passed);
        }
    }

    /// <summary>Puts the entity where the socket's joint is in its character's pose this frame; one whose character wasn't posed stays.</summary>
    private void Place(Entity entity, ref SocketAttachment socket, ref Transform transform)
    {
        Entity target = FindTarget(entity, in socket);
        HangOn(target, socket.Socket, socket.Offset, socket.Rotation, ref transform);
    }

    /// <summary>Puts a transform on the joint of the carrier's character as it was posed this frame, by an offset and a turn; one whose character wasn't posed stays.</summary>
    private void HangOn(Entity carrierEntity, string socket, Vector3 offsetBy, Quaternion turnedBy, ref Transform transform)
    {
        if (carrierEntity == Entity.Null
            || FindCharacter(carrierEntity) is not { } character
            || character.Frame != _frame
            || !_world.TryGet(carrierEntity, out Transform carrier))
        {
            return;
        }

        int joint = character.Binding.Skeleton.Find(socket);
        if (joint < 0)
        {
            return;
        }

        JointTransform placed = character.Model[joint];
        Vector3 scaled = placed.Translation * carrier.Scale;
        Vector3 turned = Vector3.Transform(scaled, carrier.Rotation);
        Quaternion jointRotation = carrier.Rotation * placed.Rotation;
        Quaternion rotation = Quaternion.Normalize(jointRotation);
        Vector3 offset = Vector3.Transform(offsetBy, rotation);
        Quaternion hung = rotation * turnedBy;
        transform.Position = carrier.Position + turned + offset;
        transform.Rotation = Quaternion.Normalize(hung);
    }

    /// <summary>The character the socket names, else the one the entity is nested under; the one found before while it keeps its name.</summary>
    private Entity FindTarget(Entity entity, in SocketAttachment socket)
    {
        string name = socket.Target;
        if (name.Length == 0)
        {
            if (_world.TryGet(entity, out NestedUnder nested))
            {
                return _world.IsAlive(nested.Parent) ? nested.Parent : Entity.Null;
            }

            if (!_world.TryGet(entity, out EntityParent parent))
            {
                return Entity.Null;
            }

            name = parent.Name;
        }

        if (_targets.TryGetValue(entity.Id, out Entity known)
            && _world.IsAlive(known)
            && _world.TryGet(known, out EntityName knownName)
            && knownName.Value == name)
        {
            return known;
        }

        int namedCount = _world.CountEntities(in Named);
        if (_missed.TryGetValue(entity.Id, out (string Name, int Named) missed) && missed.Name == name && missed.Named == namedCount)
        {
            return Entity.Null;
        }

        Entity target = FindNamedThisFrame(name);
        _targets[entity.Id] = target;
        if (target == Entity.Null)
        {
            _missed[entity.Id] = (name, namedCount);
        }
        else
        {
            _missed.Remove(entity.Id);
        }

        return target;
    }

    private Entity FindNamedThisFrame(string name)
    {
        if (!_named)
        {
            _byName.Clear();
            _world.Query(in Named, (Entity entity, ref EntityName named) => _byName.TryAdd(named.Value, entity));
            _named = true;
        }

        return _byName.GetValueOrDefault(name, Entity.Null);
    }

    /// <summary>Gathers the drawn meshes playing their own takes, advancing their time.</summary>
    private readonly struct GatherMeshes(AnimationSystem system, AnimationLibrary library, float seconds) : IForEachWithEntity<MeshRenderer, MeshAnimator>
    {
        public void Update(Entity entity, ref MeshRenderer renderer, ref MeshAnimator animator)
        {
            system.AddMesh(entity, ref renderer, ref animator, library, seconds);
        }
    }

    /// <summary>Gathers the drawn meshes with an animator, taking what it asks.</summary>
    private readonly struct GatherAnimators(AnimationSystem system, AnimationLibrary library, float seconds) : IForEachWithEntity<MeshRenderer, Animator, Transform>
    {
        public void Update(Entity entity, ref MeshRenderer renderer, ref Animator animator, ref Transform transform)
        {
            system.AddAnimator(entity, ref renderer, ref animator, ref transform, library, seconds);
        }
    }

    /// <summary>Puts what hangs on sockets in place.</summary>
    private readonly struct PlaceSockets(AnimationSystem system) : IForEachWithEntity<SocketAttachment, Transform>
    {
        public void Update(Entity entity, ref SocketAttachment socket, ref Transform transform)
        {
            system.Place(entity, ref socket, ref transform);
        }
    }

    /// <summary>Updates and evaluates the gathered characters, a range at a time.</summary>
    private sealed class UpdateJob(List<Character> characters) : IRangeJob
    {
        public void Execute(int start, int end)
        {
            for (int index = start; index < end; index++)
            {
                characters[index].Update();
            }
        }
    }

    /// <summary>Skins the gathered characters into their rooms, a range at a time.</summary>
    private sealed class SkinJob(List<Character> characters, SkinPalette palette) : IRangeJob
    {
        public void Execute(int start, int end)
        {
            for (int index = start; index < end; index++)
            {
                characters[index].Skin(palette);
            }
        }
    }

    /// <summary>An event waiting to be sent, with the order it was collected in.</summary>
    private readonly record struct PendingEvent(AnimationEvent Event, int Order);

    /// <summary>Orders events by their delay, then their character, then the order they were collected in.</summary>
    private sealed class PendingEventOrder : IComparer<PendingEvent>
    {
        public static PendingEventOrder Instance { get; } = new();

        public int Compare(PendingEvent x, PendingEvent y)
        {
            int byDelay = x.Event.Delay.CompareTo(y.Event.Delay);
            if (byDelay != 0)
            {
                return byDelay;
            }

            int byCharacter = x.Event.Character.Id.CompareTo(y.Event.Character.Id);
            if (byCharacter != 0)
            {
                return byCharacter;
            }

            return x.Order.CompareTo(y.Order);
        }
    }
}
