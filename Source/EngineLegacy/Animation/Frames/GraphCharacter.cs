using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Playables;
using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>
/// One mesh playing a setup, as an <see cref="Animator"/> asks: its play of the setup's graph, its logic when the setup has
/// parameters or machines, what it last played in each scope the animator plays into, and how it has been moving and turning,
/// which it measures into its Speed and Direction parameters, its bindings and its procedural nodes' inputs, with its place, the
/// targets the game names, the impulses started and the ground under its feet.
/// </summary>
internal sealed class GraphCharacter : Character
{
    public const string SpeedParameter = Animator.SpeedParameter;

    public const string DirectionParameter = Animator.DirectionParameter;

    /// <summary>The seconds measured motion takes to come most of the way to a new speed, so a frame's jitter does not show.</summary>
    private const float MotionTime = 0.1f;

    /// <summary>Below this speed the direction is held, as a character standing still faces no way to go.</summary>
    private const float StillSpeed = 0.05f;

    /// <summary>How far above and below a foot's floor its ray looks for the ground, in metres.</summary>
    private const float GroundReach = 0.6f;

    /// <summary>Seconds a look or a reach the timelines stop cueing takes to ease out from its whole weight.</summary>
    private const float ReleaseSeconds = 0.2f;

    private readonly Dictionary<string, string> _played = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HeldScope> _held = new(StringComparer.Ordinal);
    private readonly Dictionary<string, float> _returns = new(StringComparer.Ordinal);
    private readonly List<Tag> _cuedTags = [];
    private readonly Dictionary<string, AnimationTarget> _lastCued = new(StringComparer.Ordinal);
    private readonly List<(string Name, AnimationTarget Target)> _easing = [];
    private readonly IReadOnlyList<string> _fileMotions;
    private string[]? _pushedMotions;
    private float _seconds;
    private bool _posed;
    private bool _playedScales;
    private bool _measured;
    private Vector3 _last;
    private Vector3 _velocity;
    private float _speed;
    private float _direction;
    private float _yaw;
    private float _turnRate;

    /// <summary>
    /// A character playing the setup, with the character file's rig and motion maps, its logic reading <paramref name="sources"/>
    /// when the setup has any.
    /// </summary>
    public GraphCharacter(Entity entity, string mesh, in Animator animator, CharacterSetup setup, CharacterRig? rig, IReadOnlyList<string> fileMotions, LogicSources sources, int version)
        : base(entity, mesh, setup.Binding, setup.Reach, version)
    {
        SetupPath = animator.Setup;
        SkeletonPath = animator.Skeleton;
        CharacterPath = animator.Character;
        Setup = setup;
        Instance = new PoseGraphInstance(setup.Graph) { Rig = rig };
        _fileMotions = fileMotions;
        PoseGraph graph = setup.Graph;
        if (graph.Machines.Count > 0 || graph.SetupParameters.Count > 0)
        {
            Logic = new CharacterLogic(Instance, setup, sources, entity);
        }
    }

    public string SetupPath { get; }

    /// <summary>The setup file it plays: the animator's, else its character file's.</summary>
    public string PlayedSetup { get; init; } = "";

    public string CharacterPath { get; }

    public string SkeletonPath { get; }

    public CharacterSetup Setup { get; }

    public PoseGraphInstance Instance { get; }

    /// <summary>The setup's parameters and machines played for the character; null for a setup without either.</summary>
    public CharacterLogic? Logic { get; }

    /// <summary>What the timelines give the character this frame.</summary>
    public TimelineCue Cue { get; } = new();

    /// <summary>What its stances read of it, by the limb they reach with, measured at rest at a scale of 1.</summary>
    public Dictionary<string, StanceBody> StanceBodies { get; } = new(StringComparer.Ordinal);

    /// <summary>What a tool holds on the character over the game.</summary>
    public CharacterMocks Mocks { get; } = new();

    /// <summary>Whether a save left scopes held for a timeline that hasn't claimed them yet.</summary>
    public bool HasUnclaimed { get; private set; }

    /// <summary>The animator's speed this frame, which takes the events' delays back into game time.</summary>
    public float Speed { get; private set; } = 1;

    public override bool Scaled => Setup.Scaled || _playedScales || Logic is { ScalesJoints: true };

    protected override PoseBuffer Pose => Instance.Pose;

    /// <summary>
    /// Stacks the motion maps the animator pushed, the top first, over the character file's, when they changed since the last
    /// frame; maps that can't be found are left out.
    /// </summary>
    public void StackMotions(List<string> pushed, AnimationLibrary library)
    {
        if (Logic is null || (_pushedMotions is not null && pushed.SequenceEqual(_pushedMotions, StringComparer.Ordinal)))
        {
            return;
        }

        _pushedMotions = [.. pushed];
        List<MotionMapFile> maps = [];
        AddMotions(maps, pushed, library);
        AddMotions(maps, _fileMotions, library);
        MotionStack stack = new(maps);
        Logic.SetMotions(stack);
    }

    /// <summary>What the character plays in each scope and its logic, as a save keeps them.</summary>
    public SavedAnimation Save()
    {
        SavedAnimation saved = new() { Logic = Logic?.Snapshot() };
        foreach (string scope in Setup.Graph.Scopes)
        {
            string? path;
            bool held = _held.TryGetValue(scope, out HeldScope hold);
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
        if (saved.Logic is { } logic)
        {
            Logic?.Restore(logic);
        }

        IReadOnlyList<string> scopes = Setup.Graph.Scopes;
        foreach ((string scope, SavedPlay play) in saved.Scopes)
        {
            if (!scopes.Contains(scope) || Setup.FindPlayable(play.Plays) is not { } playable)
            {
                continue;
            }

            _playedScales |= playable.ScalesJoints;
            Instance.Play(scope, playable.Playable);
            SamplerState state = new() { Time = play.Time, Phase = play.Phase };
            Instance.SetPlayState(scope, state);
            if (play.Held)
            {
                // A timeline that came back already holds the scope with its clip, which now plays on from the save.
                if (!_held.TryGetValue(scope, out HeldScope claimed) || claimed.Path != play.Plays)
                {
                    _held[scope] = new HeldScope(null, play.Plays);
                    Logic?.Hold(scope);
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
    /// Takes the frame's animator, parameters, place and targets, on the calling thread: a frame of no time holds the pose, else
    /// motion is measured, the bound parameters filled and then those the game sets, the procedural inputs set, the machines
    /// stepped and what plays in each other scope changes as the animator asks, and the pose changes unless the animator's speed
    /// stops its time and nothing it reads changed.
    /// </summary>
    public void Prepare(in Animator animator, bool hasParameters, in AnimationParameters parameters, IReadOnlyList<Tag> owned, in Transform transform, bool hasTargets, in AnimationTargets targets, float seconds)
    {
        if (seconds <= 0 && _posed)
        {
            Changed = false;
            return;
        }

        Speed = animator.Speed;
        _seconds = seconds * animator.Speed;
        ProceduralInputs inputs = Instance.Inputs;
        inputs.Place = new JointTransform(transform.Rotation, transform.Position, transform.Scale);
        if (animator.MeasureMotion)
        {
            Measure(transform, seconds);
        }

        if (Logic is not null)
        {
            float turnRate = float.RadiansToDegrees(_turnRate);
            MeasuredMotion motion = new(_speed, _direction, turnRate);
            Logic.Bind(in motion, seconds);
        }

        if (hasParameters)
        {
            SetParameters(parameters);
        }

        IReadOnlyList<Tag> given = hasParameters ? parameters.Tags : [];
        SetTags(given, owned);
        HoldMocks();
        TakeCuedTags();
        SetTargets(hasTargets, targets);
        TakeCuedTargets();
        Logic?.Step(_seconds);
        Play(animator.Plays, animator.Fade);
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
    public void KeepHeld(string scope, string path, object owner) => Hold(scope, path, owner);

    /// <summary>Whether what plays in the scope now is the file at <paramref name="path"/>.</summary>
    public bool IsPlaying(string scope, string path)
    {
        Playable? playing = Instance.GetPlaying(scope);
        Playable? wanted = Setup.FindPlayable(path)?.Playable;
        return playing is not null && ReferenceEquals(playing, wanted);
    }

    /// <summary>
    /// Gives the scope back from the timeline, if it holds it, to the machine or the animator playing there, which plays its own again
    /// over <paramref name="fade"/> seconds.
    /// </summary>
    public void Release(string scope, object? owner, float fade)
    {
        if (!_held.TryGetValue(scope, out HeldScope held) || !ReferenceEquals(held.Owner, owner))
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
        string[] scopes = [.. _held.Where(static pair => pair.Value.Owner is null).Select(static pair => pair.Key)];
        foreach (string scope in scopes)
        {
            Release(scope, null, 0);
        }
    }

    public override void Update()
    {
        if (!Changed)
        {
            return;
        }

        Instance.Update(_seconds);
        Instance.Evaluate();
        _posed = true;
    }

    /// <summary>Starts the impulses sent for the character since its last update, for this update alone, and empties <paramref name="pending"/>.</summary>
    public void StartImpulses(List<AnimationImpulse>? pending)
    {
        ProceduralInputs inputs = Instance.Inputs;
        inputs.Impulses.Clear();
        if (pending is null)
        {
            return;
        }

        foreach (AnimationImpulse impulse in pending)
        {
            Vector3 direction = inputs.DirectionToSkeleton(impulse.Direction);
            StartedImpulse started = new(impulse.Impulse, direction, impulse.Strength);
            inputs.Impulses.Add(started);
        }

        pending.Clear();
    }

    /// <summary>
    /// Casts a ray down under each foot of a character with feet, from <see cref="GroundReach"/> above the floor where the feet
    /// were last posed (or rest) to as far below it, past the <paramref name="ignored"/> entity's own body, for the ground its feet
    /// node stands them on.
    /// </summary>
    public void FindGround(IGroundProbe probe, Entity ignored)
    {
        RigFeet? feet = Instance.Rig?.Feet;
        if (feet is null)
        {
            return;
        }

        ProceduralInputs inputs = Instance.Inputs;
        ReadOnlySpan<JointTransform> rest = Setup.Body.Skeleton.ModelRestPose;
        for (int foot = 0; foot < feet.Count; foot++)
        {
            RigLimb leg = feet.GetLeg(foot);
            Vector3 at = inputs.HasFeet ? inputs.Feet[foot] : rest[leg.End].Translation;
            Vector3 floor = new(at.X, 0, at.Z);
            Vector3 under = inputs.ToWorld(floor);
            Vector3 origin = under + (Vector3.UnitY * GroundReach);
            Ray ray = new(origin, -Vector3.UnitY);
            if (!probe.FindGround(ray, GroundReach * 2, ignored, out Vector3 point, out Vector3 normal))
            {
                inputs.Ground[foot] = default;
                continue;
            }

            Vector3 local = inputs.ToSkeleton(point);
            Vector3 facing = inputs.DirectionToSkeleton(normal);
            Vector3 up = Vector3.Normalize(facing);
            inputs.Ground[foot] = new GroundHit(true, local, up);
        }
    }

    private static void AddMotions(List<MotionMapFile> maps, IReadOnlyList<string> paths, AnimationLibrary library)
    {
        foreach (string path in paths)
        {
            if (library.FindMotions(path) is { } map)
            {
                maps.Add(map);
            }
        }
    }

    /// <summary>
    /// Plays what the animator asks in each of the setup's scopes that it changed in and no machine plays into, cross-fading but
    /// on the first frame.
    /// </summary>
    private void Play(Dictionary<string, string> plays, float fade)
    {
        float over = _posed ? fade : 0;
        IReadOnlyList<string> scopes = Setup.Graph.Scopes;
        for (int index = 0; index < scopes.Count; index++)
        {
            string scope = scopes[index];
            if (_held.ContainsKey(scope) || (Logic is not null && Logic.IsMachineScope(scope)))
            {
                continue;
            }

            plays.TryGetValue(scope, out string? wanted);
            _played.TryGetValue(scope, out string? played);
            bool returning = _returns.Remove(scope, out float back);
            if (!returning && string.Equals(wanted, played, StringComparison.Ordinal))
            {
                continue;
            }

            float blend = returning ? back : over;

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

    /// <summary>Gives the procedural nodes the targets the game names, in the skeleton's space; a name the game dropped is dropped.</summary>
    private void SetTargets(bool hasTargets, in AnimationTargets targets)
    {
        ProceduralInputs inputs = Instance.Inputs;
        inputs.ClearTargets();
        if (!hasTargets)
        {
            return;
        }

        foreach ((string name, AnimationTarget target) in targets.Targets)
        {
            Vector3 position = inputs.ToSkeleton(target.Position);
            Quaternion rotation = Quaternion.Identity;
            if (target.HasRotation)
            {
                rotation = inputs.ToSkeleton(target.Rotation);
            }

            RigTarget placed = new(position, rotation, target.HasRotation, target.Weight);
            inputs.SetTarget(name, in placed);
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
        foreach (Tag tag in _cuedTags)
        {
            if (!Cue.Tags.Contains(tag))
            {
                Instance.RemoveTag(tag);
            }
        }

        _cuedTags.Clear();
        foreach (Tag tag in Cue.Tags)
        {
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
        foreach ((string name, AnimationTarget target) in Cue.Targets)
        {
            Give(inputs, name, target);
        }

        _easing.Clear();
        foreach ((string name, AnimationTarget last) in _lastCued)
        {
            if (!Cue.Targets.ContainsKey(name))
            {
                float weight = last.Weight - (_seconds / ReleaseSeconds);
                _easing.Add((name, last with { Weight = weight }));
            }
        }

        foreach ((string name, AnimationTarget easing) in _easing)
        {
            if (easing.Weight <= 0)
            {
                _lastCued.Remove(name);
                continue;
            }

            _lastCued[name] = easing;
            if (!inputs.TryGetTarget(name, out _))
            {
                Give(inputs, name, easing);
            }
        }

        foreach ((string name, AnimationTarget target) in Cue.Targets)
        {
            _lastCued[name] = target;
        }

        foreach ((string name, AnimationTarget target) in Cue.WarpTargets)
        {
            Give(inputs, name, target);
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

        RigTarget placed = new(position, rotation, target.HasRotation, target.Weight);
        inputs.SetTarget(name, in placed);
    }

    private void SetParameters(in AnimationParameters parameters)
    {
        foreach ((string name, float value) in parameters.Values)
        {
            Instance.SetParameter(name, value);
        }
    }

    /// <summary>Gives the play the tags the game sets on its parameters, those granted to the character (a modifier's <c>Status.Drunk</c>) and those a tool holds.</summary>
    private void SetTags(IReadOnlyList<Tag> given, IReadOnlyList<Tag> owned)
    {
        if (Mocks.Tags.Count == 0 && owned.Count == 0)
        {
            Instance.SetTags(given);
            return;
        }

        List<Tag> merged = Mocks.Merged;
        merged.Clear();
        merged.AddRange(given);
        AddMissing(merged, owned);
        AddMissing(merged, Mocks.Tags);
        Instance.SetTags(merged);
    }

    private static void AddMissing(List<Tag> tags, IReadOnlyList<Tag> more)
    {
        foreach (Tag tag in more)
        {
            if (!tags.Contains(tag))
            {
                tags.Add(tag);
            }
        }
    }

    /// <summary>Holds the mocked parameters and tags over what the bindings and the game gave.</summary>
    private void HoldMocks()
    {
        foreach ((string name, float value) in Mocks.Parameters)
        {
            Instance.SetParameter(name, value);
        }

        foreach (Tag tag in Mocks.Tags)
        {
            Instance.AddTag(tag);
        }
    }

    /// <summary>Lets go of what a tool held: the mocked tags come off, and the parameters are the bindings' and the game's again.</summary>
    public void ClearMocks()
    {
        foreach (Tag tag in Mocks.Tags)
        {
            Instance.RemoveTag(tag);
        }

        Mocks.Parameters.Clear();
        Mocks.Tags.Clear();
    }

    /// <summary>
    /// Measures how the character moved and turned since the frame before, in its own space and units, smoothed over
    /// <see cref="MotionTime"/>; a move longer than a step can be, such as a load, is a jump and not measured.
    /// </summary>
    private void Measure(in Transform transform, float seconds)
    {
        Vector3 position = transform.Position;
        Vector3 moved = position - _last;
        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, transform.Rotation);
        float yaw = MathF.Atan2(ahead.X, ahead.Z);
        float turned = Wrap(yaw - _yaw);
        bool measured = _measured;
        _last = position;
        _yaw = yaw;
        _measured = true;
        if (!measured || seconds <= 0 || moved.Length() > MotionSmoothing.MaxStepDistance)
        {
            return;
        }

        Quaternion back = Quaternion.Conjugate(transform.Rotation);
        Vector3 local = Vector3.Transform(moved, back);
        Vector3 scale = transform.Scale;
        Vector3 sized = new(SafeScale(scale.X), SafeScale(scale.Y), SafeScale(scale.Z));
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

        Instance.SetParameter(SpeedParameter, _speed);
        Instance.SetParameter(DirectionParameter, _direction);
    }

    /// <summary>The angle brought within half a turn either way.</summary>
    private static float Wrap(float radians) => MathF.IEEERemainder(radians, MathF.Tau);

    private static float SafeScale(float scale) => MathF.Abs(scale) < 1e-6f ? 1 : scale;
}
