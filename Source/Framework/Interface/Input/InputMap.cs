using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input;

/// <summary>
/// What the player can mean and how: the actions with their bindings, the contexts that say which actions are read in a situation,
/// and the world, the context read outside every other (none: every action is). A project's map is an <c>.slinput</c> file:
/// <c>{ "actions": [ { "id": "Input.Move", "bindings": [ { "key": "W", "value": [0, 1] }, { "stick": "Left" } ] }, { "id": "Input.Skip",
/// "hold": 0.6, "bindings": [ { "key": "Space" }, { "gamepad": "South" } ] } ], "contexts": [ { "id": "Input.Context.World",
/// "actions": [ "Input.Move" ] } ], "world": "Input.Context.World" }</c>; a binding names a <c>key</c>, a mouse <c>button</c>,
/// <c>mouseMovement</c>, <c>scroll</c>, a <c>gamepad</c> button, an <c>axis</c> or a <c>stick</c>, and how far those go before
/// they count as down (<c>"travel": 0.3</c>, half when left out).
/// </summary>
public sealed class InputMap
{
    public const string Extension = ".slinput";

    /// <summary>The most a binding's value scales what drives it by, either way.</summary>
    public const float MostValue = 1000;

    /// <summary>The longest an action is held before it counts as held, in seconds.</summary>
    public const float MostHold = 60;

    private static readonly JsonDocumentOptions Options = CreateOptions();

    public readonly List<ActionBindings> Actions;
    public readonly List<InputContext> Contexts;
    public Tag World;

    public InputMap()
    {
        Actions = new List<ActionBindings>();
        Contexts = new List<InputContext>();
    }

    /// <summary>
    /// The map a file's text holds, its tags declared; what it can't read is told in <paramref name="problems"/> and left out. Null,
    /// and told, for a text that is no JSON object.
    /// </summary>
    public static InputMap? Read(string json, string path, TagRegistry tags, List<string> problems)
    {
        JsonDocument? document = Parse(json, path, problems);
        if (document is null)
        {
            return null;
        }

        InputMap map = new InputMap();
        FieldReader fields = FieldReader.ForFile(document.RootElement, path, problems);
        JsonElement list;
        if (fields.TryGetList("actions"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                map.ReadAction(in fields, item, path, tags);
            }
        }

        if (fields.TryGetList("contexts"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                map.ReadContext(in fields, item, path, tags);
            }
        }

        Tag world = fields.Tag("world"u8, tags);
        if (!world.IsNone && map.FindContext(world) is null)
        {
            fields.Tell("world"u8, "'" + tags.GetName(world) + "' is not a context of the map, so every action is read outside the contexts.");
            world = Tag.None;
        }

        map.World = world;
        fields.TellUnread();
        document.Dispose();
        return map;
    }

    public ActionBindings? FindAction(Tag action)
    {
        for (int i = 0; i < Actions.Count; i++)
        {
            if (Actions[i].Action == action)
            {
                return Actions[i];
            }
        }

        return null;
    }

    public InputContext? FindContext(Tag context)
    {
        for (int i = 0; i < Contexts.Count; i++)
        {
            if (Contexts[i].Context == context)
            {
                return Contexts[i];
            }
        }

        return null;
    }

    /// <summary>Whether a context reads both actions; any two are, outside the contexts, when the map names no world.</summary>
    public bool AreReadTogether(Tag first, Tag second)
    {
        if (World.IsNone)
        {
            return true;
        }

        for (int i = 0; i < Contexts.Count; i++)
        {
            List<Tag> actions = Contexts[i].Actions;
            if (actions.Contains(first) && actions.Contains(second))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Another action the same key, button or axis drives where this one is read too, so binding it here would drive both; none when
    /// there is no such action, or for the mouse's movement, its wheel and the sticks, which never clash.
    /// </summary>
    public Tag FindClash(Tag action, in InputBinding input)
    {
        if (!input.IsPressable)
        {
            return Tag.None;
        }

        for (int i = 0; i < Actions.Count; i++)
        {
            ActionBindings other = Actions[i];
            if (other.Action == action || !Drives(other, in input))
            {
                continue;
            }

            if (AreReadTogether(action, other.Action))
            {
                return other.Action;
            }
        }

        return Tag.None;
    }

    /// <summary>A map whose actions and contexts change apart from this one's.</summary>
    public InputMap Copy()
    {
        InputMap copy = new InputMap();
        for (int i = 0; i < Actions.Count; i++)
        {
            copy.Actions.Add(Actions[i].Copy());
        }

        for (int i = 0; i < Contexts.Count; i++)
        {
            copy.Contexts.Add(Contexts[i].Copy());
        }

        copy.World = World;
        return copy;
    }

    private static bool Drives(ActionBindings action, in InputBinding input)
    {
        List<InputBinding> bindings = action.Bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            if (bindings[i].SharesInput(in input))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The JSON object of a file, comments and trailing commas let be; null, and told, for any other text.</summary>
    internal static JsonDocument? Parse(string json, string path, List<string> problems)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, Options);
        }
        catch (JsonException exception)
        {
            problems.Add(path + " is not valid JSON, so it was not read: " + exception.Message);
            return null;
        }

        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            document.Dispose();
            problems.Add(path + " is not an object, so it was not read.");
            return null;
        }

        return document;
    }

    /// <summary>The input an object names and the value it adds; none, and told, when it names none there is.</summary>
    internal static InputBinding ReadBinding(in FieldReader fields)
    {
        if (!fields.IsObject)
        {
            return InputBinding.None;
        }

        BindingKindType kind = BindingKindType.None;
        int code = 0;
        string? key = fields.Text("key"u8);
        string? button = fields.Text("button"u8);
        string? pad = fields.Text("gamepad"u8);
        string? axis = fields.Text("axis"u8);
        string? stick = fields.Text("stick"u8);
        if (key is not null)
        {
            Key named;
            if (!InputNames.TryParseKey(key, out named))
            {
                return TellUnknown(in fields, "key"u8, key, "a key");
            }

            kind = BindingKindType.Key;
            code = (int)named;
        }
        else if (button is not null)
        {
            MouseButton named;
            if (!InputNames.TryParseMouseButton(button, out named))
            {
                return TellUnknown(in fields, "button"u8, button, "a mouse button");
            }

            kind = BindingKindType.MouseButton;
            code = (int)named;
        }
        else if (pad is not null)
        {
            GamepadButton named;
            if (!InputNames.TryParseGamepadButton(pad, out named))
            {
                return TellUnknown(in fields, "gamepad"u8, pad, "a gamepad's button");
            }

            kind = BindingKindType.GamepadButton;
            code = (int)named;
        }
        else if (axis is not null)
        {
            GamepadAxis named;
            if (!InputNames.TryParseGamepadAxis(axis, out named))
            {
                return TellUnknown(in fields, "axis"u8, axis, "a gamepad's axis");
            }

            kind = BindingKindType.GamepadAxis;
            code = (int)named;
        }
        else if (stick is not null)
        {
            GamepadStickType named;
            if (!InputNames.TryParseGamepadStick(stick, out named))
            {
                return TellUnknown(in fields, "stick"u8, stick, "a stick (Left or Right)");
            }

            kind = BindingKindType.GamepadStick;
            code = (int)named;
        }
        else if (fields.Switch("mouseMovement"u8, false))
        {
            kind = BindingKindType.MouseMovement;
        }
        else if (fields.Switch("scroll"u8, false))
        {
            kind = BindingKindType.Scroll;
        }
        else
        {
            fields.TellWhole("names no key, button, axis or stick, so it is left out.");
            return InputBinding.None;
        }

        Vector2 value = InputBinding.GetDefaultValue(kind);
        Span<float> numbers = stackalloc float[2];
        if (fields.Numbers("value"u8, numbers))
        {
            Vector2 read = new Vector2(numbers[0], numbers[1]);
            value = Vector2.Clamp(read, new Vector2(-MostValue), new Vector2(MostValue));
            if (value != read)
            {
                fields.Tell("value"u8, "is beyond " + MostValue.ToString(CultureInfo.InvariantCulture) + " either way, so it is held there.");
            }
        }

        float travel = fields.Number("travel"u8, InputBinding.HalfTravel, 0.05f, 0.95f);
        return new InputBinding(kind, code, value, travel);
    }

    /// <summary>The binding as a file writes it; its value and travel only where they are not what is read when they are left out.</summary>
    internal static void WriteBinding(Utf8JsonWriter writer, in InputBinding binding)
    {
        writer.WriteStartObject();
        switch (binding.Kind)
        {
            case BindingKindType.Key:
                writer.WriteString("key"u8, InputNames.GetName((Key)binding.Code));
                break;
            case BindingKindType.MouseButton:
                writer.WriteString("button"u8, InputNames.GetName((MouseButton)binding.Code));
                break;
            case BindingKindType.MouseMovement:
                writer.WriteBoolean("mouseMovement"u8, true);
                break;
            case BindingKindType.Scroll:
                writer.WriteBoolean("scroll"u8, true);
                break;
            case BindingKindType.GamepadButton:
                writer.WriteString("gamepad"u8, InputNames.GetName((GamepadButton)binding.Code));
                break;
            case BindingKindType.GamepadAxis:
                writer.WriteString("axis"u8, InputNames.GetName((GamepadAxis)binding.Code));
                break;
            case BindingKindType.GamepadStick:
                writer.WriteString("stick"u8, InputNames.GetName((GamepadStickType)binding.Code));
                break;
        }

        Vector2 standard = InputBinding.GetDefaultValue(binding.Kind);
        if (binding.Value != standard)
        {
            writer.WriteStartArray("value"u8);
            writer.WriteNumberValue(binding.Value.X);
            writer.WriteNumberValue(binding.Value.Y);
            writer.WriteEndArray();
        }

        if (binding.Travel != InputBinding.HalfTravel)
        {
            writer.WriteNumber("travel"u8, binding.Travel);
        }

        writer.WriteEndObject();
    }

    private static InputBinding TellUnknown(in FieldReader fields, ReadOnlySpan<byte> name, string text, string expected)
    {
        fields.Tell(name, "'" + text + "' is not " + expected + ", so the binding is left out.");
        return InputBinding.None;
    }

    private void ReadAction(in FieldReader file, JsonElement data, string path, TagRegistry tags)
    {
        FieldReader fields = file.Over(data, path + ": an action");
        Tag action = fields.Tag("id"u8, tags);
        if (action.IsNone)
        {
            fields.Tell("id"u8, "names no action, so the action is left out.");
            return;
        }

        string where = path + ": " + tags.GetName(action);
        fields = file.Over(data, where);
        if (FindAction(action) is not null)
        {
            fields.TellWhole("is bound twice, so the second is left out.");
            return;
        }

        float hold = fields.Number("hold"u8, 0, 0, MostHold);
        ActionBindings read = new ActionBindings(action, hold);
        JsonElement list;
        if (fields.TryGetList("bindings"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader part = file.Over(item, where + "'s binding");
                InputBinding binding = ReadBinding(in part);
                if (!binding.IsNone)
                {
                    read.Bindings.Add(binding);
                }
            }
        }

        Actions.Add(read);
    }

    private void ReadContext(in FieldReader file, JsonElement data, string path, TagRegistry tags)
    {
        FieldReader fields = file.Over(data, path + ": a context");
        Tag id = fields.Tag("id"u8, tags);
        if (id.IsNone)
        {
            fields.Tell("id"u8, "names no context, so the context is left out.");
            return;
        }

        fields = file.Over(data, path + ": " + tags.GetName(id));
        if (FindContext(id) is not null)
        {
            fields.TellWhole("is a context twice, so the second is left out.");
            return;
        }

        InputContext context = new InputContext(id);
        List<Tag> named = new List<Tag>();
        fields.Tags("actions"u8, tags, named);
        for (int i = 0; i < named.Count; i++)
        {
            if (FindAction(named[i]) is null)
            {
                fields.Tell("actions"u8, "reads " + tags.GetName(named[i]) + ", which the map does not bind, so it is left out.");
                continue;
            }

            context.Actions.Add(named[i]);
        }

        Contexts.Add(context);
    }

    private static JsonDocumentOptions CreateOptions()
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.AllowTrailingCommas = true;
        options.CommentHandling = JsonCommentHandling.Skip;
        return options;
    }
}
