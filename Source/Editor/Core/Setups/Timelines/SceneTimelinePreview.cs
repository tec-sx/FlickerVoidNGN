using System.Numerics;

using Arch.Core;

using FlickerVoid.Editor.Core.Scenes;
using FlickerVoid.Editor.Core.Setups.Live;
using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.Frames;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Animation.Timelines;
using FlickerVoid.Engine.Interaction.Interactables;
using FlickerVoid.Engine.Runtime.Components;
using FlickerVoid.Engine.Runtime.Content;
using FlickerVoid.Engine.Runtime.Entities;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>
/// The Timelines view's preview over the editor's level: a copy of the level (<see cref="EditorScene.Copy"/>) plays the setup as
/// edited, the timeline started on its player's entity standing at the use point of what it is played toward, stepped on to the time
/// asked; going back puts the bound entities as they stood and plays it again from its start. A new timeline or new entities make
/// the copy again.
/// </summary>
public sealed class SceneTimelinePreview(EditorScene scene) : ITimelinePreview, IDisposable
{
    private const float Step = 1 / 60f;
    private const float GhostGap = 0.2f;
    private const int GhostCount = 2;
    private const float Eyes = 1;
    private const float Room = 1.5f;

    private readonly Dictionary<string, Entity> _bound = new(StringComparer.Ordinal);
    private readonly List<(Entity Entity, Transform Transform, SavedAnimation? Animation)> _saved = [];
    private readonly List<(float Time, ShotFigure Figure)> _trail = [];
    private SceneCopy? _copy;
    private string _key = "";
    private int _revision = -1;
    private string _timeline = "";
    private float _time;
    private Entity _player = Entity.Null;
    private Entity _target = Entity.Null;
    private Vector3 _focus;
    private float _radius = Room;

    private World World => _copy!.Game.World;

    public IReadOnlyList<string> FindChoices(string setup, TimelineBindingSource source)
    {
        World world = scene.Game.World;
        AnimationSystem? animation = scene.Game.Services.GetService<AnimationSystem>();
        SortedSet<string> names = new(StringComparer.Ordinal);
        foreach (Entity entity in scene.Entities)
        {
            if (!world.IsAlive(entity) || !world.TryGet(entity, out EntityName name))
            {
                continue;
            }

            bool plays = animation?.FindSetupPath(entity) is { } played && ContentManager.PathComparer.Equals(played, setup);
            bool animated = world.Has<Animator>(entity);
            bool usable = world.Has<Interactable>(entity);
            bool fits = source switch
            {
                TimelineBindingSource.Player => plays,
                TimelineBindingSource.Target => usable,
                _ => animated || usable,
            };

            if (fits)
            {
                names.Add(name.Value);
            }
        }

        return [.. names];
    }

    public IReadOnlyList<string> FindPlaces(string entity)
    {
        World world = scene.Game.World;
        Entity? found = scene.Find(entity);
        SortedSet<string> names = new(StringComparer.Ordinal);
        foreach (Entity child in scene.Entities)
        {
            if (!world.IsAlive(child) || !world.TryGet(child, out EntityName name))
            {
                continue;
            }

            bool nested = found is { } parent && world.TryGet(child, out NestedUnder under) && under.Parent == parent;
            bool byName = world.TryGet(child, out EntityParent by) && by.Name == entity;
            if (nested || byName)
            {
                names.Add(name.Value);
            }
        }

        return [.. names];
    }

    public TimelineShot? Show(TimelinePreviewRequest request)
    {
        if (!request.File.Timelines.TryGetValue(request.Timeline, out TimelineFile? timeline))
        {
            return null;
        }

        string key = MakeKey(request, timeline);
        if (key != _key || _copy is null)
        {
            Close();
            _key = key;
            if (!Open(request, timeline))
            {
                Close();
                _key = key;
                return null;
            }
        }

        AnimationSystem animation = _copy!.Game.Services.GetService<AnimationSystem>()!;
        if (request.Revision != _revision)
        {
            _revision = request.Revision;
            animation.Library?.UseSetup(request.Setup, request.File);
            Restart(animation);
        }
        else if (request.Time < _time - (Step / 2))
        {
            Restart(animation);
        }

        while (_time + (Step / 2) < request.Time)
        {
            animation.Play(Step);
            _copy.Game.Hierarchy.Update(World);
            _time += Step;
            Remember(animation);
        }

        return Read(animation, request, timeline);
    }

    public void Close()
    {
        _copy?.Dispose();
        _copy = null;
        _key = "";
        _revision = -1;
        _bound.Clear();
        _saved.Clear();
        _trail.Clear();
        _player = Entity.Null;
        _target = Entity.Null;
    }

    public void Dispose() => Close();

    private static string MakeKey(TimelinePreviewRequest request, TimelineFile timeline)
    {
        IEnumerable<string> entities = timeline.Bindings.Select(binding => $"{binding.Name}={request.Entities.GetValueOrDefault(binding.Name)}");
        return $"{request.Setup}|{request.Timeline}|{string.Join(';', entities)}";
    }

    private static string FindName(TimelineBinding binding, TimelinePreviewRequest request)
    {
        if (binding.Source == TimelineBindingSource.Named && binding.Entity.Length > 0)
        {
            return binding.Entity;
        }

        return request.Entities.GetValueOrDefault(binding.Name) ?? "";
    }

    /// <summary>Copies the level, binds the timeline's entities in it and stands the player at its target's use point; false without a player.</summary>
    private bool Open(TimelinePreviewRequest request, TimelineFile timeline)
    {
        _copy = scene.Copy();
        if (_copy?.Game.Services.GetService<AnimationSystem>() is not { } animation)
        {
            return false;
        }

        _timeline = request.Timeline;
        foreach (TimelineBinding binding in timeline.Bindings)
        {
            string name = FindName(binding, request);
            Entity entity = name.Length > 0 ? animation.FindNamed(name) : Entity.Null;
            if (entity == Entity.Null)
            {
                continue;
            }

            _bound[binding.Name] = entity;
            if (binding.Source == TimelineBindingSource.Player)
            {
                _player = entity;
            }
            else if (binding.Source == TimelineBindingSource.Target && _target == Entity.Null)
            {
                _target = entity;
            }
        }

        if (_player == Entity.Null)
        {
            return false;
        }

        _revision = request.Revision;
        animation.Library?.UseSetup(request.Setup, request.File);
        animation.Play(0);
        StandAtUsePoint(animation);
        foreach (Entity entity in _bound.Values)
        {
            Transform transform = World.Get<Transform>(entity);
            _saved.Add((entity, transform, animation.Save(entity)));
        }

        Transform stands = World.Get<Transform>(_player);
        _focus = stands.Position + new Vector3(0, Eyes, 0);
        _radius = Room;
        foreach (Entity entity in _bound.Values)
        {
            float apart = Vector3.Distance(World.Get<Transform>(entity).Position, stands.Position);
            _radius = MathF.Max(_radius, apart + Room);
        }

        Begin(animation);
        return true;
    }

    private void StandAtUsePoint(AnimationSystem animation)
    {
        if (_target == Entity.Null || !animation.TryFindPlace(_target, TimelinePlace.UsePoint, out AnimationTarget use))
        {
            return;
        }

        Transform transform = World.Get<Transform>(_player);
        transform.Position = use.Position;
        if (use.HasRotation)
        {
            transform.Rotation = use.Rotation;
        }

        World.Set(_player, transform);
    }

    /// <summary>Puts the bound entities as they stood before the timeline and plays it again from its start.</summary>
    private void Restart(AnimationSystem animation)
    {
        animation.StopTimeline(_player);
        foreach ((Entity entity, Transform transform, SavedAnimation? saved) in _saved)
        {
            if (!World.IsAlive(entity))
            {
                continue;
            }

            World.Set(entity, transform);
            if (saved is not null)
            {
                animation.Restore(entity, saved);
            }
        }

        animation.Play(0);
        Begin(animation);
    }

    private void Begin(AnimationSystem animation)
    {
        Dictionary<string, Entity> given = new(_bound, StringComparer.Ordinal);
        animation.PlayTimeline(_player, _timeline, _target, given);
        _copy!.Game.Hierarchy.Update(World);
        _time = 0;
        _trail.Clear();
        Remember(animation);
    }

    /// <summary>Keeps the player's pose at the time played to, for the ghosts.</summary>
    private void Remember(AnimationSystem animation)
    {
        if (ReadFigure(animation, "", _player, true) is { } figure)
        {
            _trail.Add((_time, figure));
        }
    }

    private TimelineShot Read(AnimationSystem animation, TimelinePreviewRequest request, TimelineFile timeline)
    {
        List<ShotFigure> figures = [];
        List<ShotBox> boxes = [];
        if (request.Ghosts)
        {
            AddGhosts(figures);
        }

        foreach ((string binding, Entity entity) in _bound)
        {
            if (ReadFigure(animation, binding, entity, false) is { } figure)
            {
                figures.Add(figure);
            }
            else if (ReadBox(binding, entity) is { } box)
            {
                boxes.Add(box);
            }
        }

        List<ShotMark> marks = [];
        List<ShotLine> lines = [];
        ReadPlaces(animation, request, timeline, marks, lines);
        return new TimelineShot(figures, boxes, marks, lines, _focus, _radius);
    }

    private void AddGhosts(List<ShotFigure> figures)
    {
        for (int ghost = GhostCount; ghost >= 1; ghost--)
        {
            float at = _time - (ghost * GhostGap);
            if (at < 0)
            {
                continue;
            }

            (float Time, ShotFigure Figure) nearest = _trail.MinBy(kept => MathF.Abs(kept.Time - at));
            if (nearest.Figure is not null)
            {
                figures.Add(nearest.Figure);
            }
        }
    }

    private ShotFigure? ReadFigure(AnimationSystem animation, string binding, Entity entity, bool ghost)
    {
        if (!World.IsAlive(entity) || !animation.TryGetPose(entity, out Skeleton? skeleton, out ReadOnlySpan<JointTransform> pose) || pose.Length == 0)
        {
            return null;
        }

        Transform transform = World.Get<Transform>(entity);
        Matrix4x4 place = transform.ToMatrix();
        Vector3[] joints = new Vector3[pose.Length];
        for (int index = 0; index < pose.Length; index++)
        {
            joints[index] = Vector3.Transform(pose[index].Translation, place);
        }

        int[] parents = skeleton.Parents.ToArray();
        string name = NameOf(entity);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, transform.Rotation);
        return new ShotFigure(binding, name, new LivePose(joints, parents), ghost, forward, skeleton.Names);
    }

    private ShotBox? ReadBox(string binding, Entity entity)
    {
        if (!scene.Picker.TryGetBounds(World, entity, out Vector3 min, out Vector3 max))
        {
            return null;
        }

        Matrix4x4 place = World.Get<Transform>(entity).ToMatrix();
        Vector3[] corners = new Vector3[8];
        for (int corner = 0; corner < 8; corner++)
        {
            float x = (corner & 1) == 0 ? min.X : max.X;
            float y = (corner & 2) == 0 ? min.Y : max.Y;
            float z = (corner & 4) == 0 ? min.Z : max.Z;
            corners[corner] = Vector3.Transform(new Vector3(x, y, z), place);
        }

        return new ShotBox(binding, NameOf(entity), corners);
    }

    /// <summary>Marks each place the timeline's clips name and the use point of its target, and draws each warp's joint to its place.</summary>
    private void ReadPlaces(AnimationSystem animation, TimelinePreviewRequest request, TimelineFile timeline, List<ShotMark> marks, List<ShotLine> lines)
    {
        HashSet<(string, string)> marked = [];
        TimelinePlace? chosen = PlaceOf(request.Chosen);
        foreach (TimelineLane lane in timeline.Lanes)
        {
            foreach (TimelineClip clip in lane.Clips)
            {
                if (PlaceOf(clip) is not { } place || !_bound.TryGetValue(place.Binding, out Entity entity))
                {
                    continue;
                }

                if (!animation.TryFindPlace(entity, place.Place, out AnimationTarget found))
                {
                    continue;
                }

                bool isChosen = chosen is not null && chosen.Binding == place.Binding && chosen.Place == place.Place;
                if (marked.Add((place.Binding, place.Place)))
                {
                    ShotMarkKind kind = place.Place == TimelinePlace.UsePoint ? ShotMarkKind.UsePoint : ShotMarkKind.Place;
                    marks.Add(new ShotMark(TimelineLabels.Place(place), found.Position, kind, isChosen));
                }

                bool active = clip.Start <= request.Time && request.Time < clip.End;
                if (clip is WarpClip warp && (active || clip == request.Chosen) && FindJoint(animation, lane.Binding, warp.Joint) is { } from)
                {
                    lines.Add(new ShotLine(from, found.Position, clip == request.Chosen));
                }
            }
        }

        bool usePointMarked = marked.Any(static place => place.Item2 == TimelinePlace.UsePoint);
        if (!usePointMarked && _target != Entity.Null && animation.TryFindPlace(_target, TimelinePlace.UsePoint, out AnimationTarget use))
        {
            marks.Add(new ShotMark(TimelineLabels.UsePoint, use.Position, ShotMarkKind.UsePoint, false));
        }
    }

    /// <summary>Where the joint of the bound character is in the world; its root, where it stands, for no joint.</summary>
    private Vector3? FindJoint(AnimationSystem animation, string binding, string joint)
    {
        if (!_bound.TryGetValue(binding, out Entity entity))
        {
            return null;
        }

        if (joint.Length == 0)
        {
            return World.Get<Transform>(entity).Position;
        }

        return animation.TryFindPlace(entity, joint, out AnimationTarget found) ? found.Position : null;
    }

    private static TimelinePlace? PlaceOf(TimelineClip? clip) => clip switch
    {
        WarpClip warp => warp.Target,
        LookClip look => look.Target,
        ReachClip reach => reach.Target,
        _ => null,
    };

    private string NameOf(Entity entity) => World.TryGet(entity, out EntityName name) ? name.Value : "";
}
