using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.SLMath;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Playables;
using Straylight.Framework.Gameplay.Animation.Poses;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Gameplay.Animation.Traits;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// One character playing a setup: its play of the setup's graph, its logic when the setup has parameters or machines, what it last
/// played in each scope game code fills, and how it has been moving and turning, which it measures into its Speed and Direction
/// parameters, its bindings and its procedural nodes' inputs, with its place, the targets the game names, the impulses started,
/// the ground under its feet and what it keeps of each trait, prepared before it is posed. It ends each frame it is posed with its
/// pose in the skeleton's space and its skins as dual quaternions in its rig's order, with their scales, its morphs' weights and
/// the box the skin stays in.
/// </summary>
internal sealed class AnimatedCharacter
{
    /// <summary>The seconds measured motion takes to come most of the way to a new speed, so a frame's jitter does not show.</summary>
    private const float MotionTime = 0.1f;

    /// <summary>Below this speed the direction is held, as a character standing still faces no way to go.</summary>
    private const float StillSpeed = 0.05f;

    /// <summary>A move longer than this in one frame is a jump, such as a load, and not measured as motion, in metres.</summary>
    private const float MaxStepDistance = 5;

    /// <summary>How far above and below a foot's floor its ray looks for the ground, in metres.</summary>
    private const float GroundReach = 0.6f;

    /// <summary>Seconds a look or a reach the timelines stop cueing takes to ease out from its whole weight.</summary>
    private const float ReleaseSeconds = 0.2f;

    private static readonly LayerMask GroundLayers = LayerMask.Of(PhysicsLayerType.Static).With(PhysicsLayerType.Moving);

    public readonly Entity Entity;

    /// <summary>The paths it was made from; a character whose animator names others is made again.</summary>
    public readonly string CharacterPath;
    public readonly string SetupPath;
    public readonly string SkeletonPath;
    public readonly string ModelPath;

    /// <summary>The library's version it was made from; one made from an older version is made again.</summary>
    public readonly int Version;

    public readonly CharacterSetup Setup;
    public readonly PoseGraphInstance Instance;
    public readonly CharacterLogic? Logic;
    public readonly TimelineCue Cue = new TimelineCue();

    /// <summary>What a stance reads of the character reaching with each limb, measured the first time a stance asks.</summary>
    public readonly Dictionary<string, StanceBody> StanceBodies = new Dictionary<string, StanceBody>(StringComparer.Ordinal);

    /// <summary>The values the game set, by name, which win over the bindings and measured motion each frame until cleared; the animator's row keeps them.</summary>
    public readonly Dictionary<string, float> GameParameters;

    /// <summary>The places the game gives its procedural nodes, by name; the animator's row keeps them.</summary>
    public readonly Dictionary<string, AnimationTarget> GameTargets;

    /// <summary>The impulses sent since its last pose, started on its next.</summary>
    public readonly List<StartedImpulse> PendingImpulses = new List<StartedImpulse>();

    /// <summary>The pose in the skeleton's space, as last skinned.</summary>
    public readonly JointTransform[] Model;

    /// <summary>Each rig joint's skin as a dual quaternion, two rows a joint (real, then dual), as last skinned.</summary>
    public readonly Vector4[] Joints;

    /// <summary>Each rig joint's skin scale, as last skinned; ones while nothing scales.</summary>
    public readonly Vector4[] Scales;

    /// <summary>The weights of the model's morphs, as last posed.</summary>
    public readonly float[] Morphs;

    /// <summary>The box, in the model's space, that the skin stays in, as last skinned.</summary>
    public Bounds Bounds = Bounds.Empty;

    /// <summary>Moves on each frame the pose changed.</summary>
    public int PoseVersion;

    /// <summary>The pose version the frame's end last told of, so a pose that changed is told of once.</summary>
    public int ToldVersion;

    /// <summary>The frame it was last gathered in.</summary>
    public int Frame;

    /// <summary>Whether the pose is worked out again this frame.</summary>
    public bool Changed;

    /// <summary>Whether a load left scopes held for timelines that have not come back to claim them.</summary>
    public bool HasUnclaimed;

    /// <summary>How fast it plays, as its animator last asked.</summary>
    public float Speed = 1;

    private readonly IReadOnlyList<string> _fileMotions;
    private readonly AnimationTrait[] _prepared;
    private readonly object[] _preparedRigs;
    private readonly object?[] _preparedStates;
    private readonly JointTransform[] _skins;
    private readonly Dictionary<string, string> _played = new Dictionary<string, string>(StringComparer.Ordinal);
    private readonly Dictionary<string, HeldScope> _held = new Dictionary<string, HeldScope>(StringComparer.Ordinal);
    private readonly Dictionary<string, float> _returns = new Dictionary<string, float>(StringComparer.Ordinal);
    private readonly List<Tag> _cuedTags = new List<Tag>();
    private readonly Dictionary<string, AnimationTarget> _lastCued = new Dictionary<string, AnimationTarget>(StringComparer.Ordinal);
    private readonly List<string> _easingNames = new List<string>();
    private readonly List<AnimationTarget> _easing = new List<AnimationTarget>();
    private readonly List<string> _releasing = new List<string>();
    private string[]? _pushedMotions;
    private float _seconds;
    private bool _posed;
    private bool _skinned;
    private bool _playedScales;
    private bool _measured;
    private Vector3 _last;
    private Vector3 _velocity;
    private float _speed;
    private float _direction;
    private float _yaw;
    private float _turnRate;

    public AnimatedCharacter(Entity entity, AnimatorDescription description, CharacterSetup setup, CharacterRig? rig, IReadOnlyList<AnimationTrait> traits, IReadOnlyList<string> fileMotions, LogicSources sources, TagRegistry tags, int version, Dictionary<string, float> parameters, Dictionary<string, AnimationTarget> targets)
    {
        Entity = entity;
        GameParameters = parameters;
        GameTargets = targets;
        CharacterPath = description.Character;
        SetupPath = description.Setup;
        SkeletonPath = description.Skeleton;
        ModelPath = description.Model;
        Version = version;
        Setup = setup;
        _fileMotions = fileMotions;
        Instance = new PoseGraphInstance(setup.Graph);
        Instance.Rig = rig;
        Instance.EntityTags = sources.Tags;
        Instance.Owner = entity;
        Instance.Registry = tags;
        PoseGraph graph = setup.Graph;
        if (graph.Machines.Count > 0 || graph.SetupParameters.Count > 0)
        {
            Logic = new CharacterLogic(Instance, setup, sources, entity);
        }

        RigBinding binding = setup.Binding;
        Model = new JointTransform[binding.Skeleton.JointCount];
        int joints = binding.Rig.JointCount;
        _skins = new JointTransform[joints];
        Joints = new Vector4[joints * 2];
        Scales = new Vector4[joints];
        Array.Fill(Scales, Vector4.One);
        Morphs = new float[binding.Rig.Morphs.Length];
        List<AnimationTrait> prepared = new List<AnimationTrait>();
        List<object> preparedRigs = new List<object>();
        List<object?> preparedStates = new List<object?>();
        for (int index = 0; rig is not null && index < traits.Count; index++)
        {
            AnimationTrait trait = traits[index];
            object? part = rig.GetTrait(trait.Slot);
            if (part is null)
            {
                continue;
            }

            object? state = trait.Create(part);
            Instance.Inputs.SetTrait(trait.Slot, state);
            if (graph.NeedsTrait(trait.Slot))
            {
                prepared.Add(trait);
                preparedRigs.Add(part);
                preparedStates.Add(state);
            }
        }

        _prepared = prepared.ToArray();
        _preparedRigs = preparedRigs.ToArray();
        _preparedStates = preparedStates.ToArray();
    }

    /// <summary>Whether its skins need their scales: the rig, the body, a clip it played or its machines scale a joint.</summary>
    public bool Scaled
    {
        get
        {
            return Setup.Scaled || _playedScales || (Logic is not null && Logic.ScalesJoints);
        }
    }

    /// <summary>
    /// Stacks the motion maps the animator pushed, the top first, over the character file's, when they changed since the last
    /// frame; maps that can't be found are left out.
    /// </summary>
    public void StackMotions(List<string> pushed, AnimationLibrary library)
    {
        if (Logic is null || SameMotions(pushed))
        {
            return;
        }

        _pushedMotions = pushed.ToArray();
        List<MotionMapFile> maps = new List<MotionMapFile>();
        AddMotions(maps, pushed, library);
        AddMotions(maps, _fileMotions, library);
        MotionStack stack = new MotionStack(maps);
        Logic.SetMotions(stack);
    }

    /// <summary>What the character plays in each scope and its logic, as a save keeps them.</summary>
    public SavedAnimation Save()
    {
        SavedAnimation saved = new SavedAnimation();
        if (Logic is not null)
        {
            saved.Logic = Logic.Snapshot();
        }

        IReadOnlyList<string> scopes = Setup.Graph.Scopes;
        for (int index = 0; index < scopes.Count; index++)
        {
            string scope = scopes[index];
            string? path;
            HeldScope hold;
            bool held = _held.TryGetValue(scope, out hold);
            if (held)
            {
                path = hold.Path;
            }
            else if (Logic is not null && Logic.IsMachineScope(scope))
            {
                path = Logic.GetPlayingPath(scope);
            }
            else
            {
                _played.TryGetValue(scope, out path);
            }

            if (string.IsNullOrEmpty(path))
            {
                continue;
            }

            SamplerState play = Instance.GetPlayState(scope);
            saved.Scopes[scope] = new SavedPlay(path, play.Time, play.Phase, held);
        }

        return saved;
    }

    /// <summary>Plays on where the save left the character, posed again on its next frame; scopes and files it no longer has are passed over.</summary>
    public void Restore(SavedAnimation saved)
    {
        _lastCued.Clear();
        if (saved.Logic is not null && Logic is not null)
        {
            Logic.Restore(saved.Logic);
        }

        IReadOnlyList<string> scopes = Setup.Graph.Scopes;
        foreach (KeyValuePair<string, SavedPlay> pair in saved.Scopes)
        {
            string scope = pair.Key;
            SavedPlay play = pair.Value;
            if (!Contains(scopes, scope))
            {
                continue;
            }

            BoundPlayable? playable = Setup.FindPlayable(play.Plays);
            if (playable is null)
            {
                continue;
            }

            _playedScales |= playable.ScalesJoints;
            Instance.Play(scope, playable.Playable);
            SamplerState state = new SamplerState();
            state.Time = play.Time;
            state.Phase = play.Phase;
            Instance.SetPlayState(scope, state);
            if (play.Held)
            {
                // A timeline that came back already holds the scope with its clip, which now plays on from the save.
                HeldScope claimed;
                if (!_held.TryGetValue(scope, out claimed) || claimed.Path != play.Plays)
                {
                    _held[scope] = new HeldScope(null, play.Plays);
                    if (Logic is not null)
                    {
                        Logic.Hold(scope);
                    }

                    HasUnclaimed = true;
                }
            }
            else if (Logic is null || !Logic.IsMachineScope(scope))
            {
                _played[scope] = play.Plays;
            }
        }

        _posed = false;
    }

    /// <summary>
    /// Takes the frame's animator, place and targets, on the main thread: a frame of no time holds the pose, else motion is
    /// measured, the bound parameters filled and then those the game sets, the procedural inputs set, the machines stepped and what
    /// plays in each other scope changes as the animator asks, and the pose changes unless the animator's speed stops its time and
    /// nothing it reads changed.
    /// </summary>
    public void Prepare(AnimatorDescription description, Vector3 position, Quaternion rotation, Vector3 scale, float seconds)
    {
        if (seconds <= 0 && _posed)
        {
            Changed = false;
            return;
        }

        Speed = description.Speed;
        _seconds = seconds * description.Speed;
        ProceduralInputs inputs = Instance.Inputs;
        inputs.Place = new JointTransform(rotation, position, scale);
        if (description.MeasureMotion)
        {
            Measure(position, rotation, scale, seconds);
        }

        if (Logic is not null)
        {
            float turnRate = float.RadiansToDegrees(_turnRate);
            MeasuredMotion motion = new MeasuredMotion(_speed, _direction, turnRate);
            Logic.Bind(in motion, seconds);
        }

        foreach (KeyValuePair<string, float> pair in GameParameters)
        {
            Instance.SetParameter(pair.Key, pair.Value);
        }

        TakeCuedTags();
        SetTargets();
        TakeCuedTargets();
        if (Logic is not null)
        {
            Logic.Step(_seconds);
        }

        Play(description.Plays, description.Fade);
        Changed = _seconds != 0 || !_posed || Instance.HasChanges;
    }

    /// <summary>
    /// Plays <paramref name="path"/> into the scope for a timeline, in place of the machine or the animator playing there, until
    /// the timeline gives it back; a path the setup can't play fades the scope to rest.
    /// </summary>
    public void PlayHeld(string scope, string path, object owner, float fade, FadeCurve curve)
    {
        Hold(scope, path, owner);
        BoundPlayable? playable = Setup.FindPlayable(path);
        if (playable is null)
        {
            Instance.Stop(scope, fade);
            return;
        }

        _playedScales |= playable.ScalesJoints;
        Instance.Play(scope, playable.Playable, fade, curve);
    }

    /// <summary>Holds the scope for a timeline whose clip already plays there, as after a load.</summary>
    public void KeepHeld(string scope, string path, object owner)
    {
        Hold(scope, path, owner);
    }

    /// <summary>Whether what plays in the scope now is the file at <paramref name="path"/>.</summary>
    public bool IsPlaying(string scope, string path)
    {
        Playable? playing = Instance.GetPlaying(scope);
        BoundPlayable? wanted = Setup.FindPlayable(path);
        return playing is not null && wanted is not null && ReferenceEquals(playing, wanted.Playable);
    }

    /// <summary>
    /// Gives the scope back from the timeline, if it holds it, to the machine or the animator playing there, which plays its own again
    /// over <paramref name="fade"/> seconds.
    /// </summary>
    public void Release(string scope, object? owner, float fade)
    {
        HeldScope held;
        if (!_held.TryGetValue(scope, out held) || !ReferenceEquals(held.Owner, owner))
        {
            return;
        }

        _held.Remove(scope);
        if (Logic is not null && Logic.IsMachineScope(scope))
        {
            Logic.Release(scope, fade);
            return;
        }

        _played.Remove(scope);
        _returns[scope] = fade;
    }

    /// <summary>Gives back the scopes a save left held that no timeline claimed.</summary>
    public void ReleaseUnclaimed()
    {
        HasUnclaimed = false;
        _releasing.Clear();
        foreach (KeyValuePair<string, HeldScope> pair in _held)
        {
            if (pair.Value.Owner is null)
            {
                _releasing.Add(pair.Key);
            }
        }

        for (int index = 0; index < _releasing.Count; index++)
        {
            Release(_releasing[index], null, 0);
        }
    }

    /// <summary>Starts the impulses sent since its last pose, for this pose alone, their world directions turned into skeleton space.</summary>
    public void StartImpulses()
    {
        ProceduralInputs inputs = Instance.Inputs;
        List<StartedImpulse> started = inputs.Impulses;
        started.Clear();
        for (int index = 0; index < PendingImpulses.Count; index++)
        {
            StartedImpulse impulse = PendingImpulses[index];
            Vector3 direction = inputs.DirectionToSkeleton(impulse.Direction);
            started.Add(new StartedImpulse(impulse.Name, direction, impulse.Strength));
        }

        PendingImpulses.Clear();
    }

    /// <summary>
    /// Prepares, on the main thread before the pose is worked out, each trait a node of its graph needs where such a node runs at
    /// its level of detail, on or off screen as it is.
    /// </summary>
    public void PrepareTraits()
    {
        PoseGraph graph = Instance.Graph;
        int lod = Instance.Lod;
        bool onScreen = Instance.OnScreen;
        for (int index = 0; index < _prepared.Length; index++)
        {
            AnimationTrait trait = _prepared[index];
            if (graph.RunsTrait(trait.Slot, lod, onScreen))
            {
                trait.Prepare(Instance, _preparedRigs[index], _preparedStates[index]);
            }
        }
    }

    /// <summary>
    /// Casts a ray down under each foot of a character with feet whose setup stands them, from <see cref="GroundReach"/> above the
    /// floor where the feet were last posed (or rest) to as far below it, at the still and moving bodies, for the ground its feet
    /// node stands them on.
    /// </summary>
    public void FindGround(PhysicsManager physics)
    {
        if (Instance.Rig is null || Instance.Rig.Feet is null || !Instance.Graph.StandsFeet)
        {
            return;
        }

        RigFeet feet = Instance.Rig.Feet;
        ProceduralInputs inputs = Instance.Inputs;
        ReadOnlySpan<JointTransform> rest = Setup.Body.Skeleton.ModelRestPose;
        for (int foot = 0; foot < feet.Count; foot++)
        {
            RigLimb leg = feet.GetLeg(foot);
            Vector3 at = rest[leg.End].Translation;
            if (inputs.HasFeet)
            {
                at = inputs.Feet[foot];
            }

            Vector3 floor = new Vector3(at.X, 0, at.Z);
            Vector3 under = inputs.ToWorld(floor);
            Vector3 origin = under + (Vector3.UnitY * GroundReach);
            Ray ray = new Ray(origin, -Vector3.UnitY);
            RayHit hit;
            if (!physics.Raycast(in ray, GroundReach * 2, GroundLayers, out hit))
            {
                inputs.Ground[foot] = default;
                continue;
            }

            Vector3 local = inputs.ToSkeleton(hit.Point);
            Vector3 facing = inputs.DirectionToSkeleton(hit.Normal);
            Vector3 up = Vector3.Normalize(facing);
            inputs.Ground[foot] = new GroundHit(true, local, up);
        }
    }

    /// <summary>
    /// Works out the frame's pose when it changed, then its pose in model space, its skins and the box the skin stays in; on any
    /// thread, as each character keeps to its own memory.
    /// </summary>
    public void Update()
    {
        if (!Changed && _skinned)
        {
            return;
        }

        if (Changed)
        {
            Instance.Update(_seconds);
            Instance.Evaluate();
            _posed = true;
        }

        PoseBuffer pose = Instance.Pose;
        RigBinding binding = Setup.Binding;
        PoseMath.ToModel(pose, binding.Skeleton.Parents, Model);
        Span<Vector4> scales = Span<Vector4>.Empty;
        if (Scaled)
        {
            scales = Scales;
        }

        binding.ToSkin(Model, _skins, Joints, scales);
        Bounds = Setup.Reach.Measure(_skins);
        ReadOnlySpan<float> channels = pose.Channels;
        int weighed = Math.Min(Morphs.Length, pose.ChannelCount);
        channels.Slice(0, weighed).CopyTo(Morphs);
        _skinned = true;
        PoseVersion++;
    }

    private bool SameMotions(List<string> pushed)
    {
        if (_pushedMotions is null || _pushedMotions.Length != pushed.Count)
        {
            return false;
        }

        for (int index = 0; index < pushed.Count; index++)
        {
            if (!string.Equals(_pushedMotions[index], pushed[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static void AddMotions(List<MotionMapFile> maps, IReadOnlyList<string> paths, AnimationLibrary library)
    {
        for (int index = 0; index < paths.Count; index++)
        {
            MotionMapFile? map = library.FindMotions(paths[index]);
            if (map is not null)
            {
                maps.Add(map);
            }
        }
    }

    private static bool Contains(IReadOnlyList<string> scopes, string scope)
    {
        for (int index = 0; index < scopes.Count; index++)
        {
            if (string.Equals(scopes[index], scope, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Plays what the animator asks in each of the setup's scopes that it changed in and no machine or timeline plays into,
    /// cross-fading but on the first frame.
    /// </summary>
    private void Play(Dictionary<string, string> plays, float fade)
    {
        float over = 0;
        if (_posed)
        {
            over = fade;
        }

        IReadOnlyList<string> scopes = Setup.Graph.Scopes;
        for (int index = 0; index < scopes.Count; index++)
        {
            string scope = scopes[index];
            if (_held.ContainsKey(scope) || (Logic is not null && Logic.IsMachineScope(scope)))
            {
                continue;
            }

            string? wanted;
            string? played;
            plays.TryGetValue(scope, out wanted);
            _played.TryGetValue(scope, out played);
            float back;
            bool returning = _returns.Remove(scope, out back);
            if (!returning && string.Equals(wanted, played, StringComparison.Ordinal))
            {
                continue;
            }

            float blend = over;
            if (returning)
            {
                blend = back;
            }

            BoundPlayable? playable = null;
            if (string.IsNullOrEmpty(wanted))
            {
                _played.Remove(scope);
            }
            else
            {
                _played[scope] = wanted;
                playable = Setup.FindPlayable(wanted);
            }

            if (playable is null)
            {
                Instance.Stop(scope, blend);
                continue;
            }

            _playedScales |= playable.ScalesJoints;
            Instance.Play(scope, playable.Playable, blend);
        }
    }

    /// <summary>Gives the procedural nodes the targets the game names, in the skeleton's space.</summary>
    private void SetTargets()
    {
        ProceduralInputs inputs = Instance.Inputs;
        inputs.ClearTargets();
        foreach (KeyValuePair<string, AnimationTarget> pair in GameTargets)
        {
            AnimationTarget target = pair.Value;
            Give(inputs, pair.Key, in target);
        }
    }

    private void Hold(string scope, string path, object owner)
    {
        _held[scope] = new HeldScope(owner, path);
        _returns.Remove(scope);
        if (Logic is not null && Logic.IsMachineScope(scope))
        {
            Logic.Hold(scope);
        }
    }

    /// <summary>Gives the character the tags the timelines hold on it this frame, and takes off those they no longer hold.</summary>
    private void TakeCuedTags()
    {
        for (int index = 0; index < _cuedTags.Count; index++)
        {
            Tag tag = _cuedTags[index];
            if (!Cue.Tags.Contains(tag))
            {
                Instance.RemoveTag(tag);
            }
        }

        _cuedTags.Clear();
        for (int index = 0; index < Cue.Tags.Count; index++)
        {
            Tag tag = Cue.Tags[index];
            Instance.AddTag(tag);
            _cuedTags.Add(tag);
        }
    }

    /// <summary>
    /// Gives the procedural nodes the timelines' places and warp windows, over the game's targets of the same names; a look or a
    /// reach no longer cued (its timeline cut, its target gone) is given again at its last place as its weight falls to nothing
    /// over <see cref="ReleaseSeconds"/>, unless the game gives a target of its name.
    /// </summary>
    private void TakeCuedTargets()
    {
        ProceduralInputs inputs = Instance.Inputs;
        foreach (KeyValuePair<string, AnimationTarget> pair in Cue.Targets)
        {
            AnimationTarget target = pair.Value;
            Give(inputs, pair.Key, in target);
        }

        _easingNames.Clear();
        _easing.Clear();
        foreach (KeyValuePair<string, AnimationTarget> pair in _lastCued)
        {
            if (!Cue.Targets.ContainsKey(pair.Key))
            {
                AnimationTarget last = pair.Value;
                float weight = last.Weight - (_seconds / ReleaseSeconds);
                _easingNames.Add(pair.Key);
                _easing.Add(new AnimationTarget(last.Position, last.Rotation, last.HasRotation, weight));
            }
        }

        for (int index = 0; index < _easing.Count; index++)
        {
            string name = _easingNames[index];
            AnimationTarget easing = _easing[index];
            if (easing.Weight <= 0)
            {
                _lastCued.Remove(name);
                continue;
            }

            _lastCued[name] = easing;
            RigTarget given;
            if (!inputs.TryGetTarget(name, out given))
            {
                Give(inputs, name, in easing);
            }
        }

        foreach (KeyValuePair<string, AnimationTarget> pair in Cue.Targets)
        {
            _lastCued[pair.Key] = pair.Value;
        }

        foreach (KeyValuePair<string, AnimationTarget> pair in Cue.WarpTargets)
        {
            AnimationTarget target = pair.Value;
            Give(inputs, pair.Key, in target);
        }

        List<OpenWarp> warps = Instance.TimelineWarps;
        warps.Clear();
        warps.AddRange(Cue.Warps);
    }

    private static void Give(ProceduralInputs inputs, string name, in AnimationTarget target)
    {
        Vector3 position = inputs.ToSkeleton(target.Position);
        Quaternion rotation = Quaternion.Identity;
        if (target.HasRotation)
        {
            rotation = inputs.ToSkeleton(target.Rotation);
        }

        RigTarget placed = new RigTarget(position, rotation, target.HasRotation, target.Weight);
        inputs.SetTarget(name, in placed);
    }

    /// <summary>
    /// Measures how the character moved and turned since the frame before, in its own space and units, smoothed over
    /// <see cref="MotionTime"/>; a move longer than a step can be, such as a load, is a jump and not measured.
    /// </summary>
    private void Measure(Vector3 position, Quaternion rotation, Vector3 scale, float seconds)
    {
        Vector3 moved = position - _last;
        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, rotation);
        float yaw = MathF.Atan2(ahead.X, ahead.Z);
        float turned = MathF.IEEERemainder(yaw - _yaw, MathF.Tau);
        bool measured = _measured;
        _last = position;
        _yaw = yaw;
        _measured = true;
        if (!measured || seconds <= 0 || moved.Length() > MaxStepDistance)
        {
            return;
        }

        Quaternion back = Quaternion.Conjugate(rotation);
        Vector3 local = Vector3.Transform(moved, back);
        Vector3 sized = new Vector3(SafeScale(scale.X), SafeScale(scale.Y), SafeScale(scale.Z));
        Vector3 velocity = local / (sized * seconds);
        velocity.Y = 0;
        float share = 1 - MathF.Exp(-seconds / MotionTime);
        _velocity = Vector3.Lerp(_velocity, velocity, share);
        _turnRate += ((turned / seconds) - _turnRate) * share;
        Instance.Inputs.Velocity = _velocity;
        Instance.Inputs.TurnRate = _turnRate;
        _speed = _velocity.Length();
        if (_speed > StillSpeed)
        {
            float radians = MathF.Atan2(_velocity.X, _velocity.Z);
            _direction = float.RadiansToDegrees(radians);
        }

        Instance.SetParameter(AnimatorDescription.SpeedParameter, _speed);
        Instance.SetParameter(AnimatorDescription.DirectionParameter, _direction);
    }

    private static float SafeScale(float scale)
    {
        if (MathF.Abs(scale) < 1e-6f)
        {
            return 1;
        }

        return scale;
    }
}
