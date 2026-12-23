using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Animation;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Character.Stances;

/// <summary>
/// Where a character stands to play a timeline with a <c>stance</c> block, and what it reaches there: the place <c>Stand</c>,
/// where the stance stands its player before the place it names, and <c>Reach</c> at the height that suits the player's body, both
/// for the player of such a timeline; asked by the timeline player before it looks for a place itself.
/// </summary>
public sealed class StanceFinder : PlaceFinder
{
    /// <summary>The place a timeline's character stands on to use a thing, its stance.</summary>
    public const string Stand = "Stand";

    private readonly TimelinePlayer _timelines;
    private readonly ReachTable _reaches;
    private readonly AnimatorTable _animators;
    private readonly AnimationLibrary _library;
    private readonly TransformManager _transforms;
    private readonly EntityManager _entities;

    /// <summary>What a stance reads of a body reaching with each limb, by the rig it is measured on (the skeleton without one), measured the first time it is asked.</summary>
    private readonly Dictionary<object, Dictionary<string, StanceBody>> _bodies = new Dictionary<object, Dictionary<string, StanceBody>>();
    private int _version;

    public StanceFinder(AnimationManager animation, TransformManager transforms, EntityManager entities)
    {
        _timelines = animation.Timelines;
        _reaches = animation.Reaches;
        _animators = animation.Animators;
        _library = animation.Library;
        _transforms = transforms;
        _entities = entities;
        _version = _library.Version;
    }

    public override bool Knows(string name)
    {
        return name == Stand;
    }

    public override bool TryFind(in PlaceAsk ask, out AnimationTarget place)
    {
        place = default;
        if (ask.Timeline is null)
        {
            return false;
        }

        TimelineStance? stance = ask.Timeline.FindBlock(TimelineStance.Name) as TimelineStance;
        if (stance is null)
        {
            return false;
        }

        if (ask.Name == Stand)
        {
            return TryStand(ask.Entity, ask.User, stance, out place);
        }

        if (ask.Name == TimelinePlace.Reach)
        {
            return TryReach(ask.Entity, ask.User, stance, out place);
        }

        return false;
    }

    /// <summary>
    /// Where <paramref name="player"/> stands to play the timeline toward <paramref name="target"/>, coming from <paramref name="from"/>;
    /// false when its character is not known yet, its setup has no such timeline, the timeline has no stance or the target is gone.
    /// </summary>
    public bool TryStance(Entity player, string timeline, Entity target, Vector3 from, out Stance stance)
    {
        stance = default;
        Timeline? found = _timelines.FindTimeline(player, timeline);
        if (found is null)
        {
            return false;
        }

        TimelineStance? wanted = found.FindBlock(TimelineStance.Name) as TimelineStance;
        if (wanted is null || !_entities.IsAlive(target))
        {
            return false;
        }

        int binding = found.FindBinding(wanted.At.Binding);
        Entity at = _timelines.Resolve(found.Bindings[binding], player, target);
        return TrySolve(player, wanted, at, from, out stance);
    }

    /// <summary>Where the user stands to use the entity, by the stance, from where it stands now.</summary>
    private bool TryStand(Entity entity, Entity user, TimelineStance stance, out AnimationTarget place)
    {
        place = default;
        if (!_transforms.Has(user) || _animators.GetSkeleton(user) is null)
        {
            return false;
        }

        Vector3 from = _transforms.GetWorldPosition(user);
        Stance solved;
        if (!TrySolve(user, stance, entity, from, out solved))
        {
            return false;
        }

        place = new AnimationTarget(solved.Position, solved.Rotation, true, 1);
        return true;
    }

    /// <summary>The entity's reach point at the height that suits the user's body, turned into its face from the user's side.</summary>
    private bool TryReach(Entity entity, Entity user, TimelineStance stance, out AnimationTarget place)
    {
        place = default;
        if (!_entities.IsAlive(user) || !_transforms.Has(user) || _animators.GetSkeleton(user) is null)
        {
            return false;
        }

        Vector3 point = _reaches.GetPoint(entity);
        StanceTarget target = _reaches.GetStanceTarget(entity, point);
        Vector3 at = _transforms.GetWorldPosition(user);
        float scale = _transforms.GetLocal(user).Scale.Y;
        StanceBody body = MeasureBody(user, stance.Limb, scale);
        Vector3 fitted = StanceSolver.FitHeight(in body, in target, at.Y);
        place = _timelines.FaceReach(entity, user, fitted, in target);
        return true;
    }

    /// <summary>The user's stance before the place the stance names on <paramref name="at"/>, coming from <paramref name="from"/>.</summary>
    private bool TrySolve(Entity user, TimelineStance wanted, Entity at, Vector3 from, out Stance stance)
    {
        stance = default;
        string name = wanted.At.Place;
        if (name == Stand)
        {
            name = TimelinePlace.Reach;
        }

        AnimationTarget place;
        if (!_timelines.TryPlace(at, name, out place) && !_timelines.TryPlace(at, TimelinePlace.Reach, out place))
        {
            return false;
        }

        Quaternion facing = _transforms.GetWorldRotation(user);
        float scale = _transforms.GetLocal(user).Scale.Y;
        StanceBody body = MeasureBody(user, wanted.Limb, scale);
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

    /// <summary>What a stance reads of the character reaching with the limb, at the size it is drawn; false when its actor is not known yet.</summary>
    public bool TryMeasure(Entity user, string limb, out StanceBody body)
    {
        body = default;
        if (_animators.GetSkeleton(user) is null)
        {
            return false;
        }

        float scale = _transforms.GetLocal(user).Scale.Y;
        body = MeasureBody(user, limb, scale);
        return true;
    }

    /// <summary>What a stance reads of the user's character reaching with the limb, measured once and drawn at <paramref name="scale"/>.</summary>
    private StanceBody MeasureBody(Entity user, string limb, float scale)
    {
        if (_library.Version != _version)
        {
            _bodies.Clear();
            _version = _library.Version;
        }

        Skeleton skeleton = _animators.GetSkeleton(user)!;
        ActorRig? rig = _animators.GetRig(user);
        object key = skeleton;
        if (rig is not null)
        {
            key = rig;
        }

        Dictionary<string, StanceBody>? limbs;
        if (!_bodies.TryGetValue(key, out limbs))
        {
            limbs = new Dictionary<string, StanceBody>(StringComparer.Ordinal);
            _bodies.Add(key, limbs);
        }

        StanceBody body;
        if (!limbs.TryGetValue(limb, out body))
        {
            body = StanceBody.Measure(rig, skeleton, limb, 1);
            limbs.Add(limb, body);
        }

        return body.Scaled(MathF.Abs(scale));
    }
}
