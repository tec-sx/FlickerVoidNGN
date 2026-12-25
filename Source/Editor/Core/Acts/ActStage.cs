using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Creations;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Core.Undo;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Acts;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Acts;

/// <summary>
/// An act on the workshop's ground: whoever stands in for its roles on their marks, posed at the time the lanes show, and as ghosts
/// others of another size. Marks, the points where hands meet and where everybody comes from are dragged on the ground, a mark is
/// turned by its handle, and one that can't be stood on tells why.
/// </summary>
public sealed partial class ActStage : CreationStage, ITimelinePreview
{
    /// <summary>The path the stage's scene is shown under; no file has it.</summary>
    public const string ScenePath = "Editor/Act/Stage.slscene";

    private const string GroundMaterial = "Engine/Rendering/Materials/Concrete.slmat";
    private const ulong FirstId = 0x5E1EC7ED00000510;
    private const ulong FirstGhostId = 0x5E1EC7ED00000530;
    private const ulong FirstPieceId = 0x5E1EC7ED00000550;
    private const float GroundSize = 60;
    private const float Over = 0.012f;
    private const float Radius = 0.26f;
    private const float Handle = 0.5f;
    private const float NearPixels = 14;
    private const float Snap = 0.05f;
    private const float SnapDegrees = 5;
    private const int AskAfter = 4;

    private static readonly EntityId GroundId = new EntityId(0x5E1EC7ED00000501);
    private static readonly EntityId LampId = new EntityId(0x5E1EC7ED00000502);
    private static readonly Vector4 SpotColor = new Vector4(1, 0.72f, 0.22f, 0.95f);
    private static readonly Vector4 WrongColor = new Vector4(0.95f, 0.28f, 0.2f, 1);
    private static readonly Vector4 Lit = new Vector4(1, 0.9f, 0.5f, 1);

    private enum GripType
    {
        None,
        Mark,
        Facing,
        Meet,
        Start,
        Piece,
    }

    private readonly IActEditing _editing;
    private readonly Entity[] _cast = new Entity[ActFile.MostRoles];
    private readonly Entity[] _others = new Entity[ActFile.MostRoles];
    private readonly Entity[] _now = new Entity[2 * ActFile.MostRoles];
    private readonly IReadOnlyList<ActPiece> _pieces = ActPiece.MakeAll();
    private readonly ActRefusal[] _why = new ActRefusal[ActFile.MostVersions];
    private readonly List<CharacterLabel> _labels = new List<CharacterLabel>();
    private ActRehearsal? _rehearsal;
    private int _revision = -1;
    private float _time;
    private int _waits;
    private bool _isShown;
    private bool _hidesMarks;
    private GripType _held;
    private GripType _met;
    private int _heldIndex;
    private int _metIndex = -1;
    private Vector3 _pressed;
    private float _level;
    private Vector2 _from;
    private float _fromDegrees;

    public ActStage(EditorScene scene, EditorCamera camera, string path, UndoHistory history, Func<bool> save, IActEditing editing)
        : base(scene, camera, ScenePath, path, history, save)
    {
        _editing = editing;
        Show();
    }

    /// <summary>What can be put on the stage to try the versions on.</summary>
    public IReadOnlyList<ActPiece> Pieces
    {
        get { return _pieces; }
    }

    /// <summary>The role's mark as it is laid now: to the right of the spot and ahead of it.</summary>
    public Vector2 GetOffset(int role)
    {
        ActLayout? layout = _rehearsal?.Layout;
        if (layout is null)
        {
            return Vector2.Zero;
        }

        Vector3 offset = layout.GetOffset(role);
        return new Vector2(offset.X, offset.Z);
    }

    public void PutPiece(ActPiece piece, bool isThere)
    {
        piece.IsThere = isThere;
        StandAnew();
    }

    public override IReadOnlyList<CharacterLabel> Labels
    {
        get { return _labels; }
    }

    public override void GetBounds(out Vector3 low, out Vector3 high)
    {
        low = new Vector3(-0.6f, 0, -0.6f);
        high = new Vector3(0.6f, 1.8f, 0.6f);
    }

    /// <summary>Stands those in who are chosen now; what a drag changes is stood there when it is let go, as a scene is loaded for it.</summary>
    public void ShowCast()
    {
        if (_held == GripType.None)
        {
            Show();
        }
    }

    /// <summary>A binding of an act is its role, or the spot.</summary>
    public IReadOnlyList<TimelineChoice> FindChoices(string setup, TimelineBinding binding)
    {
        return new TimelineChoice[] { TimelineChoice.Of(binding.Name) };
    }

    /// <summary>The places of the spot: the points where hands meet, those on things too.</summary>
    public IReadOnlyList<string> FindPlaces(TimelineChoice entity)
    {
        ActFile? file = _editing.File;
        if (entity.Entity != ActFile.SpotName || file is null || _editing.Shown < 0)
        {
            return Array.Empty<string>();
        }

        ActMeet[] meets = file.Versions[_editing.Shown].Meets;
        string[] names = new string[meets.Length];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = meets[i].Name;
        }

        return names;
    }

    /// <summary>Shows the act at the request's time; the picture is the viewport's, so the shot only says who is a character.</summary>
    public TimelineShot? Show(TimelinePreviewRequest request)
    {
        _time = request.Time;
        Follow();
        ActFile? file = _editing.File;
        if (!_isShown || file is null)
        {
            return null;
        }

        List<ShotFigure> figures = new List<ShotFigure>();
        for (int role = 0; role < file.People; role++)
        {
            AddScopes(request.File, _cast[role]);
            ShotFigure? figure = SceneTimelinePreview.ReadFigure(Scene.Game, file.Roles[role].Name, file.Roles[role].Name, _cast[role], false);
            if (figure is not null)
            {
                figures.Add(figure);
            }
        }

        return new TimelineShot(figures, Array.Empty<ShotBox>(), Array.Empty<ShotMark>(), Array.Empty<ShotLine>(), Vector3.UnitY, 1);
    }

    public void Close()
    {
        EndRehearsal();
    }

    public override void Update()
    {
        base.Update();
        Follow();
        AskWhy();
    }

    public override bool KeyPressed(ViewportKey key, ChordModifiers modifiers)
    {
        if (key == ViewportKey.Escape)
        {
            return LetGo();
        }

        KeyBinding? binding = Scene.Tools.Bindings.Find(ActKeys.Section, key, modifiers);
        if (binding is null)
        {
            return false;
        }

        SetupTimelinesViewModel lanes = _editing.Lanes;
        switch (binding.Id)
        {
            case ActKeys.Play:
                lanes.TogglePlay();
                break;
            case ActKeys.Back:
                lanes.StepFrames(-1);
                break;
            case ActKeys.On:
                lanes.StepFrames(1);
                break;
            case ActKeys.Start:
                lanes.ToStart();
                break;
            case ActKeys.End:
                lanes.ToEnd();
                break;
            case ActKeys.Round:
                lanes.IsLooping = !lanes.IsLooping;
                break;
            case ActKeys.Ghost:
                _editing.ToggleGhost();
                break;
            case ActKeys.Marks:
                _hidesMarks = !_hidesMarks;
                break;
            case ActKeys.Version:
                _editing.ShowNextVersion();
                break;
            case ActKeys.Lacks:
                _editing.ToggleLacks();
                break;
            default:
                // The number from 1 the role's key ends with.
                _editing.ShowAlone(binding.Id[binding.Id.Length - 1] - '1');
                break;
        }

        return true;
    }

    public override void PointerPressed(Vector2 pixel, int width, int height)
    {
        Find(pixel, width, height);
        _held = _met;
        _heldIndex = _metIndex;
        if (_held == GripType.None)
        {
            _editing.ChooseRole(-1);
            return;
        }

        if (_held == GripType.Meet)
        {
            _editing.ChooseMeet(_heldIndex);
            _from = _editing.File!.Versions[_editing.Shown].Meets[_heldIndex].At;
            History.BeginGroup("Move " + _editing.File.Versions[_editing.Shown].Meets[_heldIndex].Name);
        }
        else if (_held == GripType.Mark || _held == GripType.Facing)
        {
            _editing.ChooseRole(_heldIndex);
            ActVersion version = _editing.File!.Versions[_editing.Shown];
            ActMark mark = version.Marks[_heldIndex];
            _from = IsOnRing(version, _heldIndex) ? GetOffset(_heldIndex) : mark.At;
            _fromDegrees = float.RadiansToDegrees(mark.Facing);
            History.BeginGroup("Move " + _editing.File.Roles[_heldIndex].Name);
        }
        else if (_held == GripType.Start)
        {
            _editing.ChooseRole(_heldIndex);
        }

        _level = GetHeldHeight(pixel, width, height);
        TryMeetGround(pixel, width, height, _level, out _pressed);
    }

    public override void PointerMoved(Vector2 pixel, int width, int height)
    {
        if (_held == GripType.None)
        {
            Find(pixel, width, height);
            return;
        }

        Vector3 at;
        if (!TryMeetGround(pixel, width, height, _level, out at))
        {
            return;
        }

        if (_held == GripType.Piece || _held == GripType.Start)
        {
            if (_held == GripType.Piece)
            {
                _pieces[_heldIndex].Place += at - _pressed;
            }
            else
            {
                MoveStart(_heldIndex, at);
            }

            _pressed = at;
            return;
        }

        // Who looks along Z, as the spot does, has their right at -X.
        Vector2 moved = new Vector2(_pressed.X - at.X, at.Z - _pressed.Z);
        Vector2 place = ToSnap(_from + moved);
        if (_held == GripType.Meet)
        {
            _editing.MoveMeet(_heldIndex, place);
        }
        else if (_held == GripType.Mark)
        {
            _editing.MoveMark(_heldIndex, place, _fromDegrees);
        }
        else
        {
            Vector3 way = at - _rehearsal!.Layout!.GetMark(_heldIndex);
            float degrees = float.RadiansToDegrees(MathF.Atan2(way.X, way.Z));
            degrees = MathF.Round(degrees / SnapDegrees) * SnapDegrees;
            _editing.MoveMark(_heldIndex, _from, degrees);
        }
    }

    public override void PointerLeft()
    {
        if (_held == GripType.None)
        {
            _met = GripType.None;
        }
    }

    public override void PointerReleased()
    {
        GripType held = _held;
        _held = GripType.None;
        if (held == GripType.Mark || held == GripType.Facing || held == GripType.Meet)
        {
            History.EndGroup();
        }

        if (held != GripType.None)
        {
            StandAnew();
        }
    }

    public override void Dispose()
    {
        if (_held != GripType.None)
        {
            PointerReleased();
        }

        EndRehearsal();
        base.Dispose();
    }

    // Stands the cast again where the file, the part or the scene is another, and plays on to the time shown.
    private void Follow()
    {
        ActFile? file = _editing.File;
        ActsExtension? extension;
        Straylight.Framework.Game game = Scene.Game;
        if (file is null || _editing.Shown < 0 || !game.Modules.TryGet(out extension))
        {
            EndRehearsal();
            return;
        }

        ActsExtension acts = extension!;
        bool isAnother = !_isShown || _rehearsal!.Layout is null || _revision != _editing.Revision || !ReferenceEquals(_rehearsal, acts.Acts.Rehearsal);
        for (int role = 0; role < ActFile.MostRoles; role++)
        {
            bool isRole = role < file.Roles.Length;
            _now[role] = isRole ? game.Names.Find(IdOf(role)) : Entity.None;
            _now[ActFile.MostRoles + role] = isRole ? game.Names.Find(GhostIdOf(role)) : Entity.None;
            isAnother |= _now[role] != _cast[role] || _now[ActFile.MostRoles + role] != _others[role];
        }

        if (isAnother)
        {
            EndRehearsal();
            _now.AsSpan(0, ActFile.MostRoles).CopyTo(_cast);
            _now.AsSpan(ActFile.MostRoles).CopyTo(_others);
            _revision = _editing.Revision;
            _rehearsal = acts.Acts.Rehearsal;
            _isShown = _rehearsal.Show(file, _editing.Shown, _cast, _others);
            if (_isShown)
            {
                _waits = AskAfter;
                _editing.Lanes.Refresh();
            }
        }

        if (_isShown)
        {
            float time;
            ActStateType part = _editing.FindPart(_time, out time);
            _rehearsal!.PlayTo(part, time);
        }
    }

    // Asked a few frames on, once all of the stage is there and a drag has come to rest.
    private void AskWhy()
    {
        if (!_isShown || _waits == 0)
        {
            return;
        }

        _waits--;
        if (_waits > 0)
        {
            return;
        }

        Array.Clear(_why);
        _rehearsal!.Ask(_why);
        TellWhy(_editing.File!);
    }

    private void TellWhy(ActFile file)
    {
        string[] lacks = new string[file.Versions.Length];
        for (int version = 0; version < lacks.Length; version++)
        {
            lacks[version] = _why[version].Type == ActRefusalType.None ? string.Empty : _why[version].Describe(file, Scene.Game);
        }

        _editing.Tell(lacks);
    }

    // A new clip may play into any scope that somebody there has.
    private void AddScopes(PoseGraphFile setup, Entity entity)
    {
        PoseGraphInstance? played = entity.IsNone ? null : Scene.Game.Animation.Animators.GetInstance(entity);
        for (int i = 0; played is not null && i < played.Graph.Scopes.Count; i++)
        {
            string scope = played.Graph.Scopes[i];
            if (!setup.Scopes.Contains(scope))
            {
                setup.Scopes.Add(scope);
            }
        }
    }

    private void EndRehearsal()
    {
        if (_isShown)
        {
            _rehearsal!.End();
        }

        _isShown = false;
    }

    // A point of a thing is where the thing has it now.
    private Vector3 GetMeet(ActVersion version, int index)
    {
        AnimationTarget target;
        if (Scene.Game.Animation.Timelines.TryPlace(_rehearsal!.Spot, version.Meets[index].Name, out target))
        {
            return target.Position;
        }

        return _rehearsal.Layout!.GetMeet(index);
    }

    // How high over the ground it is taken hold of: what is dragged stays under the pointer at that height.
    private float GetHeldHeight(Vector2 pixel, int width, int height)
    {
        switch (_held)
        {
            case GripType.Meet:
                return GetMeet(_editing.File!.Versions[_editing.Shown], _heldIndex).Y;
            case GripType.Mark:
            case GripType.Facing:
                return _rehearsal!.GetStand(_heldIndex).Y;
            case GripType.Piece:
                ActPiece piece = _pieces[_heldIndex];
                Ray ray = Camera.GetRay(pixel, width, height);
                float distance;
                ray.IntersectBox(piece.Place + piece.Low, piece.Place + piece.High, out distance);
                return ray.Origin.Y + (distance * ray.Direction.Y);
            default:
                return 0;
        }
    }

    private bool TryMeetGround(Vector2 pixel, int width, int height, float level, out Vector3 at)
    {
        Ray ray = Camera.GetRay(pixel, width, height);
        return ray.IntersectPlane(new Vector3(0, level, 0), Vector3.UnitY, out at);
    }

    private bool LetGo()
    {
        if (_editing.ChosenRole < 0 && _editing.ChosenMeet < 0)
        {
            return false;
        }

        _editing.ChooseRole(-1);
        return true;
    }
}
