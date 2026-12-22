using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>
/// An area that switches cameras, on an entity with a <c>trigger</c>: <c>"cameraCue": { "camera": "&lt;id&gt;", "switch": "push",
/// "transition": { "type": "blend", "seconds": 1 }, "on": "both", "exitCamera": "&lt;id&gt;", "exitTransition": { ... }, "once":
/// false, "when": [ conditions ] }</c>. It switches as someone enters (<c>enter</c>), as the last one leaves (<c>exit</c>), or
/// both: going back on the way out, by a pop when it pushed, else to its exit camera or the camera live when it fired. The
/// conditions are asked about who entered and the area. Saves keep which cues that fire once have fired.
/// </summary>
internal sealed class CameraCueKind : ComponentKind
{
    public const string Key = "cameraCue";

    private readonly CameraDirector? _director;
    private readonly RuleTypes _rules;
    private readonly EntityMap _map = new EntityMap(4);
    private Row[] _rows;

    public CameraCueKind(CameraDirector? director, RuleTypes rules)
        : base(Key, 61)
    {
        SetChoices("switch", new string[] { "switch", "push", "pop" });
        SetChoices("type", CameraTransition.TypeNames);
        SetEntity("camera");
        SetEntity("exitCamera");
        SetDefaults("{ \"camera\": \"\", \"switch\": \"switch\", \"transition\": { \"type\": \"cut\", \"seconds\": 0.5 }, \"on\": \"enter\", \"exitCamera\": \"\", \"exitTransition\": { \"type\": \"cut\", \"seconds\": 0.5 }, \"once\": false, \"when\": [] }");
        SetChoices("on", new string[] { "enter", "exit", "both" });
        _director = director;
        _rules = rules;
        _rows = new Row[_map.Capacity];
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public int GetRow(Entity area)
    {
        return _map.GetRow(area);
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement item = data[i];
            if (item.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its cameraCue is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(item, this, context, i);

            Row row = new Row();
            row.Camera = fields.Id("camera"u8);
            row.ExitCamera = fields.Id("exitCamera"u8);
            string? problem;
            row.Switch = CameraReading.ReadSwitchType(fields, out problem);
            Tell(context, i, problem);
            if (row.Camera.IsNone && row.Switch != CameraSwitchType.Pop)
            {
                context.Problem(i, "its cameraCue names no camera.");
            }

            row.Transition = CameraTransition.Read(fields, "transition"u8, out problem);
            Tell(context, i, problem);
            row.ExitTransition = CameraTransition.Read(fields, "exitTransition"u8, out problem);
            Tell(context, i, problem);
            string on = fields.Text("on"u8, "enter");
            switch (on)
            {
                case "enter":
                    row.On = CameraCueOnType.Enter;
                    break;
                case "exit":
                    row.On = CameraCueOnType.Exit;
                    break;
                case "both":
                    row.On = CameraCueOnType.Both;
                    break;
                default:
                    context.Problem(i, "its cameraCue's on \"" + on + "\" is none of enter, exit and both.");
                    break;
            }

            row.Once = fields.Switch("once"u8, false);
            row.When = ConditionSet.Empty;
            JsonElement when;
            if (item.TryGetProperty("when"u8, out when))
            {
                row.When = _rules.ReadConditions(when);
                row.WhenText = when.GetRawText();
            }

            Entity entity = entities[i];
            Remove(entity);
            int at = _map.Add(entity);
            if (at == _rows.Length)
            {
                Array.Resize(ref _rows, _rows.Length * 2);
            }

            _rows[at] = row;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        int at = _map.GetRow(entity);
        writer.WriteStartObject();
        if (at >= 0)
        {
            Row row = _rows[at];
            if (!row.Camera.IsNone)
            {
                writer.WriteString("camera", row.Camera.ToString());
            }

            if (row.Switch != CameraSwitchType.Switch)
            {
                writer.WriteString("switch", CameraReading.GetName(row.Switch));
            }

            row.Transition.Write(writer, "transition");
            if (row.On == CameraCueOnType.Exit)
            {
                writer.WriteString("on", "exit");
            }
            else if (row.On == CameraCueOnType.Both)
            {
                writer.WriteString("on", "both");
            }

            if (!row.ExitCamera.IsNone)
            {
                writer.WriteString("exitCamera", row.ExitCamera.ToString());
            }

            row.ExitTransition.Write(writer, "exitTransition");
            if (row.Once)
            {
                writer.WriteBoolean("once", true);
            }

            if (row.WhenText is not null)
            {
                writer.WritePropertyName("when");
                writer.WriteRawValue(row.WhenText);
            }
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        int row;
        int moved;
        if (!_map.Remove(entity, out row, out moved))
        {
            return;
        }

        _rows[row] = _rows[moved];
        _rows[moved] = default;
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (_map.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            int at = _map.GetRow(entities[i]);
            if (at >= 0 && _rows[at].Fired)
            {
                writer.Write(names.GetId(entities[i]));
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            Entity entity = names.Find(id);
            int at = _map.GetRow(entity);
            if (at >= 0)
            {
                _rows[at].Fired = true;
            }
        }
    }

    /// <summary>Someone entered the area of the row.</summary>
    public void Enter(int at, in RuleContext context, EntityNames names)
    {
        ref Row row = ref _rows[at];
        if (_director is null || row.On == CameraCueOnType.Exit || !May(ref row, in context))
        {
            return;
        }

        row.Back = names.GetId(_director.Live);
        Fire(ref row, names);
        row.Entered = true;
    }

    /// <summary>The last one inside left the area of the row.</summary>
    public void Leave(int at, in RuleContext context, EntityNames names)
    {
        ref Row row = ref _rows[at];
        if (_director is null || row.On == CameraCueOnType.Enter)
        {
            return;
        }

        if (row.On == CameraCueOnType.Exit)
        {
            if (May(ref row, in context))
            {
                Fire(ref row, names);
            }

            return;
        }

        if (!row.Entered)
        {
            return;
        }

        row.Entered = false;
        if (row.Switch == CameraSwitchType.Push)
        {
            _director.Pop(in row.ExitTransition);
            return;
        }

        EntityId back = row.ExitCamera;
        if (back.IsNone)
        {
            back = row.Back;
        }

        Entity camera = names.Find(back);
        if (!camera.IsNone)
        {
            _director.Switch(camera, in row.ExitTransition);
        }
    }

    private void Fire(ref Row row, EntityNames names)
    {
        row.Fired = true;
        Entity camera = names.Find(row.Camera);
        if (camera.IsNone && row.Switch != CameraSwitchType.Pop)
        {
            return;
        }

        _director!.Request(row.Switch, camera, in row.Transition);
    }

    private static bool May(ref Row row, in RuleContext context)
    {
        if (row.Once && row.Fired)
        {
            return false;
        }

        return row.When.Conditions.Length == 0 || row.When.Evaluate(in context);
    }

    private static void Tell(SceneContext context, int row, string? problem)
    {
        if (problem is not null)
        {
            context.Problem(row, problem);
        }
    }

    private struct Row
    {
        public EntityId Camera;
        public EntityId ExitCamera;
        public EntityId Back;
        public CameraSwitchType Switch;
        public CameraCueOnType On;
        public CameraTransition Transition;
        public CameraTransition ExitTransition;
        public ConditionSet When;
        public string? WhenText;
        public bool Once;
        public bool Fired;
        public bool Entered;
    }
}
