using System;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Presentation.Direction.Cameras;
using Straylight.Framework.Presentation.Direction.Effects;
using Straylight.Framework.Presentation.Direction.Moods;
using Straylight.Framework.Presentation.Direction.Sequences;
using Straylight.Framework.Presentation.Graphics;
using Straylight.Framework.Presentation.Graphics.Views;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Presentation.Direction;

/// <summary>
/// The tools of the picture: cameras and what moves them (following with lag, booms, rails), sequences of values over time, and the
/// mood built from layers under the lens of the camera shown. It chooses nothing: which camera is shown is the game's to say, or an
/// extension's, through <see cref="Show(Entity)"/>. Each frame, after the transforms, the sequences and movers run by the game's
/// seconds and every camera's shown pose is made; at the frame's end, before drawing, the mood is built by real seconds and the
/// views are given their cameras. Pattern: Facade.
/// </summary>
public sealed class DirectionManager : IDisposable
{
    public readonly DirectionLibrary Library;
    public readonly CameraTable Cameras;
    public readonly FollowTable Follows;
    public readonly BoomTable Booms;
    public readonly CameraRailTable CameraRails;
    public readonly MoodDirector Mood;
    public readonly SequencePlayer Sequences;

    /// <summary>The values tracks can drive, by tag; Direction's own are under <c>Track</c>.</summary>
    public readonly SequenceTargets Targets;

    /// <summary>The save section of the sequences playing, which the game registers.</summary>
    public readonly SaveSection Section;

    private readonly EntityNames _names;
    private readonly RenderManager? _graphics;
    private Entity _shown;
    private EntityId _shownId;
    private Entity _drawn;
    private CameraSetup _picture;
    private CameraSetup _from;
    private float _weight;
    private float _lensSeconds;
    private bool _between;
    private bool _hasPicture;
    private RenderView?[] _views = new RenderView?[2];
    private Entity[] _viewCameras = new Entity[2];
    private EntityId[] _viewIds = new EntityId[2];
    private Entity[] _viewDrawn = new Entity[2];
    private int _viewCount;
    private long _cuts;
    private string? _topMood;
    private bool _disposed;

    public DirectionManager(
        TransformManager transforms,
        EntityNames names,
        ComponentKinds kinds,
        TagRegistry tags,
        RuleTypes rules,
        RailTable rails,
        PhysicsManager physics,
        RenderManager? graphics,
        ResourceManager resources,
        LogCategory log)
    {
        _names = names;
        _graphics = graphics;
        bool textures = graphics is not null;
        Library = new DirectionLibrary(resources, tags, textures, log);
        Cameras = new CameraTable(transforms);
        Follows = new FollowTable(transforms);
        Booms = new BoomTable(transforms, physics, Cameras);
        CameraRails = new CameraRailTable(transforms, rails);
        Mood = new MoodDirector();
        Targets = new SequenceTargets();
        Sequences = new SequencePlayer(Targets, names, Library);
        Section = new DirectionSection(Sequences);
        kinds.Register(new CameraKind(Cameras));
        kinds.Register(new FollowKind(Follows, names));
        kinds.Register(new BoomKind(Booms));
        kinds.Register(new CameraRailKind(CameraRails, rails, names));
        RegisterTarget(tags, "Track.Position.X", ToolTargetType.PositionX, transforms);
        RegisterTarget(tags, "Track.Position.Y", ToolTargetType.PositionY, transforms);
        RegisterTarget(tags, "Track.Position.Z", ToolTargetType.PositionZ, transforms);
        RegisterTarget(tags, "Track.Camera.Zoom", ToolTargetType.CameraZoom, transforms);
        RegisterTarget(tags, "Track.Rail.Distance", ToolTargetType.RailDistance, transforms);
        RegisterTarget(tags, "Track.Boom.Yaw", ToolTargetType.BoomYaw, transforms);
        RegisterTarget(tags, "Track.Boom.Pitch", ToolTargetType.BoomPitch, transforms);
        RegisterTarget(tags, "Track.Boom.Length", ToolTargetType.BoomLength, transforms);
        RegisterEffects(this, rules);
        if (graphics is not null)
        {
            graphics.MainView.Mood = Mood.Current;
        }
    }

    /// <summary>
    /// The camera the main picture is seen through; none when the game or an extension directs the views itself. A camera of a scene
    /// laid back by a load or come back to by a travel is found again by its id.
    /// </summary>
    public Entity Shown
    {
        get
        {
            Refind(ref _shown, _shownId);
            return _shown;
        }
    }

    /// <summary>Whether <see cref="Picture"/> was seen in the last frame: a camera was shown.</summary>
    public bool HasPicture
    {
        get
        {
            return _hasPicture;
        }
    }

    /// <summary>The main picture as it was last given to the view, part way between two in a blend: where it was seen from and through which lens.</summary>
    public CameraSetup Picture
    {
        get
        {
            return _picture;
        }
    }

    /// <summary>
    /// The mood file laid over all, the lens included (<see cref="MoodDirector.Top"/>), read again when it changes: the editor's View
    /// tab, or the command line's <c>--mood</c>; null for none.
    /// </summary>
    public string? TopMood
    {
        get { return _topMood; }
        set { _topMood = value; }
    }

    /// <summary>
    /// For a game without presentation: its kinds are read and kept by nothing, quietly, and its effects are read and do nothing, so
    /// the same scenes and scripts load with and without it.
    /// </summary>
    public static void LeaveOut(ComponentKinds kinds, RuleTypes rules)
    {
        kinds.LeaveOut(CameraKind.Key);
        kinds.LeaveOut(FollowKind.Key);
        kinds.LeaveOut(BoomKind.Key);
        kinds.LeaveOut(CameraRailKind.Key);
        RegisterEffects(null, rules);
    }

    /// <summary>
    /// Shows the main picture through the camera from this frame, its lens finishing the mood; a new camera is a cut, so the frame
    /// history starts afresh. None leaves the main view and the lens to whoever sets them.
    /// </summary>
    public void Show(Entity camera)
    {
        _between = false;
        _lensSeconds = 0;
        _shown = camera;
        _shownId = EntityId.None;
        if (!camera.IsNone)
        {
            _shownId = _names.GetId(camera);
        }

        if (camera.IsNone)
        {
            Mood.SetLens(null, 0);
        }
    }

    /// <summary>
    /// Shows the main picture, for this frame, part way from a picture toward the camera's by the weight, and the camera's lens
    /// blending in over the seconds when it is another: called each frame of a blend, the picture moves there with no cut, and
    /// showing the camera once the blend ends is no cut either.
    /// </summary>
    public void ShowBetween(in CameraSetup from, Entity camera, float weight, float lensSeconds)
    {
        Show(camera);
        _between = true;
        _from = from;
        _weight = weight;
        _lensSeconds = lensSeconds;
    }

    /// <summary>Shows another view (a stage in a menu, a picture in a picture) through the camera; none lets it go.</summary>
    public void Show(RenderView view, Entity camera)
    {
        if (_graphics is not null && ReferenceEquals(view, _graphics.MainView))
        {
            Show(camera);
            return;
        }

        int found = -1;
        for (int i = 0; i < _viewCount; i++)
        {
            if (ReferenceEquals(_views[i], view))
            {
                found = i;
            }
        }

        if (camera.IsNone)
        {
            if (found >= 0)
            {
                _viewCount--;
                _views[found] = _views[_viewCount];
                _viewCameras[found] = _viewCameras[_viewCount];
                _viewIds[found] = _viewIds[_viewCount];
                _viewDrawn[found] = _viewDrawn[_viewCount];
                _views[_viewCount] = null;
            }

            return;
        }

        if (found < 0)
        {
            if (_viewCount == _views.Length)
            {
                int size = _views.Length * 2;
                Array.Resize(ref _views, size);
                Array.Resize(ref _viewCameras, size);
                Array.Resize(ref _viewIds, size);
                Array.Resize(ref _viewDrawn, size);
            }

            found = _viewCount;
            _views[found] = view;
            _viewDrawn[found] = Entity.None;
            _viewCount++;
        }

        _viewCameras[found] = camera;
        _viewIds[found] = _names.GetId(camera);
    }

    /// <summary>The camera an effect means: the one of the id, or the camera shown for none; none when it is no camera.</summary>
    public Entity FindCamera(EntityId id)
    {
        Entity camera = Shown;
        if (!id.IsNone)
        {
            camera = _names.Find(id);
        }

        if (camera.IsNone || !Cameras.Has(camera))
        {
            return Entity.None;
        }

        return camera;
    }

    /// <summary>
    /// Once a frame after the transforms: while the game runs, the sequences and then the followers, riders and booms by its seconds;
    /// while edited, the booms placed at once (the editor shows where their cameras look from); always, every camera's shown pose, shaken and punched by the same seconds (held while paused or edited).
    /// </summary>
    public void Update(float seconds, bool simulating)
    {
        if (simulating)
        {
            Sequences.Update(seconds);
            Follows.Update(seconds);
            CameraRails.Update(seconds);
            Booms.Update(seconds);
        }
        else
        {
            Booms.Place();
        }

        Cameras.Update(seconds);
    }

    /// <summary>
    /// Once a frame before drawing, by real seconds: the lens of the camera shown, the mood built, and every view directed here given
    /// its camera's shown pose, cut when its camera changed.
    /// </summary>
    public void Present(float seconds)
    {
        Refind(ref _shown, _shownId);
        if (!_shown.IsNone && !Cameras.Has(_shown))
        {
            Show(Entity.None);
        }

        _hasPicture = !_shown.IsNone;
        if (_hasPicture)
        {
            string path = Cameras.GetLens(_shown);
            Lens? lens = null;
            if (path.Length > 0)
            {
                lens = Library.FindLens(path);
            }

            Mood.SetLens(lens, _lensSeconds);
            CameraSetup setup = Cameras.GetSetup(_shown);
            if (_between)
            {
                setup = CameraBlend.Between(in _from, in setup, _weight);
            }

            _picture = setup;
        }

        bool between = _between;
        _between = false;
        MoodFile? top = null;
        if (_topMood is not null)
        {
            top = Library.FindMood(_topMood);
        }

        Mood.Top = top;
        Mood.Update(seconds);
        if (_graphics is null)
        {
            return;
        }

        if (!_shown.IsNone)
        {
            RenderView main = _graphics.MainView;
            main.Camera = _picture;
            if (_shown != _drawn)
            {
                _drawn = _shown;
                if (!between)
                {
                    main.Cut = true;
                    _cuts++;
                }
            }
        }

        for (int i = 0; i < _viewCount; i++)
        {
            Refind(ref _viewCameras[i], _viewIds[i]);
            Entity camera = _viewCameras[i];
            if (!Cameras.Has(camera))
            {
                continue;
            }

            Direct(_views[i]!, camera, ref _viewDrawn[i]);
        }
    }

    public void GetStatistics(ref DirectionStatistics statistics)
    {
        statistics.Cameras = Cameras.Count;
        statistics.Follows = Follows.Count;
        statistics.Booms = Booms.Count;
        statistics.Riders = CameraRails.Count;
        statistics.Sequences = Sequences.Count;
        statistics.Casts = Booms.Casts;
        statistics.Layers = Mood.LayerCount;
        statistics.MoodBuilds = Mood.Builds;
        statistics.Cuts = _cuts;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Library.Dispose();
    }

    // A camera that is no camera any more (its scene laid back or left and come back to) is found again by its id.
    private void Refind(ref Entity camera, EntityId id)
    {
        if (camera.IsNone || Cameras.Has(camera) || id.IsNone)
        {
            return;
        }

        Entity again = _names.Find(id);
        if (!again.IsNone && Cameras.Has(again))
        {
            camera = again;
        }
    }

    private void Direct(RenderView view, Entity camera, ref Entity drawn)
    {
        view.Camera = Cameras.GetSetup(camera);
        if (camera != drawn)
        {
            view.Cut = true;
            drawn = camera;
            _cuts++;
        }
    }

    private void RegisterTarget(TagRegistry tags, string name, ToolTargetType type, TransformManager transforms)
    {
        Tag tag = tags.Declare(name);
        ToolTarget target = new ToolTarget(type, transforms, Cameras, CameraRails, Booms);
        Targets.Register(tag, target);
    }

    private static void RegisterEffects(DirectionManager? direction, RuleTypes rules)
    {
        EffectReader reader = new EffectReader(direction);
        rules.RegisterEffect(ShakeCameraEffect.Name, reader.ReadShake);
        rules.RegisterEffect(PunchCameraEffect.Name, reader.ReadPunch);
        rules.RegisterEffect(PlaySequenceEffect.Name, reader.ReadPlay);
        rules.SetEntity(ShakeCameraEffect.Name, "camera");
        rules.SetEntity(PunchCameraEffect.Name, "camera");
    }

    private sealed class EffectReader
    {
        private readonly DirectionManager? _direction;

        public EffectReader(DirectionManager? direction)
        {
            _direction = direction;
        }

        public ShakeCameraEffect ReadShake(FieldReader fields)
        {
            return ShakeCameraEffect.Read(_direction, fields);
        }

        public PunchCameraEffect ReadPunch(FieldReader fields)
        {
            return PunchCameraEffect.Read(_direction, fields);
        }

        public PlaySequenceEffect ReadPlay(FieldReader fields)
        {
            return PlaySequenceEffect.Read(_direction, fields);
        }
    }
}
