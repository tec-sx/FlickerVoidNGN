using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Interaction.Debugging;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Physics;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>
/// The interactor's trace: a sphere swept from its eyes or along the camera's line of sight, the interactables it meets scored by how
/// near the line of sight and how close they are, scaled by their weight, the best that passes the occlusion test (the safe trace,
/// a line from the trace's start to the point the interactable says must be seen) becoming the focus.
/// </summary>
public sealed partial class InteractionSystem
{
    /// <summary>How much the current focus's score is raised, so the focus doesn't flicker between near-equal candidates.</summary>
    private const float FocusBias = 1.1f;

    private readonly List<RayHit> _hits = [];
    private readonly List<Entity> _nested = [];

    /// <summary>
    /// Where the focus indicator of an interactable shows, in the world: the middle, top or bottom of the box its bodies (its own and
    /// its nested entities') take up, as its definition anchors it, moved by its offset in its space; where it stands without bodies.
    /// </summary>
    public Vector3 GetFocusPoint(Entity target)
    {
        if (!IsInteractable(target) || !World.TryGet(target, out Transform transform))
        {
            return Vector3.Zero;
        }

        InteractableDefinition definition = World.Get<ActiveInteractable>(target).Definition;
        Vector3 location = transform.Position;
        Bounds bounds = GetBounds(target);
        if (!bounds.IsEmpty)
        {
            location = bounds.Center;
            if (definition.FocusIndicatorAnchor == FocusIndicatorAnchor.Top)
            {
                location.Y = bounds.Max.Y;
            }
            else if (definition.FocusIndicatorAnchor == FocusIndicatorAnchor.Bottom)
            {
                location.Y = bounds.Min.Y;
            }
        }

        Vector3 offset = Vector3.Transform(definition.FocusIndicatorOffset, transform.Rotation);
        return location + offset;
    }

    /// <summary>The box the bodies of the entity and of those nested under it take up; empty when none has a body.</summary>
    public Bounds GetBounds(Entity target)
    {
        Bounds bounds = Bounds.Empty;
        if (FindPhysics() is not { } physics)
        {
            return bounds;
        }

        if (physics.TryGetBounds(target, out Bounds own))
        {
            bounds = own;
        }

        TransformHierarchy.CollectDescendants(World, target, _nested);
        foreach (Entity entity in _nested)
        {
            if (FindInteractableOwner(entity) == target && physics.TryGetBounds(entity, out Bounds part))
            {
                bounds = bounds.Include(part);
            }
        }

        return bounds;
    }

    private void Trace(Entity interactor, ActiveInteractor active)
    {
        IPhysicsSystem? physics = FindPhysics();
        if (physics is null || !TryGetView(interactor, active, out TraceView view))
        {
            if (World.Has<InteractorFocus>(interactor))
            {
                Release(interactor);
                RefreshOffers(interactor, force: true);
            }

            return;
        }

        InteractorDetection detection = active.Detection;
        Ray ray = new(view.Start, view.Direction);
        physics.SphereCast(ray, detection.TraceRadius, detection.TraceRange, active.Ignored, _hits);

        TryGetFocus(interactor, out Entity current);
        Entity best = Entity.Null;
        float bestScore = -1;
        foreach (RayHit hit in _hits)
        {
            Entity candidate = FindInteractableOwner(hit.Entity);
            if (!IsCandidate(candidate, active))
            {
                continue;
            }

            float score = Score(candidate, hit, view, detection, physics);
            if (candidate == current)
            {
                score *= FocusBias;
            }

            if (score <= bestScore || IsOccluded(interactor, active.Ignored, view.Start, candidate, hit, physics))
            {
                continue;
            }

            bestScore = score;
            best = candidate;
        }

        Vector3 end = view.Start + (view.Direction * detection.TraceRange);
        DebugTrace trace = new(view.Start, end, detection.TraceRadius, view.CameraDirection);
        Debug.RecordTrace(interactor, trace, _hits);
        if (best == current)
        {
            return;
        }

        SetFocus(interactor, best);
        RefreshOffers(interactor, force: true);
    }

    private bool IsCandidate(Entity candidate, ActiveInteractor active)
    {
        if (candidate == Entity.Null)
        {
            return false;
        }

        ActiveInteractable interactable = World.Get<ActiveInteractable>(candidate);
        InteractableDefinition definition = interactable.Definition;
        return interactable.CanInteract && definition.Channel == active.Detection.Channel && definition.Accepts(active.Kind);
    }

    /// <summary>
    /// The candidate's score: its weight times one, plus how near the camera's line of sight it is (measured to the point of its
    /// body's box nearest that line, so a door counts as aligned whenever the view passes through it), plus how close the hit is.
    /// </summary>
    private float Score(Entity candidate, RayHit hit, TraceView view, InteractorDetection detection, IPhysicsSystem physics)
    {
        Vector3 focus = hit.Point;
        if (physics.TryGetBounds(hit.Entity, out Bounds bounds))
        {
            Vector3 toCenter = bounds.Center - view.CameraLocation;
            float along = Vector3.Dot(toCenter, view.CameraDirection);
            Vector3 onViewLine = view.CameraLocation + (view.CameraDirection * along);
            focus = Vector3.Clamp(onViewLine, bounds.Min, bounds.Max);
        }

        Vector3 toFocus = focus - view.CameraLocation;
        float angle = 0;
        if (toFocus.LengthSquared() > 1e-8f)
        {
            Vector3 direction = Vector3.Normalize(toFocus);
            float cosine = Math.Clamp(Vector3.Dot(view.CameraDirection, direction), -1, 1);
            angle = float.RadiansToDegrees(MathF.Acos(cosine));
        }

        float limit = Math.Clamp(detection.AlignmentAngle, InteractorDetection.MinAlignmentAngle, InteractorDetection.MaxAlignmentAngle);
        float alignment = Math.Clamp(1 - (angle / limit), 0, 1);
        float closeness = Math.Clamp(1 - (hit.Distance / detection.TraceRange), 0, 1);
        int weight = World.Get<ActiveInteractable>(candidate).Definition.DetectionWeight;
        return weight * (1 + (detection.AlignmentWeight * alignment) + (detection.DistanceWeight * closeness));
    }

    /// <summary>
    /// The occlusion test: whether a line from the trace's start to the point of the candidate its definition names (where the trace
    /// met it, its focus point, or a nested socket) meets something else first, passing through what the trace ignores.
    /// </summary>
    private bool IsOccluded(Entity interactor, IReadOnlyCollection<Entity> ignored, Vector3 start, Entity candidate, RayHit hit, IPhysicsSystem physics)
    {
        InteractableDefinition definition = World.Get<ActiveInteractable>(candidate).Definition;
        Vector3 point;
        switch (definition.Occlusion)
        {
            case OcclusionMode.None:
                return false;
            case OcclusionMode.Location:
                point = GetFocusPoint(candidate);
                break;
            case OcclusionMode.Socket:
                point = GetSocketPoint(candidate, definition.OcclusionSocket);
                break;
            default:
                point = hit.Point;
                break;
        }

        Vector3 toPoint = point - start;
        float distance = toPoint.Length();
        if (distance < 1e-4f)
        {
            return false;
        }

        Ray line = new(start, toPoint / distance);
        RayHit? met = null;
        bool blocked = false;
        if (physics.RayCast(line, distance, ignored, out RayHit occluder))
        {
            met = occluder;
            Entity owner = FindInteractableOwner(occluder.Entity);
            blocked = owner != candidate && occluder.Entity != candidate;
        }

        Debug.RecordOcclusion(interactor, candidate, met);
        return blocked;
    }

    /// <summary>Where the candidate's nested entity of the name stands; its focus point when it has none.</summary>
    private Vector3 GetSocketPoint(Entity candidate, string socket)
    {
        TransformHierarchy.CollectDescendants(World, candidate, _nested);
        foreach (Entity entity in _nested)
        {
            bool child = TransformHierarchy.TryGetParent(World, entity, out Entity parent) && parent == candidate;
            if (child && World.TryGet(entity, out EntityName name) && name.Value == socket && World.TryGet(entity, out Transform transform))
            {
                return transform.Position;
            }
        }

        return GetFocusPoint(candidate);
    }

    /// <summary>The interactable the entity is, or the nearest it is nested under, such as a door's panel's door; null when none.</summary>
    public Entity FindInteractableOwner(Entity entity)
    {
        Entity current = entity;
        for (int depth = 0; depth < 32 && current != Entity.Null && World.IsAlive(current); depth++)
        {
            if (World.Has<ActiveInteractable>(current))
            {
                return current;
            }

            if (!TransformHierarchy.TryGetParent(World, current, out Entity parent))
            {
                return Entity.Null;
            }

            current = parent;
        }

        return Entity.Null;
    }

    /// <summary>
    /// Where the trace starts and which way it goes: from the interactor's eyes the way it faces, or along the camera's line of sight
    /// from level with its eyes; moved by the mode's offset in that view's space. The camera's view scores the candidates either way,
    /// or the interactor's own without a camera.
    /// </summary>
    private bool TryGetView(Entity interactor, ActiveInteractor active, out TraceView view)
    {
        view = default;
        if (!World.TryGet(interactor, out Transform transform))
        {
            return false;
        }

        Interactor settings = World.Get<Interactor>(interactor);
        Vector3 eyes = transform.Position + (Vector3.UnitY * settings.EyeHeight);
        Vector3 facing = Vector3.Transform(Vector3.UnitZ, transform.Rotation);
        Vector3 cameraLocation = eyes;
        Vector3 cameraDirection = facing;
        if (ActiveCamera.Find(World) is RenderCamera camera)
        {
            cameraLocation = camera.Transform.Position;
            cameraDirection = Vector3.Transform(-Vector3.UnitZ, camera.Transform.Rotation);
        }

        InteractorDetection detection = active.Detection;
        Vector3 start = eyes;
        Vector3 direction = facing;
        if (detection.TraceOrigin == TraceOrigin.Camera)
        {
            Vector3 toEyes = eyes - cameraLocation;
            float along = MathF.Max(Vector3.Dot(toEyes, cameraDirection), 0);
            start = cameraLocation + (cameraDirection * along);
            direction = cameraDirection;
        }

        Vector3 right = Vector3.Cross(direction, Vector3.UnitY);
        if (right.LengthSquared() < 1e-6f)
        {
            right = Vector3.UnitX;
        }

        right = Vector3.Normalize(right);
        Vector3 up = Vector3.Cross(right, direction);
        Vector3 offset = detection.TraceOffset;
        start += (right * offset.X) + (up * offset.Y) + (direction * offset.Z);
        view = new TraceView(start, direction, cameraLocation, cameraDirection);
        return true;
    }

    /// <summary>Where a trace starts and goes, and the camera's view its candidates are scored from.</summary>
    private readonly record struct TraceView(Vector3 Start, Vector3 Direction, Vector3 CameraLocation, Vector3 CameraDirection);
}
