using System.Numerics;

using Arch.Core;

using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Poses;
using FlickerVoid.Engine.Runtime.Components;
using FlickerVoid.Engine.Runtime.Entities;

namespace FlickerVoid.Engine.Animation.Frames;

/// <summary>
/// One mesh playing a setup, as an <see cref="Animator"/> asks: its play of the setup's graph, what it last played in each
/// scope, and how it has been moving, which it measures into its Speed and Direction parameters.
/// </summary>
internal sealed class GraphCharacter : Character
{
    public const string SpeedParameter = Animator.SpeedParameter;

    public const string DirectionParameter = Animator.DirectionParameter;

    /// <summary>The seconds measured motion takes to come most of the way to a new speed, so a frame's jitter does not show.</summary>
    private const float MotionTime = 0.1f;

    /// <summary>Below this speed the direction is held, as a character standing still faces no way to go.</summary>
    private const float StillSpeed = 0.05f;

    private readonly Dictionary<string, string> _played = new(StringComparer.Ordinal);
    private float _seconds;
    private bool _posed;
    private bool _playedScales;
    private bool _measured;
    private Vector3 _last;
    private Vector3 _velocity;
    private float _direction;

    public GraphCharacter(Entity entity, string mesh, string setupPath, string skeletonPath, CharacterSetup setup, int version)
        : base(entity, mesh, setup.Binding, setup.Reach, version)
    {
        SetupPath = setupPath;
        SkeletonPath = skeletonPath;
        Setup = setup;
        Instance = new PoseGraphInstance(setup.Graph);
    }

    public string SetupPath { get; }

    public string SkeletonPath { get; }

    public CharacterSetup Setup { get; }

    public PoseGraphInstance Instance { get; }

    /// <summary>The animator's speed this frame, which takes the events' delays back into game time.</summary>
    public float Speed { get; private set; } = 1;

    public override bool Scaled => Setup.Scaled || _playedScales;

    protected override PoseBuffer Pose => Instance.Pose;

    /// <summary>
    /// Takes the frame's animator, parameters and place, on the calling thread: a frame of no time holds the pose, else what plays
    /// in each scope changes as the animator asks, measured motion and the parameters are set, and the pose changes unless the
    /// animator's speed stops its time and nothing it reads changed.
    /// </summary>
    public void Prepare(in Animator animator, bool hasParameters, in AnimationParameters parameters, in Transform transform, float seconds)
    {
        if (seconds <= 0 && _posed)
        {
            Changed = false;
            return;
        }

        Speed = animator.Speed;
        _seconds = seconds * animator.Speed;
        if (animator.MeasureMotion)
        {
            Measure(transform, seconds);
        }

        if (hasParameters)
        {
            SetParameters(parameters);
        }

        Play(animator.Plays, animator.Fade);
        Changed = _seconds != 0 || !_posed || Instance.HasChanges;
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

    /// <summary>Plays what the animator asks in each of the setup's scopes that it changed in, cross-fading but on the first frame.</summary>
    private void Play(Dictionary<string, string> plays, float fade)
    {
        float over = _posed ? fade : 0;
        IReadOnlyList<string> scopes = Setup.Graph.Scopes;
        for (int index = 0; index < scopes.Count; index++)
        {
            string scope = scopes[index];
            plays.TryGetValue(scope, out string? wanted);
            _played.TryGetValue(scope, out string? played);
            if (string.Equals(wanted, played, StringComparison.Ordinal))
            {
                continue;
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
                Instance.Stop(scope, over);
                continue;
            }

            _playedScales |= playable.ScalesJoints;
            Instance.Play(scope, playable.Playable, over);
        }
    }

    private void SetParameters(in AnimationParameters parameters)
    {
        foreach ((string name, float value) in parameters.Values)
        {
            Instance.SetParameter(name, value);
        }

        Instance.SetTags(parameters.Tags);
    }

    /// <summary>
    /// Measures how the character moved since the frame before, in its own space and units, smoothed over <see cref="MotionTime"/>;
    /// a move longer than a step can be, such as a load, is a jump and not measured.
    /// </summary>
    private void Measure(in Transform transform, float seconds)
    {
        Vector3 position = transform.Position;
        Vector3 moved = position - _last;
        bool measured = _measured;
        _last = position;
        _measured = true;
        if (!measured || seconds <= 0 || moved.Length() > MotionSmoothing.MaxStepDistance)
        {
            return;
        }

        Quaternion back = Quaternion.Conjugate(transform.Rotation);
        Vector3 turned = Vector3.Transform(moved, back);
        Vector3 scale = transform.Scale;
        Vector3 sized = new(SafeScale(scale.X), SafeScale(scale.Y), SafeScale(scale.Z));
        Vector3 velocity = turned / (sized * seconds);
        velocity.Y = 0;
        float share = 1 - MathF.Exp(-seconds / MotionTime);
        _velocity = Vector3.Lerp(_velocity, velocity, share);
        float speed = _velocity.Length();
        if (speed > StillSpeed)
        {
            float radians = MathF.Atan2(_velocity.X, _velocity.Z);
            _direction = float.RadiansToDegrees(radians);
        }

        Instance.SetParameter(SpeedParameter, speed);
        Instance.SetParameter(DirectionParameter, _direction);
    }

    private static float SafeScale(float scale) => MathF.Abs(scale) < 1e-6f ? 1 : scale;
}
