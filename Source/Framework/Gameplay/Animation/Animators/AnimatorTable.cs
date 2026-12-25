using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Logic;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Animation.Animators;

/// <summary>
/// The animated actors, by entity: what each animator asks to play, the values and places the game gives it, and the pose it
/// ended the last frame with: each rig joint's skin as a dual quaternion (two rows a joint), its scales, the morphs' weights and the
/// box the skin stays in. An actor is made from its files on the first frame it is animated, and made again when they change;
/// what the game gave it is kept across. Pattern: data-oriented table.
/// </summary>
public sealed class AnimatorTable
{
    private readonly EntityMap _map = new EntityMap(64);
    private readonly List<Entity> _added = new List<Entity>();
    private readonly TransformManager _transforms;
    private AnimatorDescription[] _descriptions;
    private AnimatedActor?[] _actors;
    private string[] _models;
    private Dictionary<string, float>[] _parameters;
    private Dictionary<string, AnimationTarget>[] _targets;
    private SavedAnimation?[] _restores;
    private int[] _failed;
    private bool[] _offScreen;
    private bool[] _undrawn;
    private int[] _lods;
    private bool[] _realTime;

    public AnimatorTable(TransformManager transforms)
    {
        _transforms = transforms;
        int capacity = _map.Capacity;
        _descriptions = new AnimatorDescription[capacity];
        _actors = new AnimatedActor?[capacity];
        _models = new string[capacity];
        _parameters = new Dictionary<string, float>[capacity];
        _targets = new Dictionary<string, AnimationTarget>[capacity];
        _restores = new SavedAnimation?[capacity];
        _failed = new int[capacity];
        _offScreen = new bool[capacity];
        _undrawn = new bool[capacity];
        _lods = new int[capacity];
        _realTime = new bool[capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>An animator on an entity with a transform, in place of any it had; its actor is made on the next frame.</summary>
    public void Add(Entity entity, AnimatorDescription description)
    {
        if (!_transforms.Has(entity))
        {
            throw new ArgumentException("An animator's entity has a transform.", nameof(entity));
        }

        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = _map.Add(entity);
            if (row == _descriptions.Length)
            {
                Grow();
            }

            _parameters[row] = new Dictionary<string, float>(StringComparer.Ordinal);
            _targets[row] = new Dictionary<string, AnimationTarget>(StringComparer.Ordinal);
            _transforms.SetCarrier(entity, CarrierReason.Animator, true);
        }
        else
        {
            _parameters[row].Clear();
            _targets[row].Clear();
        }

        _descriptions[row] = description;
        _added.Add(entity);
        _actors[row] = null;
        _models[row] = "";
        _restores[row] = null;
        _failed[row] = -1;
        _offScreen[row] = false;
        _undrawn[row] = false;
        _lods[row] = 0;
        _realTime[row] = false;
    }

    public bool Remove(Entity entity)
    {
        int row;
        int moved;
        if (!_map.Remove(entity, out row, out moved))
        {
            return false;
        }

        if (row != moved)
        {
            _descriptions[row] = _descriptions[moved];
            _actors[row] = _actors[moved];
            _models[row] = _models[moved];
            _parameters[row] = _parameters[moved];
            _targets[row] = _targets[moved];
            _restores[row] = _restores[moved];
            _failed[row] = _failed[moved];
            _offScreen[row] = _offScreen[moved];
            _undrawn[row] = _undrawn[moved];
            _lods[row] = _lods[moved];
            _realTime[row] = _realTime[moved];
        }

        _descriptions[moved] = null!;
        _actors[moved] = null;
        _models[moved] = null!;
        _parameters[moved] = null!;
        _targets[moved] = null!;
        _restores[moved] = null;
        _transforms.SetCarrier(entity, CarrierReason.Animator, false);
        return true;
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    /// <summary>What the animator asks for; a change to it shows from the next frame, and a change of its files makes the actor again.</summary>
    public AnimatorDescription GetDescription(Entity entity)
    {
        return _descriptions[RowOf(entity)];
    }

    /// <summary>Whether its actor was made and posed at least once.</summary>
    public bool IsPosed(Entity entity)
    {
        AnimatedActor? actor = _actors[RowOf(entity)];
        return actor is not null && actor.PoseVersion > 0;
    }

    /// <summary>The model whose rig is skinned, as the actor was made; empty before.</summary>
    public string GetModel(Entity entity)
    {
        return _models[RowOf(entity)];
    }

    /// <summary>A value that wins over the setup's bindings and measured motion each frame until cleared.</summary>
    public void SetParameter(Entity entity, string name, float value)
    {
        _parameters[RowOf(entity)][name] = value;
    }

    public bool ClearParameter(Entity entity, string name)
    {
        return _parameters[RowOf(entity)].Remove(name);
    }

    /// <summary>The value the actor's graph read last frame; before its first frame, the game's value, else 0.</summary>
    public float GetParameter(Entity entity, string name)
    {
        int row = RowOf(entity);
        AnimatedActor? actor = _actors[row];
        if (actor is not null)
        {
            return actor.Instance.GetParameter(name);
        }

        float value;
        _parameters[row].TryGetValue(name, out value);
        return value;
    }

    /// <summary>A place its procedural nodes reach for or look at, by the name they read (a limb's, <see cref="AnimationTargets.Look"/>, a warp's), in the world.</summary>
    public void SetTarget(Entity entity, string name, in AnimationTarget target)
    {
        _targets[RowOf(entity)][name] = target;
    }

    public bool ClearTarget(Entity entity, string name)
    {
        return _targets[RowOf(entity)].Remove(name);
    }

    /// <summary>Starts the actor's impulse of that name (a hit, a flinch) on its next pose, coming from <paramref name="direction"/> in the world; false while it has no actor.</summary>
    public bool SendImpulse(Entity entity, string name, Vector3 direction, float strength)
    {
        AnimatedActor? actor = _actors[RowOf(entity)];
        if (actor is null)
        {
            return false;
        }

        actor.PendingImpulses.Add(new StartedImpulse(name, direction, strength));
        return true;
    }

    /// <summary>The state the machine is in, or empty before its first step or for a machine the setup has not.</summary>
    public string GetState(Entity entity, string machine)
    {
        AnimatedActor? actor = _actors[RowOf(entity)];
        if (actor is null || actor.Logic is null)
        {
            return "";
        }

        return actor.Logic.GetState(machine);
    }

    /// <summary>The actor's pose graph as it plays, for tools that show it live; null before the actor is made.</summary>
    public PoseGraphInstance? GetInstance(Entity entity)
    {
        AnimatedActor? actor = Find(entity);
        if (actor is null)
        {
            return null;
        }

        return actor.Instance;
    }

    /// <summary>The actor's machines as they run, for tools that show them live; null before the actor is made or for a setup with none.</summary>
    public ActorLogic? GetLogic(Entity entity)
    {
        AnimatedActor? actor = Find(entity);
        if (actor is null)
        {
            return null;
        }

        return actor.Logic;
    }

    /// <summary>The setup file the actor plays; empty before the actor is made.</summary>
    public string GetSetupPath(Entity entity)
    {
        AnimatedActor? actor = Find(entity);
        if (actor is null)
        {
            return "";
        }

        return actor.PlayedSetupPath;
    }

    /// <summary>Each rig joint's skin as a dual quaternion, two rows a joint (real, then dual), as last posed; empty before.</summary>
    public ReadOnlySpan<Vector4> GetPose(Entity entity)
    {
        AnimatedActor? actor = _actors[RowOf(entity)];
        if (actor is null)
        {
            return ReadOnlySpan<Vector4>.Empty;
        }

        return actor.Joints;
    }

    /// <summary>
    /// The skin of the animator in that row of <see cref="Entities"/>, in one look-up; false while it has no actor or has not
    /// been posed.
    /// </summary>
    public bool GetSkin(int row, out AnimatorSkin skin)
    {
        skin = new AnimatorSkin();
        AnimatedActor? actor = _actors[row];
        if (actor is null || actor.PoseVersion == 0)
        {
            skin.Morphs = Array.Empty<float>();
            return false;
        }

        skin.Joints = actor.Joints;
        skin.JointCount = actor.Joints.Length / 2;
        if (actor.Scaled)
        {
            skin.Scales = actor.Scales;
        }

        skin.Morphs = actor.Morphs;
        skin.Version = actor.PoseVersion;
        skin.Bounds = actor.Bounds;
        return true;
    }

    /// <summary>Each rig joint's skin scale, as last posed; ones while nothing scales.</summary>
    public ReadOnlySpan<Vector4> GetScales(Entity entity)
    {
        AnimatedActor? actor = _actors[RowOf(entity)];
        if (actor is null)
        {
            return ReadOnlySpan<Vector4>.Empty;
        }

        return actor.Scales;
    }

    public ReadOnlySpan<float> GetMorphWeights(Entity entity)
    {
        AnimatedActor? actor = _actors[RowOf(entity)];
        if (actor is null)
        {
            return ReadOnlySpan<float>.Empty;
        }

        return actor.Morphs;
    }

    /// <summary>The pose in the skeleton's space, joint by joint, as last posed.</summary>
    public ReadOnlySpan<JointTransform> GetModelPose(Entity entity)
    {
        AnimatedActor? actor = _actors[RowOf(entity)];
        if (actor is null)
        {
            return ReadOnlySpan<JointTransform>.Empty;
        }

        return actor.Model;
    }

    /// <summary>The skeleton the entity's actor is posed on; null for an entity without an animator or whose actor is not made yet.</summary>
    public Skeleton? GetSkeleton(Entity entity)
    {
        AnimatedActor? actor = Find(entity);
        if (actor is null)
        {
            return null;
        }

        return actor.Setup.Graph.Body.Skeleton;
    }

    /// <summary>The procedural set-up of the entity's actor file on its body; null without an actor file or an actor made yet.</summary>
    public ActorRig? GetRig(Entity entity)
    {
        AnimatedActor? actor = Find(entity);
        if (actor is null)
        {
            return null;
        }

        return actor.Instance.Rig;
    }

    /// <summary>What the entity's actor keeps of the trait at the slot; null for nothing or an actor not made yet.</summary>
    public object? GetTrait(Entity entity, int slot)
    {
        AnimatedActor? actor = Find(entity);
        if (actor is null)
        {
            return null;
        }

        return actor.Instance.Inputs.GetTrait(slot);
    }

    /// <summary>The box, in the model's space, the skin stays in, as last posed.</summary>
    public Bounds GetBounds(Entity entity)
    {
        AnimatedActor? actor = _actors[RowOf(entity)];
        if (actor is null)
        {
            return Bounds.Empty;
        }

        return actor.Bounds;
    }

    /// <summary>Moves on each frame the pose changed; 0 before the first.</summary>
    public int GetPoseVersion(Entity entity)
    {
        AnimatedActor? actor = _actors[RowOf(entity)];
        if (actor is null)
        {
            return 0;
        }

        return actor.PoseVersion;
    }

    /// <summary>Where a joint of the skeleton is in the world, as last posed and as the entity stands now; false for a joint it has not.</summary>
    public bool TryGetJoint(Entity entity, string joint, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.Zero;
        rotation = Quaternion.Identity;
        AnimatedActor? actor = _actors[RowOf(entity)];
        if (actor is null || actor.PoseVersion == 0)
        {
            return false;
        }

        int index = actor.Setup.Binding.Skeleton.Find(joint);
        if (index < 0)
        {
            return false;
        }

        JointTransform placed = actor.Model[index];
        ToWorld(entity, in placed, Vector3.Zero, Quaternion.Identity, out position, out rotation);
        return true;
    }

    /// <summary>Whether the game drew it last frame; nodes that only show run while it is on screen. True until told.</summary>
    public void SetOnScreen(Entity entity, bool onScreen)
    {
        _offScreen[RowOf(entity)] = !onScreen;
    }

    public bool IsOnScreen(Entity entity)
    {
        return !_offScreen[RowOf(entity)];
    }

    /// <summary>
    /// Whether anything drew it last frame, a view, a shadow or the rays; one nothing drew plays on but is posed only now and then.
    /// True until told.
    /// </summary>
    public void SetDrawn(Entity entity, bool drawn)
    {
        _undrawn[RowOf(entity)] = !drawn;
    }

    public bool IsDrawn(Entity entity)
    {
        return !_undrawn[RowOf(entity)];
    }

    /// <summary>Whether its skins need their scales (<see cref="GetScales"/>): its rig, its body, a clip it played or its machines scale a joint.</summary>
    public bool IsScaled(Entity entity)
    {
        AnimatedActor? actor = _actors[RowOf(entity)];
        return actor is not null && actor.Scaled;
    }

    /// <summary>The level of detail it is posed at, 0 the nearest.</summary>
    public void SetLod(Entity entity, int lod)
    {
        _lods[RowOf(entity)] = lod;
    }

    /// <summary>Whether it plays by real seconds, paused or not, as an actor on a menu's stage does; false (the game's seconds) until told.</summary>
    public void SetRealTime(Entity entity, bool realTime)
    {
        _realTime[RowOf(entity)] = realTime;
    }

    public bool IsRealTime(Entity entity)
    {
        return _realTime[RowOf(entity)];
    }

    /// <summary>The seconds into what plays in the scope of the entity's actor; 0 for an actor not made yet or a scope its setup lacks.</summary>
    public float GetTime(Entity entity, string scope)
    {
        AnimatedActor? actor = Find(entity);
        if (actor is null || !HasScope(actor, scope))
        {
            return 0;
        }

        return actor.Instance.GetTime(scope);
    }

    /// <summary>Puts what plays in the scope at the seconds, as a scrub does (a cut), shown at the next update; false for an actor not made yet or a scope its setup lacks.</summary>
    public bool SetTime(Entity entity, string scope, float seconds)
    {
        AnimatedActor? actor = Find(entity);
        if (actor is null || !HasScope(actor, scope))
        {
            return false;
        }

        actor.Instance.SetTime(scope, seconds);
        return true;
    }

    /// <summary>Puts what plays in the scope at the phase, as a scrub of a blend space's phases does; false for an actor not made yet or a scope its setup lacks.</summary>
    public bool SetPhase(Entity entity, string scope, float phase)
    {
        AnimatedActor? actor = Find(entity);
        if (actor is null || !HasScope(actor, scope))
        {
            return false;
        }

        actor.Instance.SetPhase(scope, phase);
        return true;
    }

    private static bool HasScope(AnimatedActor actor, string scope)
    {
        IReadOnlyList<string> scopes = actor.Setup.Graph.Scopes;
        for (int index = 0; index < scopes.Count; index++)
        {
            if (scopes[index] == scope)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Plays on where a save left the actor, on its next frame.</summary>
    internal void Restore(Entity entity, SavedAnimation saved)
    {
        _restores[RowOf(entity)] = saved;
    }

    /// <summary>What a save keeps of the actor, what it plays and its logic; a restore not taken yet while it has none.</summary>
    internal SavedAnimation? Save(Entity entity)
    {
        int row = RowOf(entity);
        AnimatedActor? actor = _actors[row];
        if (actor is null)
        {
            return _restores[row];
        }

        return actor.Save();
    }

    /// <summary>The values the game gave it, by name.</summary>
    internal Dictionary<string, float> GetParameters(Entity entity)
    {
        return _parameters[RowOf(entity)];
    }

    /// <summary>The places the game gave it, by name.</summary>
    internal Dictionary<string, AnimationTarget> GetTargets(Entity entity)
    {
        return _targets[RowOf(entity)];
    }

    internal AnimatedActor? Find(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return null;
        }

        return _actors[row];
    }

    internal AnimatorDescription GetDescriptionAt(int row)
    {
        return _descriptions[row];
    }

    /// <summary>The entity's row, -1 for an entity with no animator.</summary>
    internal int FindRow(Entity entity)
    {
        return _map.GetRow(entity);
    }

    internal AnimatedActor? GetActorAt(int row)
    {
        return _actors[row];
    }

    internal void SetActorAt(int row, AnimatedActor? actor, string model, int failedVersion)
    {
        _actors[row] = actor;
        _models[row] = model;
        _failed[row] = failedVersion;
    }

    /// <summary>Whether the entity has an animator whose actor is still to be made, rather than one its files could not make.</summary>
    internal bool AwaitsActor(Entity entity)
    {
        int row = _map.GetRow(entity);
        return row >= 0 && _actors[row] is null && _failed[row] < 0;
    }

    internal int GetFailedAt(int row)
    {
        return _failed[row];
    }

    internal Dictionary<string, float> GetParametersAt(int row)
    {
        return _parameters[row];
    }

    internal Dictionary<string, AnimationTarget> GetTargetsAt(int row)
    {
        return _targets[row];
    }

    /// <summary>The entities given animators since the last call, whose actors the next frame makes before its timelines start.</summary>
    internal List<Entity> TakeAdded()
    {
        return _added;
    }

    internal SavedAnimation? TakeRestoreAt(int row)
    {
        SavedAnimation? saved = _restores[row];
        _restores[row] = null;
        return saved;
    }

    internal bool IsOnScreenAt(int row)
    {
        return !_offScreen[row];
    }

    internal bool IsDrawnAt(int row)
    {
        return !_undrawn[row];
    }

    internal int GetLodAt(int row)
    {
        return _lods[row];
    }

    internal bool IsRealTimeAt(int row)
    {
        return _realTime[row];
    }

    /// <summary>A joint's place in the skeleton's space turned into the world as the entity stands, moved by an offset in the joint's frame and turned after.</summary>
    internal void ToWorld(Entity entity, in JointTransform joint, Vector3 offset, Quaternion turn, out Vector3 position, out Quaternion rotation)
    {
        ref readonly Matrix4x4 world = ref _transforms.GetWorld(entity);
        Quaternion facing = _transforms.GetWorldRotation(entity);
        Vector3 scale = PlaceMath.GetScale(in world);
        Vector3 scaled = joint.Translation * scale;
        Vector3 turned = Vector3.Transform(scaled, facing);
        Quaternion jointRotation = facing * joint.Rotation;
        Quaternion placed = Quaternion.Normalize(jointRotation);
        Vector3 moved = Vector3.Transform(offset, placed);
        Quaternion hung = placed * turn;
        position = world.Translation + turned + moved;
        rotation = Quaternion.Normalize(hung);
    }

    private int RowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity has no animator.", nameof(entity));
        }

        return row;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow()
    {
        int size = _descriptions.Length * 2;
        Array.Resize(ref _descriptions, size);
        Array.Resize(ref _actors, size);
        Array.Resize(ref _models, size);
        Array.Resize(ref _parameters, size);
        Array.Resize(ref _targets, size);
        Array.Resize(ref _restores, size);
        Array.Resize(ref _failed, size);
        Array.Resize(ref _offScreen, size);
        Array.Resize(ref _undrawn, size);
        Array.Resize(ref _lods, size);
        Array.Resize(ref _realTime, size);
    }
}
