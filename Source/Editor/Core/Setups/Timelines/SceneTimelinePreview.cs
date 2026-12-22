using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using Straylight.Extensions.Gameplay.Character.Stances;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Setups.Live;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;

using Entity = Straylight.Framework.Entities.Entity;
using FrameworkGame = Straylight.Framework.Game;
using SceneEntity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Setups.Timelines;

/// <summary>
/// The Timelines view's preview over the editor's level: a game of its own (the project's, nothing drawn or heard) loads the level as
/// edited and the setup as edited, and plays the timeline on its player's entity, standing where its stance stands it, stepped on to
/// the time asked; going back puts the bound entities as they stood and plays it again from its start, or makes the copy again once an
/// event's effects have run in it. New stand-ins, a new timeline or an edit make the copy again.
/// </summary>
public sealed class SceneTimelinePreview : ITimelinePreview, IDisposable
{
    private const float Step = 1 / 60f;
    private const float GhostGap = 0.2f;
    private const int GhostCount = 2;
    private const float Eyes = 1;
    private const float Room = 1.5f;

    /// <summary>Seconds the reach mark stays filled after the Use event.</summary>
    private const float UsedFor = 0.3f;

    private readonly EditorScene _scene;
    private readonly Func<string, byte[]?> _readSetup;
    private readonly Dictionary<string, Entity> _bound = new Dictionary<string, Entity>(StringComparer.Ordinal);
    private readonly List<SavedPlace> _saved = new List<SavedPlace>();
    private readonly List<TrailFigure> _trail = new List<TrailFigure>();
    private GameSetup? _setup;
    private FrameworkGame? _copy;
    private string _key = "";
    private int _revision = -1;
    private string _timeline = "";
    private float _time;
    private bool _effected;
    private Entity _player = Entity.None;
    private Entity _target = Entity.None;
    private string _targetBinding = "";
    private bool _hasStance;
    private Stance _stance;
    private string _stanceBinding = "";
    private bool _twoSided;
    private Vector3 _focus;
    private float _radius = Room;

    /// <param name="readSetup">The setup file's contents as the editor holds them, unsaved edits included; null to read it from the content.</param>
    public SceneTimelinePreview(EditorScene scene, Func<string, byte[]?> readSetup)
    {
        _scene = scene;
        _readSetup = readSetup;
    }

    /// <summary>The copy of the level the timeline plays in, or null while there is none.</summary>
    internal FrameworkGame? Played
    {
        get
        {
            return _copy;
        }
    }

    public IReadOnlyList<TimelineChoice> FindChoices(string setup, TimelineBinding binding)
    {
        FrameworkGame game = _scene.Game;
        AnimationManager animation = game.Animation;
        List<TimelineChoice> choices = new List<TimelineChoice>();
        IReadOnlyList<SceneEntity> entities = _scene.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            SceneEntity placed = entities[i];
            string name = placed.Name;
            if (name.Length == 0)
            {
                continue;
            }

            if (binding.Source != TimelineBindingSource.Player && binding.Source != TimelineBindingSource.Target)
            {
                if (name == binding.Entity)
                {
                    List<TimelineChoice> one = new List<TimelineChoice>();
                    one.Add(TimelineChoice.Of(name));
                    return one;
                }

                continue;
            }

            Entity entity = FindIn(game, placed.Id);
            if (entity.IsNone)
            {
                continue;
            }

            if (binding.Source == TimelineBindingSource.Player)
            {
                if (animation.Animators.Has(entity) && SamePath(animation.Animators.GetSetupPath(entity), setup))
                {
                    choices.Add(TimelineChoice.Of(name));
                }
            }
            else if (Fits(game, entity, binding.Accepts))
            {
                choices.Add(TimelineChoice.Of(name));
            }
        }

        choices.Sort(CompareLabels);
        return choices;
    }

    public IReadOnlyList<string> FindPlaces(TimelineChoice entity)
    {
        SortedSet<string> names = new SortedSet<string>(StringComparer.Ordinal);
        SceneEntity? placed = _scene.Find(entity.Entity);
        if (placed is not null)
        {
            IReadOnlyList<SceneEntity> children = _scene.GetChildren(placed);
            for (int i = 0; i < children.Count; i++)
            {
                string name;
                if (_scene.TryGetName(children[i], out name) && name.Length > 0)
                {
                    names.Add(name);
                }
            }
        }

        List<string> found = new List<string>(names);
        return found;
    }

    public TimelineShot? Show(TimelinePreviewRequest request)
    {
        TimelineFile? timeline;
        if (!request.File.Timelines.TryGetValue(request.Timeline, out timeline))
        {
            return null;
        }

        string key = MakeKey(request, timeline);
        bool remake = key != _key || _copy is null || request.Revision != _revision;
        bool back = request.Time < _time - (Step / 2);
        if (!remake && _effected && back)
        {
            remake = true;
        }

        if (remake)
        {
            if (!Reopen(request, timeline, key))
            {
                return null;
            }
        }
        else if (back)
        {
            Restart();
        }

        AnimationManager animation = _copy!.Animation;
        float effects = FindEffects(timeline);
        while (_time + (Step / 2) < request.Time)
        {
            animation.Update(Step);
            _time += Step;
            if (_time + (Step / 2) >= effects)
            {
                _effected = true;
            }

            Remember();
        }

        return Read(request, timeline);
    }

    public void Close()
    {
        if (_copy is not null)
        {
            _copy.Dispose();
            _copy = null;
        }

        if (_setup is not null)
        {
            _setup.Dispose();
            _setup = null;
        }

        _key = "";
        _revision = -1;
        _bound.Clear();
        _saved.Clear();
        _trail.Clear();
        _player = Entity.None;
        _target = Entity.None;
        _targetBinding = "";
        _hasStance = false;
        _stanceBinding = "";
        _twoSided = false;
        _effected = false;
        _time = 0;
    }

    public void Dispose()
    {
        Close();
    }

    private static int CompareLabels(TimelineChoice one, TimelineChoice other)
    {
        return string.CompareOrdinal(one.Label, other.Label);
    }

    private static bool SamePath(string one, string other)
    {
        return Straylight.Editor.Assets.ContentManager.PathComparer.Equals(one, other);
    }

    private static string MakeKey(TimelinePreviewRequest request, TimelineFile timeline)
    {
        StringBuilder key = new StringBuilder();
        key.Append(request.Setup).Append('|').Append(request.Timeline).Append('|');
        for (int i = 0; i < timeline.Bindings.Count; i++)
        {
            TimelineBinding binding = timeline.Bindings[i];
            key.Append(binding.Name).Append('=');
            TimelineChoice? choice;
            if (request.Entities.TryGetValue(binding.Name, out choice))
            {
                key.Append(choice.Entity).Append('/').Append(choice.Part);
            }

            key.Append(';');
        }

        key.Append('|').Append(request.OtherSide ? '1' : '0');
        return key.ToString();
    }

    /// <summary>When the timeline's first event with effects passes, or never.</summary>
    private static float FindEffects(TimelineFile timeline)
    {
        float first = float.PositiveInfinity;
        for (int i = 0; i < timeline.Lanes.Count; i++)
        {
            List<TimelineEvent> events = timeline.Lanes[i].Events;
            for (int j = 0; j < events.Count; j++)
            {
                if (events[j].Effects.Count > 0)
                {
                    first = MathF.Min(first, events[j].Time);
                }
            }
        }

        return first;
    }

    /// <summary>An entity of the game by the id of its place in the scene; none when the game has no such entity.</summary>
    private static Entity FindIn(FrameworkGame game, string id)
    {
        EntityId parsed;
        if (!EntityId.TryParse(id, out parsed))
        {
            return Entity.None;
        }

        Entity entity = game.Names.Find(parsed);
        if (entity.IsNone || !game.Transforms.Has(entity))
        {
            return Entity.None;
        }

        return entity;
    }

    /// <summary>Whether the entity is something a timeline is played toward: it has a reach, of the kind accepted when one is.</summary>
    private static bool Fits(FrameworkGame game, Entity entity, Tag accepts)
    {
        if (!game.Animation.Reaches.Has(entity))
        {
            return false;
        }

        return accepts.IsNone || game.EntityTags.Has(entity, accepts);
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

    /// <summary>Makes the copy of the level, binds the timeline's entities in it as the game does and stands the player where its stance says; false without a player.</summary>
    private bool Open(TimelinePreviewRequest request, TimelineFile timeline)
    {
        string? scenePath = _scene.ScenePath;
        string? text = _scene.Capture();
        if (scenePath is null || text is null)
        {
            return false;
        }

        FrameworkGame? copy = MakeCopy(request.Setup);
        if (copy is null)
        {
            return false;
        }

        _copy = copy;
        Straylight.Framework.Scenes.Scene? loaded;
        string problem;
        if (!copy.Scenes.TryLoad(scenePath, out loaded, out problem))
        {
            return false;
        }

        copy.Animation.Update(0);
        _timeline = request.Timeline;
        for (int i = 0; i < timeline.Bindings.Count; i++)
        {
            TimelineBinding binding = timeline.Bindings[i];
            Entity entity = Bind(binding, request);
            if (entity.IsNone || !copy.Transforms.Has(entity))
            {
                continue;
            }

            _bound[binding.Name] = entity;
            if (binding.Source == TimelineBindingSource.Player)
            {
                _player = entity;
            }
            else if (binding.Source == TimelineBindingSource.Target && _target.IsNone)
            {
                _target = entity;
                _targetBinding = binding.Name;
            }
        }

        if (_player.IsNone || !copy.Animation.Animators.Has(_player))
        {
            return false;
        }

        _revision = request.Revision;
        Stand(timeline, request.OtherSide);
        foreach (KeyValuePair<string, Entity> bound in _bound)
        {
            Transform local = copy.Transforms.GetLocal(bound.Value);
            _saved.Add(new SavedPlace(bound.Value, local));
        }

        Vector3 stands = copy.Transforms.GetWorldPosition(_player);
        _focus = stands + new Vector3(0, Eyes, 0);
        _radius = Room;
        foreach (KeyValuePair<string, Entity> bound in _bound)
        {
            Vector3 at = copy.Transforms.GetWorldPosition(bound.Value);
            float apart = Vector3.Distance(at, stands);
            _radius = MathF.Max(_radius, apart + Room);
        }

        Begin();
        return true;
    }

    /// <summary>A game of the project's own with the level and the setup as edited laid over its content; nothing drawn, heard or felt.</summary>
    private FrameworkGame? MakeCopy(string setupPath)
    {
        GameSetup setup = _scene.Code.CreateSetup();
        GameOptions options = new GameOptions();
        setup.Configure(options, _scene.BuiltContent);
        options.Engine.ManualTime = true;
        options.Engine.Graphics = null;
        options.Engine.Sound = null;
        options.Engine.Input = false;
        options.Engine.SettingsFile = null;
        options.Engine.UserSettingsFile = null;
        options.Interface = false;
        options.UserBindingsFile = null;
        options.InputMap = null;
        options.StartScene = null;
        options.StartPlaying = false;
        options.SavesFolder = null;
        options.Saves = null;
        MemoryFileSource edits = new MemoryFileSource("timeline preview", false);
        edits.Add(_scene.ScenePath!, _scene.Capture()!);
        byte[]? held = _readSetup(setupPath);
        if (held is not null)
        {
            edits.Add(setupPath, held);
        }

        IFileSource[] sources = options.Engine.Resources.Sources;
        IFileSource[] withEdits = new IFileSource[sources.Length + 1];
        Array.Copy(sources, withEdits, sources.Length);
        withEdits[sources.Length] = edits;
        options.Engine.Resources.Sources = withEdits;
        FrameworkGame game;
        try
        {
            game = FrameworkGame.Create(options);
        }
        catch (Exception exception) when (exception is InvalidOperationException or InvalidDataException or IOException or NotSupportedException)
        {
            setup.Dispose();
            return null;
        }

        _setup = setup;
        return game;
    }

    /// <summary>The binding's entity in the copy: the one a named binding names, found as the game finds it, else the stand-in chosen.</summary>
    private Entity Bind(TimelineBinding binding, TimelinePreviewRequest request)
    {
        FrameworkGame copy = _copy!;
        if (binding.Source == TimelineBindingSource.Named)
        {
            string name = binding.Entity;
            if (name.Length == 0)
            {
                name = binding.Name;
            }

            return copy.Animation.Timelines.FindNamed(name);
        }

        TimelineChoice? choice;
        if (!request.Entities.TryGetValue(binding.Name, out choice) || choice.Entity.Length == 0)
        {
            return Entity.None;
        }

        SceneEntity? placed = _scene.Find(choice.Entity);
        if (placed is null)
        {
            return Entity.None;
        }

        return FindIn(copy, placed.Id);
    }

    /// <summary>
    /// Stands the player where the timeline's stance stands it, coming from where it stands in the level, or from as far beyond the
    /// target's face for the other side; without a stance it stays where it is.
    /// </summary>
    private void Stand(TimelineFile timeline, bool otherSide)
    {
        FrameworkGame copy = _copy!;
        AnimationTarget reach;
        if (_target.IsNone || !copy.Animation.Timelines.TryPlace(_target, TimelinePlace.Reach, out reach))
        {
            return;
        }

        StanceTarget target = copy.Animation.Reaches.GetStanceTarget(_target, reach.Position);
        _twoSided = target.TwoSided;
        Vector3 from = copy.Transforms.GetWorldPosition(_player);
        if (otherSide)
        {
            from = Mirror(from, reach.Position, target.Face);
        }

        TimelineStance? wanted = TimelineStances.Get(timeline);
        CharacterExtension? character;
        if (wanted is null || !copy.Modules.TryGet(out character) || character!.Stances is null)
        {
            return;
        }

        Stance stance;
        if (!character.Stances.TryStance(_player, _timeline, _target, from, out stance))
        {
            return;
        }

        Transform local = copy.Transforms.GetLocal(_player);
        local.Position = stance.Position;
        local.Rotation = stance.Rotation;
        copy.Transforms.SetLocal(_player, in local);
        _stance = stance;
        _hasStance = true;
        _stanceBinding = wanted.At.Binding;
    }

    /// <summary>The point as far the other side of the face through <paramref name="point"/>; through the point itself without a face.</summary>
    private static Vector3 Mirror(Vector3 from, Vector3 point, Vector3 face)
    {
        if (face.LengthSquared() < 1e-8f)
        {
            Vector3 opposite = (2 * point) - from;
            opposite.Y = from.Y;
            return opposite;
        }

        Vector3 normal = Vector3.Normalize(face);
        float ahead = Vector3.Dot(from - point, normal);
        return from - (2 * ahead * normal);
    }

    /// <summary>Puts the bound entities as they stood before the timeline and plays it again from its start.</summary>
    private void Restart()
    {
        FrameworkGame copy = _copy!;
        copy.Animation.Timelines.Stop(_player);
        for (int i = 0; i < _saved.Count; i++)
        {
            SavedPlace saved = _saved[i];
            if (copy.Transforms.Has(saved.Entity))
            {
                copy.Transforms.SetLocal(saved.Entity, in saved.Local);
            }
        }

        copy.Animation.Update(0);
        Begin();
    }

    private void Begin()
    {
        FrameworkGame copy = _copy!;
        copy.Animation.Timelines.Play(_player, _timeline, _target);
        copy.Animation.Update(0);
        _time = 0;
        _trail.Clear();
        Remember();
    }

    /// <summary>Keeps the player's pose at the time played to, for the ghosts.</summary>
    private void Remember()
    {
        ShotFigure? figure = ReadFigure("", _player, true);
        if (figure is not null)
        {
            _trail.Add(new TrailFigure(_time, figure));
        }
    }

    private TimelineShot Read(TimelinePreviewRequest request, TimelineFile timeline)
    {
        List<ShotFigure> figures = new List<ShotFigure>();
        List<ShotBox> boxes = new List<ShotBox>();
        if (request.Ghosts)
        {
            AddGhosts(figures);
        }

        foreach (KeyValuePair<string, Entity> bound in _bound)
        {
            ShotFigure? figure = ReadFigure(bound.Key, bound.Value, false);
            if (figure is not null)
            {
                figures.Add(figure);
                continue;
            }

            ShotBox? box = ReadBox(bound.Key, bound.Value);
            if (box is not null)
            {
                TimelineBindingSource source = FindSource(timeline, bound.Key);
                ShotBox shown = box with { Icon = TimelineLabels.Icon(source) };
                boxes.Add(shown);
            }
        }

        List<ShotMark> marks = new List<ShotMark>();
        List<ShotLine> lines = new List<ShotLine>();
        ReadPlaces(request, timeline, marks, lines);
        float stands = -1;
        float shortBy = 0;
        if (_hasStance)
        {
            Vector3 apart = _stance.Reach - _stance.Position;
            stands = new Vector2(apart.X, apart.Z).Length();
            shortBy = _stance.Short;
        }

        TimelineShot shot = new TimelineShot(figures, boxes, marks, lines, _focus, _radius);
        return shot with
        {
            Stands = stands,
            Short = shortBy,
            Sweep = ReadSweep(),
            HasOtherSide = _twoSided,
            Used = IsUsed(timeline),
        };
    }

    private static TimelineBindingSource FindSource(TimelineFile timeline, string binding)
    {
        for (int i = 0; i < timeline.Bindings.Count; i++)
        {
            if (timeline.Bindings[i].Name == binding)
            {
                return timeline.Bindings[i].Source;
            }
        }

        return TimelineBindingSource.Named;
    }

    /// <summary>Whether the timeline's Use event passed less than <see cref="UsedFor"/> ago.</summary>
    private bool IsUsed(TimelineFile timeline)
    {
        for (int i = 0; i < timeline.Lanes.Count; i++)
        {
            List<TimelineEvent> events = timeline.Lanes[i].Events;
            for (int j = 0; j < events.Count; j++)
            {
                TimelineEvent moment = events[j];
                if (moment.Name == Timeline.UseEvent && _time + (Step / 2) >= moment.Time && _time < moment.Time + UsedFor)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The ground the target's leaf sweeps, from shut toward the side it opens to; null for a target that sweeps none.</summary>
    private ShotArc? ReadSweep()
    {
        FrameworkGame copy = _copy!;
        AnimationTarget reach;
        if (_target.IsNone || !copy.Transforms.Has(_target) || !copy.Animation.Timelines.TryPlace(_target, TimelinePlace.Reach, out reach))
        {
            return null;
        }

        StanceTarget target = copy.Animation.Reaches.GetStanceTarget(_target, reach.Position);
        Vector3 shut = reach.Position - target.Pivot;
        shut.Y = 0;
        if (!target.HasSweep || shut.LengthSquared() < 1e-8f || target.Face.LengthSquared() < 1e-8f)
        {
            return null;
        }

        Vector3 face = Vector3.Normalize(target.Face);
        Vector3 open = -face;
        if (target.SweepsFront)
        {
            open = face;
        }

        Vector3 along = Vector3.Normalize(shut);
        return new ShotArc(target.Pivot, target.Radius, along, open);
    }

    private void AddGhosts(List<ShotFigure> figures)
    {
        for (int ghost = GhostCount; ghost >= 1; ghost--)
        {
            float at = _time - (ghost * GhostGap);
            if (at < 0 || _trail.Count == 0)
            {
                continue;
            }

            TrailFigure nearest = _trail[0];
            for (int i = 1; i < _trail.Count; i++)
            {
                if (MathF.Abs(_trail[i].Time - at) < MathF.Abs(nearest.Time - at))
                {
                    nearest = _trail[i];
                }
            }

            figures.Add(nearest.Figure);
        }
    }

    private ShotFigure? ReadFigure(string binding, Entity entity, bool ghost)
    {
        FrameworkGame copy = _copy!;
        AnimatorTable animators = copy.Animation.Animators;
        if (!copy.Transforms.Has(entity) || !animators.Has(entity))
        {
            return null;
        }

        Skeleton? skeleton = animators.GetSkeleton(entity);
        ReadOnlySpan<JointTransform> pose = animators.GetModelPose(entity);
        if (skeleton is null || pose.Length == 0)
        {
            return null;
        }

        Matrix4x4 place = copy.Transforms.GetWorld(entity);
        Vector3 root = copy.Transforms.GetWorldPosition(entity);
        Quaternion turned = copy.Transforms.GetWorldRotation(entity);
        Vector3[] joints = new Vector3[pose.Length];
        float top = float.NegativeInfinity;
        for (int index = 0; index < pose.Length; index++)
        {
            joints[index] = Vector3.Transform(pose[index].Translation, place);
            top = MathF.Max(top, joints[index].Y);
        }

        int[] parents = skeleton.Parents.ToArray();
        string name = NameOf(entity);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, turned);
        List<string> limbs = new List<string>();
        ActorRig? rig = animators.GetRig(entity);
        if (rig is not null)
        {
            foreach (string limb in rig.Limbs.Keys)
            {
                limbs.Add(limb);
            }

            limbs.Sort(StringComparer.Ordinal);
        }

        LivePose live = new LivePose(joints, parents);
        ShotFigure figure = new ShotFigure(binding, name, live, ghost, forward, skeleton.Names);
        return figure with
        {
            Height = top - root.Y,
            Limbs = limbs,
        };
    }

    /// <summary>The entity's mesh box as the edited level draws it, put where the copy has the entity; null for an entity with none.</summary>
    private ShotBox? ReadBox(string binding, Entity entity)
    {
        FrameworkGame copy = _copy!;
        EntityId id = copy.Names.GetId(entity);
        string text = id.ToString();
        Bounds box;
        if (!_scene.View.TryGetMeshBox(text, out box))
        {
            return null;
        }

        Vector3 min = box.Min;
        Vector3 max = box.Max;
        Matrix4x4 place = copy.Transforms.GetWorld(entity);
        Vector3[] corners = new Vector3[8];
        for (int corner = 0; corner < 8; corner++)
        {
            float x = min.X;
            if ((corner & 1) != 0)
            {
                x = max.X;
            }

            float y = min.Y;
            if ((corner & 2) != 0)
            {
                y = max.Y;
            }

            float z = min.Z;
            if ((corner & 4) != 0)
            {
                z = max.Z;
            }

            corners[corner] = Vector3.Transform(new Vector3(x, y, z), place);
        }

        return new ShotBox(binding, NameOf(entity), corners);
    }

    /// <summary>
    /// Marks each place the timeline's clips name, the reach of its target and where its stance stands the player, those two with the
    /// way they face, and draws each warp's joint to its place.
    /// </summary>
    private void ReadPlaces(TimelinePreviewRequest request, TimelineFile timeline, List<ShotMark> marks, List<ShotLine> lines)
    {
        FrameworkGame copy = _copy!;
        HashSet<string> marked = new HashSet<string>(StringComparer.Ordinal);
        TimelinePlace? chosen = PlaceOf(request.Chosen);
        for (int i = 0; i < timeline.Lanes.Count; i++)
        {
            TimelineLane lane = timeline.Lanes[i];
            for (int j = 0; j < lane.Clips.Count; j++)
            {
                TimelineClip clip = lane.Clips[j];
                TimelinePlace? place = PlaceOf(clip);
                Entity entity;
                if (place is null || place.Place == TimelineStances.Stand || !_bound.TryGetValue(place.Binding, out entity))
                {
                    continue;
                }

                AnimationTarget found;
                if (!copy.Animation.Timelines.TryPlace(entity, place.Place, out found))
                {
                    continue;
                }

                bool isChosen = chosen is not null && chosen.Binding == place.Binding && chosen.Place == place.Place;
                if (marked.Add(place.Binding + "\n" + place.Place))
                {
                    marks.Add(Mark(place, found, isChosen));
                }

                bool active = clip.Start <= request.Time && request.Time < clip.End;
                WarpClip? warp = clip as WarpClip;
                if (warp is not null && (active || clip == request.Chosen))
                {
                    Vector3 from;
                    if (TryFindJoint(lane.Binding, warp.Joint, out from))
                    {
                        lines.Add(new ShotLine(from, found.Position, clip == request.Chosen));
                    }
                }
            }
        }

        TimelinePlace reach = new TimelinePlace();
        reach.Binding = _targetBinding;
        reach.Place = TimelinePlace.Reach;
        bool reachMarked = marked.Contains(reach.Binding + "\n" + reach.Place);
        AnimationTarget use;
        if (!reachMarked && !_target.IsNone && copy.Animation.Timelines.TryPlace(_target, TimelinePlace.Reach, out use))
        {
            marks.Add(Mark(reach, use, false));
        }

        if (_hasStance)
        {
            TimelinePlace stand = new TimelinePlace();
            stand.Binding = _stanceBinding;
            stand.Place = TimelineStances.Stand;
            AnimationTarget stands = new AnimationTarget(_stance.Position, _stance.Rotation, true, 1);
            bool standChosen = chosen is not null && chosen.Place == TimelineStances.Stand;
            marks.Add(Mark(stand, stands, standChosen));
        }
    }

    private static ShotMark Mark(TimelinePlace place, AnimationTarget found, bool isChosen)
    {
        ShotMarkKind kind = ShotMarkKind.Place;
        if (place.Place == TimelinePlace.Reach)
        {
            kind = ShotMarkKind.Reach;
        }
        else if (place.Place == TimelineStances.Stand)
        {
            kind = ShotMarkKind.Stand;
        }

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
        ShotMark mark = new ShotMark(label, found.Position, kind, isChosen);
        return mark with { Facing = facing };
    }

    /// <summary>Where the joint of the bound character is in the world; its root, where it stands, for no joint.</summary>
    private bool TryFindJoint(string binding, string joint, out Vector3 position)
    {
        FrameworkGame copy = _copy!;
        position = Vector3.Zero;
        Entity entity;
        if (!_bound.TryGetValue(binding, out entity))
        {
            return false;
        }

        if (joint.Length == 0)
        {
            position = copy.Transforms.GetWorldPosition(entity);
            return true;
        }

        AnimationTarget found;
        if (!copy.Animation.Timelines.TryPlace(entity, joint, out found))
        {
            return false;
        }

        position = found.Position;
        return true;
    }

    private static TimelinePlace? PlaceOf(TimelineClip? clip)
    {
        WarpClip? warp = clip as WarpClip;
        if (warp is not null)
        {
            return warp.Target;
        }

        LookClip? look = clip as LookClip;
        if (look is not null)
        {
            return look.Target;
        }

        ReachClip? reach = clip as ReachClip;
        if (reach is not null)
        {
            return reach.Target;
        }

        return null;
    }

    private string NameOf(Entity entity)
    {
        FrameworkGame copy = _copy!;
        EntityId id = copy.Names.GetId(entity);
        SceneEntity? placed = _scene.FindById(id.ToString());
        if (placed is null)
        {
            return "";
        }

        return placed.Name;
    }

    /// <summary>Where a bound entity stood before the timeline played.</summary>
    private readonly struct SavedPlace
    {
        public readonly Entity Entity;
        public readonly Transform Local;

        public SavedPlace(Entity entity, Transform local)
        {
            Entity = entity;
            Local = local;
        }
    }

    /// <summary>The player's pose at a time played to.</summary>
    private readonly struct TrailFigure
    {
        public readonly float Time;
        public readonly ShotFigure Figure;

        public TrailFigure(float time, ShotFigure figure)
        {
            Time = time;
            Figure = figure;
        }
    }
}
