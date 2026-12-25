using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Creations;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Props;

/// <summary>
/// The prop a creator makes, on the workshop's ground: its parts are chosen by a click, moved, turned and sized by handles, and new ones
/// are drawn on it; a door shows how it hangs and opens, and the whole is tried and put back.
/// </summary>
public sealed class PropStage : CreationStage
{
    /// <summary>The path the stage's scene is shown under; no file has it.</summary>
    public const string ScenePath = "Editor/Prop/Stage.slscene";

    private const string GroundMaterial = "Engine/Rendering/Materials/Concrete.slmat";
    private const float GroundSize = 60;
    private const float LightNear = 12;
    private const float LightOver = 0.06f;
    private const float Snaps = 8;

    // How long a part stands open after its opening was changed, in seconds.
    private const float ShownSeconds = 1.2f;

    private static readonly EntityId RootId = new EntityId(0x5E1EC7ED00000401);
    private static readonly EntityId GroundId = new EntityId(0x5E1EC7ED00000402);
    private static readonly EntityId HandId = new EntityId(0x5E1EC7ED00000403);
    private static readonly EntityId LampId = new EntityId(0x5E1EC7ED00000404);

    private static readonly string[] ToolNames = new string[] { "Move", "Turn", "Size", "Box", "Cylinder", "Wedge", "Door or lid", "Drawer", "Light" };
    private static readonly string[] ToolKeys = new string[] { "G", "R", "S", "B", "C", "V", "D", "F", "L" };
    private static readonly string[] ToolIcons = new string[] { "Move", "Rotate", "Scale", "Cube", "Cylinder", "Wedge", "Door", "Drawer", "PointLight" };

    private static readonly ViewportKey[] Keys = new ViewportKey[]
    {
        ViewportKey.G, ViewportKey.R, ViewportKey.S, ViewportKey.B, ViewportKey.C, ViewportKey.V, ViewportKey.D, ViewportKey.F, ViewportKey.L,
    };

    private readonly IPropEditing _editing;
    private readonly PropDrawing _drawing;
    private readonly PropGrips _grips;
    private readonly TransformGizmo _gizmo = new TransformGizmo();
    private Transform _gizmoAt;
    private PropToolType _tool;
    private int _opened = -1;
    private float _openedFor;
    private int _version = -1;

    public PropStage(EditorScene scene, EditorCamera camera, string path, UndoHistory history, Func<bool> save, IPropEditing editing)
        : base(scene, camera, ScenePath, path, history, save)
    {
        _editing = editing;
        _drawing = new PropDrawing(editing, camera);
        _grips = new PropGrips(editing, camera);
        Trial = new PropTrial(scene, camera, RootId, HandId);
        Show();
    }

    /// <summary>Raised when the prop was made again after an edit, so what follows from it can be read.</summary>
    public event Action? Made;

    public PropTrial Trial { get; }

    public PropToolType Tool
    {
        get { return _tool; }
    }

    /// <summary>What the tool in hand waits for; empty for one that waits for nothing.</summary>
    public string Hint
    {
        get
        {
            if (_tool == PropToolType.Light)
            {
                return "Click where the light goes.";
            }

            if (IsDrawingTool(_tool))
            {
                return _drawing.Hint;
            }

            return string.Empty;
        }
    }

    public override IReadOnlyList<CreationTool> Tools
    {
        get
        {
            CreationTool[] tools = new CreationTool[ToolNames.Length];
            for (int i = 0; i < tools.Length; i++)
            {
                PropToolType tool = (PropToolType)i;
                bool hasLine = tool == PropToolType.Box || tool == PropToolType.Door || tool == PropToolType.Light;
                tools[i] = new CreationTool(ToolNames[i], ToolKeys[i], ToolIcons[i], hasLine, tool == _tool);
            }

            return tools;
        }
    }

    public override void TakeTool(int tool)
    {
        Trial.Stop();
        _tool = (PropToolType)tool;
        _drawing.Take(_tool);
        _grips.ShowsSides = _tool == PropToolType.Size;
        _gizmo.Mode = GizmoMode.Select;
        if (_tool == PropToolType.Move)
        {
            _gizmo.Mode = GizmoMode.Move;
        }
        else if (_tool == PropToolType.Turn)
        {
            _gizmo.Mode = GizmoMode.Rotate;
        }

        TellTools();
    }

    public override void GetBounds(out Vector3 low, out Vector3 high)
    {
        Bounds box = PropCarpenter.GetBox(_editing.File);
        low = box.Min;
        high = box.Max;
    }

    /// <summary>Shows the scene again when it is to hold something else, such as another variant.</summary>
    public void ShowVariant()
    {
        Show();
    }

    /// <summary>Stands a part open for a moment, so that how far it goes is seen.</summary>
    public void ShowOpen(int part)
    {
        _opened = part;
        _openedFor = ShownSeconds;
    }

    public void Try(bool tries)
    {
        if (tries)
        {
            TakeTool((int)PropToolType.Move);
            _opened = -1;
            Trial.Start();
            return;
        }

        Trial.Stop();
    }

    public override bool KeyPressed(ViewportKey key, ChordModifiers modifiers)
    {
        if (modifiers != ChordModifiers.None)
        {
            return false;
        }

        if (Trial.IsRunning)
        {
            if (key == ViewportKey.Escape || key == ViewportKey.T)
            {
                Trial.Stop();
            }

            return true;
        }

        if (key == ViewportKey.T)
        {
            Try(true);
            return true;
        }

        if (key == ViewportKey.Escape)
        {
            return StepBack();
        }

        int tool = Array.IndexOf(Keys, key);
        if (tool >= 0)
        {
            TakeTool(tool);
            return true;
        }

        if (key == ViewportKey.X || key == ViewportKey.Delete)
        {
            _editing.Remove();
            return true;
        }

        return false;
    }

    public override void Advance(in ViewportInput input, float seconds)
    {
        Trial.Advance(seconds);
        if (_opened < 0)
        {
            return;
        }

        Entity prop;
        PropTable? props = Trial.FindProps(out prop);
        bool isThere = props is not null && _opened < _editing.File.Parts.Length && !props.Parts.GetEntity(prop, _opened).IsNone;
        if (_grips.Held != PropGripType.Opening)
        {
            _openedFor -= seconds;
        }

        if (isThere && _openedFor > 0)
        {
            props!.Parts.SetShare(prop, _opened, 1);
            return;
        }

        if (isThere)
        {
            props!.Parts.SetShare(prop, _opened, 0);
        }

        if (_openedFor <= 0)
        {
            _opened = -1;
        }
    }

    public override void Update()
    {
        base.Update();
        Entity prop;
        PropTable? props = Trial.FindProps(out prop);
        if (props is not null && props.Version != _version && !Trial.IsRunning)
        {
            _version = props.Version;
            Made?.Invoke();
        }
    }

    public override void PointerPressed(Vector2 pixel, int width, int height)
    {
        if (Trial.IsRunning)
        {
            Trial.Press(pixel, width, height);
            return;
        }

        if (_tool == PropToolType.Light)
        {
            PutLight(pixel, width, height);
            return;
        }

        if (IsDrawingTool(_tool))
        {
            if (_drawing.Press(pixel, width, height))
            {
                TakeTool((int)PropToolType.Move);
            }

            TellTools();
            return;
        }

        if (_grips.Press(pixel, width, height))
        {
            History.BeginGroup("Shape the prop");
            return;
        }

        if (TryGetGizmo(out _gizmoAt) && _gizmo.BeginDrag(Camera, in _gizmoAt, pixel, width, height))
        {
            string name = GetChosenName();
            History.BeginGroup("Move " + name);
            return;
        }

        Choose(pixel, width, height);
    }

    public override void PointerMoved(Vector2 pixel, int width, int height)
    {
        if (Trial.IsRunning)
        {
            Trial.Move(pixel, width, height);
            return;
        }

        if (IsDrawingTool(_tool))
        {
            _drawing.Move(pixel, width, height);
            Trial.TellChanged();
            return;
        }

        if (_grips.Held != PropGripType.None)
        {
            if (_grips.Move(pixel, width, height))
            {
                if (_grips.Held == PropGripType.Opening)
                {
                    ShowOpen(_editing.ChosenPart);
                }

                _editing.Keep();
            }

            return;
        }

        if (_gizmo.IsDragging)
        {
            DragGizmo(pixel, width, height);
            return;
        }

        _grips.Hover(pixel, width, height);
        Transform at;
        if (TryGetGizmo(out at))
        {
            _gizmo.Hover(Camera, in at, pixel, width, height);
        }
    }

    public override void PointerLeft()
    {
        _grips.Leave();
        _gizmo.Leave();
    }

    public override void PointerReleased()
    {
        Trial.Release();
        if (_grips.Held != PropGripType.None)
        {
            _grips.Release();
            History.EndGroup();
        }

        if (_gizmo.IsDragging)
        {
            _gizmo.EndDrag();
            History.EndGroup();
        }

        if (_drawing.Release())
        {
            ShowOpen(_editing.ChosenPart);
            TakeTool((int)PropToolType.Move);
        }
    }

    public override void Draw(OverlayBuilder overlay)
    {
        if (Trial.IsRunning)
        {
            return;
        }

        if (IsDrawingTool(_tool))
        {
            _drawing.Draw(overlay);
            return;
        }

        _grips.Draw(overlay);
        Transform at;
        if (TryGetGizmo(out at))
        {
            _gizmo.Draw(overlay, Camera, in at, Scene.View.Height);
        }
    }

    public override void Dispose()
    {
        PointerReleased();
        Trial.Stop();
        base.Dispose();
    }

    protected override void WriteEntities(JsonArray entities)
    {
        JsonObject ground = new JsonObject();
        ground["box"] = new JsonArray(GroundSize, 1, GroundSize);
        ground["material"] = GroundMaterial;
        AddEntity(entities, GroundId, "Ground", new Vector3(0, -1, 0), "solid", ground);
        JsonObject prop = new JsonObject();
        prop["file"] = Path;
        prop["variant"] = _editing.Variant;
        AddEntity(entities, RootId, "Prop", Vector3.Zero, PropTools.RowKind, prop);
        AddEntity(entities, HandId, "Hand", Vector3.Zero, null, null);

        // A second light from above and before it, so its form reads and it throws a shadow on the ground.
        JsonObject lamp = new JsonObject();
        lamp["range"] = 14;
        lamp["intensity"] = 15;
        lamp["castsShadows"] = true;
        AddEntity(entities, LampId, "Lamp", new Vector3(2.4f, 3.8f, 2.6f), "pointLight", lamp);
    }

    private static bool IsDrawingTool(PropToolType tool)
    {
        return tool >= PropToolType.Box && tool <= PropToolType.Drawer;
    }

    private static void AddEntity(JsonArray entities, EntityId id, string name, Vector3 position, string? kind, JsonObject? row)
    {
        JsonObject place = new JsonObject();
        place["position"] = new JsonArray(position.X, position.Y, position.Z);
        JsonObject entity = new JsonObject();
        entity["id"] = id.ToString();
        entity["name"] = name;
        entity["transform"] = place;
        if (kind is not null)
        {
            entity[kind] = row;
        }

        entities.Add(entity);
    }

    // To a millimetre.
    private static Vector3 Round(Vector3 place)
    {
        return Vector3.Round(place * 1000) / 1000;
    }

    // One thing at a time: what is being drawn, the tool, what is chosen; then the stage itself.
    private bool StepBack()
    {
        if (_drawing.IsRising || _drawing.IsSpreading)
        {
            _drawing.Cancel();
            TellTools();
            return true;
        }

        if (_tool != PropToolType.Move)
        {
            TakeTool((int)PropToolType.Move);
            return true;
        }

        if (_editing.ChosenPart >= 0 || _editing.ChosenHelper >= 0)
        {
            _editing.ChoosePart(-1);
            return true;
        }

        return false;
    }

    private void Choose(Vector2 pixel, int width, int height)
    {
        PropFile file = _editing.File;
        int helper = -1;
        float least = LightNear;
        for (int i = 0; i < file.Helpers.Length; i++)
        {
            Vector2 shown = Camera.Project(file.Helpers[i].Position, width, height);
            float far = Vector2.Distance(shown, pixel);
            if (file.Helpers[i].Type == PropHelperType.Light && far < least)
            {
                least = far;
                helper = i;
            }
        }

        if (helper >= 0)
        {
            _editing.ChooseHelper(helper);
            return;
        }

        Ray ray = Camera.GetRay(pixel, width, height);
        float distance;
        Vector3 normal;
        int part = PropSight.FindPart(file, in ray, out distance, out normal);
        _editing.ChoosePart(part);
    }

    // Just off the side that is clicked, warm as a lamp.
    private void PutLight(Vector2 pixel, int width, int height)
    {
        PropFile file = _editing.File;
        Ray ray = Camera.GetRay(pixel, width, height);
        float distance;
        Vector3 normal;
        int part = PropSight.FindPart(file, in ray, out distance, out normal);
        if (part < 0 || file.Helpers.Length == PropFile.MostHelpers)
        {
            return;
        }

        PropHelper light = new PropHelper();
        light.Type = PropHelperType.Light;
        light.Name = "Light";
        for (int number = 2; file.FindHelper(light.Name) >= 0; number++)
        {
            light.Name = "Light." + number;
        }

        Vector3 at = ray.GetPoint(distance) + (normal * LightOver);
        light.Position = Round(at);
        light.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        light.Part = -1;
        if (file.FindMoving(part) >= 0)
        {
            light.Part = file.FindMoving(part);
        }

        light.Color = new Vector3(1, 0.7f, 0.4f);
        light.Intensity = 6;
        light.Range = 4;
        light.IsOn = true;
        light.Shadows = true;
        light.GlowLook = -1;
        light.GlowFile = string.Empty;
        light.Sound = string.Empty;
        Array.Resize(ref file.Helpers, file.Helpers.Length + 1);
        file.Helpers[file.Helpers.Length - 1] = light;
        _editing.Keep();
        _editing.ChooseHelper(_editing.File.Helpers.Length - 1);
        TakeTool((int)PropToolType.Move);
    }

    private string GetChosenName()
    {
        if (_editing.ChosenHelper >= 0)
        {
            return _editing.File.Helpers[_editing.ChosenHelper].Name;
        }

        return _editing.File.Parts[_editing.ChosenPart].Name;
    }

    // The arrows stand in the middle of the part, or at the light.
    private bool TryGetGizmo(out Transform at)
    {
        at = Transform.Identity;
        PropFile file = _editing.File;
        int helper = _editing.ChosenHelper;
        int part = _editing.ChosenPart;
        if (helper >= 0)
        {
            at.Position = file.Helpers[helper].Position;
            at.Rotation = file.Helpers[helper].Rotation;
            return _gizmo.Mode == GizmoMode.Move || file.Helpers[helper].Cone > 0;
        }

        if (part < 0)
        {
            return false;
        }

        at.Position = PropCarpenter.GetBox(file, part).Center;
        at.Rotation = Quaternion.CreateFromRotationMatrix(file.Parts[part].Place);
        return true;
    }

    private void DragGizmo(Vector2 pixel, int width, int height)
    {
        PropFile file = _editing.File;
        Transform wanted = _gizmo.Drag(Camera, pixel, width, height);
        if (_gizmo.Mode == GizmoMode.Move)
        {
            wanted.Position = Settle(file, wanted.Position, height);
        }

        Matrix4x4 way = Matrix4x4.CreateTranslation(-_gizmoAt.Position);
        Quaternion turn = wanted.Rotation * Quaternion.Inverse(_gizmoAt.Rotation);
        turn = Quaternion.Normalize(turn);
        way *= Matrix4x4.CreateFromQuaternion(turn);
        way *= Matrix4x4.CreateTranslation(wanted.Position);
        if (Vector3.Distance(wanted.Position, _gizmoAt.Position) < 1e-5f && MathF.Abs(turn.W) > 0.999999f)
        {
            return;
        }

        if (_editing.ChosenHelper >= 0)
        {
            ref PropHelper helper = ref file.Helpers[_editing.ChosenHelper];
            helper.Position = wanted.Position;
            helper.Rotation = wanted.Rotation;
        }
        else
        {
            PropCarpenter.Move(file, _editing.ChosenPart, in way);
        }

        _gizmoAt = wanted;
        _editing.Keep();
    }

    // A part comes to rest beside, on and in line with the others, along the ways it is moved.
    private Vector3 Settle(PropFile file, Vector3 wanted, int height)
    {
        int part = _editing.ChosenPart;
        if (part < 0)
        {
            return Round(wanted);
        }

        float reach = Camera.WorldUnitsPerPixel(wanted, height) * Snaps;
        Vector3 half = PropCarpenter.GetBox(file, part).Extents;
        for (int axis = 0; axis < 3; axis++)
        {
            if (MathF.Abs(wanted[axis] - _gizmoAt.Position[axis]) < 1e-6f)
            {
                continue;
            }

            Vector3 along = Vector3.Zero;
            along[axis] = 1;
            float low = wanted[axis] - half[axis];
            float high = wanted[axis] + half[axis];
            float lowRests = PropSight.Snap(file, part, along, low, reach);
            float highRests = PropSight.Snap(file, part, along, high, reach);
            float moves = lowRests - low;
            if (MathF.Abs(highRests - high) < MathF.Abs(moves))
            {
                moves = highRests - high;
            }

            wanted[axis] += moves;
        }

        return wanted;
    }
}
