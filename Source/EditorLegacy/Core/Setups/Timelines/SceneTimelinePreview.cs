using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EditorLegacy.Core.Setups.Live;
using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Creations;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>
/// The Timelines view's preview over the editor's level: a copy of the level (<see cref="EditorScene.Copy"/>) plays the setup as
/// edited, the timeline started on its player's entity standing where its stance stands it, as the game stands it, stepped on to the
/// time asked; going back puts the bound entities as they stood and plays it again from its start, or makes the copy again once an
/// event's effects have run in it. New stand-ins or a new timeline make the copy again.
/// </summary>
public sealed class SceneTimelinePreview(EditorScene scene) : ITimelinePreview, IDisposable
{
    private const float Step = 1 / 60f;
    private const float GhostGap = 0.2f;
    private const int GhostCount = 2;
    private const float Eyes = 1;
    private const float Room = 1.5f;

    /// <summary>Seconds the reach mark stays filled after the Use event.</summary>
    private const float UsedFor = 0.3f;

    private readonly Dictionary<string, Entity> _bound = new(StringComparer.Ordinal);
    private readonly List<(Entity Entity, Transform Transform, SavedAnimation? Animation)> _saved = [];
    private readonly List<(float Time, ShotFigure Figure)> _trail = [];
    private SceneCopy? _copy;
    private string _key = "";
    private int _revision = -1;
    private string _timeline = "";
    private float _time;
    private bool _effected;
    private Entity _player = Entity.Null;
    private Entity _target = Entity.Null;
    private string _targetBinding = "";
    private Stance? _stance;
    private string _stanceBinding = "";
    private bool _twoSided;
    private Vector3 _focus;
    private float _radius = Room;

    /// <summary>The copy of the level the timeline plays in, or null while there is none.</summary>
    internal Game? Played => _copy?.Game;

    private World World => _copy!.Game.World;

    public IReadOnlyList<TimelineChoice> FindChoices(string setup, TimelineBinding binding)
    {
        World world = scene.Game.World;
        AnimationSystem? animation = scene.Game.Services.GetService<AnimationSystem>();
        CreationParts? parts = scene.Game.Services.GetService<CreationParts>();
        List<TimelineChoice> choices = [];
        foreach (Entity entity in scene.Entities)
        {
            if (!world.IsAlive(entity) || !world.TryGet(entity, out EntityName name))
            {
                continue;
            }

            switch (binding.Source)
            {
                case TimelineBindingSource.Player:
                    if (animation?.FindSetupPath(entity) is { } played && ContentManager.PathComparer.Equals(played, setup))
                    {
                        choices.Add(TimelineChoice.Of(name.Value));
                    }

                    break;
                case TimelineBindingSource.Target:
                    AddTargets(choices, animation, parts, entity, name.Value, binding.Accepts);
                    break;
                default:
                    if (name.Value == binding.Entity)
                    {
                        return [TimelineChoice.Of(name.Value)];
                    }

                    break;
            }
        }

        choices.Sort(static (one, other) => string.CompareOrdinal(one.Label, other.Label));
        return choices;
    }

    public IReadOnlyList<string> FindPlaces(TimelineChoice entity)
    {
        World world = scene.Game.World;
        Entity placed = scene.Find(entity.Entity) ?? Entity.Null;
        Entity found = Find(scene.Game, placed, entity);
        SortedSet<string> names = new(StringComparer.Ordinal);
        foreach (Entity child in scene.Entities)
        {
            if (!world.IsAlive(child) || !world.TryGet(child, out EntityName name))
            {
                continue;
            }

            bool nested = found != Entity.Null && world.TryGet(child, out NestedUnder under) && under.Parent == found;
            bool byName = entity.Part.Length == 0 && world.TryGet(child, out EntityParent by) && by.Name == entity.Entity;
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
        if ((key != _key || _copy is null) && !Reopen(request, timeline, key))
        {
            return null;
        }

        bool back = request.Time < _time - (Step / 2);
        if (_effected && (back || request.Revision != _revision))
        {
            if (!Reopen(request, timeline, key))
            {
                return null;
            }

            back = false;
        }

        AnimationSystem animation = _copy!.Game.Services.GetService<AnimationSystem>()!;
        if (request.Revision != _revision)
        {
            _revision = request.Revision;
            animation.Library?.UseSetup(request.Setup, request.File);
            Restart(animation);
        }
        else if (back)
        {
            Restart(animation);
        }

        float effects = FindEffects(timeline);
        while (_time + (Step / 2) < request.Time)
        {
            animation.Play(Step);
            _copy.Game.Hierarchy.Update(World);
            _time += Step;
            _effected |= _time + (Step / 2) >= effects;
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
        _targetBinding = "";
        _stance = null;
        _stanceBinding = "";
        _twoSided = false;
        _effected = false;
    }

    public void Dispose() => Close();

    private static string MakeKey(TimelinePreviewRequest request, TimelineFile timeline)
    {
        IEnumerable<string> entities = timeline.Bindings.Select(binding => $"{binding.Name}={Describe(request.Entities.GetValueOrDefault(binding.Name))}");
        return $"{request.Setup}|{request.Timeline}|{string.Join(';', entities)}|{request.OtherSide}";
    }

    private static string Describe(TimelineChoice? choice) => choice is null ? "" : $"{choice.Entity}/{choice.Part}";

    /// <summary>When the timeline's first event with effects passes, or never.</summary>
    private static float FindEffects(TimelineFile timeline)
    {
        float first = float.PositiveInfinity;
        foreach (TimelineEvent moment in timeline.Lanes.SelectMany(static lane => lane.Events))
        {
            if (moment.Effects.Count > 0)
            {
                first = MathF.Min(first, moment.Time);
            }
        }

        return first;
    }

    /// <summary>The entity the choice names in the game: the one placed, or the part spawned under it; <see cref="Entity.Null"/> for none.</summary>
    private static Entity Find(Game game, Entity placed, TimelineChoice choice)
    {
        if (placed == Entity.Null || choice.Part.Length == 0)
        {
            return placed;
        }

        CreationParts? parts = game.Services.GetService<CreationParts>();
        return parts?.Find(placed, choice.Part) ?? Entity.Null;
    }

    /// <summary>Adds the entity and the parts spawned under it that are of a kind, the kind accepted when one is.</summary>
    private void AddTargets(List<TimelineChoice> choices, AnimationSystem? animation, CreationParts? parts, Entity entity, string name, Tag accepts)
    {
        if (animation is null)
        {
            return;
        }

        if (Fits(animation, entity, accepts))
        {
            choices.Add(TimelineChoice.Of(name));
        }

        IReadOnlyList<Entity> spawned = parts?.FindAll(entity) ?? [];
        foreach (Entity part in spawned)
        {
            if (Fits(animation, part, accepts) && scene.Game.World.TryGet(part, out CreationPart found))
            {
                choices.Add(TimelineChoice.Of(name, found.Id));
            }
        }
    }

    private static bool Fits(AnimationSystem animation, Entity entity, Tag accepts)
    {
        Tag kind = animation.FindKind(entity);
        if (!kind.IsValid)
        {
            return false;
        }

        return !accepts.IsValid || kind.MatchesTag(accepts);
    }

    /// <summary>Lets go of the copy and makes it again for the request; false, with no copy, when the timeline can't be played.</summary>
    private bool Reopen(TimelinePreviewRequest request, TimelineFile timeline, string key)
    {
        Close();
        _key = key;
        if (Open(request, timeline))
        {
            return true;
        }

        Close();
        _key = key;
        return false;
    }

    /// <summary>Copies the level, binds the timeline's entities in it as the game does and stands the player where its stance says; false without a player.</summary>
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
            Entity entity = Bind(animation, binding, request);
            if (entity == Entity.Null || !World.IsAlive(entity))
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
                _targetBinding = binding.Name;
            }
        }

        if (_player == Entity.Null)
        {
            return false;
        }

        _revision = request.Revision;
        animation.Library?.UseSetup(request.Setup, request.File);
        animation.Play(0);
        Stand(animation, timeline, request.OtherSide);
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

    /// <summary>The binding's entity in the copy: the one a named binding names, found as the game finds it, else the stand-in chosen.</summary>
    private Entity Bind(AnimationSystem animation, TimelineBinding binding, TimelinePreviewRequest request)
    {
        if (binding.Source == TimelineBindingSource.Named)
        {
            string name = binding.Entity.Length > 0 ? binding.Entity : binding.Name;
            return animation.FindNamed(name);
        }

        if (!request.Entities.TryGetValue(binding.Name, out TimelineChoice? choice) || choice.Entity.Length == 0)
        {
            return Entity.Null;
        }

        Entity placed = animation.FindNamed(choice.Entity);
        return Find(_copy!.Game, placed, choice);
    }

    /// <summary>
    /// Stands the player where the timeline's stance stands it, coming from where it stands in the level, or from as far beyond the
    /// target's face for the other side; without a stance it stays where it is.
    /// </summary>
    private void Stand(AnimationSystem animation, TimelineFile timeline, bool otherSide)
    {
        if (_target == Entity.Null || !animation.TryFindPlace(_target, TimelinePlace.Reach, out AnimationTarget reach))
        {
            return;
        }

        StanceTarget target = StanceTarget.From(World, _target, reach.Position);
        _twoSided = target.TwoSided;
        Transform player = World.Get<Transform>(_player);
        Vector3 from = player.Position;
        if (otherSide)
        {
            from = Mirror(from, reach.Position, target.Face);
        }

        if (timeline.Stance is not { } wanted || !animation.TryFindStance(_player, _timeline, _target, from, out Stance stance))
        {
            return;
        }

        player.Position = stance.Position;
        player.Rotation = stance.Rotation;
        World.Set(_player, player);
        _stance = stance;
        _stanceBinding = wanted.At.Binding;
    }

    /// <summary>The point as far the other side of the face through <paramref name="point"/>; through the point itself without a face.</summary>
    private static Vector3 Mirror(Vector3 from, Vector3 point, Vector3 face)
    {
        if (face.LengthSquared() < 1e-8f)
        {
            Vector3 opposite = (2 * point) - from;
            return opposite with { Y = from.Y };
        }

        Vector3 normal = Vector3.Normalize(face);
        float ahead = Vector3.Dot(from - point, normal);
        return from - (2 * ahead * normal);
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
        animation.PlayTimeline(_player, _timeline, _target);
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
                TimelineBindingSource source = timeline.Bindings.FirstOrDefault(found => found.Name == binding)?.Source ?? TimelineBindingSource.Named;
                boxes.Add(box with { Icon = TimelineLabels.Icon(source) });
            }
        }

        List<ShotMark> marks = [];
        List<ShotLine> lines = [];
        ReadPlaces(animation, request, timeline, marks, lines);
        float stands = -1;
        float shortBy = 0;
        if (_stance is { } stance)
        {
            Vector3 apart = stance.Reach - stance.Position;
            stands = new Vector2(apart.X, apart.Z).Length();
            shortBy = stance.Short;
        }

        return new TimelineShot(figures, boxes, marks, lines, _focus, _radius)
        {
            Stands = stands,
            Short = shortBy,
            Sweep = ReadSweep(animation),
            HasOtherSide = _twoSided,
            Used = IsUsed(timeline),
        };
    }

    /// <summary>Whether the timeline's Use event passed less than <see cref="UsedFor"/> ago.</summary>
    private bool IsUsed(TimelineFile timeline)
    {
        foreach (TimelineEvent moment in timeline.Lanes.SelectMany(static lane => lane.Events))
        {
            if (moment.Name == Timeline.UseEvent && _time + (Step / 2) >= moment.Time && _time < moment.Time + UsedFor)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The ground the target's leaf sweeps, from shut toward the side it opens to; null for a target that sweeps none.</summary>
    private ShotArc? ReadSweep(AnimationSystem animation)
    {
        if (_target == Entity.Null || !World.IsAlive(_target) || !animation.TryFindPlace(_target, TimelinePlace.Reach, out AnimationTarget reach))
        {
            return null;
        }

        StanceTarget target = StanceTarget.From(World, _target, reach.Position);
        Vector3 shut = reach.Position - target.Pivot;
        shut.Y = 0;
        if (!target.HasSweep || shut.LengthSquared() < 1e-8f || target.Face.LengthSquared() < 1e-8f)
        {
            return null;
        }

        Vector3 face = Vector3.Normalize(target.Face);
        Vector3 open = target.SweepsFront ? face : -face;
        Vector3 along = Vector3.Normalize(shut);
        return new ShotArc(target.Pivot, target.Radius, along, open);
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
        float top = float.NegativeInfinity;
        for (int index = 0; index < pose.Length; index++)
        {
            joints[index] = Vector3.Transform(pose[index].Translation, place);
            top = MathF.Max(top, joints[index].Y);
        }

        int[] parents = skeleton.Parents.ToArray();
        string name = NameOf(entity);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, transform.Rotation);
        IEnumerable<string> limbs = animation.FindInstance(entity)?.Rig?.Limbs.Keys ?? [];
        return new ShotFigure(binding, name, new LivePose(joints, parents), ghost, forward, skeleton.Names)
        {
            Height = top - transform.Position.Y,
            Limbs = [.. limbs.Order(StringComparer.Ordinal)],
        };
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

    /// <summary>
    /// Marks each place the timeline's clips name, the reach of its target and where its stance stands the player, those two with the
    /// way they face, and draws each warp's joint to its place.
    /// </summary>
    private void ReadPlaces(AnimationSystem animation, TimelinePreviewRequest request, TimelineFile timeline, List<ShotMark> marks, List<ShotLine> lines)
    {
        HashSet<(string, string)> marked = [];
        TimelinePlace? chosen = PlaceOf(request.Chosen);
        foreach (TimelineLane lane in timeline.Lanes)
        {
            foreach (TimelineClip clip in lane.Clips)
            {
                if (PlaceOf(clip) is not { } place || place.Place == TimelinePlace.Stand || !_bound.TryGetValue(place.Binding, out Entity entity))
                {
                    continue;
                }

                if (!animation.TryFindPlace(entity, place.Place, _player, _timeline, out AnimationTarget found))
                {
                    continue;
                }

                bool isChosen = chosen is not null && chosen.Binding == place.Binding && chosen.Place == place.Place;
                if (marked.Add((place.Binding, place.Place)))
                {
                    marks.Add(Mark(place, found, isChosen));
                }

                bool active = clip.Start <= request.Time && request.Time < clip.End;
                if (clip is WarpClip warp && (active || clip == request.Chosen) && FindJoint(animation, lane.Binding, warp.Joint) is { } from)
                {
                    lines.Add(new ShotLine(from, found.Position, clip == request.Chosen));
                }
            }
        }

        TimelinePlace reach = new() { Binding = _targetBinding, Place = TimelinePlace.Reach };
        bool reachMarked = marked.Contains((reach.Binding, reach.Place));
        if (!reachMarked && _target != Entity.Null && animation.TryFindPlace(_target, TimelinePlace.Reach, _player, _timeline, out AnimationTarget use))
        {
            marks.Add(Mark(reach, use, false));
        }

        if (_stance is { } stance)
        {
            TimelinePlace stand = new() { Binding = _stanceBinding, Place = TimelinePlace.Stand };
            AnimationTarget stands = new(stance.Position, stance.Rotation, true);
            bool standChosen = chosen?.Place == TimelinePlace.Stand;
            marks.Add(Mark(stand, stands, standChosen));
        }
    }

    private static ShotMark Mark(TimelinePlace place, AnimationTarget found, bool isChosen)
    {
        ShotMarkKind kind = place.Place switch
        {
            TimelinePlace.Reach => ShotMarkKind.Reach,
            TimelinePlace.Stand => ShotMarkKind.Stand,
            _ => ShotMarkKind.Place,
        };

        Vector3 facing = Vector3.Zero;
        if (kind != ShotMarkKind.Place && found.HasRotation)
        {
            Vector3 ahead = Vector3.Transform(Vector3.UnitZ, found.Rotation);
            ahead.Y = 0;
            if (ahead.LengthSquared() > 1e-8f)
            {
                facing = Vector3.Normalize(ahead);
            }
        }

        string label = TimelineLabels.Target(place);
        return new ShotMark(label, found.Position, kind, isChosen) { Facing = facing };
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
