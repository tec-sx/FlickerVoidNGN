using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Creations;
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
/// An act on the workshop's ground: whoever stands in for its roles on their marks, posed at the time the lanes show. Marks and the
/// points where hands meet are dragged on the ground, a mark is turned by its handle, and one that can't be stood on tells why.
/// </summary>
public sealed class ActStage : CreationStage, ITimelinePreview
{
    /// <summary>The path the stage's scene is shown under; no file has it.</summary>
    public const string ScenePath = "Editor/Act/Stage.slscene";

    private const string GroundMaterial = "Engine/Rendering/Materials/Concrete.slmat";
    private const ulong FirstId = 0x5E1EC7ED00000510;
    private const float GroundSize = 60;
    private const float Over = 0.012f;
    private const float Radius = 0.26f;
    private const float Handle = 0.5f;
    private const float NearPixels = 14;
    private const float Snap = 0.05f;
    private const float SnapDegrees = 5;
    private const float WallHalf = 1.2f;
    private const int AskAfter = 4;

    private static readonly EntityId GroundId = new EntityId(0x5E1EC7ED00000501);
    private static readonly EntityId LampId = new EntityId(0x5E1EC7ED00000502);
    private static readonly EntityId WallId = new EntityId(0x5E1EC7ED00000503);
    private static readonly Vector4 SpotColor = new Vector4(1, 0.72f, 0.22f, 0.95f);
    private static readonly Vector4 WrongColor = new Vector4(0.95f, 0.28f, 0.2f, 1);
    private static readonly Vector4 Lit = new Vector4(1, 0.9f, 0.5f, 1);

    private enum GripType
    {
        None,
        Mark,
        Facing,
        Meet,
        Wall,
    }

    private readonly IActEditing _editing;
    private readonly Entity[] _cast = new Entity[ActFile.MostRoles];
    private readonly Entity[] _now = new Entity[ActFile.MostRoles];
    private readonly ActRefusal[] _why = new ActRefusal[ActFile.MostVersions];
    private readonly List<CharacterLabel> _labels = new List<CharacterLabel>();
    private ActRehearsal? _rehearsal;
    private int _revision = -1;
    private string _part = string.Empty;
    private float _time;
    private int _waits;
    private ActStateType _state;
    private bool _isShown;
    private bool _hasWall;
    private Vector3 _wall = new Vector3(0, 0, -1.1f);
    private GripType _held;
    private GripType _met;
    private int _heldIndex;
    private int _metIndex = -1;
    private Vector3 _pressed;
    private Vector2 _from;
    private float _fromDegrees;

    public ActStage(EditorScene scene, EditorCamera camera, string path, UndoHistory history, Func<bool> save, IActEditing editing)
        : base(scene, camera, ScenePath, path, history, save)
    {
        _editing = editing;
        Show();
    }

    /// <summary>Whether a wall stands on the stage, to try the versions beside one.</summary>
    public bool HasWall
    {
        get { return _hasWall; }
        set
        {
            _hasWall = value;
            Show();
        }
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

    /// <summary>Stands those in who are chosen now.</summary>
    public void ShowCast()
    {
        Show();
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

    /// <summary>Shows the part of the act at the request's time; the picture is the viewport's, so the shot only says who is a character.</summary>
    public TimelineShot? Show(TimelinePreviewRequest request)
    {
        _part = request.Timeline;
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

    public override bool KeyPressed(ViewportKey key)
    {
        switch (key)
        {
            case ViewportKey.Space:
                _editing.Lanes.TogglePlay();
                return true;
            case ViewportKey.Home:
                _editing.Lanes.ToStart();
                return true;
            case ViewportKey.Period:
                _editing.Lanes.Time += 1 / SetupTimelinesViewModel.FramesPerSecond;
                return true;
            case ViewportKey.L:
                _editing.Lanes.IsLooping = !_editing.Lanes.IsLooping;
                return true;
            case ViewportKey.V:
                _editing.ShowNextVersion();
                return true;
            case ViewportKey.Escape:
                return LetGo();
            default:
                return false;
        }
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
        else if (_held != GripType.Wall)
        {
            _editing.ChooseRole(_heldIndex);
            ActMark mark = _editing.File!.Versions[_editing.Shown].Marks[_heldIndex];
            _from = mark.At;
            _fromDegrees = float.RadiansToDegrees(mark.Facing);
            History.BeginGroup("Move " + _editing.File.Roles[_heldIndex].Name);
        }

        TryMeetGround(pixel, width, height, GetHeldHeight(), out _pressed);
    }

    public override void PointerMoved(Vector2 pixel, int width, int height)
    {
        if (_held == GripType.None)
        {
            Find(pixel, width, height);
            return;
        }

        Vector3 at;
        if (!TryMeetGround(pixel, width, height, GetHeldHeight(), out at))
        {
            return;
        }

        if (_held == GripType.Wall)
        {
            _wall += at - _pressed;
            _pressed = at;
            Show();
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
        if (_held != GripType.None && _held != GripType.Wall)
        {
            History.EndGroup();
        }

        _held = GripType.None;
    }

    public override void Draw(OverlayBuilder overlay)
    {
        _labels.Clear();
        ActFile? file = _editing.File;
        ActLayout? layout = _rehearsal?.Layout;
        if (!_isShown || file is null || layout is null)
        {
            return;
        }

        Vector3 up = new Vector3(0, Over, 0);
        overlay.AddLine(new Vector3(-0.09f, Over, 0), new Vector3(0.09f, Over, 0), SpotColor, 2);
        overlay.AddLine(new Vector3(0, Over, -0.09f), new Vector3(0, Over, 0.16f), SpotColor, 2);
        ActVersion version = file.Versions[_editing.Shown];
        ActRefusal why = _why[_editing.Shown];
        for (int role = 0; role < file.People; role++)
        {
            bool isWrong = why.Type != ActRefusalType.None && why.Role == role;
            bool isThere = !_cast[role].IsNone;
            DrawMark(overlay, layout, role, isThere, isWrong);
            string note = isWrong ? why.GetText().Text : string.Empty;
            if (isWrong || role == _editing.ChosenRole || (_met != GripType.None && _met != GripType.Meet && _metIndex == role))
            {
                _labels.Add(new CharacterLabel(layout.GetMark(role) + up, file.Roles[role].Name, CharacterLabelKind.Joint, note));
            }
        }

        for (int i = 0; i < version.Meets.Length && i < ActLayout.MostMeets; i++)
        {
            Vector3 place = GetMeet(version, i);
            bool isLit = i == _editing.ChosenMeet || (_met == GripType.Meet && _metIndex == i);
            Vector4 color = isLit ? Lit : new Vector4(1, 1, 1, 0.85f);
            Vector3 foot = new Vector3(place.X, Over, place.Z);
            overlay.AddDashedLine(foot, place, color with { W = 0.4f }, 1);
            overlay.AddHandle(place, 4, color, new Vector4(0.08f, 0.07f, 0.06f, 1));
            if (isLit)
            {
                _labels.Add(new CharacterLabel(place, version.Meets[i].Name, CharacterLabelKind.Joint));
            }
        }
    }

    public override void Dispose()
    {
        PointerReleased();
        EndRehearsal();
        base.Dispose();
    }

    protected override void WriteEntities(JsonArray entities)
    {
        JsonObject ground = new JsonObject();
        ground["box"] = new JsonArray(GroundSize, 1, GroundSize);
        ground["material"] = GroundMaterial;
        JsonObject solid = new JsonObject();
        solid["solid"] = ground;
        Add(entities, GroundId, "Ground", new Vector3(0, -1, 0), 1, solid);
        JsonObject lamp = new JsonObject();
        lamp["range"] = 16;
        lamp["intensity"] = 24;
        lamp["castsShadows"] = true;
        JsonObject light = new JsonObject();
        light["pointLight"] = lamp;
        Add(entities, LampId, "Lamp", new Vector3(2.6f, 4.2f, 2.8f), 1, light);
        if (_hasWall)
        {
            JsonObject box = new JsonObject();
            box["box"] = new JsonArray(2 * WallHalf, 2.2f, 0.16f);
            box["material"] = GroundMaterial;
            JsonObject wall = new JsonObject();
            wall["solid"] = box;
            Add(entities, WallId, "Wall", _wall, 1, wall);
        }

        ActFile? file = _editing.File;
        for (int role = 0; file is not null && role < file.Roles.Length; role++)
        {
            ActStandIn? standIn = _editing.GetStandIn(role);
            if (standIn is null)
            {
                continue;
            }

            float size = _editing.GetSize(role);
            JsonObject kinds = (JsonObject)standIn.Kinds.DeepClone();
            JsonObject? mover = kinds["mover"] as JsonObject;
            float lift = 0;
            if (mover is not null)
            {
                lift = ReadNumber(mover["groundOffset"]) * size;
                mover["groundOffset"] = lift;
            }

            Add(entities, IdOf(role), file.Roles[role].Name, new Vector3(0, lift, 0), size, kinds);
        }
    }

    private static EntityId IdOf(int role)
    {
        return new EntityId(FirstId + (ulong)role);
    }

    private static float ReadNumber(JsonNode? number)
    {
        return number is null ? 0 : (float)number;
    }

    private static Vector2 ToSnap(Vector2 at)
    {
        return new Vector2(MathF.Round(at.X / Snap) * Snap, MathF.Round(at.Y / Snap) * Snap);
    }

    private static void Add(JsonArray entities, EntityId id, string name, Vector3 position, float size, JsonObject kinds)
    {
        JsonObject place = new JsonObject();
        place["position"] = new JsonArray(position.X, position.Y, position.Z);
        if (size != 1)
        {
            place["scale"] = new JsonArray(size, size, size);
        }

        kinds["id"] = id.ToString();
        kinds["name"] = name;
        kinds["transform"] = place;
        entities.Add(kinds);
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

        bool isAnother = !_isShown || _rehearsal!.Layout is null || _revision != _editing.Revision || !ReferenceEquals(_rehearsal, extension!.Acts.Rehearsal);
        for (int role = 0; role < _now.Length; role++)
        {
            _now[role] = role < file.Roles.Length ? game.Names.Find(IdOf(role)) : Entity.None;
            isAnother |= _now[role] != _cast[role];
        }

        ActStateType state = ActStateType.Enter;
        if (_part == "Hold")
        {
            state = ActStateType.Hold;
        }
        else if (_part == "Leave")
        {
            state = ActStateType.Leave;
        }

        if (isAnother || _state != state)
        {
            EndRehearsal();
            _now.CopyTo(_cast, 0);
            _state = state;
            _revision = _editing.Revision;
            _rehearsal = extension!.Acts.Rehearsal;
            _isShown = _rehearsal.Show(file, _editing.Shown, _cast, state);
            if (_isShown)
            {
                _waits = AskAfter;
                _editing.Lanes.Refresh();
            }
        }

        if (_isShown)
        {
            _rehearsal!.PlayTo(_time);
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
            lacks[version] = _why[version].Type == ActRefusalType.None ? string.Empty : _why[version].Describe(file, Scene.Game.Names);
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

    private void DrawMark(OverlayBuilder overlay, ActLayout layout, int role, bool isThere, bool isWrong)
    {
        Vector3 up = new Vector3(0, Over, 0);
        Vector3 place = layout.GetMark(role) + up;
        float yaw = layout.GetFacing(role);
        Vector3 ahead = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
        bool isMet = _metIndex == role && (_met == GripType.Mark || _met == GripType.Facing);
        bool isLit = role == _editing.ChosenRole || isMet;
        Vector4 color = isWrong ? WrongColor : ActColors.Get(role, isThere ? 1 : 0.5f);
        Span<Vector3> disc = stackalloc Vector3[24];
        for (int i = 0; i < disc.Length; i++)
        {
            float angle = MathF.Tau * i / disc.Length;
            disc[i] = place + (Radius * new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle)));
        }

        overlay.AddFill(disc, color with { W = isLit ? 0.45f : 0.25f });
        overlay.AddLoop(disc, color, isLit ? 3 : 2, !isThere);
        overlay.AddLine(place + (ahead * Radius), place + (ahead * Handle), color, 2);
        overlay.AddDot(place + (ahead * Handle), _met == GripType.Facing && isMet ? 6 : 4, color);
    }

    // What the pointer is over: the points where hands meet first, then a mark's handle, then the mark itself.
    private void Find(Vector2 pixel, int width, int height)
    {
        _met = GripType.None;
        _metIndex = -1;
        ActFile? file = _editing.File;
        ActLayout? layout = _rehearsal?.Layout;
        if (!_isShown || file is null || layout is null)
        {
            return;
        }

        ActVersion version = file.Versions[_editing.Shown];
        float least = NearPixels;
        for (int i = 0; i < version.Meets.Length && i < ActLayout.MostMeets; i++)
        {
            Take(GripType.Meet, i, GetMeet(version, i), pixel, width, height, ref least);
        }

        for (int role = 0; role < file.People && _met == GripType.None; role++)
        {
            if (!version.Marks[role].IsSet || version.Marks[role].Stays)
            {
                continue;
            }

            float yaw = layout.GetFacing(role);
            Vector3 ahead = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
            Take(GripType.Facing, role, layout.GetMark(role) + (ahead * Handle), pixel, width, height, ref least);
        }

        Vector3 at;
        if (_met != GripType.None || !TryMeetGround(pixel, width, height, 0, out at))
        {
            return;
        }

        float nearest = Radius;
        for (int role = 0; role < file.People; role++)
        {
            Vector3 way = at - layout.GetMark(role);
            way.Y = 0;
            if (way.Length() < nearest && version.Marks[role].IsSet && !version.Marks[role].Stays)
            {
                nearest = way.Length();
                _met = GripType.Mark;
                _metIndex = role;
            }
        }

        if (_met == GripType.None && _hasWall && MathF.Abs(at.X - _wall.X) < WallHalf && MathF.Abs(at.Z - _wall.Z) < Radius)
        {
            _met = GripType.Wall;
        }
    }

    private void Take(GripType grip, int index, Vector3 place, Vector2 pixel, int width, int height, ref float least)
    {
        Vector2 shown = Camera.Project(place, width, height);
        float far = Vector2.Distance(shown, pixel);
        if (far < least)
        {
            least = far;
            _met = grip;
            _metIndex = index;
        }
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

    private float GetHeldHeight()
    {
        if (_held != GripType.Meet)
        {
            return 0;
        }

        return GetMeet(_editing.File!.Versions[_editing.Shown], _heldIndex).Y;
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
